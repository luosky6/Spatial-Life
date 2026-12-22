using System;
using System.Collections.Generic;
using System.Text;

namespace SpatialLife.Infrastructure.Secrets
{
    /// <summary>
    /// Replaces known secret values in text. Values are registered as they are resolved
    /// (<see cref="RedactingSecretStore"/>). All occurrences of all values are located in the original text first, overlapping
    /// or touching ranges are merged, and only then replaced, so one value never hides part of another. Both the value and its
    /// trimmed form are registered. Only exact (ordinal) occurrences are found: transformed copies (Base64, URL-encoded,
    /// escaped, or split across lines) are NOT redacted.
    /// </summary>
    public sealed class SecretRedactor
    {
        public const string Mask = "***";

        /// <summary>
        /// Secrets shorter than this are still redacted, but replacing 1-7 character strings mangles ordinary log text and a value
        /// this short is guessable anyway, so <see cref="RedactingSecretStore"/> logs a warning (reference only) when one is resolved.
        /// Real API keys are far longer; 8 is the smallest length for which a chance match in text is unlikely.
        /// </summary>
        public const int MinSafeLength = 8;

        private readonly object _gate = new object();
        private volatile string[] _values = new string[0];   // replaced wholesale on Add (copy on write), read without a lock

        public void Add(string value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            lock (_gate)
            {
                var all = new HashSet<string>(_values, StringComparer.Ordinal);
                if (value.Length > 0) all.Add(value);
                var trimmed = value.Trim();
                if (trimmed.Length > 0) all.Add(trimmed);
                { var copy = new string[all.Count]; all.CopyTo(copy); _values = copy; }
            }
        }

        public string Redact(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var values = _values;
            List<int[]>? ranges = null;
            foreach (var value in values)
            {
                var from = 0;
                int at;
                while ((at = text.IndexOf(value, from, StringComparison.Ordinal)) >= 0)
                {
                    (ranges ??= new List<int[]>()).Add(new[] { at, at + value.Length });
                    from = at + 1;                       // overlapping occurrences count too
                }
            }

            if (ranges == null) return text;
            ranges.Sort((a, b) => a[0] != b[0] ? a[0].CompareTo(b[0]) : b[1].CompareTo(a[1]));
            var sb = new StringBuilder(text.Length);
            var pos = 0;
            var i = 0;
            while (i < ranges.Count)
            {
                var start = ranges[i][0];
                var end = ranges[i][1];
                for (i++; i < ranges.Count && ranges[i][0] <= end; i++) end = Math.Max(end, ranges[i][1]);   // merge overlapping and touching
                sb.Append(text, pos, start - pos).Append(Mask);
                pos = end;
            }

            sb.Append(text, pos, text.Length - pos);
            return sb.ToString();
        }

        public override string ToString() => nameof(SecretRedactor);
    }
}
