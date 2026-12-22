using System;
using System.Diagnostics.CodeAnalysis;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Abstractions.Secrets;

namespace SpatialLife.Infrastructure.Secrets
{
    /// <summary>Wraps a store so every value it hands out is registered with a <see cref="SecretRedactor"/> first.</summary>
    public sealed class RedactingSecretStore : ISecretStore
    {
        private readonly ISecretStore _inner;
        private readonly SecretRedactor _redactor;

        private readonly ILog? _log;

        public RedactingSecretStore(ISecretStore inner, SecretRedactor redactor, ILog? log = null)
        {
            _log = log;
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _redactor = redactor ?? throw new ArgumentNullException(nameof(redactor));
        }

        public bool TryResolve(SecretRef reference, [MaybeNullWhen(false)] out string value)
        {
            if (!_inner.TryResolve(reference, out value)) return false;
            _redactor.Add(value);
            if (value.Length < SecretRedactor.MinSafeLength)
                _log?.Write(LogLevel.Warn, "secrets", "secret " + reference + " is shorter than " + SecretRedactor.MinSafeLength + " characters; it is redacted from logs but is easy to guess and may mangle log text");
            return true;
        }

        public override string ToString() => nameof(RedactingSecretStore);
    }
}
