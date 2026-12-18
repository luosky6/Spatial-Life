using System;

namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Canonical JSON text for payloads, so that "same content" can be decided by comparing text
    /// (duplicate vs ID conflict, spec §5). Rules: no whitespace outside strings; member order kept;
    /// number tokens copied verbatim (<c>1.10</c> stays <c>1.10</c>, <c>1e2</c> stays <c>1e2</c>, no precision loss);
    /// strings re-escaped uniformly (<c>\" \\ \b \f \n \r \t</c>, other control characters and unpaired surrogates
    /// as lowercase <c>\uXXXX</c>, everything else literal). Idempotent:
    /// <c>Canonicalize(Canonicalize(x)) == Canonicalize(x)</c>. Every event log canonicalizes payloads before storing
    /// and comparing, and <see cref="IEventSerializer.Deserialize"/> produces the same form.
    /// </summary>
    public static class CanonicalJson
    {
        /// <summary>Canonical form of a strict JSON value. Throws <see cref="FormatException"/> if the text is not strict JSON.</summary>
        public static string Canonicalize(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            return StrictJson.TryCanonicalize(json) ?? throw new FormatException("not strict JSON");
        }
    }
}
