using System;
using System.Collections.Generic;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Abstractions.Storage
{
    /// <summary>
    /// Append-only local event log. There is no update or delete. <c>seq</c> is the local append order
    /// (starting at 1, without gaps); causal order across nodes is by HLC.
    /// </summary>
    public interface IEventLog
    {
        /// <summary>
        /// Append a batch atomically. Every envelope is validated first (<see cref="EnvelopeValidationException"/>,
        /// nothing written). An ID already in the log (or earlier in the batch) with identical content is
        /// skipped as <see cref="AppendOutcome.Duplicate"/>; with different content the whole batch is rejected
        /// with <see cref="EventIdConflictException"/>.
        /// </summary>
        AppendResult Append(IReadOnlyList<EventEnvelope> batch);

        /// <summary>Events with <c>seq &gt; afterSeq</c> in ascending order, at most <paramref name="maxCount"/>.</summary>
        IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount);

        /// <summary>The event with this ID, or null.</summary>
        StoredEvent? Find(Uuid7 id);

        /// <summary>Highest <c>seq</c> in the log; 0 when empty.</summary>
        long LastSeq { get; }

        /// <summary>Largest HLC among events; null when empty. To seed the clock use <see cref="IStorage.MaxHlc"/>, which also counts snapshots.</summary>
        HlcTimestamp? MaxHlc { get; }
    }

    /// <summary>An envelope as stored, with its local sequence number.</summary>
    public sealed class StoredEvent
    {
        public StoredEvent(long seq, EventEnvelope envelope)
        {
            Seq = seq;
            Envelope = envelope ?? throw new ArgumentNullException(nameof(envelope));
        }

        public long Seq { get; }

        public EventEnvelope Envelope { get; }
    }

    /// <summary>Per-envelope outcome of <see cref="IEventLog.Append"/>.</summary>
    public enum AppendOutcome
    {
        Appended,
        Duplicate,
    }

    /// <summary>Result of <see cref="IEventLog.Append"/>.</summary>
    public sealed class AppendResult
    {
        public AppendResult(IReadOnlyList<AppendOutcome> outcomes, long lastSeq)
        {
            Outcomes = outcomes ?? throw new ArgumentNullException(nameof(outcomes));
            LastSeq = lastSeq;
        }

        /// <summary>One entry per envelope of the batch, in batch order.</summary>
        public IReadOnlyList<AppendOutcome> Outcomes { get; }

        /// <summary>The log's <see cref="IEventLog.LastSeq"/> after the append.</summary>
        public long LastSeq { get; }
    }
}
