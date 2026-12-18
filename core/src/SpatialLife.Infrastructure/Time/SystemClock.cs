using System;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Time
{
    /// <summary>The device's UTC wall clock. The only place core reads the system time.</summary>
    public sealed class SystemClock : IClock
    {
        public long UtcNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }
}
