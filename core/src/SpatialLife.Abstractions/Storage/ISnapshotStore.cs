using System;
using System.Collections.Generic;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Abstractions.Storage
{
    /// <summary>
    /// Per-component state snapshots. Saving is atomic; snapshots beyond the retention count
    /// (<c>runtime.storage.snapshots_kept</c>) for the same component and branch are deleted in the same
    /// transaction. Retention deletes are allowed here: only the event log is append-only.
    /// </summary>
    public interface ISnapshotStore
    {
        void Save(Snapshot snapshot);

        /// <summary>Most recently saved snapshot of <paramref name="component"/> on the branch (null = main branch).</summary>
        Snapshot? LoadLatest(string component, string? branchId = null);

        /// <summary>All retained snapshots of the component on the branch, newest first.</summary>
        IReadOnlyList<Snapshot> LoadAll(string component, string? branchId = null);
    }

    /// <summary>A component's state as of a log position.</summary>
    public sealed class Snapshot
    {
        public Snapshot(
            Uuid7 id,
            string component,
            int schemaVersion,
            long atSeq,
            HlcTimestamp hlc,
            byte[] payload,
            long? leaseEpoch = null,
            string? branchId = null)
        {
            if (!id.IsValid) throw new ArgumentException("id must be a UUIDv7", nameof(id));
            if (string.IsNullOrEmpty(component)) throw new ArgumentException("component is required", nameof(component));
            if (schemaVersion < 1) throw new ArgumentOutOfRangeException(nameof(schemaVersion), schemaVersion, "must be >= 1");
            if (atSeq < 0) throw new ArgumentOutOfRangeException(nameof(atSeq), atSeq, "must be >= 0");
            if (leaseEpoch.HasValue && leaseEpoch.Value < 0) throw new ArgumentOutOfRangeException(nameof(leaseEpoch), leaseEpoch, "must be >= 0");
            Id = id;
            Component = component;
            SchemaVersion = schemaVersion;
            AtSeq = atSeq;
            Hlc = hlc;
            Payload = payload ?? throw new ArgumentNullException(nameof(payload));
            LeaseEpoch = leaseEpoch;
            BranchId = branchId;
        }

        public Uuid7 Id { get; }

        /// <summary>Component name, e.g. <c>life</c> or <c>spatial</c>.</summary>
        public string Component { get; }

        /// <summary>Version of the component's state format.</summary>
        public int SchemaVersion { get; }

        /// <summary>Last log <c>seq</c> covered by this state; replay events with a larger seq on top.</summary>
        public long AtSeq { get; }

        public HlcTimestamp Hlc { get; }

        public long? LeaseEpoch { get; }

        public string? BranchId { get; }

        /// <summary>Opaque state bytes. Treat as read-only.</summary>
        public byte[] Payload { get; }
    }
}
