using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Events
{
    /// <summary>
    /// Envelope JSON in the schema's snake_case form. Uses Newtonsoft's reader/writer and JObject only
    /// (no reflection-based serialization) to stay IL2CPP-friendly. Dates in the payload are kept as strings.
    /// Deserialized payloads are re-emitted in compact form, so equal payloads compare equal as text.
    /// </summary>
    public sealed class JsonEventSerializer : IEventSerializer
    {
        private static readonly JsonLoadSettings LoadSettings = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
            LineInfoHandling = LineInfoHandling.Ignore,
        };

        private static readonly string[] Known =
        {
            "id", "type", "schema_version", "hlc", "node", "source", "domain", "lease_epoch", "branch_id", "correlation_id", "payload",
        };

        public string Serialize(EventEnvelope envelope)
        {
            if (envelope == null) throw new ArgumentNullException(nameof(envelope));
            if (!EnvelopeValidator.IsJsonObject(envelope.PayloadJson)) throw new EnvelopeFormatException("payload must be a JSON object");
            var sw = new StringWriter(CultureInfo.InvariantCulture);
            using (var w = new JsonTextWriter(sw) { Formatting = Formatting.None })
            {
                w.WriteStartObject();
                w.WritePropertyName("id");
                w.WriteValue(envelope.Id.ToString());
                w.WritePropertyName("type");
                w.WriteValue(envelope.Type);
                w.WritePropertyName("schema_version");
                w.WriteValue(envelope.SchemaVersion);
                w.WritePropertyName("hlc");
                w.WriteStartObject();
                w.WritePropertyName("wall_ms");
                w.WriteValue(envelope.Hlc.WallMs);
                w.WritePropertyName("counter");
                w.WriteValue(envelope.Hlc.Counter);
                w.WriteEndObject();
                w.WritePropertyName("node");
                w.WriteValue(envelope.Node);
                w.WritePropertyName("source");
                w.WriteValue(ToWire(envelope.Source));
                w.WritePropertyName("domain");
                w.WriteValue(ToWire(envelope.Domain));
                if (envelope.LeaseEpoch.HasValue)
                {
                    w.WritePropertyName("lease_epoch");
                    w.WriteValue(envelope.LeaseEpoch.Value);
                }
                if (envelope.BranchId != null)
                {
                    w.WritePropertyName("branch_id");
                    w.WriteValue(envelope.BranchId);
                }
                if (envelope.CorrelationId != null)
                {
                    w.WritePropertyName("correlation_id");
                    w.WriteValue(envelope.CorrelationId);
                }
                w.WritePropertyName("payload");
                w.WriteRawValue(CanonicalJson.Canonicalize(envelope.PayloadJson));
                w.WriteEndObject();
            }
            return sw.ToString();
        }

        public EventEnvelope Deserialize(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            string canonicalDocument;
            try
            {
                canonicalDocument = CanonicalJson.Canonicalize(json);
            }
            catch (FormatException e)
            {
                throw new EnvelopeFormatException("not strict JSON", e);
            }
            JObject root;
            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                {
                    root = JObject.Load(reader, LoadSettings);
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment) throw new EnvelopeFormatException("trailing content after the envelope");
                    }
                }
            }
            catch (JsonException e)
            {
                throw new EnvelopeFormatException("not a JSON object: " + e.Message, e);
            }

            foreach (var p in root.Properties())
            {
                if (Array.IndexOf(Known, p.Name) < 0) throw new EnvelopeFormatException("unknown field '" + p.Name + "'");
            }

            try
            {
                if (!Uuid7.TryParse(RequiredString(root, "id"), out var id)) throw new EnvelopeFormatException("id: not a lowercase UUIDv7");
                var hlcToken = Required(root, "hlc") as JObject ?? throw new EnvelopeFormatException("hlc: must be an object");
                foreach (var p in hlcToken.Properties())
                {
                    if (p.Name != "wall_ms" && p.Name != "counter") throw new EnvelopeFormatException("hlc: unknown field '" + p.Name + "'");
                }
                var hlc = new HlcTimestamp(RequiredInteger(hlcToken, "wall_ms", 0, long.MaxValue), (int)RequiredInteger(hlcToken, "counter", 0, int.MaxValue));
                if (!(Required(root, "payload") is JObject)) throw new EnvelopeFormatException("payload: must be an object");
                // Take the payload's own text (numbers verbatim) rather than re-serializing the JObject (review fix 1).
                string payload = TopLevelMember(canonicalDocument, "payload");
                return new EventEnvelope(
                    id,
                    RequiredString(root, "type"),
                    (int)RequiredInteger(root, "schema_version", int.MinValue, int.MaxValue),
                    hlc,
                    RequiredString(root, "node"),
                    ParseSource(RequiredString(root, "source")),
                    ParseDomain(RequiredString(root, "domain")),
                    payload,
                    root.ContainsKey("lease_epoch") ? RequiredInteger(root, "lease_epoch", long.MinValue, long.MaxValue) : (long?)null,
                    root.ContainsKey("branch_id") ? RequiredString(root, "branch_id") : null,
                    root.ContainsKey("correlation_id") ? RequiredString(root, "correlation_id") : null);
            }
            catch (ArgumentException e)
            {
                throw new EnvelopeFormatException(e.Message, e);
            }
        }

        internal static string ToWire(EventSource source)
        {
            switch (source)
            {
                case EventSource.Observed: return "observed";
                case EventSource.Realtime: return "realtime";
                case EventSource.Simulated: return "simulated";
                case EventSource.Inferred: return "inferred";
                case EventSource.User: return "user";
                default: throw new EnvelopeFormatException("source: unknown value " + (int)source);
            }
        }

        internal static string ToWire(StateDomain domain)
        {
            switch (domain)
            {
                case StateDomain.RealWorld: return "real_world";
                case StateDomain.Memory: return "memory";
                case StateDomain.VirtualAssets: return "virtual_assets";
                case StateDomain.Life: return "life";
                case StateDomain.Tasks: return "tasks";
                case StateDomain.System: return "system";
                default: throw new EnvelopeFormatException("domain: unknown value " + (int)domain);
            }
        }

        internal static EventSource ParseSource(string wire)
        {
            switch (wire)
            {
                case "observed": return EventSource.Observed;
                case "realtime": return EventSource.Realtime;
                case "simulated": return EventSource.Simulated;
                case "inferred": return EventSource.Inferred;
                case "user": return EventSource.User;
                default: throw new EnvelopeFormatException("source: unknown value '" + wire + "'");
            }
        }

        internal static StateDomain ParseDomain(string wire)
        {
            switch (wire)
            {
                case "real_world": return StateDomain.RealWorld;
                case "memory": return StateDomain.Memory;
                case "virtual_assets": return StateDomain.VirtualAssets;
                case "life": return StateDomain.Life;
                case "tasks": return StateDomain.Tasks;
                case "system": return StateDomain.System;
                default: throw new EnvelopeFormatException("domain: unknown value '" + wire + "'");
            }
        }

        /// <summary>
        /// Text of a top-level member's value in a canonical (compact, strict) JSON object. Member names are
        /// compared in canonical form, so escaped spellings of "payload" are found too.
        /// </summary>
        private static string TopLevelMember(string canonicalObject, string name)
        {
            string key = "\"" + name + "\":";
            int depth = 0;
            bool inString = false;
            for (int i = 0; i < canonicalObject.Length; i++)
            {
                char c = canonicalObject[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"')
                {
                    // A key at depth 1 follows '{' or ','.
                    char before = canonicalObject[i - 1];
                    if (depth == 1 && (before == '{' || before == ',') && string.CompareOrdinal(canonicalObject, i, key, 0, key.Length) == 0)
                        return ValueAt(canonicalObject, i + key.Length);
                    inString = true;
                }
                else if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') depth--;
            }
            throw new EnvelopeFormatException(name + ": required");
        }

        private static string ValueAt(string s, int start)
        {
            int depth = 0;
            bool inString = false;
            for (int i = start; i < s.Length; i++)
            {
                char c = s[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']')
                {
                    if (depth == 0) return s.Substring(start, i - start);
                    depth--;
                    if (depth == 0) return s.Substring(start, i + 1 - start);
                }
                else if (c == ',' && depth == 0) return s.Substring(start, i - start);
            }
            throw new EnvelopeFormatException("unterminated value");
        }

        private static JToken Required(JObject o, string name) =>
            o.TryGetValue(name, StringComparison.Ordinal, out var t) ? t! : throw new EnvelopeFormatException(name + ": required");

        private static string RequiredString(JObject o, string name)
        {
            var t = Required(o, name);
            if (t.Type != JTokenType.String) throw new EnvelopeFormatException(name + ": must be a string");
            return (string)t!;
        }

        private static long RequiredInteger(JObject o, string name, long min, long max)
        {
            var t = Required(o, name);
            if (t.Type != JTokenType.Integer) throw new EnvelopeFormatException(name + ": must be an integer");
            var v = ((JValue)t).Value;
            if (!(v is long l)) throw new EnvelopeFormatException(name + ": out of range");
            if (l < min || l > max) throw new EnvelopeFormatException(name + ": out of range");
            return l;
        }
    }
}
