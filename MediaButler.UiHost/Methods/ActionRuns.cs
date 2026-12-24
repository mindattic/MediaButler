using System.Diagnostics;
using MediaButler.Contract;
using MediaButler.Desktop;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>
/// Runs one action at a time in the background, with the log and busy wording of the WPF shell's
/// <c>Run.Execute</c>.
/// </summary>
public sealed class ActionRuns(
    DesktopRunner runner,
    SettingsService settings,
    RunState state,
    LogStream log,
    IElectronEvents events,
    ILogger<ActionRuns> logger)
{
    // Guards running together with the busy state, so the two never disagree.
    private readonly Lock gate = new();
    private bool running;

    /// <summary>Starts <paramref name="action"/> and returns its label without waiting for it to end.</summary>
    /// <param name="confirmedLive">
    /// The person agreed to this one run in LIVE mode. It is not remembered: the next run needs its own.
    /// </param>
    /// <exception cref="HostMethodException">
    /// Another action is running, or this one would move real files and nobody confirmed it.
    /// </exception>
    public string Start(Desktop.PipelineAction action, string? folder, bool confirmedLive)
    {
        string label;
        MediaButlerSettings runSettings;
        lock (gate)
        {
            ThrowIfRunning();
            var info = ActionCatalog.For(action);
            // The run uses these same settings, so MindAttic Vault can't switch it to LIVE after this check.
            runSettings = settings.Load();
            if (info.LiveConfirmation is not null && !runSettings.DryRun && !confirmedLive)
            {
                // The page may still show dry-run.
                state.RefreshHeader();
                throw new HostMethodException(
                    JsonRpcErrorCodes.Refused,
                    $"{info.LogLabel} was not started: MediaButler is in LIVE mode and this run was not confirmed. No files were moved.");
            }
            label = info.LabelFor(runSettings.DryRun);
            running = true;
            state.SetBusy(true, label + " — running…");
        }
        _ = Task.Run(() => Execute(action, label, folder, runSettings));
        return label;
    }

    /// <summary>Does <paramref name="change"/> with no action running, and none able to start until it returns.</summary>
    /// <exception cref="HostMethodException">An action is running.</exception>
    public T WhileIdle<T>(Func<T> change)
    {
        lock (gate)
        {
            ThrowIfRunning();
            return change();
        }
    }

    private void ThrowIfRunning()
    {
        if (running) throw new HostMethodException(JsonRpcErrorCodes.Busy, "An action is already running.");
    }

    private void Execute(Desktop.PipelineAction action, string label, string? folder, MediaButlerSettings runSettings)
    {
        var clock = Stopwatch.StartNew();
        string? report = null;
        string? error = null;
        string busyText;
        try
        {
            log.Append($"=== {label} ===");
            var result = runner.Run(action, log.Append, folder, runSettings);
            if (ActionCatalog.For(action).PrintsReport)
            {
                report = DesktopRunner.FormatReport(runSettings, result);
                log.Append(report);
            }
            busyText = $"{label} done in {clock.Elapsed.TotalSeconds:F1}s";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Action} failed", label);
            log.Append("!! Exception: " + ex.Message);
            report = null;
            error = ex.Message;
            busyText = label + " failed.";
        }

        try
        {
            log.Flush();
            state.RefreshHeader();
        }
        catch (Exception ex)
        {
            // The page must still leave its busy state.
            logger.LogError(ex, "The header could not be refreshed after {Action}", label);
        }

        lock (gate)
        {
            running = false;
            state.SetBusy(false, busyText);
        }
        events.Publish(
            MediaButlerEventNames.RunFinished,
            new RunFinished(action.ToContract(), label, clock.Elapsed.TotalSeconds, report, error));
    }
}
