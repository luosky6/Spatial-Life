using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Infrastructure.Runtime;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Runtime.Tests;

/// <summary>
/// S02-AC-12: main queue (FIFO, per-pump budget), background tasks (timeout, cancel, concurrency, exactly-once
/// completion on the pump thread). Time comes from ManualClock; real threads are only synchronised, never timed.
/// </summary>
public class SchedulerTests
{
    private const int Budget = 8;
    private const int TimeoutMs = 30_000;
    private readonly ManualClock _clock = new(0);
    private readonly RecordingLog _log = new();

    private Scheduler New(int maxConcurrent = 2, int budgetMs = Budget, int timeoutMs = TimeoutMs) =>
        new(() => _clock.UtcNowMs, _log, budgetMs, maxConcurrent, timeoutMs);

    // ---- main queue ----

    [Fact]
    public void Ac12_MainQueueRunsOnlyInsidePumpInFifoOrder()
    {
        var s = New();
        var order = new List<int>();
        for (int i = 1; i <= 3; i++) { var n = i; s.Enqueue(() => order.Add(n)); }
        Assert.Empty(order);
        Assert.Equal(3, s.Pump());
        Assert.Equal(new[] { 1, 2, 3 }, order);
        Assert.Equal(0, s.Pump());
    }

    [Fact]
    public void Ac12_APumpStopsStartingNewItemsOnceTheBudgetIsSpent()
    {
        var s = New(budgetMs: 8);
        var ran = new List<int>();
        for (int i = 1; i <= 5; i++) { var n = i; s.Enqueue(() => { ran.Add(n); _clock.Advance(5); }); }
        Assert.Equal(2, s.Pump());                      // 0 ms elapsed -> run, 5 ms -> run, 10 ms >= 8 -> stop
        Assert.Equal(new[] { 1, 2 }, ran);
        Assert.Equal(3, s.PendingMainQueue);
        Assert.Equal(2, s.Pump());
        Assert.Equal(1, s.Pump());
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, ran);
    }

    [Fact]
    public void Ac12_AtLeastOneItemRunsPerPumpEvenIfItAloneExceedsTheBudget()
    {
        var s = New(budgetMs: 1);
        var n = 0;
        s.Enqueue(() => { n++; _clock.Advance(100); });
        s.Enqueue(() => n++);
        Assert.Equal(1, s.Pump());
        Assert.Equal(1, s.Pump());
        Assert.Equal(2, n);
    }

    [Fact]
    public void Ac12_AThrowingItemIsLoggedAndTheNextItemStillRuns()
    {
        var s = New();
        var after = false;
        s.Enqueue(() => throw new InvalidOperationException("item boom"));
        s.Enqueue(() => after = true);
        s.Pump();
        Assert.True(after);
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error && e.Error?.Message == "item boom");
    }

    // ---- background ----

    private sealed class Results
    {
        public readonly List<BackgroundResult> List = new();
        public readonly List<int> Threads = new();
        public void Add(BackgroundResult r) { lock (List) { List.Add(r); Threads.Add(Environment.CurrentManagedThreadId); } }
        public int Count { get { lock (List) return List.Count; } }
    }

    [Fact]
    public void Ac12_CompletedResultIsDeliveredByPumpOnThePumpThreadExactlyOnce()
    {
        var s = New();
        var r = new Results();
        s.RunBackground(_ => 42, r.Add);
        Spin.Until(() => r.Count == 1, () => s.Pump());
        Assert.Equal(BackgroundStatus.Completed, r.List[0].Status);
        Assert.Equal(42, r.List[0].Value);
        Assert.Equal(Environment.CurrentManagedThreadId, r.Threads[0]);
        for (int i = 0; i < 50; i++) s.Pump();
        Assert.Equal(1, r.Count);
    }

    [Fact]
    public void Ac12_AFailingTaskReportsFailedWithTheException()
    {
        var s = New();
        var r = new Results();
        s.RunBackground(_ => throw new InvalidOperationException("bg boom"), r.Add);
        Spin.Until(() => r.Count == 1, () => s.Pump());
        Assert.Equal(BackgroundStatus.Failed, r.List[0].Status);
        Assert.Equal("bg boom", r.List[0].Error!.Message);
    }

    [Fact]
    public void Ac12_ATaskPastTheTimeoutIsCancelledAndReportedTimedOutWithoutBlockingPump()
    {
        var s = New(timeoutMs: 30_000);
        var r = new Results();
        var started = new ManualResetEventSlim();
        CancellationToken seen = default;
        var exited = new ManualResetEventSlim();
        s.RunBackground(t => { seen = t; started.Set(); t.WaitHandle.WaitOne(); exited.Set(); return "late"; }, r.Add);
        started.Wait();

        _clock.Advance(29_999);
        s.Pump();
        Assert.Equal(0, r.Count);                       // not yet
        Assert.False(seen.IsCancellationRequested);

        _clock.Advance(1);
        s.Pump();                                       // deadline reached: reported in this very pump
        Assert.Equal(1, r.Count);
        Assert.Equal(BackgroundStatus.TimedOut, r.List[0].Status);
        Assert.True(seen.IsCancellationRequested);
        Assert.Contains(_log.Entries, e => e.Level >= LogLevel.Warn);

        exited.Wait();                                  // the worker's late return value is discarded
        for (int i = 0; i < 20; i++) { s.Pump(); Thread.Yield(); }
        Assert.Equal(1, r.Count);
    }

    [Fact]
    public void Ac12_CallerCancellationReportsCancelled()
    {
        var s = New();
        var r = new Results();
        using var cts = new CancellationTokenSource();
        var started = new ManualResetEventSlim();
        CancellationToken seen = default;
        s.RunBackground(t => { seen = t; started.Set(); t.WaitHandle.WaitOne(); t.ThrowIfCancellationRequested(); return null; }, r.Add, cts.Token);
        started.Wait();
        cts.Cancel();
        Spin.Until(() => r.Count == 1, () => s.Pump());
        Assert.Equal(BackgroundStatus.Cancelled, r.List[0].Status);
        Assert.True(seen.IsCancellationRequested);
        for (int i = 0; i < 20; i++) s.Pump();
        Assert.Equal(1, r.Count);
    }

    [Fact]
    public void Ac12_ATokenCancelledBeforeStartNeverRunsTheWork()
    {
        var s = New();
        var r = new Results();
        var ran = false;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        s.RunBackground(_ => { ran = true; return null; }, r.Add, cts.Token);
        s.Pump();
        Assert.Equal(BackgroundStatus.Cancelled, Assert.Single(r.List).Status);
        Assert.False(ran);
    }

    [Fact]
    public void Ac12_NoMoreThanMaxConcurrentTasksRunAndTheRestWaitTheirTurn()
    {
        var s = New(maxConcurrent: 2);
        var r = new Results();
        var gate = new ManualResetEventSlim();
        int running = 0, peak = 0;
        for (int i = 0; i < 5; i++)
            s.RunBackground(_ =>
            {
                var now = Interlocked.Increment(ref running);
                int p; while ((p = Volatile.Read(ref peak)) < now && Interlocked.CompareExchange(ref peak, now, p) != p) { }
                gate.Wait();
                Interlocked.Decrement(ref running);
                return null;
            }, r.Add);
        Spin.Until(() => Volatile.Read(ref running) == 2);
        for (int i = 0; i < 100; i++) { s.Pump(); Thread.Yield(); }
        Assert.Equal(2, Volatile.Read(ref running));    // the other three are queued, not running
        gate.Set();
        Spin.Until(() => r.Count == 5, () => s.Pump());
        Assert.True(peak <= 2, "peak concurrency " + peak);
        Assert.All(r.List, x => Assert.Equal(BackgroundStatus.Completed, x.Status));
    }

    [Fact]
    public void Ac12_ZeroConcurrencyMeansBackgroundWorkIsRefusedLoudly()
    {
        var s = New(maxConcurrent: 0);
        Assert.Throws<InvalidOperationException>(() => s.RunBackground(_ => null, _ => { }));
    }

    [Fact]
    public void Ac12_ACompletionCallbackThatThrowsIsLoggedAndNotRepeated()
    {
        var s = New();
        var calls = 0;
        s.RunBackground(_ => 1, _ => { calls++; throw new InvalidOperationException("cb boom"); });
        Spin.Until(() => calls == 1, () => s.Pump());
        for (int i = 0; i < 20; i++) s.Pump();
        Assert.Equal(1, calls);
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error && e.Error?.Message == "cb boom");
    }

    // ---- races: whatever wins, onComplete runs exactly once ----

    [Fact]
    public void Ac12_TimeoutRacingWithCompletionYieldsExactlyOneResult()
    {
        for (int i = 0; i < 300; i++)
        {
            var clock = new ManualClock(0);
            var s = new Scheduler(() => clock.UtcNowMs, _log, Budget, 2, 100);
            var results = new Results();
            var started = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            s.RunBackground(_ => { started.Set(); release.Wait(); return 1; }, results.Add);
            started.Wait();
            clock.Advance(100);                                                     // deadline reached
            var racer = Task.Run(() => release.Set());                              // completion at the same moment
            s.Pump();
            racer.Wait();
            Spin.Until(() => results.Count >= 1, () => s.Pump());
            for (int k = 0; k < 10; k++) { s.Pump(); Thread.Yield(); }
            Assert.Equal(1, results.Count);
            Assert.Contains(results.List[0].Status, new[] { BackgroundStatus.Completed, BackgroundStatus.TimedOut });
            s.Stop();
        }
    }

    [Fact]
    public void Ac12_CancelRacingWithCompletionYieldsExactlyOneResult()
    {
        for (int i = 0; i < 300; i++)
        {
            var s = New();
            var results = new Results();
            using var cts = new CancellationTokenSource();
            var started = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            s.RunBackground(_ => { started.Set(); release.Wait(); return 1; }, results.Add, cts.Token);
            started.Wait();
            var a = Task.Run(() => release.Set());
            var b = Task.Run(() => cts.Cancel());
            Task.WaitAll(a, b);
            Spin.Until(() => results.Count >= 1, () => s.Pump());
            for (int k = 0; k < 10; k++) { s.Pump(); Thread.Yield(); }
            Assert.Equal(1, results.Count);
            Assert.Contains(results.List[0].Status, new[] { BackgroundStatus.Completed, BackgroundStatus.Cancelled });
            s.Stop();
        }
    }

    [Fact]
    public void Ac12_EnqueueFromManyThreadsRunsEveryItemOnceOnThePumpThread()
    {
        var s = New(budgetMs: 1000);
        var ran = new List<int>();
        var threads = new List<int>();
        var done = 0;
        var tasks = Enumerable.Range(0, 4).Select(t => Task.Run(() =>
        {
            for (int i = 0; i < 100; i++) { var n = t * 100 + i; s.Enqueue(() => { ran.Add(n); threads.Add(Environment.CurrentManagedThreadId); }); }
            Interlocked.Increment(ref done);
        })).ToArray();
        Spin.Until(() => Volatile.Read(ref done) == 4 && s.PendingMainQueue == 0, () => s.Pump());
        Task.WaitAll(tasks);
        Assert.Equal(400, ran.Count);
        Assert.Equal(400, ran.Distinct().Count());
        Assert.All(threads, t => Assert.Equal(Environment.CurrentManagedThreadId, t));
    }

    // ---- shutdown ----

    [Fact]
    public void Shutdown_CancelAllCancelsRunningWorkAndReportsItCancelled()
    {
        var s = New();
        var r = new Results();
        var started = new ManualResetEventSlim();
        CancellationToken seen = default;
        s.RunBackground(t => { seen = t; started.Set(); t.WaitHandle.WaitOne(); return null; }, r.Add);
        started.Wait();
        s.CancelAll();
        Assert.True(seen.IsCancellationRequested);
        Assert.True(s.WaitForIdle(20_000));
        s.Pump();
        Assert.Equal(BackgroundStatus.Cancelled, Assert.Single(r.List).Status);
    }

    [Fact]
    public void Shutdown_WaitForIdleGivesUpOnWorkThatIgnoresCancellation()
    {
        var s = New();
        var started = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        s.RunBackground(_ => { started.Set(); release.Wait(); return null; }, _ => { });
        started.Wait();
        s.CancelAll();
        Assert.False(s.WaitForIdle(50));                // does not hang; real wait kept tiny on purpose
        release.Set();
        Assert.True(s.WaitForIdle(20_000));
    }

    [Fact]
    public void Shutdown_AfterStopEveryEntryPointRefuses()
    {
        var s = New();
        s.Stop();
        Assert.Throws<InvalidOperationException>(() => s.Enqueue(() => { }));
        Assert.Throws<InvalidOperationException>(() => s.RunBackground(_ => null, _ => { }));
        Assert.Throws<InvalidOperationException>(() => s.Pump());
    }

    // ---- snapshot timer ----

    [Fact]
    public void SnapshotTimer_IsDueAfterTheIntervalAndAgainOnlyAfterAnotherInterval()
    {
        var t = new SnapshotTimer(() => _clock.UtcNowMs, 300_000);
        Assert.False(t.IsDue());
        _clock.Advance(299_999);
        Assert.False(t.IsDue());
        _clock.Advance(1);
        Assert.True(t.IsDue());
        t.MarkTaken();
        Assert.False(t.IsDue());
        _clock.Advance(300_000);
        Assert.True(t.IsDue());
    }

    [Fact]
    public void SnapshotTimer_AClockThatGoesBackwardsRestartsTheInterval()
    {
        var t = new SnapshotTimer(() => _clock.UtcNowMs, 1000);
        _clock.Advance(900);
        _clock.Advance(-5000);
        Assert.False(t.IsDue());
        _clock.Advance(999);
        Assert.False(t.IsDue());
        _clock.Advance(1);
        Assert.True(t.IsDue());
    }
}
