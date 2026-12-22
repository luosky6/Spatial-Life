using System;

namespace SpatialLife.Infrastructure.Runtime
{
    /// <summary>
    /// Says when a periodic snapshot is due (<c>runtime.storage.snapshot_interval_s</c>). The time source is injected; if it
    /// goes backwards (wall-clock adjustment) the interval restarts from the new time instead of waiting for it to catch up.
    /// </summary>
    public sealed class SnapshotTimer
    {
        private readonly Func<long> _nowMs;
        private readonly long _intervalMs;
        private long _lastMs;

        public SnapshotTimer(Func<long> nowMs, long intervalMs)
        {
            if (intervalMs < 1) throw new ArgumentOutOfRangeException(nameof(intervalMs), intervalMs, "must be >= 1");
            _nowMs = nowMs ?? throw new ArgumentNullException(nameof(nowMs));
            _intervalMs = intervalMs;
            _lastMs = nowMs();
        }

        public bool IsDue()
        {
            var now = _nowMs();
            if (now < _lastMs)
            {
                _lastMs = now;
                return false;
            }

            return now - _lastMs >= _intervalMs;
        }

        /// <summary>Call after a snapshot was written; the next one is due one interval later.</summary>
        public void MarkTaken() => _lastMs = _nowMs();
    }
}
