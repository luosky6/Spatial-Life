using System;
using System.Collections.Generic;
using System.Text;

namespace SpatialLife.Abstractions.Config
{
    /// <summary>
    /// One configuration problem: where it is and what is wrong. The message names keys, expected types and
    /// <c>secret://</c> references only; it must never quote a value that could be a secret (spec §6).
    /// </summary>
    public sealed class ConfigError
    {
        public ConfigError(string file, string keyPath, string message, int? line = null)
        {
            if (line.HasValue && line.Value < 1) throw new ArgumentOutOfRangeException(nameof(line), line, "must be >= 1");
            File = file ?? throw new ArgumentNullException(nameof(file));
            KeyPath = keyPath ?? throw new ArgumentNullException(nameof(keyPath));
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Line = line;
        }

        /// <summary>The document the problem is in (<see cref="ConfigDocument.Name"/>); empty when it is not tied to one file.</summary>
        public string File { get; }

        /// <summary>Absolute dot-separated key path, e.g. <c>runtime.storage.busy_timeout_ms</c>; empty when not tied to a key (e.g. a YAML syntax error).</summary>
        public string KeyPath { get; }

        /// <summary>1-based line number in <see cref="File"/> when known (YAML syntax errors), otherwise null.</summary>
        public int? Line { get; }

        public string Message { get; }

        /// <summary><c>file:line: key.path: message</c>, omitting the parts that are empty.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            if (File.Length > 0)
            {
                sb.Append(File);
                if (Line.HasValue) sb.Append(':').Append(Line.Value);
                sb.Append(": ");
            }

            if (KeyPath.Length > 0) sb.Append(KeyPath).Append(": ");
            sb.Append(Message);
            return sb.ToString();
        }
    }

    /// <summary>
    /// The configuration could not be loaded, merged or validated, or a key was read with the wrong type.
    /// Carries every error found, not only the first (spec §7). No inner exception is kept, because parser
    /// exceptions may quote document text.
    /// </summary>
    public sealed class ConfigException : Exception
    {
        public ConfigException(IReadOnlyList<ConfigError> errors)
            : base(BuildMessage(errors))
        {
            var copy = new ConfigError[errors.Count];
            for (var i = 0; i < copy.Length; i++) copy[i] = errors[i];
            Errors = copy;
        }

        public ConfigException(ConfigError error)
            : this(new[] { error ?? throw new ArgumentNullException(nameof(error)) })
        {
        }

        /// <summary>At least one error.</summary>
        public IReadOnlyList<ConfigError> Errors { get; }

        private static string BuildMessage(IReadOnlyList<ConfigError> errors)
        {
            if (errors == null) throw new ArgumentNullException(nameof(errors));
            if (errors.Count == 0) throw new ArgumentException("at least one error is required", nameof(errors));
            var sb = new StringBuilder();
            sb.Append("invalid configuration (").Append(errors.Count).Append(errors.Count == 1 ? " error)" : " errors)");
            foreach (var error in errors)
            {
                if (error == null) throw new ArgumentException("errors must not contain null", nameof(errors));
                sb.Append('\n').Append("  ").Append(error);
            }

            return sb.ToString();
        }
    }
}
