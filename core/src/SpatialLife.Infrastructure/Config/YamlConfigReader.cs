using System;
using System.Collections.Generic;
using System.IO;
using SpatialLife.Abstractions.Config;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>
    /// Reads one YAML document into a <see cref="ConfigNode"/> tree using YamlDotNet's parser events only
    /// (no reflection, no YamlStream; S02-Q2). Anchors, aliases, tags, duplicate keys, non-scalar keys,
    /// extra documents and very deep nesting are errors. Error messages never include scalar text.
    /// </summary>
    internal static class YamlConfigReader
    {
        private const int MaxDepth = 32;

        /// <summary>Parses <paramref name="text"/>; returns null and fills <paramref name="errors"/> on failure. An empty document is an empty map.</summary>
        public static MapNode? ReadMap(string file, string text, List<ConfigError> errors)
        {
            var before = errors.Count;
            try
            {
                var parser = new Parser(new StringReader(text));
                Next(parser);
                if (!(parser.Current is StreamStart)) throw new SyntaxErrorException("unexpected start of input");
                Next(parser);
                if (parser.Current is StreamEnd) return new MapNode(file, 1);
                if (!(parser.Current is DocumentStart)) throw new SyntaxErrorException("unexpected start of document");
                Next(parser);
                var node = ReadValue(file, parser, errors, 0);
                Next(parser);
                if (!(parser.Current is DocumentEnd)) throw new SyntaxErrorException("unexpected end of document");
                Next(parser);
                if (!(parser.Current is StreamEnd))
                    errors.Add(new ConfigError(file, "", "only one YAML document per file is allowed", LineOf(parser.Current!.Start)));
                if (errors.Count > before) return null;
                if (node is MapNode map) return map;
                if (node is ScalarNode s && s.Kind == ScalarKind.Null) return new MapNode(file, 1);
                errors.Add(new ConfigError(file, "", "top level must be a mapping", Math.Max(1, node.Line)));
                return null;
            }
            catch (YamlException e)
            {
                errors.Add(new ConfigError(file, "", "YAML syntax error: " + Reason(e.Message), LineOf(e.Start)));
                return null;
            }
        }

        public static string BoolMessage(string word) =>
            "unquoted '" + word + "' is a YAML 1.1 boolean in other parsers; put it in quotes or use another word";

        // YamlDotNet's message is "(Line: n, Col: n, Idx: n) - (Line: ...): reason"; keep only the reason (it may quote nothing sensitive, but be safe).
        private static string Reason(string message)
        {
            var i = message.IndexOf('\n');
            var line = i < 0 ? message : message.Substring(0, i);
            var colon = line.LastIndexOf("): ", StringComparison.Ordinal);
            return colon >= 0 ? line.Substring(colon + 3) : "invalid syntax";
        }

        private static int LineOf(Mark mark) => (int)Math.Max(1, Math.Min(mark.Line, int.MaxValue));

        private static void Next(Parser parser)
        {
            if (!parser.MoveNext()) throw new SyntaxErrorException("unexpected end of input");
        }

        /// <summary>Converts the event the parser is currently on (and, for containers, everything up to the matching end).</summary>
        private static ConfigNode ReadValue(string file, Parser parser, List<ConfigError> errors, int depth)
        {
            var ev = parser.Current!;
            var line = LineOf(ev.Start);
            if (depth > MaxDepth) throw new SyntaxErrorException("nesting is deeper than " + MaxDepth + " levels");

            switch (ev)
            {
                case Scalar scalar:
                    CheckDecorations(file, errors, line, scalar.Anchor, scalar.Tag);
                    return scalar.Style == ScalarStyle.Plain
                        ? ScalarResolver.ResolvePlain(file, line, scalar.Value)
                        : new ScalarNode(file, line, ScalarKind.String, scalar.Value);

                case SequenceStart seq:
                    {
                        CheckDecorations(file, errors, line, seq.Anchor, seq.Tag);
                        var items = new List<ConfigNode>();
                        while (true)
                        {
                            Next(parser);
                            if (parser.Current is SequenceEnd) break;
                            items.Add(ReadValue(file, parser, errors, depth + 1));
                        }

                        return new SeqNode(file, line, items);
                    }

                case MappingStart map:
                    {
                        CheckDecorations(file, errors, line, map.Anchor, map.Tag);
                        var result = new MapNode(file, line);
                        while (true)
                        {
                            Next(parser);
                            if (parser.Current is MappingEnd) break;
                            var keyEvent = parser.Current!;
                            Next(parser);
                            var value = ReadValue(file, parser, errors, depth + 1);   // always consume the value, even for a bad key
                            if (!(keyEvent is Scalar key))
                            {
                                errors.Add(new ConfigError(file, "", "mapping keys must be plain strings", LineOf(keyEvent.Start)));
                                continue;
                            }

                            var keyLine = LineOf(key.Start);
                            if (key.Style == ScalarStyle.Plain && ScalarResolver.IsYaml11BoolWord(key.Value))
                                result.KeyProblems.Add((key.Value, keyLine, BoolMessage(key.Value)));
                            if (result.ContainsKey(key.Value)) result.KeyProblems.Add((key.Value, keyLine, "duplicate key"));
                            else result.Set(key.Value, value);
                        }

                        return result;
                    }

                case AnchorAlias _:
                    errors.Add(new ConfigError(file, "", "anchors and aliases are not supported", line));
                    return new ScalarNode(file, line, ScalarKind.Null, "");

                default:
                    throw new SyntaxErrorException("unexpected " + ev.GetType().Name);
            }
        }

        private static void CheckDecorations(string file, List<ConfigError> errors, int line, AnchorName anchor, TagName tag)
        {
            if (!anchor.IsEmpty || !tag.IsEmpty) errors.Add(new ConfigError(file, "", "anchors and tags are not supported", line));
        }
    }
}
