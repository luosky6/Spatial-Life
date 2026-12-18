using System;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Time
{
    public sealed class HybridLogicalClock : IHybridLogicalClock
    {
        public HybridLogicalClock(IClock clock, long maxDriftMs) { }
        public HlcTimestamp Last => throw new NotImplementedException();
        public HlcTimestamp Now() => throw new NotImplementedException();
        public HlcObserveResult Observe(HlcTimestamp remote) => throw new NotImplementedException();
        public void Seed(HlcTimestamp floor) => throw new NotImplementedException();
    }
}
