using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MediaButler.Desktop;
using MediaButler.FileBot;
using MediaButler.Settings;
using MediaButler.Wpf.UI.Services;

namespace MediaButler.Wpf.UI.Pages;

public partial class Run : ComponentBase, IDisposable
{
    [Inject] private SettingsService SettingsSvc { get; set; } = null!;
    [Inject] private DesktopRunner Runner { get; set; } = null!;
    [Inject] private IDialogService Dialogs { get; set; } = null!;
    [Inject] private IJSRuntime JS { get; set; } = null!;

    // Ring of the most recent log lines. A full-library run emits thousands
    // of lines; keeping every line and re-materializing the whole log on
    // each append is O(n^2) and eventually janks the UI. Cap and reuse.
    private const int MaxLogLines = 2000;
    private readonly LinkedList<string> logLines = new();
    private readonly object logLock = new();
    private bool logDirty;
    private string logText = "";

    private bool busy;
    // Guards the window between a button click and its confirmation/prompt
    // dialog resolving. The dialog backdrop visually blocks other buttons
    // once rendered, but Blazor dispatches queued click events before that
    // render round-trip completes, so a fast second click (e.g. "Fix
    // Library…" then "Relocate…") could otherwise reach DialogService.Show
    // while the first request is still pending, silently overwriting it and
    // leaving the first await unresolved forever.
    private bool dialogInFlight;
    private bool dryRun = true;
    private string busyText = "Ready.";
    private string pathsLine = "";
    private string fileBotLine = "";

    // Blazor re-renders (real DOM diffing) are materially more expensive per
    // update than MAUI's native Label.Text set was. A full run can emit
    // thousands of lines, so batch UI flushes instead of rendering on every
    // single emitted line.
    private Timer? flushTimer;

    protected override void OnInitialized()
    {
        // Safety workflow: every app launch begins in dry-run mode so the
        // user can preview the planned actions before any disk mutation.
        // The toggle remains user-controllable during the session.
        SettingsSvc.Load(); // seeds defaults + manifest on a first run
        SettingsSvc.SetDryRun(true);
        RefreshHeader();

        flushTimer = new Timer(_ => FlushLog(), null, 100, 100);
    }

    /// <summary>
    /// Re-syncs the dry-run badge/checkbox and the paths/FileBot status lines
    /// from persisted settings. Called on load and after every action, and
    /// by <see cref="Layout.TabShell"/> when the window regains focus after
    /// the settings cog sent the user to MindAttic Vault: settings edited
    /// there (e.g. paths or DryRun) would otherwise keep showing stale values
    /// here, even though pipeline actions already honor the saved value.
    /// </summary>
    public void RefreshHeader()
    {
        var s = SettingsSvc.Load();
        dryRun = s.DryRun;
        pathsLine = $"Source: {s.SourcePath}    TV: {s.TvDestination}    Movies: {s.MoviesDestination}";
        var fb = FileBotClient.TryLocate(s.FileBotPath);
        fileBotLine = fb is null
            ? "FileBot: NOT FOUND — set FileBot executable in Settings (MindAttic Vault)"
            : "FileBot: " + fb;
    }

    /// <summary>Called by <see cref="Layout.TabShell"/> to re-read settings (e.g. after the settings cog).</summary>
    public void OnTabActivated()
    {
        RefreshHeader();
        StateHasChanged();
    }

    private void OnDryRunToggled()
    {
        SettingsSvc.SetDryRun(dryRun);
        RefreshHeader();
    }

    private void OnClearLog()
    {
        lock (logLock)
        {
            logLines.Clear();
            logText = "";
        }
        StateHasChanged();
    }

    private Task OnRunFull()          => ConfirmAndExecute(PipelineAction.RunFull);
    private Task OnRename()           => Execute(PipelineAction.Rename);
    private Task OnFileBotTv()        => Execute(PipelineAction.FileBotTv);
    private Task OnFileBotMovies()    => Execute(PipelineAction.FileBotMovies);
    private Task OnFileBotSubtitles() => Execute(PipelineAction.FileBotSubtitles);
    private Task OnMove()             => ConfirmAndExecute(PipelineAction.Move);
    private Task OnFixLibrary()       => PromptAndExecute(PipelineAction.FixLibraryMovies);
    private Task OnRelocate()         => PromptAndExecute(PipelineAction.Relocate);
    private Task OnScan()             => Execute(PipelineAction.Scan);
    private Task OnStatus()           => Execute(PipelineAction.Status);

