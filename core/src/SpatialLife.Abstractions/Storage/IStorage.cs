using System;
using SpatialLife.Abstractions.Ids;

namespace SpatialLife.Abstractions.Storage
{
    /// <summary>
    /// Opens the local store. Options (file path, durability, retention) are constructor arguments of the
    /// implementation. Opening creates a new store, migrates an older one inside a transaction, or refuses
    /// (<see cref="StorageVersionTooNewException"/>, <see cref="StorageCorruptedException"/>) without touching the file.
    /// </summary>
    public interface IStorageFactory
    {
        IStorage Open();
    }

    /// <summary>
    /// An open store: an append-only event log plus snapshots. Synchronous and thread-safe (S01-Q8);
    /// callers move work off the main thread. Dispose to close.
    /// </summary>
    public interface IStorage : IDisposable
    {
        StorageInfo Info { get; }

        IEventLog Events { get; }

        ISnapshotStore Snapshots { get; }
    }

    /// <summary>Store metadata, fixed when the store is created (except <see cref="SchemaVersion"/>, which migrations raise).</summary>
    public sealed class StorageInfo
    {
        public StorageInfo(int schemaVersion, Uuid7 nodeId, long createdAtMs)
        {
            SchemaVersion = schemaVersion;
            NodeId = nodeId;
            CreatedAtMs = createdAtMs;
        }

        /// <summary>Store schema version (table layout), unrelated to an envelope's <c>schema_version</c>.</summary>
        public int SchemaVersion { get; }

        /// <summary>This device's node ID, generated when the store was created (S01-Q7).</summary>
        public Uuid7 NodeId { get; }

        /// <summary>Creation time, Unix milliseconds.</summary>
        public long CreatedAtMs { get; }
    }
}
