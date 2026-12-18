using System;
using System.Globalization;

namespace SpatialLife.Abstractions.Time
{
    /// <summary>
    /// Hybrid logical clock timestamp (spec §11.1, envelope field <c>hlc</c>).
    /// Ordered by (<see cref="WallMs"/>, <see cref="Counter"/>); ties across nodes are broken by
    /// the envelope's <c>node</c> and <c>id</c>, not here.
    /// </summary>
    public readonly struct HlcTimestamp : IEquatable<HlcTimestamp>, IComparable<HlcTimestamp>
    {
        public HlcTimestamp(long wallMs, int counter)
        {
            if (wallMs < 0) throw new ArgumentOutOfRangeException(nameof(wallMs), wallMs, "wall_ms must be >= 0");
            if (counter < 0) throw new ArgumentOutOfRangeException(nameof(counter), counter, "counter must be >= 0");
            WallMs = wallMs;
            Counter = counter;
        }

        /// <summary>Physical component, Unix milliseconds.</summary>
        public long WallMs { get; }

        /// <summary>Logical component; increments while <see cref="WallMs"/> stands still.</summary>
        public int Counter { get; }

        public int CompareTo(HlcTimestamp other)
        {
            int c = WallMs.CompareTo(other.WallMs);
            return c != 0 ? c : Counter.CompareTo(other.Counter);
        }

        public bool Equals(HlcTimestamp other) => WallMs == other.WallMs && Counter == other.Counter;

        public override bool Equals(object? obj) => obj is HlcTimestamp other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(WallMs, Counter);

        public override string ToString() =>
            WallMs.ToString(CultureInfo.InvariantCulture) + "." + Counter.ToString(CultureInfo.InvariantCulture);

        public static bool operator ==(HlcTimestamp a, HlcTimestamp b) => a.Equals(b);
        public static bool operator !=(HlcTimestamp a, HlcTimestamp b) => !a.Equals(b);
        public static bool operator <(HlcTimestamp a, HlcTimestamp b) => a.CompareTo(b) < 0;
        public static bool operator >(HlcTimestamp a, HlcTimestamp b) => a.CompareTo(b) > 0;
        public static bool operator <=(HlcTimestamp a, HlcTimestamp b) => a.CompareTo(b) <= 0;
        public static bool operator >=(HlcTimestamp a, HlcTimestamp b) => a.CompareTo(b) >= 0;
    }
}
