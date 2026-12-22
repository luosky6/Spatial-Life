using System;
using SpatialLife.Abstractions.Secrets;

namespace SpatialLife.Infrastructure.Secrets
{
    public static class SecretStoreExtensions
    {
        /// <summary>The secret's value, or <see cref="SecretUnavailableException"/> (message: the reference only).</summary>
        public static string Resolve(this ISecretStore store, SecretRef reference)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (!reference.IsValid) throw new ArgumentException("reference must be valid", nameof(reference));
            if (store.TryResolve(reference, out var value)) return value;
            throw new SecretUnavailableException(reference);
        }

        /// <summary>
        /// Parses <paramref name="text"/> and resolves it. A malformed reference throws <see cref="ArgumentException"/>
        /// without echoing the text (it may be a key pasted by mistake).
        /// </summary>
        public static string Resolve(this ISecretStore store, string text)
        {
            if (!SecretRef.TryParse(text, out var reference))
                throw new ArgumentException("not a valid secret reference (expected secret://<group>/<name>)", nameof(text));
            return store.Resolve(reference);
        }
    }
}
