using System;
using System.Collections.Generic;
using SpatialLife.Abstractions.Runtime;

namespace SpatialLife.Providers.Mock
{
    /// <summary>One entry kept by <see cref="RecordingLog"/>.</summary>
    public sealed class LogEntry
    {
        public LogEntry(LogLevel level, string category, string message, Exception? error)
        {
            Level = level;
            Category = category;
            Message = message;
            Error = error;
        }

        public LogLevel Level { get; }

        public string Category { get; }

        public string Message { get; }

        public Exception? Error { get; }
    }

    /// <summary>Log that keeps every entry in memory (no redaction; tests that check redaction use the real Log). Thread-safe.</summary>
    public sealed class RecordingLog : ILog
    {
        private readonly object _gate = new object();
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private readonly LogLevel _minLevel;

        public RecordingLog(LogLevel minLevel = LogLevel.Trace)
        {
            _minLevel = minLevel;
        }

        public IReadOnlyList<LogEntry> Entries
        {
            get { lock (_gate) return _entries.ToArray(); }
        }

        public bool IsEnabled(LogLevel level) => level >= _minLevel;

        public void Write(LogLevel level, string category, string message, Exception? error = null)
        {
            if (!IsEnabled(level)) return;
            lock (_gate) _entries.Add(new LogEntry(level, category, message, error));
        }
    }
}
