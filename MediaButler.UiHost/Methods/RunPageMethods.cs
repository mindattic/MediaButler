using MediaButler.Contract;
using MediaButler.Desktop;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>
/// The contract's methods, which the Electron Run page calls. <c>docs/electron/contract.md</c> says how to use them.
/// </summary>
public sealed class RunPageMethods(SettingsService settings, RunState state, LogStream log, ActionRuns runs)
    : IMediaButlerMethods
{
    public Task<Catalog> CatalogGetAsync(CatalogGetParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(new Catalog([.. ActionCatalog.All.Select(info => info.ToContract())]));

    public Task<RunHeader> SettingsSetDryRunAsync(SettingsSetDryRunParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(runs.WhileIdle(() =>
        {
            settings.SetDryRun(parameters.DryRun);
            return state.RefreshHeader();
        }));

    public Task<SettingsOpenResult> SettingsOpenAsync(SettingsOpenParams parameters, CancellationToken cancellationToken)
    {
        var result = SettingsCog.Open();
        return Task.FromResult(new SettingsOpenResult(result.Opened, result.Message));
    }

    public Task<RunHeader> HeaderRefreshAsync(HeaderRefreshParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(state.RefreshHeader());

    public Task<LogLines> LogGetAsync(LogGetParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(log.Read());

    public Task<LogClearResult> LogClearAsync(LogClearParams parameters, CancellationToken cancellationToken)
    {
        log.Clear();
        return Task.FromResult(new LogClearResult());
    }

    public Task<RunStarted> ActionsRunAsync(ActionsRunParams parameters, CancellationToken cancellationToken)
    {
        // The enum also binds from a number, which can be out of range.
        if (!Enum.IsDefined(parameters.Action))
            throw new HostMethodException(JsonRpcErrorCodes.InvalidParams, "action is not a known action.");
        var action = parameters.Action.ToDesktop();

        // Without this, a Relocate with no folder would run on the source path.
        var needsFolder = ActionCatalog.For(action).FolderPrompt is not null;
        if (needsFolder && string.IsNullOrWhiteSpace(parameters.Folder))
            throw new HostMethodException(JsonRpcErrorCodes.InvalidParams, "folder is required for this action.");

        // A relative path would be looked up from the host's own folder.
        if (needsFolder && !(Path.IsPathFullyQualified(parameters.Folder!) && Directory.Exists(parameters.Folder)))
            throw new HostMethodException(JsonRpcErrorCodes.InvalidParams, $"The folder does not exist: {parameters.Folder}");

        return Task.FromResult(new RunStarted(
            runs.Start(action, needsFolder ? parameters.Folder : null, parameters.ConfirmedLive ?? false)));
    }
}
