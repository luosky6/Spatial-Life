using System;
using System.Diagnostics.CodeAnalysis;

namespace SpatialLife.Abstractions.Secrets
{
    /// <summary>
    /// Resolves <see cref="SecretRef"/> to secret values. The runtime resolves only the references used by
    /// the providers that are actually selected (S02-Q7), during startup, and passes each value straight to
    /// the provider's constructor; values never enter the configuration tree, logs, events, snapshots or
    /// exception messages (spec §5, §6).
    /// <para>
    /// The default store maps a reference to an environment variable; platform stores (Android Keystore and
    /// the like) are injected by the host (S02-Q6). Implementations must be safe to call from any thread and
    /// must not log or otherwise expose the values they return.
    /// </para>
    /// </summary>
    public interface ISecretStore
    {
        /// <summary>
        /// Look up <paramref name="reference"/>. Returns false when the store holds no value for it (the
        /// caller then throws <see cref="SecretUnavailableException"/>; there is no fallback to a mock,
        /// S02-Q7). Throws <see cref="ArgumentException"/> for an invalid (<c>default</c>) reference. Any
        /// exception thrown must name only the reference, never a value.
        /// </summary>
        bool TryResolve(SecretRef reference, [MaybeNullWhen(false)] out string value);
    }

    /// <summary>
    /// A secret needed by a selected provider could not be resolved. The message contains only the
    /// <c>secret://</c> reference, never a value (spec §6).
    /// </summary>
    public sealed class SecretUnavailableException : Exception
    {
        public SecretUnavailableException(SecretRef reference)
            : base("secret " + reference + " is not available from the configured secret store")
        {
            if (!reference.IsValid) throw new ArgumentException("reference must be valid", nameof(reference));
            Reference = reference;
        }

        /// <summary>The reference that could not be resolved.</summary>
        public SecretRef Reference { get; }
    }
}
