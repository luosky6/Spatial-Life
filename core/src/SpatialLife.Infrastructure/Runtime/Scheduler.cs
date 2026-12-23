using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SpatialLife.Abstractions.Runtime;

namespace SpatialLife.Infrastructure.Runtime
{
    /// <summary>
    /// Single-pump scheduler (S02-Q9). The main queue runs only inside <see cref="Pump"/> on the pump thread, FIFO, until
    /// the per-pump budget is spent (at least one item always runs; items queued during the pump wait for the next one).
    /// Background work runs on the thread pool, at most <c>max_concurrent_background</c> at a time; its outcome (completed,
    /// failed, timed out, cancelled) is delivered through the main queue, exactly once, whichever of those happens first.
    /// <para>
    /// Time comes from an injected millisecond source (a stopwatch in production, a manual clock in tests). A task's timeout
    /// counts from when its work starts, and is detected by <see cref="Pump"/>, so a host that stops pumping also stops timing out.
    /// A timed-out or cancelled task keeps its concurrency slot until its work actually returns. With
    /// <c>max_concurrent_background</c> = 0 background work is switched off: <see cref="RunBackground"/> throws
    /// <see cref="InvalidOperationException"/> instead of queueing work that could never run.
    /// </para>
    /// </summary>
    public sealed class Scheduler : IScheduler
    {
        private const string Category = "scheduler";

        private readonly Func<long> _nowMs;
        private readonly ILog _log;
        private readonly int _budgetMs;
        private readonly int _maxConcurrent;
        private readonly int _timeoutMs;
        private readonly object _gate = new object();
        private readonly Queue<Action> _main = new Queue<Action>();
        private readonly List<BackgroundTask> _waiting = new List<BackgroundTask>();
        private readonly List<BackgroundTask> _running = new List<BackgroundTask>();
        private int _active;
        private int _pumping;
        private long _pumpCount;
        private bool _accepting = true;
        private bool _stopped;

        public Scheduler(Func<long> nowMs, ILog log, int mainLaneBudgetMs, int maxConcurrentBackground, int backgroundTimeoutMs)
        {
            if (mainLaneBudgetMs < 1) throw new ArgumentOutOfRangeException(nameof(mainLaneBudgetMs), mainLaneBudgetMs, "must be >= 1");
            if (maxConcurrentBackground < 0) throw new ArgumentOutOfRangeException(nameof(maxConcurrentBackground), maxConcurrentBackground, "must be >= 0");
            if (backgroundTimeoutMs < 1) throw new ArgumentOutOfRangeException(nameof(backgroundTimeoutMs), backgroundTimeoutMs, "must be >= 1");
            _nowMs = nowMs ?? throw new ArgumentNullException(nameof(nowMs));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _budgetMs = mainLaneBudgetMs;
            _maxConcurrent = maxConcurrentBackground;
            _timeoutMs = backgroundTimeoutMs;
        }

        public int PendingMainQueue
        {
            get { lock (_gate) return _main.Count; }
        }

        /// <summary>Background tasks waiting for a free slot.</summary>
        public int WaitingCount
        {
            get { lock (_gate) return _waiting.Count; }
        }

        public void Enqueue(Action work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            lock (_gate)
            {
                ThrowIfNotAccepting();
                _main.Enqueue(work);
            }
        }

        public void RunBackground(Func<CancellationToken, object?> work, Action<BackgroundResult> onComplete, CancellationToken cancel = default)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            if (onComplete == null) throw new ArgumentNullException(nameof(onComplete));
            var task = new BackgroundTask(work, onComplete, cancel);
            Placement placement;
            lock (_gate)
            {
                ThrowIfNotAccepting();
                if (_maxConcurrent == 0) throw new InvalidOperationException("background work is disabled (runtime.scheduler.max_concurrent_background is 0)");
                // Decide once, under the lock. A task that took a slot is always launched (even if it was cancelled in
                // the meantime) so the slot comes back when its worker returns.
                if (cancel.IsCancellationRequested) placement = Placement.AlreadyCancelled;
                else if (_active < _maxConcurrent) { placement = Placement.Start; Start(task); }
                else
                {
                    placement = Placement.Wait;
                    task.InWaiting = true;
                    task.DeadlineMs = _nowMs() + _timeoutMs;       // queueing time counts against the same limit
                    _waiting.Add(task);
                }
            }

            if (placement == Placement.AlreadyCancelled)
            {
                Finish(task, BackgroundStatus.Cancelled, null, null);
                task.Cleanup();
                return;
            }

            if (cancel.CanBeCanceled) task.Attach(cancel.Register(() => Finish(task, BackgroundStatus.Cancelled, null, null)));
            if (placement == Placement.Start) Launch(task);
        }

