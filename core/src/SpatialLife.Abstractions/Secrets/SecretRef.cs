using System;

namespace SpatialLife.Abstractions.Secrets
{
    /// <summary>
    /// A reference to a secret, <c>secret://&lt;group&gt;/&lt;name&gt;</c>. Both parts match
    /// <c>[a-z0-9_.-]+</c>, the same pattern as <c>schema/config/providers.schema.json</c>. A reference is not
    /// sensitive and may appear in configuration, logs and errors; the value it resolves to may not
    /// (AGENTS.md rule 8).
    /// <para>
    /// <c>default(SecretRef)</c> is not a valid reference (<see cref="IsValid"/> is false); only
    /// <see cref="TryParse"/> produces valid ones.
    /// </para>
    /// </summary>
    public readonly struct SecretRef : IEquatable<SecretRef>
    {
        /// <summary>The scheme prefix, <c>secret://</c>.</summary>
        public const string Scheme = "secret://";

        private readonly string? _group;
        private readonly string? _name;

        private SecretRef(string group, string name)
        {
            _group = group;
            _name = name;
        }

        /// <summary>The group part, e.g. <c>openai</c>; empty for <c>default</c>.</summary>
        public string Group => _group ?? string.Empty;

        /// <summary>The name part, e.g. <c>api_key</c>; empty for <c>default</c>.</summary>
        public string Name => _name ?? string.Empty;

        /// <summary>False only for <c>default(SecretRef)</c>.</summary>
        public bool IsValid => _group != null;

        /// <summary>
        /// Parse <c>secret://&lt;group&gt;/&lt;name&gt;</c>. Returns false (and <c>default</c>) for anything
        /// else, including surrounding whitespace, upper-case letters or extra path segments. Never throws.
        /// </summary>
        public static bool TryParse(string? text, out SecretRef value)
        {
            value = default;
            if (text == null || !text.StartsWith(Scheme, StringComparison.Ordinal)) return false;
            var slash = text.IndexOf('/', Scheme.Length);
            if (slash < 0) return false;
            var group = text.Substring(Scheme.Length, slash - Scheme.Length);
            var name = text.Substring(slash + 1);
            if (!IsValidPart(group) || !IsValidPart(name)) return false;
            value = new SecretRef(group, name);
            return true;
        }

        /// <summary>The reference itself, <c>secret://group/name</c>; never a value.</summary>
        public override string ToString() => Scheme + Group + "/" + Name;

        public bool Equals(SecretRef other) =>
            string.Equals(_group, other._group, StringComparison.Ordinal)
            && string.Equals(_name, other._name, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is SecretRef other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_group, _name);

        public static bool operator ==(SecretRef left, SecretRef right) => left.Equals(right);

        public static bool operator !=(SecretRef left, SecretRef right) => !left.Equals(right);

        private static bool IsValidPart(string part)
        {
            if (part.Length == 0) return false;
            foreach (var c in part)
            {
                var ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                if (!ok) return false;
            }

            return true;
        }
    }
}
