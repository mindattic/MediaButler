using MediaButler.Desktop;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>Result of <c>catalog.get</c>: every action, in button order.</summary>
public sealed record Catalog(IReadOnlyList<ActionInfo> Actions);

/// <summary>Result of <c>actions.run</c>: the label of the action that started.</summary>
public sealed record RunStarted(string Label);

/// <summary>The methods the Electron Run page calls. <c>docs/electron/contract.md</c> describes them.</summary>
public sealed class RunPageMethods(SettingsService settings, RunState state, LogStream log, ActionRuns runs)
{
    [HostMethod("catalog.get")]
    public Catalog GetCatalog() => new(ActionCatalog.All);

    [HostMethod("settings.setDryRun")]
    public RunHeader SetDryRun(bool dryRun) => runs.WhileIdle(() =>
    {
        settings.SetDryRun(dryRun);
        return state.RefreshHeader();
    });

    [HostMethod("settings.open")]
    public SettingsCog.Result OpenSettings() => SettingsCog.Open();

    [HostMethod("header.refresh")]
    public RunHeader RefreshHeader() => state.RefreshHeader();

    [HostMethod("log.clear")]
    public void ClearLog() => log.Clear();

    [HostMethod("actions.run")]
    public RunStarted Run(PipelineAction action, string? folder = null)
    {
        // The enum also binds from a number, which can be out of range.
        if (!Enum.IsDefined(action))
            throw new HostMethodException(JsonRpcErrorCodes.InvalidParams, "action is not a known action.");

        // Without this, a Relocate with no folder would run on the source path.
        var needsFolder = ActionCatalog.For(action).FolderPrompt is not null;
        if (needsFolder && string.IsNullOrWhiteSpace(folder))
            throw new HostMethodException(JsonRpcErrorCodes.InvalidParams, "folder is required for this action.");

        return new RunStarted(runs.Start(action, needsFolder ? folder : null));
    }
}
