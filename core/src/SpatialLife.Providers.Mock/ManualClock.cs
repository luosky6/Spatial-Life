using System.Threading;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Providers.Mock
{
    /// <summary>Clock that only moves when told to; can stand still or go backwards. Thread-safe.</summary>
    public sealed class ManualClock : IClock
    {
        private long _nowMs;

        public ManualClock(long startMs = 1_700_000_000_000)
        {
            _nowMs = startMs;
        }

        public long UtcNowMs => Interlocked.Read(ref _nowMs);

        public void Set(long unixMs) => Interlocked.Exchange(ref _nowMs, unixMs);

        /// <summary>Move by <paramref name="deltaMs"/>; negative values roll the clock back.</summary>
        public void Advance(long deltaMs) => Interlocked.Add(ref _nowMs, deltaMs);
    }
}
