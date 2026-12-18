using System;
using System.Security.Cryptography;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Ids
{
    /// <summary>
    /// UUIDv7 generator (RFC 9562, method 1 "fixed bit-length dedicated counter"): <c>rand_a</c> is a 12-bit
    /// counter that starts at a random value in the lower half each new millisecond and increments within it;
    /// on overflow the next millisecond is borrowed. When the clock goes back, the last millisecond is kept.
    /// So IDs from one instance are strictly increasing. <c>rand_b</c> is 62 random bits. Thread-safe.
    /// </summary>
    public sealed class Uuid7Generator : IIdGenerator, IDisposable
    {
        private readonly IClock _clock;
        private readonly RandomNumberGenerator _rng = RandomNumberGenerator.Create();
        private readonly byte[] _buffer = new byte[10];
        private readonly object _gate = new object();
        private long _lastMs = -1;
        private int _counter;

        public Uuid7Generator(IClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public Uuid7 NewId()
        {
            lock (_gate)
            {
                _rng.GetBytes(_buffer);
                int randomStart = ((_buffer[8] << 8) | _buffer[9]) & 0x7FF; // leave headroom for the counter
                long now = _clock.UtcNowMs;
                if (now > _lastMs)
                {
                    _lastMs = now;
                    _counter = randomStart;
                }
                else if (++_counter > Uuid7.MaxRandA)
                {
                    _lastMs++;
                    _counter = randomStart;
                }
                return Uuid7.Create(_lastMs, _counter, BitConverter.ToUInt64(_buffer, 0));
            }
        }

        public void Dispose() => _rng.Dispose();
    }
}
