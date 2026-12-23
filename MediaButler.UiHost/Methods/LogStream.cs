using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>Event <see cref="LogStream.LinesEvent"/>: consecutive log lines.</summary>
/// <param name="FirstSequence">The number of <c>Lines[0]</c>; each line after it is one higher.</param>
public sealed record LogLines(long FirstSequence, IReadOnlyList<string> Lines);

/// <summary>
/// The Run page's output log. Numbers every line and sends them to the pages in batches, because a full run
/// writes thousands. The lines are not kept here: a page keeps those numbered above
/// <see cref="RunLog.Sequence"/> minus <see cref="RunLog.Length"/>, which is also how it sees a clear.
/// </summary>
public sealed class LogStream : IDisposable
{
    public const string LinesEvent = "log.lines";

    /// <summary>How many of the newest lines the log holds, as in the WPF shell.</summary>
    public const int MaxLines = 2000;

    private static readonly TimeSpan FlushDelay = TimeSpan.FromMilliseconds(100);

    private readonly IElectronEvents events;
    private readonly RunState state;
    private readonly Timer flushTimer;

    // Taken before lineLock, and held while publishing so batches and clears go out in order.
    private readonly Lock publishLock = new();
    private readonly Lock lineLock = new();
    private readonly Queue<string> pending = new();
    private int length;
    private long sequence;

    public LogStream(IElectronEvents events, RunState state)
    {
        this.events = events;
        this.state = state;
        flushTimer = new Timer(_ => Flush());
    }

    /// <summary>Adds <paramref name="text"/>, one log line per line of text. It goes out with the next batch.</summary>
    public void Append(string text)
    {
        lock (lineLock)
        {
            if (pending.Count == 0) flushTimer.Change(FlushDelay, Timeout.InfiniteTimeSpan);
            foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
            {
                pending.Enqueue(line);
                if (pending.Count > MaxLines) pending.Dequeue();
                length = Math.Min(length + 1, MaxLines);
                sequence++;
            }
        }
    }

    /// <summary>Sends the waiting lines now.</summary>
    public void Flush()
    {
        lock (publishLock)
        {
            LogLines batch;
            RunLog position;
            lock (lineLock)
            {
                if (pending.Count == 0) return;
                batch = new LogLines(sequence - pending.Count + 1, pending.ToArray());
                position = new RunLog(length, sequence);
                pending.Clear();
            }
            events.Publish(LinesEvent, batch);
            state.SetLog(position.Length, position.Sequence);
        }
    }

    /// <summary>Empties the log on every page. Lines still waiting are dropped; numbering carries on.</summary>
    public void Clear()
    {
        lock (publishLock)
        {
            long last;
            lock (lineLock)
            {
                pending.Clear();
                length = 0;
                last = sequence;
            }
            state.SetLog(0, last);
        }
    }

    public void Dispose() => flushTimer.Dispose();
}
