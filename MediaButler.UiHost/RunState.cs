using MediaButler.Contract;
using MediaButler.FileBot;
using MediaButler.Pipeline;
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

    /// <summary>Publishes the first header and busy state. Like every GUI launch, it begins in dry-run mode.</summary>
    public void Start()
    {
        settings.Load(); // seeds defaults + manifest on a first run
        settings.SetDryRun(true);
        RefreshHeader();
        SetBusy(false, "Ready.");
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
                s.SourcePath,
                [.. PipelineRunner.EffectiveSources(s)],
                Destinations(s));
            state.Set(MediaButlerStatePaths.RunHeader, header);
            return header;
        }
    }

    private static IReadOnlyList<RunFolder> Destinations(MediaButlerSettings s)
    {
        List<RunFolder> folders = [new("TV", s.TvDestination), new("Movies", s.MoviesDestination)];
        // Without one, music stays where it is.
        if (!string.IsNullOrWhiteSpace(s.MusicDestination)) folders.Add(new RunFolder("Music", s.MusicDestination));
        return folders;
    }

    public void SetBusy(bool busy, string text) => state.Set(MediaButlerStatePaths.RunBusy, new RunBusy(busy, text));

    public void SetLog(RunLog log) => state.Set(MediaButlerStatePaths.RunLog, log);
}
