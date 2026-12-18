using System;

namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>Config <c>runtime.storage.sqlite_synchronous</c>.</summary>
    public enum SqliteSynchronous
    {
        /// <summary><c>full</c>: committed transactions survive power loss.</summary>
        Full,

        /// <summary><c>normal</c>: committed transactions survive a process kill; the last ones may be lost on power loss.</summary>
        Normal,
    }

    /// <summary>Config <c>runtime.storage.integrity_check_on_open</c>.</summary>
    public enum IntegrityCheckMode
    {
        /// <summary><c>disabled</c>: only the header and version are checked.</summary>
        Disabled,

        /// <summary><c>quick</c>: <c>PRAGMA quick_check</c>.</summary>
        Quick,

        /// <summary><c>full</c>: <c>PRAGMA integrity_check</c>.</summary>
        Full,
    }

    /// <summary>
    /// Options for <see cref="SqliteStorageFactory"/>. Every value comes from the <c>runtime.storage</c> config
    /// section, so the constructor has no defaults (AGENTS.md rule 6).
    /// </summary>
    public sealed class SqliteStorageOptions
    {
        public SqliteStorageOptions(
            string databasePath,
            SqliteSynchronous synchronous,
            int busyTimeoutMs,
            IntegrityCheckMode integrityCheckOnOpen,
            int snapshotsKept)
        {
            if (string.IsNullOrEmpty(databasePath)) throw new ArgumentException("database path is required", nameof(databasePath));
            if (busyTimeoutMs < 0) throw new ArgumentOutOfRangeException(nameof(busyTimeoutMs), busyTimeoutMs, "must be >= 0");
            if (snapshotsKept < 1) throw new ArgumentOutOfRangeException(nameof(snapshotsKept), snapshotsKept, "must be >= 1");
            DatabasePath = databasePath;
            Synchronous = synchronous;
            BusyTimeoutMs = busyTimeoutMs;
            IntegrityCheckOnOpen = integrityCheckOnOpen;
            SnapshotsKept = snapshotsKept;
        }

        /// <summary>Full path of the database file (<c>runtime.storage.database_file</c> resolved by the runtime).</summary>
        public string DatabasePath { get; }

        public SqliteSynchronous Synchronous { get; }

        public int BusyTimeoutMs { get; }

        public IntegrityCheckMode IntegrityCheckOnOpen { get; }

        public int SnapshotsKept { get; }
    }
}
