using System;

namespace SpatialLife.Abstractions.Runtime
{
    /// <summary>Log severity, lowest first.</summary>
    public enum LogLevel
    {
        Trace,
        Debug,
        Info,
        Warn,
        Error,
    }

    /// <summary>
    /// Log sink used by core code. Implementations are thread-safe. When <c>privacy.log_redaction</c> is on,
    /// the runtime's sink replaces every resolved secret value in the message and exception text before
    /// writing (spec §6); callers still must not log secret values or provider sections of the configuration.
    /// </summary>
    public interface ILog
    {
        /// <summary>True when a message at <paramref name="level"/> would be written; use it to skip costly formatting.</summary>
        bool IsEnabled(LogLevel level);

        /// <summary>
        /// Write one entry. <paramref name="category"/> names the source, e.g. <c>runtime.bus</c>. Never throws.
        /// </summary>
        void Write(LogLevel level, string category, string message, Exception? error = null);
    }
}
