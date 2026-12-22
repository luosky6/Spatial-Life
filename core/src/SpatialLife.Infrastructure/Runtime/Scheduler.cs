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
        private readonly Queue<BackgroundTask> _waiting = new Queue<BackgroundTask>();
        private readonly List<BackgroundTask> _running = new List<BackgroundTask>();
        private int _active;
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

        public void Enqueue(Action work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            lock (_gate)
            {
                ThrowIfStopped();
                _main.Enqueue(work);
            }
        }

        public void RunBackground(Func<CancellationToken, object?> work, Action<BackgroundResult> onComplete, CancellationToken cancel = default)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            if (onComplete == null) throw new ArgumentNullException(nameof(onComplete));
            var task = new BackgroundTask(work, onComplete, cancel);
            bool startNow;
            lock (_gate)
            {
                ThrowIfStopped();
                if (_maxConcurrent == 0) throw new InvalidOperationException("background work is disabled (runtime.scheduler.max_concurrent_background is 0)");
                if (cancel.IsCancellationRequested) startNow = false;
                else if (_active < _maxConcurrent) { startNow = true; Start(task); }
                else { startNow = false; _waiting.Enqueue(task); }
            }

            if (cancel.IsCancellationRequested)
            {
                Finish(task, BackgroundStatus.Cancelled, null, null);
                task.Cleanup();
            }
            else
            {
                task.Registration = cancel.CanBeCanceled ? cancel.Register(() => Finish(task, BackgroundStatus.Cancelled, null, null)) : default;
                if (startNow) Launch(task);
            }
        }

        /// <summary>Reports tasks past their deadline, then runs main-queue items within the budget. Returns how many items ran.</summary>
        public int Pump()
        {
            BackgroundTask[] running;
            int toRun;
            lock (_gate)
            {
                ThrowIfStopped();
                running = _running.ToArray();
            }

            var now = _nowMs();
            foreach (var task in running)
            {
                if (task.Finished || now < task.DeadlineMs) continue;
                if (Finish(task, BackgroundStatus.TimedOut, null, null))
                    _log.Write(LogLevel.Warn, Category, "a background task exceeded its " + _timeoutMs + " ms timeout and was cancelled");
            }

            lock (_gate) toRun = _main.Count;      // items queued from now on wait for the next pump
            var start = _nowMs();
            var ran = 0;
            while (ran < toRun)
            {
                if (ran > 0 && _nowMs() - start >= _budgetMs) break;
                Action item;
                lock (_gate)
                {
                    if (_main.Count == 0) break;
                    item = _main.Dequeue();
                }

                ran++;
                try { item(); }
                catch (Exception e) { _log.Write(LogLevel.Error, Category, "a main-queue item threw", e); }
            }

            return ran;
        }

        /// <summary>Cancels every running and waiting background task (shutdown). Their results are still delivered by the next pump.</summary>
        public void CancelAll()
        {
            BackgroundTask[] all;
            lock (_gate)
            {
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

        /// <summary>After this every entry point throws <see cref="InvalidOperationException"/>. Call <see cref="CancelAll"/> first.</summary>
        public void Stop()
        {
            lock (_gate)
            {
                _stopped = true;
                _main.Clear();
                _waiting.Clear();
            }
        }

        private void ThrowIfStopped()
        {
            if (_stopped) throw new InvalidOperationException("the runtime has stopped");
        }

        // Caller holds _gate.
        private void Start(BackgroundTask task)
        {
            _active++;
            task.DeadlineMs = _nowMs() + _timeoutMs;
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
                lock (_gate)
                {
                    _active--;
                    _running.Remove(task);
                    while (!_stopped && _active < _maxConcurrent && _waiting.Count > 0)
                    {
                        var candidate = _waiting.Dequeue();
                        if (candidate.Finished) { candidate.Cleanup(); continue; }   // cancelled while it waited
                        Start(candidate);
                        next.Add(candidate);
                    }

                    Monitor.PulseAll(_gate);
                }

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
            lock (_gate)
            {
                if (_stopped) return true;
                _main.Enqueue(() =>
                {
                    try { task.OnComplete(result); }
                    catch (Exception e) { _log.Write(LogLevel.Error, Category, "a background completion callback threw", e); }
                });
            }

            return true;
        }

        private sealed class BackgroundTask
        {
            public BackgroundTask(Func<CancellationToken, object?> work, Action<BackgroundResult> onComplete, CancellationToken cancel)
            {
                Work = work;
                OnComplete = onComplete;
                Cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            }

            public Func<CancellationToken, object?> Work { get; }

            public Action<BackgroundResult> OnComplete { get; }

            public CancellationTokenSource Cts { get; }

            public CancellationTokenRegistration Registration;

            public long DeadlineMs;

            public int State;     // 0 = no outcome yet, 1 = outcome chosen (callback queued)

            public bool Finished => Volatile.Read(ref State) != 0;

            /// <summary>Release the linked token source and the caller-token registration; safe to call once the task can no longer run.</summary>
            public void Cleanup()
            {
                Registration.Dispose();
                Cts.Dispose();
            }
        }
    }
}