        /// <summary>Reports tasks past their deadline, then runs main-queue items within the budget. Returns how many items ran. Not re-entrant.</summary>
        public int Pump()
        {
            EnterPump();
            try
            {
                CheckDeadlines();
                int toRun;
                lock (_gate)
                {
                    ThrowIfStopped();
                    toRun = _main.Count;      // items queued from now on wait for the next pump
                }

                var start = _nowMs();
                var ran = 0;
                while (ran < toRun)
                {
                    if (ran > 0 && _nowMs() - start >= _budgetMs) break;
                    if (!RunOne()) break;
                    ran++;
                }

                return ran;
            }
            finally
            {
                Volatile.Write(ref _pumping, 0);
            }
        }

        /// <summary>
        /// For shutdown: runs the main queue until it is empty (items added meanwhile included), ignoring the per-pump budget, for at most
        /// <paramref name="timeoutMs"/> of real time. Returns whether the queue was emptied. Call <see cref="StopAccepting"/> and
        /// <see cref="CancelAll"/> first so every outcome is already queued.
        /// </summary>
        public bool Drain(int timeoutMs)
        {
            EnterPump();
            try
            {
                var sw = Stopwatch.StartNew();
                while (true)
                {
                    if (!RunOne()) return true;
                    if (sw.ElapsedMilliseconds >= timeoutMs) return PendingMainQueue == 0;
                }
            }
            finally
            {
                Volatile.Write(ref _pumping, 0);
            }
        }

        /// <summary>From now on <see cref="Enqueue"/> and <see cref="RunBackground"/> throw; <see cref="Pump"/> and <see cref="Drain"/> still work.</summary>
        public void StopAccepting()
        {
            lock (_gate) _accepting = false;
        }

        /// <summary>Cancels every running and waiting background task and refuses new ones. Their results are still delivered by pump / drain.</summary>
        public void CancelAll()
        {
            BackgroundTask[] all;
            lock (_gate)
            {
                _accepting = false;
                all = new BackgroundTask[_running.Count + _waiting.Count];
                _running.CopyTo(all, 0);
                _waiting.CopyTo(all, _running.Count);
            }

            foreach (var task in all) Finish(task, BackgroundStatus.Cancelled, null, null);
        }

        /// <summary>Waits (real time) until no background work is executing; false if it did not end within <paramref name="timeoutMs"/>.</summary>
        public bool WaitForIdle(int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_active > 0)
                {
                    var left = timeoutMs - sw.ElapsedMilliseconds;
                    if (left <= 0) return false;
                    Monitor.Wait(_gate, (int)Math.Min(left, int.MaxValue));
                }

