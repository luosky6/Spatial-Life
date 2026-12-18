using System;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Time
{
    /// <summary>
    /// Hybrid logical clock (Kulkarni et al., 2014). When the counter would overflow, <c>wall_ms</c> moves
    /// forward one millisecond instead. Remote timestamps ahead of the physical clock by more than
    /// <c>runtime.clock.hlc_max_drift_ms</c> are rejected without changing local state. Thread-safe.
    /// </summary>
    public sealed class HybridLogicalClock : IHybridLogicalClock
    {
        private readonly IClock _clock;
        private readonly long _maxDriftMs;
        private readonly object _gate = new object();
        private long _wall;
        private int _counter;

        public HybridLogicalClock(IClock clock, long maxDriftMs)
        {
            if (maxDriftMs < 0) throw new ArgumentOutOfRangeException(nameof(maxDriftMs), maxDriftMs, "must be >= 0");
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _maxDriftMs = maxDriftMs;
        }

        public HlcTimestamp Last
        {
            get { lock (_gate) return new HlcTimestamp(_wall, _counter); }
        }

        public HlcTimestamp Now()
        {
            lock (_gate)
            {
                long pt = Math.Max(0, _clock.UtcNowMs);
                if (pt > _wall) Set(pt, 0);
                else Set(_wall, (long)_counter + 1);
                return new HlcTimestamp(_wall, _counter);
            }
        }

        public HlcObserveResult Observe(HlcTimestamp remote)
        {
            lock (_gate)
            {
                long pt = Math.Max(0, _clock.UtcNowMs);
                if (remote.WallMs - pt > _maxDriftMs) return HlcObserveResult.RejectedDrift;
                long wall = Math.Max(Math.Max(_wall, remote.WallMs), pt);
                long counter;
                if (wall == _wall && wall == remote.WallMs) counter = (long)Math.Max(_counter, remote.Counter) + 1;
                else if (wall == _wall) counter = (long)_counter + 1;
                else if (wall == remote.WallMs) counter = (long)remote.Counter + 1;
                else counter = 0;
                Set(wall, counter);
                return HlcObserveResult.Accepted;
            }
        }

        public void Seed(HlcTimestamp floor)
        {
            lock (_gate)
            {
                if (floor > new HlcTimestamp(_wall, _counter))
                {
                    _wall = floor.WallMs;
                    _counter = floor.Counter;
                }
            }
        }

        private void Set(long wall, long counter)
        {
            if (counter > int.MaxValue)
            {
                wall++;
                counter = 0;
            }
            _wall = wall;
            _counter = (int)counter;
        }
    }
}
