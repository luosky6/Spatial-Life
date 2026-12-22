using System;
using System.Collections.Generic;

namespace SpatialLife.Abstractions.Config
{
    /// <summary>
    /// Supplies the raw text of every configuration layer and schema (configuration.md §2). Provided by the
    /// host: under dotnet it reads the repository directories, under Unity it reads packaged resources
    /// (packaging is settled in SP10). The loader calls it only during startup, from the thread that starts
    /// the runtime; implementations need not be thread-safe.
    /// <para>
    /// An I/O failure should be reported as <see cref="ConfigException"/> naming the document; it must not
    /// echo file contents, which may hold a pasted key.
    /// </para>
    /// </summary>
    public interface IConfigSource
    {
        /// <summary>Every defaults document (<c>config/defaults/*.yaml</c>), one per top-level section.</summary>
        IReadOnlyList<ConfigDocument> Defaults();

        /// <summary>The profile overlay <c>config/profiles/&lt;name&gt;.yaml</c>, or null when it does not exist.</summary>
        ConfigDocument? Profile(string name);

        /// <summary>The local, per-machine overlay, or null when there is none.</summary>
        ConfigDocument? Local();

        /// <summary>Text of <c>schema/config/&lt;section&gt;.schema.json</c>, or null when that section has no schema.</summary>
        string? Schema(string section);
    }

    /// <summary>One YAML configuration document as text, before parsing.</summary>
    public sealed class ConfigDocument
    {
        public ConfigDocument(string name, string text)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("name is required", nameof(name));
            Name = name;
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>Display name used in <see cref="ConfigError.File"/>, e.g. <c>config/defaults/runtime.yaml</c>.</summary>
        public string Name { get; }

        /// <summary>The YAML text. Never include it in errors or logs: it may contain a pasted key.</summary>
        public string Text { get; }

        /// <summary>Returns <see cref="Name"/> only, never the text.</summary>
        public override string ToString() => Name;
    }
}
