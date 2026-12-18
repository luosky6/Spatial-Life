using System;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Abstractions.Events
{
    /// <summary>
    /// Immutable event envelope; one property per field of <c>schema/events/event-envelope.schema.json</c>.
    /// The constructor only rejects nulls; schema rules are checked by <see cref="EnvelopeValidator"/>,
    /// which every event log runs before appending.
    /// </summary>
    public sealed class EventEnvelope : IEquatable<EventEnvelope>
    {
        public EventEnvelope(
            Uuid7 id,
            string type,
            int schemaVersion,
            HlcTimestamp hlc,
            string node,
            EventSource source,
            StateDomain domain,
            string payloadJson,
            long? leaseEpoch = null,
            string? branchId = null,
            string? correlationId = null)
        {
            Id = id;
            Type = type ?? throw new ArgumentNullException(nameof(type));
            SchemaVersion = schemaVersion;
            Hlc = hlc;
            Node = node ?? throw new ArgumentNullException(nameof(node));
            Source = source;
            Domain = domain;
            PayloadJson = payloadJson ?? throw new ArgumentNullException(nameof(payloadJson));
            LeaseEpoch = leaseEpoch;
            BranchId = branchId;
            CorrelationId = correlationId;
        }

        /// <summary><c>id</c>: UUIDv7.</summary>
        public Uuid7 Id { get; }

        /// <summary><c>type</c>: dotted name, e.g. <c>spatial.object_moved</c>.</summary>
        public string Type { get; }

        /// <summary><c>schema_version</c>: version of this event type's payload schema (not the store's schema).</summary>
        public int SchemaVersion { get; }

        /// <summary><c>hlc</c></summary>
        public HlcTimestamp Hlc { get; }

        /// <summary><c>node</c>: device that produced the event.</summary>
        public string Node { get; }

        /// <summary><c>source</c></summary>
        public EventSource Source { get; }

        /// <summary><c>domain</c></summary>
        public StateDomain Domain { get; }

        /// <summary><c>lease_epoch</c>: required when <see cref="Domain"/> is <see cref="StateDomain.Life"/>.</summary>
        public long? LeaseEpoch { get; }

        /// <summary><c>branch_id</c>: set when produced on a forked branch (spec §11.2).</summary>
        public string? BranchId { get; }

        /// <summary><c>correlation_id</c></summary>
        public string? CorrelationId { get; }

        /// <summary>
        /// <c>payload</c> as raw JSON object text. Abstractions does not depend on a JSON library;
        /// the payload is compared as text (serializers emit it in compact form).
        /// </summary>
        public string PayloadJson { get; }

        /// <summary>
        /// This envelope with its payload in <see cref="CanonicalJson"/> form (itself if already canonical).
        /// Event logs call this before storing and comparing. Throws <see cref="FormatException"/> if the payload is not strict JSON.
        /// </summary>
        public EventEnvelope WithCanonicalPayload()
        {
            var canonical = CanonicalJson.Canonicalize(PayloadJson);
            if (string.Equals(canonical, PayloadJson, StringComparison.Ordinal)) return this;
            return new EventEnvelope(Id, Type, SchemaVersion, Hlc, Node, Source, Domain, canonical, LeaseEpoch, BranchId, CorrelationId);
        }

        /// <summary>
        /// Field-by-field equality; the payload is compared as ordinal text, so compare envelopes after
        /// <see cref="WithCanonicalPayload"/> to decide "same content".
        /// </summary>
        public bool Equals(EventEnvelope? other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other is null) return false;
            return Id == other.Id
                && string.Equals(Type, other.Type, StringComparison.Ordinal)
                && SchemaVersion == other.SchemaVersion
                && Hlc == other.Hlc
                && string.Equals(Node, other.Node, StringComparison.Ordinal)
                && Source == other.Source
                && Domain == other.Domain
                && LeaseEpoch == other.LeaseEpoch
                && string.Equals(BranchId, other.BranchId, StringComparison.Ordinal)
                && string.Equals(CorrelationId, other.CorrelationId, StringComparison.Ordinal)
                && string.Equals(PayloadJson, other.PayloadJson, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is EventEnvelope other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Id, Type, Hlc);

        /// <summary>Only non-sensitive fields; the payload is never included (spec §6).</summary>
        public override string ToString() => Type + " " + Id + " (" + Domain + ")";
    }
}
