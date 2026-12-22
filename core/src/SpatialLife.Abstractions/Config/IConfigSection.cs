using System.Collections.Generic;

namespace SpatialLife.Abstractions.Config
{
    /// <summary>
    /// Read-only view of one node of the merged, validated configuration tree. The tree is built once at
    /// startup and never changes afterwards (S02-Q5), so instances are immutable and safe to read from any
    /// thread.
    /// <para>
    /// Every <c>key</c> argument is a dot-separated path relative to this section, e.g.
    /// <c>Section("runtime").GetInt("storage.busy_timeout_ms")</c>. A missing key, or a value of the wrong
    /// type, throws <see cref="ConfigException"/>; use <see cref="Has"/> to probe optional keys.
    /// </para>
    /// <para>
    /// Provider sections hold only <c>secret://</c> references, never secret values (configuration.md §5);
    /// <see cref="GetString"/> returns such a reference as plain text, and resolving it is the job of
    /// <see cref="Secrets.ISecretStore"/>.
    /// </para>
    /// </summary>
    public interface IConfigSection
    {
        /// <summary>Absolute dot-separated path of this section in the tree, e.g. <c>runtime</c>; empty for the root.</summary>
        string Path { get; }

        /// <summary>Direct child keys of this section, in a stable order. Empty for a section without children.</summary>
        IReadOnlyList<string> Keys { get; }

        /// <summary>True when <paramref name="key"/> exists (with any value type, including a nested section).</summary>
        bool Has(string key);

        /// <summary>The nested section at <paramref name="key"/>. Throws <see cref="ConfigException"/> when it is missing or not a mapping.</summary>
        IConfigSection Section(string key);

        /// <summary>A string value. Throws <see cref="ConfigException"/> when missing or not a string.</summary>
        string GetString(string key);

        /// <summary>An integer value. Throws <see cref="ConfigException"/> when missing, not an integer, or outside the range of <see cref="long"/>.</summary>
        long GetInt(string key);

        /// <summary>A numeric value; integers are accepted. Throws <see cref="ConfigException"/> when missing or not a number.</summary>
        double GetNumber(string key);

        /// <summary>A boolean value. Throws <see cref="ConfigException"/> when missing or not a boolean.</summary>
        bool GetBool(string key);

        /// <summary>A list whose items are all strings. Throws <see cref="ConfigException"/> when missing, not a list, or holding a non-string item.</summary>
        IReadOnlyList<string> GetStringList(string key);
    }
}
