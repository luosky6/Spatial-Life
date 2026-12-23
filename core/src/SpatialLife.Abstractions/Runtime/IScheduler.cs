using System;
using System.Threading;

namespace SpatialLife.Abstractions.Runtime
{
    /// <summary>
    /// Work scheduling under the single-pump model (S02-Q9). The main queue runs only inside the pump, on
    /// the pump thread, and is the only place runtime state may change. Background work runs on the thread
    /// pool and hands its result back through the main queue.
    /// </summary>
    public interface IScheduler
    {
        /// <summary>
        /// Queue <paramref name="work"/> on the main queue. Items run in FIFO order inside the pump, within
        /// <c>runtime.scheduler.main_lane_budget_ms</c> per pump; what does not fit waits for the next pump.
        /// An item that throws is logged and the next item runs. Safe to call from any thread. Throws
        /// <see cref="InvalidOperationException"/> once the runtime has stopped accepting work (shutdown begins; already queued items still run).
        /// </summary>
        void Enqueue(Action work);

        /// <summary>
        /// Run <paramref name="work"/> on the thread pool. <paramref name="work"/> must not touch runtime
        /// state; it receives a token that is cancelled on timeout
        /// (<c>runtime.scheduler.background_task_timeout_s</c>, counted from when the work starts; time spent waiting for a free slot also counts against the same limit, and a task that times out while waiting never runs), when <paramref name="cancel"/> is cancelled,
        /// or at shutdown. <paramref name="onComplete"/> is called exactly once, on the main queue, with the
        /// outcome; a result that arrives after a timeout or cancellation is discarded. A timeout is logged
        /// and never blocks the main queue (spec §7). Safe to call from any thread. Throws
        /// <see cref="InvalidOperationException"/> once the runtime has stopped accepting work (shutdown begins; already queued items still run).
        /// </summary>
        void RunBackground(
            Func<CancellationToken, object?> work,
            Action<BackgroundResult> onComplete,
            CancellationToken cancel = default);
    }

    /// <summary>How a background task ended.</summary>
    public enum BackgroundStatus
    {
        /// <summary>The work returned; <see cref="BackgroundResult.Value"/> holds its return value.</summary>
        Completed,

        /// <summary>The work threw; <see cref="BackgroundResult.Error"/> holds the exception.</summary>
        Failed,

        /// <summary>The work exceeded <c>runtime.scheduler.background_task_timeout_s</c> and was cancelled.</summary>
        TimedOut,

        /// <summary>The caller's token or runtime shutdown cancelled the work.</summary>
        Cancelled,
    }

    /// <summary>Outcome of <see cref="IScheduler.RunBackground"/>, delivered on the main queue.</summary>
    public sealed class BackgroundResult
    {
        public BackgroundResult(BackgroundStatus status, object? value = null, Exception? error = null)
        {
            if (status == BackgroundStatus.Failed && error == null) throw new ArgumentException("a failed result needs an error", nameof(error));
            if (status != BackgroundStatus.Failed && error != null) throw new ArgumentException("only a failed result carries an error", nameof(error));
            if (status != BackgroundStatus.Completed && value != null) throw new ArgumentException("only a completed result carries a value", nameof(value));
            Status = status;
            Value = value;
            Error = error;
        }

        public BackgroundStatus Status { get; }

        /// <summary>The work's return value when <see cref="Status"/> is <see cref="BackgroundStatus.Completed"/>; otherwise null.</summary>
        public object? Value { get; }

        /// <summary>The exception when <see cref="Status"/> is <see cref="BackgroundStatus.Failed"/>; otherwise null.</summary>
        public Exception? Error { get; }
    }
}
