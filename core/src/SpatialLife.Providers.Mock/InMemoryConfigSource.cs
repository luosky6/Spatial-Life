using System;
using System.Collections.Generic;
using System.Linq;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Providers.Mock
{
    /// <summary>Config layers held in memory, for tests and for hosts that bundle their config as resources.</summary>
    public sealed class InMemoryConfigSource : IConfigSource
    {
        private readonly List<ConfigDocument> _defaults;
        private readonly Dictionary<string, ConfigDocument> _profiles;
        private readonly ConfigDocument? _local;
        private readonly Dictionary<string, string> _schemas;

        public InMemoryConfigSource(
            IEnumerable<ConfigDocument> defaults,
            IDictionary<string, string> schemas,
            IDictionary<string, ConfigDocument>? profiles = null,
            ConfigDocument? local = null)
        {
            _defaults = (defaults ?? throw new ArgumentNullException(nameof(defaults))).ToList();
            _schemas = new Dictionary<string, string>(schemas ?? throw new ArgumentNullException(nameof(schemas)), StringComparer.Ordinal);
            _profiles = profiles == null
                ? new Dictionary<string, ConfigDocument>(StringComparer.Ordinal)
                : new Dictionary<string, ConfigDocument>(profiles, StringComparer.Ordinal);
            _local = local;
        }

        public IReadOnlyList<ConfigDocument> Defaults() => _defaults;

        public ConfigDocument? Profile(string name) => _profiles.TryGetValue(name, out var doc) ? doc : null;

        public ConfigDocument? Local() => _local;

        public string? Schema(string section) => _schemas.TryGetValue(section, out var text) ? text : null;
    }
}
