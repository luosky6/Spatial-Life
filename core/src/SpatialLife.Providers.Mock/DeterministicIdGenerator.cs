using System;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Providers.Mock
{
    /// <summary>
    /// Reproducible UUIDv7 source: the same seed and clock readings give the same IDs. Uses the same
    /// monotonic scheme as the real generator (12-bit counter in <c>rand_a</c>, borrow the next millisecond
    /// on overflow, keep the last millisecond when the clock goes back), so IDs are strictly increasing.
    /// </summary>
    public sealed class DeterministicIdGenerator : IIdGenerator
    {
        private readonly IClock _clock;
        private readonly Random _random;
        private readonly object _gate = new object();
        private long _lastMs = -1;
        private int _counter;

        public DeterministicIdGenerator(int seed = 1, IClock? clock = null)
        {
            _clock = clock ?? new ManualClock();
            _random = new Random(seed);
        }

        public Uuid7 NewId()
        {
            lock (_gate)
            {
                long now = _clock.UtcNowMs;
                if (now > _lastMs)
                {
                    _lastMs = now;
                    _counter = _random.Next(0, 0x800);
                }
                else if (++_counter > Uuid7.MaxRandA)
                {
                    _lastMs++;
                    _counter = _random.Next(0, 0x800);
                }
                var b = new byte[8];
                _random.NextBytes(b);
                return Uuid7.Create(_lastMs, _counter, BitConverter.ToUInt64(b, 0));
            }
        }
    }
}
