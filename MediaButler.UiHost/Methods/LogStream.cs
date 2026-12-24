using MediaButler.Contract;
using MindAttic.Components.Electron.Host;

namespace MediaButler.UiHost.Methods;

/// <summary>
/// The Run page's output log. Numbers every line, holds the newest <see cref="MaxLines"/> for a page that opens or
/// reconnects, and sends new lines to the pages in batches, because a full run writes thousands.
/// </summary>
public sealed class LogStream : IDisposable
{
    /// <summary>How many of the newest lines the log holds, as in the WPF shell.</summary>
    public const int MaxLines = 2000;

    /// <summary>
    /// A batch this long goes out at once, and the writer waits for it: a dry run can write more than
    /// <see cref="MaxLines"/> within one <see cref="FlushDelay"/>, and the oldest would be gone before they were sent.
    /// </summary>
    private const int MaxBatch = 500;

    private static readonly TimeSpan FlushDelay = TimeSpan.FromMilliseconds(100);

    private readonly IElectronEvents events;
    private readonly RunState state;
    private readonly Timer flushTimer;

    // Numbering restarts with the process, so a page needs this to tell line 5 of this host from line 5 of the last.
    private readonly string logId = Guid.NewGuid().ToString("N");

    // Taken before lineLock, and held while publishing so batches and clears go out in order.
    private readonly Lock publishLock = new();
    private readonly Lock lineLock = new();
    private readonly Queue<string> kept = new();
    private long sequence;
    private long publishedThrough;

    public LogStream(IElectronEvents events, RunState state)
    {
        this.events = events;
        this.state = state;
        flushTimer = new Timer(_ => Flush());
    }

    /// <summary>Publishes the empty log.</summary>
    public void Start() => state.SetLog(new RunLog(logId, null));

    /// <summary>Adds <paramref name="text"/>, one log line per line of text. It goes out within about 100 ms.</summary>
    public void Append(string text)
    {
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            bool full;
            lock (lineLock)
            {
                if (sequence == publishedThrough) flushTimer.Change(FlushDelay, Timeout.InfiniteTimeSpan);
                kept.Enqueue(line);
                if (kept.Count > MaxLines) kept.Dequeue();
                sequence++;
                full = sequence - publishedThrough >= MaxBatch;
            }
            if (full) Flush();
        }
    }

    /// <summary>
    /// Every line held. It can include lines whose batch has not gone out yet; the page skips the numbers it has.
    /// </summary>
    public LogLines Read()
    {
        lock (lineLock) return Newest(kept.Count);
    }

    /// <summary>Sends the waiting lines now.</summary>
    public void Flush()
    {
        lock (publishLock)
        {
            LogLines batch;
            lock (lineLock)
            {
                if (sequence == publishedThrough) return;
                batch = Newest((int)Math.Min(sequence - publishedThrough, kept.Count));
                publishedThrough = sequence;
            }
            events.Publish(MediaButlerEventNames.LogLines, batch);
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
                kept.Clear();
                last = publishedThrough = sequence;
            }
            state.SetLog(new RunLog(logId, last));
        }
    }

    public void Dispose() => flushTimer.Dispose();

    /// <summary>Call with <see cref="lineLock"/> held.</summary>
    private LogLines Newest(int count) => new(logId, sequence - count + 1, [.. kept.Skip(kept.Count - count)]);
}
