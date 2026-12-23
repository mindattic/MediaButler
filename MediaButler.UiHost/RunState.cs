using MediaButler.Contract;
using MediaButler.FileBot;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost;

/// <summary>
/// Publishes what the Run page shows as Electron Host state. The wording matches the WPF shell's
/// <c>Pages/Run.razor.cs</c>.
/// </summary>
public sealed class RunState(SettingsService settings, IElectronState state)
{
    // Two refreshes at once could otherwise publish the older settings last and show the wrong mode.
    private readonly Lock headerLock = new();

    /// <summary>Publishes the first value of every path. Like every GUI launch, it begins in dry-run mode.</summary>
    public void Start()
    {
        settings.Load(); // seeds defaults + manifest on a first run
        settings.SetDryRun(true);
        RefreshHeader();
        SetBusy(false, "Ready.");
        SetLog(new RunLog(0, 0));
    }

    /// <summary>Re-reads the header from the saved settings, which MindAttic Vault can change at any time.</summary>
    public RunHeader RefreshHeader()
    {
        lock (headerLock)
        {
            var s = settings.Load();
            var fileBot = FileBotClient.TryLocate(s.FileBotPath);
            var header = new RunHeader(
                s.DryRun,
                s.DryRun ? "DRY RUN" : "LIVE",
                $"Source: {s.SourcePath}    TV: {s.TvDestination}    Movies: {s.MoviesDestination}",
                fileBot is null
                    ? "FileBot: NOT FOUND — set FileBot executable in Settings (MindAttic Vault)"
                    : "FileBot: " + fileBot,
                s.SourcePath);
            state.Set(MediaButlerStatePaths.RunHeader, header);
            return header;
        }
    }

    public void SetBusy(bool busy, string text) => state.Set(MediaButlerStatePaths.RunBusy, new RunBusy(busy, text));

    /// <summary>Every call is a patch to each connected page, so callers batch rather than call per line.</summary>
    public void SetLog(RunLog position) => state.Set(MediaButlerStatePaths.RunLog, position);
}
