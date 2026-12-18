using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Checks an envelope against the rules of <c>schema/events/event-envelope.schema.json</c> that the
    /// C# types do not already enforce. Kept equivalent to the schema; the fixtures under
    /// <c>schema/events/fixtures/envelope/</c> are run through both (S01-AC-06).
    /// </summary>
    public static class EnvelopeValidator
    {
        // The schema's "type" pattern with ECMA-262 semantics: in .NET '$' also matches before a final '\n', so use \z.
        private static readonly Regex TypePattern = new Regex("^[a-z]+(\\.[a-z_]+)+\\z", RegexOptions.CultureInvariant);

        /// <summary>Returns the rule violations; empty means valid.</summary>
        public static IReadOnlyList<string> Validate(EventEnvelope envelope)
        {
            if (envelope == null) throw new ArgumentNullException(nameof(envelope));
            var errors = new List<string>();
            if (!envelope.Id.IsValid) errors.Add("id: not a UUIDv7");
            if (!TypePattern.IsMatch(envelope.Type)) errors.Add("type: must match ^[a-z]+(\\.[a-z_]+)+$");
            if (envelope.SchemaVersion < 1) errors.Add("schema_version: must be >= 1");
            if (!Enum.IsDefined(typeof(EventSource), envelope.Source)) errors.Add("source: unknown value");
            if (!Enum.IsDefined(typeof(StateDomain), envelope.Domain)) errors.Add("domain: unknown value");
            if (envelope.LeaseEpoch.HasValue && envelope.LeaseEpoch.Value < 0) errors.Add("lease_epoch: must be >= 0");
            if (envelope.Domain == StateDomain.Life && !envelope.LeaseEpoch.HasValue) errors.Add("lease_epoch: required when domain is life");
            if (!IsJsonObject(envelope.PayloadJson)) errors.Add("payload: must be a JSON object");
            return errors;
        }

        /// <summary>True if <paramref name="json"/> is exactly one strict (RFC 8259) JSON object.</summary>
        public static bool IsJsonObject(string? json) => json != null && StrictJson.IsSingleObject(json);
    }
}
