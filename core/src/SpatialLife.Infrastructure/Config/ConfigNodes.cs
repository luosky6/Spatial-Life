using System;
using System.Collections.Generic;
using System.Globalization;

namespace SpatialLife.Infrastructure.Config
{
    internal enum ScalarKind { Null, Bool, Int, Number, String }

    /// <summary>Immutable parsed YAML value. Every node remembers the file it came from (provenance for error messages).</summary>
    internal abstract class ConfigNode
    {
        protected ConfigNode(string file, int line)
        {
            File = file;
            Line = line;
        }

        public string File { get; }

        public int Line { get; }
    }

    internal sealed class ScalarNode : ConfigNode
    {
        public ScalarNode(string file, int line, ScalarKind kind, string text, bool boolValue = false, long intValue = 0, double numberValue = 0, bool yaml11Bool = false)
            : base(file, line)
        {
            Yaml11Bool = yaml11Bool;
            Kind = kind;
            Text = text;
            BoolValue = boolValue;
            IntValue = intValue;
            NumberValue = numberValue;
        }

        public ScalarKind Kind { get; }

        /// <summary>A plain (unquoted) on/off/yes/no, which YAML 1.1 parsers read as a boolean.</summary>
        public bool Yaml11Bool { get; }

        /// <summary>The scalar as written (without quotes). Never printed in error messages.</summary>
        public string Text { get; }

        public bool BoolValue { get; }

        public long IntValue { get; }

        public double NumberValue { get; }

        public bool IsNumeric => Kind == ScalarKind.Int || Kind == ScalarKind.Number;

        public double AsDouble => Kind == ScalarKind.Int ? IntValue : NumberValue;

        public bool IsIntegral => Kind == ScalarKind.Int || (Kind == ScalarKind.Number && !double.IsInfinity(NumberValue) && Math.Floor(NumberValue) == NumberValue);

        public long AsLong => Kind == ScalarKind.Int ? IntValue : (long)NumberValue;
    }

    internal sealed class SeqNode : ConfigNode
    {
        public SeqNode(string file, int line, IReadOnlyList<ConfigNode> items)
            : base(file, line)
        {
            Items = items;
        }

        public IReadOnlyList<ConfigNode> Items { get; }
    }

    internal sealed class MapNode : ConfigNode
    {
        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, ConfigNode> _values = new Dictionary<string, ConfigNode>(StringComparer.Ordinal);

        public MapNode(string file, int line)
            : base(file, line)
        {
        }

        public IReadOnlyList<string> Keys => _keys;

        /// <summary>Problems found while reading keys (duplicates, unquoted YAML 1.1 bool words); reported with full paths by <see cref="FileScanner"/>.</summary>
        public List<(string Key, int Line, string Message)> KeyProblems { get; } = new List<(string Key, int Line, string Message)>();

        public int Count => _keys.Count;

        public bool TryGet(string key, out ConfigNode value) => _values.TryGetValue(key, out value!);

        public ConfigNode this[string key] => _values[key];

        public bool ContainsKey(string key) => _values.ContainsKey(key);

        /// <summary>Add a new key, or replace the value of an existing one (keeps its position).</summary>
        public void Set(string key, ConfigNode value)
        {
            if (!_values.ContainsKey(key)) _keys.Add(key);
            _values[key] = value;
        }
    }

    /// <summary>Resolves plain YAML scalars with the YAML 1.2 core rules we rely on; anything else is a string.</summary>
    internal static class ScalarResolver
    {
        public static bool IsYaml11BoolWord(string text)
        {
            switch (text.ToLowerInvariant())
            {
                case "on":
                case "off":
                case "yes":
                case "no":
                    return true;
                default:
                    return false;
            }
        }

        public static ScalarNode ResolvePlain(string file, int line, string text)
        {
            if (text.Length == 0 || text == "~" || text == "null" || text == "Null" || text == "NULL")
                return new ScalarNode(file, line, ScalarKind.Null, text);
            if (text == "true" || text == "True" || text == "TRUE") return new ScalarNode(file, line, ScalarKind.Bool, text, boolValue: true);
            if (text == "false" || text == "False" || text == "FALSE") return new ScalarNode(file, line, ScalarKind.Bool, text, boolValue: false);
            if (IsDecimalInteger(text) && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i))
                return new ScalarNode(file, line, ScalarKind.Int, text, intValue: i);
            if (IsFloat(text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && !double.IsInfinity(d))
                return new ScalarNode(file, line, ScalarKind.Number, text, numberValue: d);
            return new ScalarNode(file, line, ScalarKind.String, text, yaml11Bool: IsYaml11BoolWord(text));
        }

        // [-+]?(0|[1-9][0-9]*)
        private static bool IsDecimalInteger(string s)
        {
            var i = 0;
            if (s.Length > 0 && (s[0] == '-' || s[0] == '+')) i++;
            if (i >= s.Length) return false;
            if (s[i] == '0') return i + 1 == s.Length;
            for (; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        // [-+]?([0-9]+\.[0-9]*|\.[0-9]+)([eE][-+]?[0-9]+)?
        private static bool IsFloat(string s)
        {
            var i = 0;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            var digitsBefore = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { i++; digitsBefore++; }
            if (i >= s.Length || s[i] != '.') return false;
            i++;
            var digitsAfter = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { i++; digitsAfter++; }
            if (digitsBefore == 0 && digitsAfter == 0) return false;
            if (digitsBefore == 0 && digitsAfter == 0) return false;
            if (i == s.Length) return true;
            if (s[i] != 'e' && s[i] != 'E') return false;
            i++;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            var exp = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { i++; exp++; }
            return exp > 0 && i == s.Length;
        }
    }
}
