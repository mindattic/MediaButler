using System.Diagnostics;
using MediaButler.Desktop;
using MediaButler.Settings;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>Event <see cref="ActionRuns.FinishedEvent"/>: an action ended.</summary>
/// <param name="Label">The label the log header shows, with the mode when the action has one.</param>
/// <param name="Report">The summary, already in the log; null when the action prints none or failed.</param>
/// <param name="Error">Why it failed; null when it ran to the end.</param>
public sealed record RunFinished(
    PipelineAction Action, string Label, double ElapsedSeconds, string? Report, string? Error);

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
    public const string FinishedEvent = "run.finished";

    // Guards running together with the busy state, so the two never disagree.
    private readonly Lock gate = new();
    private bool running;

    /// <summary>Starts <paramref name="action"/> and returns its label without waiting for it to end.</summary>
    /// <exception cref="HostMethodException">Another action is running.</exception>
    public string Start(PipelineAction action, string? folder)
    {
        string label;
        lock (gate)
        {
            ThrowIfRunning();
            label = ActionCatalog.For(action).LabelFor(settings.Load().DryRun);
            running = true;
            state.SetBusy(true, label + " — running…");
        }
        _ = Task.Run(() => Execute(action, label, folder));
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

    private void Execute(PipelineAction action, string label, string? folder)
    {
        var clock = Stopwatch.StartNew();
        string? report = null;
        string? error = null;
        string busyText;
        try
        {
            log.Append($"=== {label} ===");
            var result = runner.Run(action, log.Append, folder);
            if (ActionCatalog.For(action).PrintsReport)
            {
                report = DesktopRunner.FormatReport(settings.Load(), result);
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
        events.Publish(FinishedEvent, new RunFinished(action, label, clock.Elapsed.TotalSeconds, report, error));
    }
}
