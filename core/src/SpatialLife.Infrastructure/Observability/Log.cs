using System;
using System.Globalization;
using System.Text;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Abstractions.Time;
using SpatialLife.Infrastructure.Secrets;

namespace SpatialLife.Infrastructure.Observability
{
    /// <summary>
    /// Writes one text line per entry (plus the exception's full text on following lines) to a sink supplied by the host.
    /// When a <see cref="SecretRedactor"/> is given (privacy.log_redaction), the whole formatted entry (category, message and
    /// every layer of the exception, including inner exceptions) is redacted before it reaches the sink. Never throws.
    /// </summary>
    public sealed class Log : ILog
    {
        private readonly LogLevel _minLevel;
        private readonly Action<string> _writeLine;
        private readonly IClock _clock;
        private readonly SecretRedactor? _redactor;

        public Log(LogLevel minLevel, Action<string> writeLine, IClock clock, SecretRedactor? redactor)
        {
            _minLevel = minLevel;
            _writeLine = writeLine ?? throw new ArgumentNullException(nameof(writeLine));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _redactor = redactor;
        }

        public bool IsEnabled(LogLevel level) => level >= _minLevel;

        public void Write(LogLevel level, string category, string message, Exception? error = null)
        {
            if (!IsEnabled(level)) return;
            try
            {
                var sb = new StringBuilder();
                sb.Append(DateTimeOffset.FromUnixTimeMilliseconds(_clock.UtcNowMs).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
                sb.Append(' ').Append(level.ToString().ToUpperInvariant()).Append(' ').Append(category).Append(' ').Append(message);
                if (error != null) sb.Append('\n').Append(Describe(error));
                var line = sb.ToString();
                _writeLine(_redactor != null ? _redactor.Redact(line) : line);
            }
            catch (Exception)
            {
                // Logging must never take the runtime down; a failing sink loses the line.
            }
        }

        private static string Describe(Exception error)
        {
            try { return error.ToString(); }
            catch (Exception) { return error.GetType().FullName ?? "exception"; }
        }
    }
}
