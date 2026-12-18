namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Converts envelopes to and from their JSON wire form (snake_case field names of the envelope schema).
    /// </summary>
    public interface IEventSerializer
    {
        /// <summary>Serialize to a JSON object. Throws <see cref="EnvelopeFormatException"/> if the payload is not a JSON object.</summary>
        string Serialize(EventEnvelope envelope);

        /// <summary>
        /// Parse a JSON envelope. Structural problems (bad JSON, missing or unknown fields, wrong types,
        /// unknown enum values, malformed id) throw <see cref="EnvelopeFormatException"/>. Rule checks such as
        /// the <c>type</c> pattern are left to <see cref="EnvelopeValidator"/>.
        /// </summary>
        EventEnvelope Deserialize(string json);
    }
}
