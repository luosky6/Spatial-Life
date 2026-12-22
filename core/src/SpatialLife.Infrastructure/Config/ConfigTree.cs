using System;
using System.Collections.Generic;
using System.Globalization;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>Read-only view over a merged <see cref="MapNode"/>. Keys may be dotted paths. Failures throw <see cref="ConfigException"/> naming the key, never a value.</summary>
    internal sealed class ConfigSection : IConfigSection
    {
        private readonly MapNode _map;

        public ConfigSection(MapNode map, string path)
        {
            _map = map;
            Path = path;
        }

        public string Path { get; }

        public IReadOnlyList<string> Keys => _map.Keys;

        public bool Has(string key) => TryFind(key, out _);

        public IConfigSection Section(string key)
        {
            var node = Find(key);
            if (node is MapNode map) return new ConfigSection(map, FileScanner.Join(Path, key));
            throw Fail(key, node, "is not a section");
        }

        public string GetString(string key)
        {
            var node = Find(key);
            if (node is ScalarNode s && s.Kind == ScalarKind.String) return s.Text;
            throw Fail(key, node, "is not a string");
        }

        public long GetInt(string key)
        {
            var node = Find(key);
            if (node is ScalarNode s && s.IsNumeric && s.IsIntegral) return s.AsLong;
            throw Fail(key, node, "is not an integer");
        }

        public double GetNumber(string key)
        {
            var node = Find(key);
            if (node is ScalarNode s && s.IsNumeric) return s.AsDouble;
            throw Fail(key, node, "is not a number");
        }

        public bool GetBool(string key)
        {
            var node = Find(key);
            if (node is ScalarNode s && s.Kind == ScalarKind.Bool) return s.BoolValue;
            throw Fail(key, node, "is not a boolean");
        }

        public IReadOnlyList<string> GetStringList(string key)
        {
            var node = Find(key);
            if (node is SeqNode seq)
            {
                var list = new List<string>(seq.Items.Count);
                foreach (var item in seq.Items)
                {
                    if (!(item is ScalarNode s) || s.Kind != ScalarKind.String) throw Fail(key, node, "is not a list of strings");
                    list.Add(s.Text);
                }

                return list;
            }

            throw Fail(key, node, "is not a list of strings");
        }

        public override string ToString() => "config section '" + Path + "'";

        private ConfigNode Find(string key)
        {
            if (TryFind(key, out var node)) return node;
            throw new ConfigException(new ConfigError(_map.File, FileScanner.Join(Path, key), "key not found"));
        }

        private bool TryFind(string key, out ConfigNode node)
        {
            node = _map;
            if (string.IsNullOrEmpty(key)) return false;
            foreach (var part in key.Split('.'))
            {
                if (!(node is MapNode m) || !m.TryGet(part, out var next)) return false;
                node = next;
            }

            return true;
        }

        private ConfigException Fail(string key, ConfigNode node, string what) =>
            new ConfigException(new ConfigError(node.File, FileScanner.Join(Path, key), what, node.Line > 0 ? node.Line : (int?)null));
    }
}
