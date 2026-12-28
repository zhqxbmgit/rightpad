using System.Diagnostics;
using Rightpad.Face.Camera;
using CaptureProgram = Rightpad.Face.Camera.Program;

namespace Rightpad.Face.Demonstration;

internal delegate Task Feed(FrameBridge bridge, CancellationToken token);
internal delegate Task Observe(Guide guide, CancellationToken token);

internal sealed class Session : IDisposable
{
    private readonly Observe observe;
    private readonly CancellationTokenSource stop = new();
    private readonly Timer? watchdog;
    private bool disposed;
    internal Guide Book { get; }
    internal Task Completion { get; private set; } = Task.CompletedTask;
    internal Exception? Failure { get; private set; }

    internal Session(Observe reader, Func<long>? testClock = null)
    {
        observe = reader;
        Book = new Guide(testClock ?? (() => Time.Now));
        if (testClock == null)
            watchdog = new Timer(_ => Protect(), null, Timeout.Infinite, Timeout.Infinite);
    }

    internal bool Start()
    {
        if (!Book.Begin()) return false;
        watchdog?.Change(20, 20);
        Completion = Task.Run(async () =>
        {
            try
            {
                if (!stop.IsCancellationRequested) await observe(Book, stop.Token);
            }
            catch (OperationCanceledException ex) when (stop.IsCancellationRequested && ex.CancellationToken == stop.Token) { }
            catch (Exception ex) { Failure = ex; }
            finally { Book.Released(Failure == null); }
        });
        return true;
    }

    internal void Protect()
    {
        if (Book.Guard()) stop.Cancel();
    }

    internal void Stop()
    {
        Book.Stop();
        stop.Cancel();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
        watchdog?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Completion.GetAwaiter().GetResult();
        stop.Dispose();
        Book.Dispose();
    }

    // Only the one-use launch path can create this observer. The offline
    // harness passes a generated producer, never the camera executable.
    internal static Task Hardware(Guide book, CancellationToken token)
    {
        if (!Entry.Claimed) throw new InvalidOperationException("Missing one-use claim");
        return Process(book, token, (bridge, cancel) =>
        {
            cancel.ThrowIfCancellationRequested();
            var frames = new Frames(2160, raw: true, transport: bridge.Slots);
            return CaptureProgram.Capture("TailUhd60", CaptureProgram.TailCaptureLimit, frames, cancel,
                compare: true, requireClean: true);
        }, false);
    }

    internal static Task Process(Guide book, CancellationToken token, Feed source, bool generated = true)
    {
        if (generated == Entry.Claimed) throw new InvalidOperationException("Source mode");
        string work = Path.Combine(Entry.TaskPath, "scratch", generated ? "generated" : "session");
        Directory.CreateDirectory(work);
        return Locator.Run(Entry.Runtime, work, generated, token, async locator =>
        {
            using var bridge = new FrameBridge(book);
            using var end = CancellationTokenSource.CreateLinkedTokenSource(token);
            Task pump = source(bridge, end.Token);
            try
            {
                long last = 0;
                while (!token.IsCancellationRequested && !pump.IsCompleted)
                {
                    if (await bridge.Take(locator, book.Receive, token)) last = Stopwatch.GetTimestamp();
                    else
                    {
                        if (last > 0 && Stopwatch.GetElapsedTime(last).TotalSeconds >= 2.5)
                            throw new TimeoutException("Source stalled");
                        await Task.Delay(2);
                    }
                }
                if (!token.IsCancellationRequested) throw new EndOfStreamException("Early source exit");
            }
            finally
            {
                end.Cancel();
                await pump;
            }
        });
    }
}
