using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>
    /// JSON Schema subset validator for schema/config/*.schema.json (S02-Q3). Supported keywords:
    /// type, enum, const, minimum, maximum, required, additionalProperties (boolean or schema), properties,
    /// items (schema), minItems, maxItems, pattern; annotations ($schema, $id, $comment, title, description,
    /// default, examples, x-*) are ignored. Any other keyword is an error, never silently skipped.
    /// All violations are collected. Messages never contain the offending value.
    /// </summary>
    internal sealed class SchemaValidator
    {
        private static readonly HashSet<string> Annotations = new HashSet<string>(StringComparer.Ordinal)
        {
            "$schema", "$id", "$comment", "title", "description", "default", "examples",
        };

        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "type", "enum", "const", "minimum", "maximum", "required", "additionalProperties", "properties", "items",
            "minItems", "maxItems", "pattern",
        };

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

        private readonly string _schemaFile;
        private readonly HashSet<string> _suppressed;
        private readonly List<ConfigError> _errors;

        public SchemaValidator(string schemaFile, List<ConfigError> errors, HashSet<string> suppressedPaths)
        {
            _schemaFile = schemaFile;
            _errors = errors;
            _suppressed = suppressedPaths;
        }

        /// <summary>Checks that the schema only uses supported keywords (reported once per schema, with a pointer into it).</summary>
        public bool CheckSchema(JToken schema, string pointer)
        {
            var ok = true;
            if (schema.Type == JTokenType.Boolean) return true;
            if (!(schema is JObject obj))
            {
                _errors.Add(new ConfigError(_schemaFile, "", "schema at " + pointer + " must be an object"));
                return false;
            }

            foreach (var prop in obj.Properties())
            {
                var name = prop.Name;
                if (Annotations.Contains(name) || name.StartsWith("x-", StringComparison.Ordinal)) continue;
                if (!Keywords.Contains(name))
                {
                    _errors.Add(new ConfigError(_schemaFile, "", "unsupported schema keyword '" + name + "' at " + pointer));
                    ok = false;
                    continue;
                }

                if (name == "properties" && prop.Value is JObject props)
                {
                    foreach (var p in props.Properties()) ok &= CheckSchema(p.Value, pointer + "/properties/" + p.Name);
                }
                else if (name == "items" || name == "additionalProperties")
                {
                    ok &= CheckSchema(prop.Value, pointer + "/" + name);
                }
            }

            return ok;
        }

        public void Validate(ConfigNode node, JToken schema, string path, string fallbackFile)
        {
            if (schema.Type == JTokenType.Boolean)
            {
                if (!schema.Value<bool>()) Add(node, path, fallbackFile, "no value is allowed here");
                return;
            }

            var s = (JObject)schema;
            if (s.TryGetValue("type", out var type) && !TypeMatches(node, type)) Add(node, path, fallbackFile, "must be of type " + TypeText(type));
            if (s.TryGetValue("enum", out var en) && en is JArray options && !options.Any(o => Equal(o, node)))
                Add(node, path, fallbackFile, "must be one of " + string.Join(", ", options.Select(o => o.ToString(Newtonsoft.Json.Formatting.None))));
            if (s.TryGetValue("const", out var c) && !Equal(c, node)) Add(node, path, fallbackFile, "must be " + c.ToString(Newtonsoft.Json.Formatting.None));

            if (node is ScalarNode scalar)
            {
                if (scalar.IsNumeric)
                {
                    if (s.TryGetValue("minimum", out var min) && scalar.AsDouble < min.Value<double>()) Add(node, path, fallbackFile, "must be >= " + min.ToString(Newtonsoft.Json.Formatting.None));
                    if (s.TryGetValue("maximum", out var max) && scalar.AsDouble > max.Value<double>()) Add(node, path, fallbackFile, "must be <= " + max.ToString(Newtonsoft.Json.Formatting.None));
                }

                if (scalar.Kind == ScalarKind.String && s.TryGetValue("pattern", out var pattern))
                {
                    bool matches;
                    try { matches = Regex.IsMatch(scalar.Text, pattern.Value<string>()!, RegexOptions.CultureInvariant, RegexTimeout); }
                    catch (RegexMatchTimeoutException) { matches = false; }
                    if (!matches) Add(node, path, fallbackFile, "does not match the required pattern " + pattern.ToString(Newtonsoft.Json.Formatting.None));
                }
            }
            else if (node is SeqNode seq)
            {
                if (s.TryGetValue("minItems", out var minItems) && seq.Items.Count < minItems.Value<int>()) Add(node, path, fallbackFile, "must have at least " + minItems + " items");
                if (s.TryGetValue("maxItems", out var maxItems) && seq.Items.Count > maxItems.Value<int>()) Add(node, path, fallbackFile, "must have at most " + maxItems + " items");
                if (s.TryGetValue("items", out var items))
                {
                    for (var i = 0; i < seq.Items.Count; i++) Validate(seq.Items[i], items, path + "[" + i + "]", fallbackFile);
                }
            }
            else if (node is MapNode map)
            {
                var props = s["properties"] as JObject;
                if (s.TryGetValue("required", out var req) && req is JArray required)
                {
                    foreach (var r in required)
                    {
                        var key = r.Value<string>()!;
                        if (!map.ContainsKey(key)) AddAt(FileScanner.Join(path, key), map.File.Length > 0 ? map.File : fallbackFile, map.Line, "missing required key");
                    }
                }

                foreach (var key in map.Keys)
                {
                    var child = FileScanner.Join(path, key);
                    if (props != null && props.TryGetValue(key, out var childSchema)) Validate(map[key], childSchema, child, fallbackFile);
                    else if (s.TryGetValue("additionalProperties", out var additional))
                    {
                        if (additional.Type == JTokenType.Boolean && !additional.Value<bool>()) Add(map[key], child, fallbackFile, "unknown key");
                        else if (additional.Type != JTokenType.Boolean) Validate(map[key], additional, child, fallbackFile);
                    }
                }
            }
        }

        private static string TypeText(JToken type) => type is JArray a ? string.Join(" or ", a.Select(t => t.Value<string>())) : type.Value<string>()!;

        private static bool TypeMatches(ConfigNode node, JToken type)
        {
            if (type is JArray many) return many.Any(t => TypeMatches(node, t));
            switch (type.Value<string>())
            {
                case "object": return node is MapNode;
                case "array": return node is SeqNode;
                case "string": return node is ScalarNode s1 && s1.Kind == ScalarKind.String;
                case "boolean": return node is ScalarNode s2 && s2.Kind == ScalarKind.Bool;
                case "null": return node is ScalarNode s3 && s3.Kind == ScalarKind.Null;
                case "integer": return node is ScalarNode s4 && s4.IsNumeric && s4.IsIntegral;
                case "number": return node is ScalarNode s5 && s5.IsNumeric;
                default: return false;
            }
        }

        private static bool Equal(JToken expected, ConfigNode node)
        {
            if (!(node is ScalarNode s)) return false;
            switch (expected.Type)
            {
                case JTokenType.String: return s.Kind == ScalarKind.String && string.Equals(s.Text, expected.Value<string>(), StringComparison.Ordinal);
                case JTokenType.Boolean: return s.Kind == ScalarKind.Bool && s.BoolValue == expected.Value<bool>();
                case JTokenType.Integer:
                case JTokenType.Float: return s.IsNumeric && s.AsDouble == expected.Value<double>();
                case JTokenType.Null: return s.Kind == ScalarKind.Null;
                default: return false;
            }
        }

        private void Add(ConfigNode node, string path, string fallbackFile, string message) =>
            AddAt(path, node.File.Length > 0 ? node.File : fallbackFile, node.Line, message);

        private void AddAt(string path, string file, int line, string message)
        {
            if (_suppressed.Contains(path)) return;     // already reported by the file scan (bool word, plaintext secret, duplicate)
            _errors.Add(new ConfigError(file, path, message, line));
        }
    }
}
