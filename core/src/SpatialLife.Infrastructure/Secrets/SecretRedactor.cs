using System;
using System.Collections.Generic;
using System.Linq;

namespace SpatialLife.Infrastructure.Secrets
{
    /// <summary>
    /// Replaces known secret values in text. Values are registered as they are resolved
    /// (<see cref="RedactingSecretStore"/>); longer values are replaced first so a value that contains another is fully masked.
    /// Both the value and its trimmed form are registered. Only exact (ordinal) occurrences are found; transformed copies
    /// (Base64, URL-encoded, split) are not.
    /// </summary>
    public sealed class SecretRedactor
    {
        public const string Mask = "***";

        private readonly object _gate = new object();
        private string[] _values = new string[0];   // longest first; replaced wholesale on Add (copy on write)

        public void Add(string value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            lock (_gate)
            {
                var all = new HashSet<string>(_values, StringComparer.Ordinal);
                if (value.Length > 0) all.Add(value);
                var trimmed = value.Trim();
                if (trimmed.Length > 0) all.Add(trimmed);
                _values = all.OrderByDescending(v => v.Length).ThenBy(v => v, StringComparer.Ordinal).ToArray();
            }
        }

        public string Redact(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var values = _values;
            foreach (var value in values)
            {
                if (text.IndexOf(value, StringComparison.Ordinal) >= 0) text = text.Replace(value, Mask);
            }

            return text;
        }

        public override string ToString() => nameof(SecretRedactor);
    }
}
