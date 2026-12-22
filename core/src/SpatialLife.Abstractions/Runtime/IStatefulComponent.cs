using SpatialLife.Abstractions.Storage;

namespace SpatialLife.Abstractions.Runtime
{
    /// <summary>
    /// A component whose state is rebuilt from a snapshot plus the events after it (spec §5). At startup the
    /// runtime calls <see cref="Restore"/> once, then <see cref="Replay"/> for every stored event after the
    /// snapshot's <see cref="Snapshot.AtSeq"/> in <c>seq</c> order, all before <see cref="IModule.Start"/>.
    /// While running it calls <see cref="Capture"/> every <c>runtime.storage.snapshot_interval_s</c> and once
    /// more at shutdown. Every call is made on the pump thread, so implementations need no locking.
    /// </summary>
    public interface IStatefulComponent
    {
        /// <summary>The snapshot's component key (<see cref="Snapshot.Component"/>); unique within the runtime.</summary>
        string ComponentId { get; }

        /// <summary>Version of the bytes returned by <see cref="Capture"/>; at least 1.</summary>
        int SnapshotSchemaVersion { get; }

        /// <summary>Serialize the current state. Must not contain secret values.</summary>
        byte[] Capture();

        /// <summary>
        /// Load state from <paramref name="snapshot"/>; null means no snapshot exists and the component starts
        /// from its initial state. A snapshot with an unsupported <see cref="Snapshot.SchemaVersion"/> should
        /// throw, which fails startup.
        /// </summary>
        void Restore(Snapshot? snapshot);

        /// <summary>
        /// Apply one stored event to the state. Must be deterministic and free of side effects: no publishing,
        /// no scheduling, no I/O.
        /// </summary>
        void Replay(StoredEvent stored);
    }
}
