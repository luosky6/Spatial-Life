using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using SpatialLife.Abstractions.Secrets;

namespace SpatialLife.Providers.Mock
{
    /// <summary>Secret store backed by a dictionary, for tests and offline development. Values never appear in <see cref="ToString"/>.</summary>
    public sealed class InMemorySecretStore : ISecretStore
    {
        private readonly object _gate = new object();
        private readonly Dictionary<SecretRef, string> _values = new Dictionary<SecretRef, string>();

        public void Set(SecretRef reference, string value)
        {
            if (!reference.IsValid) throw new ArgumentException("reference must be valid", nameof(reference));
            lock (_gate) _values[reference] = value ?? throw new ArgumentNullException(nameof(value));
        }

        public bool TryResolve(SecretRef reference, [MaybeNullWhen(false)] out string value)
        {
            lock (_gate) return _values.TryGetValue(reference, out value);
        }

        public override string ToString() => nameof(InMemorySecretStore);
    }
}