                return true;
            }
        }

        /// <summary>After this every entry point throws <see cref="InvalidOperationException"/>.</summary>
        public void Stop()
        {
            lock (_gate)
            {
                _accepting = false;
                _stopped = true;
                _main.Clear();
                _waiting.Clear();
            }
        }

        private enum Placement { AlreadyCancelled, Start, Wait }

        private void EnterPump()
        {
            if (Interlocked.CompareExchange(ref _pumping, 1, 0) != 0)
                throw new InvalidOperationException("Pump is already running (it is not re-entrant and must be called from one thread)");
            lock (_gate)
            {
                if (_stopped)
                {
                    Volatile.Write(ref _pumping, 0);
                    throw new InvalidOperationException("the runtime has stopped");
                }
            }
        }

        private bool RunOne()
        {
            Action item;
            lock (_gate)
            {
                if (_main.Count == 0) return false;
                item = _main.Dequeue();
            }

            try { item(); }
            catch (Exception e) { _log.Write(LogLevel.Error, Category, "a main-queue item threw", e); }
            return true;
        }

        private void CheckDeadlines()
        {
            BackgroundTask[] running;
            BackgroundTask[] waiting;
            long pumpNo;
            lock (_gate)
            {
                running = _running.ToArray();
                waiting = _waiting.ToArray();
                pumpNo = ++_pumpCount;
            }

            var now = _nowMs();
            foreach (var task in waiting)
            {
                if (!task.Finished && now >= task.DeadlineMs && Finish(task, BackgroundStatus.TimedOut, null, null))
                    _log.Write(LogLevel.Warn, Category, "a queued background task waited " + _timeoutMs + " ms for a free slot and was timed out without running");
            }

            foreach (var task in running)
            {
                if (!task.Finished)
                {
                    if (now >= task.DeadlineMs && Finish(task, BackgroundStatus.TimedOut, null, null))
                    {
                        task.OutcomePump = pumpNo;
                        _log.Write(LogLevel.Warn, Category, "a background task exceeded its " + _timeoutMs + " ms timeout and was cancelled");
                    }
                }
                else if (task.OutcomePump != 0 && task.OutcomePump < pumpNo && !task.HungLogged)
                {
                    task.HungLogged = true;
                    _log.Write(LogLevel.Error, Category, "a background task was cancelled by timeout but its work did not return; it still holds a concurrency slot");
                }
            }
        }

        private void ThrowIfNotAccepting()
        {
            if (_stopped || !_accepting) throw new InvalidOperationException("the runtime has stopped");
        }

        private void ThrowIfStopped()
        {
            if (_stopped) throw new InvalidOperationException("the runtime has stopped");
        }

        // Caller holds _gate.
        private void Start(BackgroundTask task)
        {
            _active++;
            task.InWaiting = false;
            task.DeadlineMs = _nowMs() + _timeoutMs;    // the execution timeout starts when the work starts
            _running.Add(task);
        }

        private void Launch(BackgroundTask task)
        {
            Task.Run(() => RunWorker(task));
        }

        private void RunWorker(BackgroundTask task)
        {
            try
            {
                if (task.Finished) return;                 // finished (cancelled or timed out) before it got going
                var value = task.Work(task.Cts.Token);
                Finish(task, BackgroundStatus.Completed, value, null);
            }
            catch (OperationCanceledException) when (task.Cts.IsCancellationRequested)
            {
                Finish(task, BackgroundStatus.Cancelled, null, null);   // no-op if a timeout or caller cancellation already won
            }
            catch (Exception e)
            {
                Finish(task, BackgroundStatus.Failed, null, e);
            }
            finally
            {
                var next = new List<BackgroundTask>();
                var dropped = new List<BackgroundTask>();
                lock (_gate)
                {
                    _active--;
                    _running.Remove(task);
                    while (_accepting && !_stopped && _active < _maxConcurrent && _waiting.Count > 0)
                    {
                        var candidate = _waiting[0];
                        _waiting.RemoveAt(0);
                        if (candidate.Finished) { dropped.Add(candidate); continue; }   // cleaned up below, outside the lock
                        Start(candidate);
                        next.Add(candidate);
                    }

                    Monitor.PulseAll(_gate);
                }

                foreach (var t in dropped) t.Cleanup();
                task.Cleanup();
                foreach (var t in next) Launch(t);
            }
        }

        /// <summary>The first call for a task wins: it cancels the token if needed and queues the one completion callback. Returns whether it won.</summary>
        private bool Finish(BackgroundTask task, BackgroundStatus status, object? value, Exception? error)
        {
            if (Interlocked.CompareExchange(ref task.State, 1, 0) != 0) return false;
            if (status == BackgroundStatus.Cancelled || status == BackgroundStatus.TimedOut)
            {
                try { task.Cts.Cancel(); }
                catch (Exception e) { _log.Write(LogLevel.Error, Category, "a cancellation callback threw", e); }
            }

            var result = new BackgroundResult(status, status == BackgroundStatus.Completed ? value : null, status == BackgroundStatus.Failed ? error : null);
            var removedFromQueue = false;
            lock (_gate)
            {
                if (task.InWaiting)
                {
                    task.InWaiting = false;
                    removedFromQueue = _waiting.Remove(task);       // a queued task that is done leaves the queue now
                }

                if (!_stopped)
                {
                    _main.Enqueue(() =>
                    {
                        try { task.OnComplete(result); }
                        catch (Exception e) { _log.Write(LogLevel.Error, Category, "a background completion callback threw", e); }
                    });
                }
            }

            if (removedFromQueue) task.Cleanup();
            return true;
        }

        private sealed class BackgroundTask
        {
            private readonly object _cleanupGate = new object();
            private bool _cleaned;
            private CancellationTokenRegistration _registration;

            public BackgroundTask(Func<CancellationToken, object?> work, Action<BackgroundResult> onComplete, CancellationToken cancel)
            {
                Work = work;
                OnComplete = onComplete;
                Cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            }

            public Func<CancellationToken, object?> Work { get; }

            public Action<BackgroundResult> OnComplete { get; }

            public CancellationTokenSource Cts { get; }

            public long DeadlineMs;

            public bool InWaiting;            // guarded by the scheduler's gate

            public long OutcomePump;          // pump number that reported a timeout, 0 if none

            public bool HungLogged;

            public int State;                 // 0 = no outcome yet, 1 = outcome chosen (callback queued)

            public bool Finished => Volatile.Read(ref State) != 0;

            /// <summary>Keep the caller-token registration; if the task was already cleaned up, drop it at once (no leaked registration).</summary>
            public void Attach(CancellationTokenRegistration registration)
            {
                lock (_cleanupGate)
                {
                    if (_cleaned) { registration.Dispose(); return; }
                    _registration = registration;
                }
            }

            /// <summary>
            /// Release the linked token source and the registration; safe to call more than once.
            /// Must NOT be called while holding the scheduler's gate: disposing a registration waits for a cancel callback that may be
            /// running on another thread, and that callback (<c>Finish</c>) takes the gate.
            /// </summary>
            public void Cleanup()
            {
                lock (_cleanupGate)
                {
                    if (_cleaned) return;
                    _cleaned = true;
                    _registration.Dispose();
                }

                Cts.Dispose();
            }
        }
    }
}