    /// <summary>Runs the action, asking its <see cref="LiveConfirmation"/> first when dry-run is off.</summary>
    private async Task ConfirmAndExecute(PipelineAction action)
    {
        if (busy || dialogInFlight) return;
        if (ActionCatalog.For(action).LiveConfirmation is { } confirmation && !SettingsSvc.Load().DryRun)
        {
            bool ok;
            dialogInFlight = true;
            StateHasChanged();
            try
            {
                ok = await Dialogs.ConfirmAsync(
                    confirmation.Title,
                    confirmation.Message,
                    confirmation.AcceptText,
                    confirmation.CancelText);
            }
            finally
            {
                dialogInFlight = false;
            }
            if (!ok) { StateHasChanged(); return; }
        }
        await Execute(action);
    }

    /// <summary>
    /// Asks the action's <see cref="FolderPrompt"/>, then its <see cref="ActionChoice"/> if it has one,
    /// and runs the chosen action on that folder.
    /// </summary>
    private async Task PromptAndExecute(PipelineAction action)
    {
        if (busy || dialogInFlight) return;
        var info = ActionCatalog.For(action);
        var prompt = info.FolderPrompt!;
        var initialValue = prompt.StartsWithSourcePath ? SettingsSvc.Load().SourcePath : "";
        string? folder;
        dialogInFlight = true;
        StateHasChanged();
        try
        {
            folder = await Dialogs.PromptAsync(prompt.Title, prompt.Message, initialValue, prompt.MaxLength);
            if (string.IsNullOrWhiteSpace(folder)) return;

            if (info.Choice is { } choice)
            {
                var picked = await Dialogs.ChooseAsync(
                    choice.Title, choice.CancelText, choice.Options.Select(o => o.Label).ToArray());
                if (picked is null) return;
                action = choice.Options.First(o => o.Label == picked).Action;
            }
        }
        finally
        {
            dialogInFlight = false;
            StateHasChanged();
        }
        await Execute(action, folder);
    }

    private async Task Execute(PipelineAction action, string? folderOverride = null)
    {
        if (busy) return;
        var info = ActionCatalog.For(action);
        // The label carries the current mode so the log header announces it.
        var label = info.LabelFor(SettingsSvc.Load().DryRun);
        busy = true;
        busyText = label + " — running…";
        AppendLine($"=== {label} ===");
        StateHasChanged();
        var startedAt = DateTime.Now;

        try
        {
            var report = await Task.Run(() => Runner.Run(action, AppendLine, folderOverride));
            if (info.PrintsReport)
                AppendLine(DesktopRunner.FormatReport(SettingsSvc.Load(), report));
            var elapsed = DateTime.Now - startedAt;
            busyText = $"{label} done in {elapsed.TotalSeconds:F1}s";
        }
        catch (Exception ex)
        {
            AppendLine("!! Exception: " + ex.Message);
            busyText = label + " failed.";
        }
        finally
        {
            busy = false;
            RefreshHeader();
            StateHasChanged();
        }
    }

    private void AppendLine(string line)
    {
        lock (logLock)
        {
            logLines.AddLast(line);
            while (logLines.Count > MaxLogLines) logLines.RemoveFirst();
            logDirty = true;
        }
    }

    private void FlushLog()
    {
        string text;
        lock (logLock)
        {
            if (!logDirty) return;
            logDirty = false;
            text = string.Join(Environment.NewLine, logLines);
        }
        _ = InvokeAsync(async () =>
        {
            logText = text;
            StateHasChanged();
            try { await JS.InvokeVoidAsync("mediaButlerInterop.scrollToBottom", "log-output"); }
            catch (JSDisconnectedException) { /* window closing */ }
        });
    }

    public void Dispose() => flushTimer?.Dispose();
}
