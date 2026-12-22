using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SpatialLife.Abstractions.Config;

namespace SpatialLife.Infrastructure.Config
{
    /// <summary>
    /// Reads layers from a repository (or deployment) directory: config/defaults/*.yaml, config/profiles/&lt;name&gt;.yaml,
    /// config/local/local.yaml and schema/config/&lt;section&gt;.schema.json. Document names are root-relative with '/'.
    /// Profile and section names may only contain letters, digits, '_' and '-'; anything else is treated as missing.
    /// </summary>
    public sealed class FileSystemConfigSource : IConfigSource
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private readonly string _root;

        public FileSystemConfigSource(string rootDirectory)
        {
            if (string.IsNullOrEmpty(rootDirectory)) throw new ArgumentException("root directory is required", nameof(rootDirectory));
            _root = rootDirectory;
        }

        public IReadOnlyList<ConfigDocument> Defaults()
        {
            var dir = System.IO.Path.Combine(_root, "config", "defaults");
            if (!Directory.Exists(dir)) return new ConfigDocument[0];
            return Directory.GetFiles(dir, "*.yaml")
                .Select(f => System.IO.Path.GetFileName(f))
                .OrderBy(n => n, StringComparer.Ordinal)
                .Select(n => Read("config/defaults/" + n)!)
                .ToList();
        }

        public ConfigDocument? Profile(string name) => IsSafe(name) ? Read("config/profiles/" + name + ".yaml") : null;

        public ConfigDocument? Local() => Read("config/local/local.yaml");

        public string? Schema(string section) => IsSafe(section) ? ReadText("schema/config/" + section + ".schema.json") : null;

        private ConfigDocument? Read(string relative)
        {
            var text = ReadText(relative);
            return text == null ? null : new ConfigDocument(relative, text);
        }

        private string? ReadText(string relative)
        {
            var path = System.IO.Path.Combine(_root, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
            if (!File.Exists(path)) return null;
            // Share read/write/delete so an editor or another process holding the file does not break loading on Windows.
            byte[] bytes;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[stream.Length];
                    var read = 0;
                    while (read < bytes.Length)
                    {
                        var n = stream.Read(bytes, read, bytes.Length - read);
                        if (n == 0) break;
                        read += n;
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Only the file and the kind of failure: the system message can contain full local paths.
                throw new ConfigException(new ConfigError(relative, "", "could not read the file (" + e.GetType().Name + ")"));
            }

            try
            {
                var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                return StrictUtf8.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                throw new ConfigException(new ConfigError(relative, "", "the file is not valid UTF-8"));
            }
        }

        private static bool IsSafe(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var c in name)
            {
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) return false;
            }

            return true;
        }
    }
}
