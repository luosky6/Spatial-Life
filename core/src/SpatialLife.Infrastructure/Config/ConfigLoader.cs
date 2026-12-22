using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>
    /// Loads layered config (defaults, then profile, then local; configuration.md §2), merges it and validates
    /// every section against its schema. Objects merge by key, scalars and arrays are replaced as a whole, and an
    /// overlay may not introduce a key that defaults lack. All problems from all files are collected into one
    /// <see cref="ConfigException"/>; nothing is partially returned.
    /// </summary>
    public static class ConfigLoader
    {
        /// <param name="source">Where the layers' text comes from.</param>
        /// <param name="profile">Profile name, or null for defaults (+ local) only.</param>
        public static IConfigSection Load(IConfigSource source, string? profile)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var errors = new List<ConfigError>();
            var flagged = new HashSet<string>(StringComparer.Ordinal);

            // 1. defaults: exactly one section per file, no section twice.
            var merged = new MapNode("", 1);
            var defaultDocs = source.Defaults();
            if (defaultDocs.Count == 0) errors.Add(new ConfigError("", "", "no defaults were found (expected config/defaults/*.yaml)"));
            foreach (var doc in defaultDocs)
            {
                var root = Parse(doc, errors, flagged);
                if (root == null) continue;
                if (root.Count != 1) errors.Add(new ConfigError(doc.Name, "", "a defaults file must contain exactly one top-level section"));
                foreach (var key in root.Keys)
                {
                    if (merged.ContainsKey(key)) errors.Add(new ConfigError(doc.Name, key, "section is defined in more than one defaults file"));
                    else merged.Set(key, root[key]);
                }
            }

            // 2. overlays.
            if (profile != null)
            {
                var doc = source.Profile(profile);
                if (doc == null) errors.Add(new ConfigError("", "", "profile '" + profile + "' was not found"));
                else merged = Overlay(merged, doc, errors, flagged);
            }

            var local = source.Local();
            if (local != null) merged = Overlay(merged, local, errors, flagged);

            // 3. schema per section.
            foreach (var section in merged.Keys)
            {
                var schemaText = source.Schema(section);
                var schemaFile = "schema/config/" + section + ".schema.json";
                if (schemaText == null)
                {
                    errors.Add(new ConfigError(schemaFile, section, "section has no schema"));
                    continue;
                }

                JToken schema;
                try { schema = JToken.Parse(schemaText); }
                catch (JsonReaderException)
                {
                    errors.Add(new ConfigError(schemaFile, section, "schema is not valid JSON"));
                    continue;
                }

                var validator = new SchemaValidator(schemaFile, errors, flagged);
                if (!validator.CheckSchema(schema, "#")) continue;
                validator.Validate(merged[section], schema, section, schemaFile);
            }

            if (errors.Count > 0) throw new ConfigException(errors);
            return new ConfigSection(merged, "");
        }

        private static MapNode? Parse(ConfigDocument doc, List<ConfigError> errors, HashSet<string> flagged)
        {
            var root = YamlConfigReader.ReadMap(doc.Name, doc.Text, errors);
            if (root == null) return null;
            FileScanner.Scan(root, errors, flagged);
            return root;
        }

        private static MapNode Overlay(MapNode baseTree, ConfigDocument doc, List<ConfigError> errors, HashSet<string> flagged)
        {
            var over = Parse(doc, errors, flagged);
            return over == null ? baseTree : Merge(baseTree, over, "", errors);
        }

        private static MapNode Merge(MapNode baseMap, MapNode over, string path, List<ConfigError> errors)
        {
            var result = new MapNode(baseMap.File, baseMap.Line);
            foreach (var key in baseMap.Keys) result.Set(key, baseMap[key]);
            foreach (var key in over.Keys)
            {
                var keyPath = FileScanner.Join(path, key);
                var value = over[key];
                if (!baseMap.TryGet(key, out var existing))
                {
                    errors.Add(new ConfigError(value.File, keyPath, "unknown key (add it to config/defaults first)", value.Line));
                    continue;
                }

                if (existing is MapNode baseChild && value is MapNode overChild) result.Set(key, Merge(baseChild, overChild, keyPath, errors));
                else result.Set(key, value);
            }

            return result;
        }
    }
}
