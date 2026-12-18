using System;

namespace SpatialLife.Abstractions.Ids
{
    /// <summary>
    /// UUID version 7 (RFC 9562): 48-bit Unix milliseconds, version 7, 12-bit <c>rand_a</c>,
    /// variant <c>10</c>, 62-bit <c>rand_b</c>. Stored as two big-endian 64-bit halves so that
    /// <see cref="CompareTo"/>, byte order and the lowercase string all sort the same way.
    /// <see cref="System.Guid"/> is deliberately not used (its little-endian fields break ordering).
    /// </summary>
    public readonly struct Uuid7 : IEquatable<Uuid7>, IComparable<Uuid7>
    {
        /// <summary>Largest Unix millisecond value that fits the 48-bit timestamp field.</summary>
        public const long MaxUnixMs = (1L << 48) - 1;

        /// <summary>Largest value of the 12-bit <c>rand_a</c> field.</summary>
        public const int MaxRandA = 0xFFF;

        private readonly ulong _high;
        private readonly ulong _low;

        private Uuid7(ulong high, ulong low)
        {
            _high = high;
            _low = low;
        }

        /// <summary>
        /// Build an ID from its fields. Generators use this; the version and variant bits are set here.
        /// </summary>
        /// <param name="unixMs">Unix milliseconds, 0..<see cref="MaxUnixMs"/>.</param>
        /// <param name="randA">12-bit field, 0..<see cref="MaxRandA"/> (monotonic counter or random).</param>
        /// <param name="randB">Only the low 62 bits are used.</param>
        public static Uuid7 Create(long unixMs, int randA, ulong randB)
        {
            if (unixMs < 0 || unixMs > MaxUnixMs) throw new ArgumentOutOfRangeException(nameof(unixMs), unixMs, "must fit in 48 bits");
            if (randA < 0 || randA > MaxRandA) throw new ArgumentOutOfRangeException(nameof(randA), randA, "must fit in 12 bits");
            ulong high = ((ulong)unixMs << 16) | (0x7UL << 12) | (uint)randA;
            ulong low = (0x2UL << 62) | (randB & 0x3FFF_FFFF_FFFF_FFFFUL);
            return new Uuid7(high, low);
        }

        /// <summary>Timestamp field (first 48 bits), Unix milliseconds.</summary>
        public long UnixMs => (long)(_high >> 16);

        /// <summary>The 12-bit <c>rand_a</c> field.</summary>
        public int RandA => (int)(_high & 0xFFF);

        /// <summary>
        /// False only for <c>default(Uuid7)</c>; every value from <see cref="Create"/> or
        /// <see cref="TryParse"/> carries version 7 and variant <c>10</c>.
        /// </summary>
        public bool IsValid => ((_high >> 12) & 0xF) == 0x7 && (_low >> 62) == 0x2;

        /// <summary>16 bytes, big-endian (network order, as in RFC 9562).</summary>
        public byte[] ToByteArray()
        {
            var bytes = new byte[16];
            for (int i = 0; i < 8; i++)
            {
                bytes[i] = (byte)(_high >> (56 - 8 * i));
                bytes[8 + i] = (byte)(_low >> (56 - 8 * i));
            }
            return bytes;
        }

        /// <summary>Canonical 36-character lowercase form, e.g. <c>01890a5d-ac96-774b-bcce-b302099a8057</c>.</summary>
        public override string ToString()
        {
            var chars = new char[36];
            int c = 0;
            for (int nibble = 0; nibble < 32; nibble++)
            {
                if (nibble == 8 || nibble == 12 || nibble == 16 || nibble == 20) chars[c++] = '-';
                ulong half = nibble < 16 ? _high : _low;
                int shift = 60 - 4 * (nibble % 16);
                chars[c++] = "0123456789abcdef"[(int)((half >> shift) & 0xF)];
            }
            return new string(chars);
        }

        /// <summary>
        /// Parse the canonical lowercase form. Accepts exactly what the envelope schema's <c>id</c>
        /// pattern accepts: lowercase hex, version 7, variant <c>10</c>.
        /// </summary>
        public static bool TryParse(string? text, out Uuid7 id)
        {
            id = default;
            if (text == null || text.Length != 36) return false;
            ulong high = 0, low = 0;
            int nibble = 0;
            for (int i = 0; i < 36; i++)
            {
                char ch = text[i];
                if (i == 8 || i == 13 || i == 18 || i == 23)
                {
                    if (ch != '-') return false;
                    continue;
                }
                int v;
                if (ch >= '0' && ch <= '9') v = ch - '0';
                else if (ch >= 'a' && ch <= 'f') v = ch - 'a' + 10;
                else return false;
                if (nibble < 16) high = (high << 4) | (uint)v;
                else low = (low << 4) | (uint)v;
                nibble++;
            }
            var parsed = new Uuid7(high, low);
            if (!parsed.IsValid) return false;
            id = parsed;
            return true;
        }

        /// <summary>Parse or throw <see cref="FormatException"/>.</summary>
        public static Uuid7 Parse(string text)
        {
            if (!TryParse(text, out var id)) throw new FormatException("not a lowercase UUIDv7: " + text);
            return id;
        }

        public int CompareTo(Uuid7 other)
        {
            int c = _high.CompareTo(other._high);
            return c != 0 ? c : _low.CompareTo(other._low);
        }

        public bool Equals(Uuid7 other) => _high == other._high && _low == other._low;

        public override bool Equals(object? obj) => obj is Uuid7 other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_high, _low);

        public static bool operator ==(Uuid7 a, Uuid7 b) => a.Equals(b);
        public static bool operator !=(Uuid7 a, Uuid7 b) => !a.Equals(b);
        public static bool operator <(Uuid7 a, Uuid7 b) => a.CompareTo(b) < 0;
        public static bool operator >(Uuid7 a, Uuid7 b) => a.CompareTo(b) > 0;
        public static bool operator <=(Uuid7 a, Uuid7 b) => a.CompareTo(b) <= 0;
        public static bool operator >=(Uuid7 a, Uuid7 b) => a.CompareTo(b) >= 0;
    }
}
