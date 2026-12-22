using System.Collections.Generic;
using System.Text.RegularExpressions;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>
    /// Per-file checks done on the parsed tree before merging: unquoted YAML 1.1 boolean words (S02-Q4),
    /// duplicate keys, and scalars that look like a plaintext API key (same pattern as scripts/check_config.py).
    /// Messages never contain the scalar text.
    /// </summary>
    internal static class FileScanner
    {
        // Keep in sync with SECRET_LIKE in scripts/check_config.py.
        private static readonly Regex SecretLike = new Regex(@"\b(sk-[A-Za-z0-9]{16,}|AKIA[0-9A-Z]{16})\b", RegexOptions.CultureInvariant);

        public static void Scan(MapNode root, List<ConfigError> errors, HashSet<string> flaggedPaths)
        {
            Walk(root, "", errors, flaggedPaths);
        }

        public static string Join(string path, string key) => path.Length == 0 ? key : path + "." + key;

        private static void Walk(ConfigNode node, string path, List<ConfigError> errors, HashSet<string> flagged)
        {
            switch (node)
            {
                case MapNode map:
                    foreach (var problem in map.KeyProblems)
                    {
                        var p = Join(path, problem.Key);
                        errors.Add(new ConfigError(map.File, p, problem.Message, problem.Line));
                        flagged.Add(p);
                    }

                    foreach (var key in map.Keys) Walk(map[key], Join(path, key), errors, flagged);
                    break;
                case SeqNode seq:
                    for (var i = 0; i < seq.Items.Count; i++) Walk(seq.Items[i], path + "[" + i + "]", errors, flagged);
                    break;
                case ScalarNode scalar:
                    if (scalar.Yaml11Bool)
                    {
                        errors.Add(new ConfigError(scalar.File, path, YamlConfigReader.BoolMessage(scalar.Text), scalar.Line));
                        flagged.Add(path);
                    }
                    else if (scalar.Kind == ScalarKind.String && SecretLike.IsMatch(scalar.Text))
                    {
                        errors.Add(new ConfigError(scalar.File, path, "looks like a plaintext secret; use a secret:// reference instead", scalar.Line));
                        flagged.Add(path);
                    }

                    break;
            }
        }
    }
}
