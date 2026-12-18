using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>
    /// Opens the SQLite store (spec §3 scenario 1):
    /// existing file → read-only pre-check (header, store schema version, integrity check per
    /// <see cref="SqliteStorageOptions.IntegrityCheckOnOpen"/>) so a damaged or too-new file is refused
    /// without a single write; then WAL mode, and in one transaction either create schema version 1 with a
    /// new node ID, or run the registered migrations in order.
    /// </summary>
    public sealed class SqliteStorageFactory : IStorageFactory
    {
        /// <summary>The table layout this code creates for a new store.</summary>
        public const int BaseSchemaVersion = 1;

        private readonly SqliteStorageOptions _options;
        private readonly IIdGenerator _ids;
        private readonly IClock _clock;
        private readonly IStorageMigration[] _migrations; // index i migrates BaseSchemaVersion + i

        public SqliteStorageFactory(SqliteStorageOptions options, IIdGenerator ids, IClock clock, IReadOnlyList<IStorageMigration>? migrations = null)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _ids = ids ?? throw new ArgumentNullException(nameof(ids));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            var list = new List<IStorageMigration>(migrations ?? Array.Empty<IStorageMigration>());
            list.Sort((a, b) => a.FromVersion.CompareTo(b.FromVersion));
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].FromVersion != BaseSchemaVersion + i)
                    throw new ArgumentException("migrations must form a chain starting at version " + BaseSchemaVersion + "; found from-version " + list[i].FromVersion, nameof(migrations));
            }
            _migrations = list.ToArray();
        }

        /// <summary>Highest store schema version this program understands.</summary>
        public int SupportedSchemaVersion => BaseSchemaVersion + _migrations.Length;

        public IStorage Open()
        {
            string path = _options.DatabasePath;
            if (File.Exists(path) && new FileInfo(path).Length > 0) PreCheck(path);

            var db = SqliteDb.Open(path, readOnly: false, _options.BusyTimeoutMs);
            try
            {
                string mode = db.ScalarText("PRAGMA journal_mode = WAL") ?? "";
                if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
                    throw new StorageException("could not switch the store to WAL mode (got '" + mode + "')");
                db.Exec(_options.Synchronous == SqliteSynchronous.Full ? "PRAGMA synchronous = FULL" : "PRAGMA synchronous = NORMAL");
                PrepareSchema(db);
                return new SqliteStorage(db, _options.SnapshotsKept);
            }
            catch
            {
                db.Dispose();
                throw;
            }
        }

        private void PreCheck(string path)
        {
            // Without a -wal, open immutable so a refused file gets no -wal / -shm next to it (review fix 2).
            // With a -wal (e.g. after a kill), a normal read-only open is needed to see the committed frames.
            bool hasWal = File.Exists(path + "-wal");
            using (var db = hasWal ? SqliteDb.Open(path, readOnly: true, _options.BusyTimeoutMs) : SqliteDb.OpenImmutable(path, _options.BusyTimeoutMs))
            {
                int version;
                try
                {
                    version = (int)db.ScalarLong("PRAGMA user_version");
                    if (version == 0 && db.ScalarLong("SELECT count(*) FROM sqlite_master") > 0)
                        throw new StorageCorruptedException("file is an SQLite database but not a SpatialLife store: " + path);
                }
                catch (StorageCorruptedException)
                {
                    throw;
                }
                catch (StorageBusyException)
                {
                    throw;
                }
                catch (StorageException e)
                {
                    throw new StorageCorruptedException("cannot read store header: " + e.Message, e);
                }
                if (version > SupportedSchemaVersion) throw new StorageVersionTooNewException(version, SupportedSchemaVersion);
                if (_options.IntegrityCheckOnOpen == IntegrityCheckMode.Disabled) return;
                string pragma = _options.IntegrityCheckOnOpen == IntegrityCheckMode.Full ? "PRAGMA integrity_check" : "PRAGMA quick_check";
                string? result;
                try
                {
                    result = db.ScalarText(pragma);
                }
                catch (StorageBusyException)
                {
                    throw;
                }
                catch (StorageException e)
                {
                    throw new StorageCorruptedException("integrity check could not run: " + e.Message, e);
                }
                if (!string.Equals(result, "ok", StringComparison.Ordinal))
                    throw new StorageCorruptedException("integrity check failed: " + result);
            }
        }

        private void PrepareSchema(SqliteDb db)
        {
            db.Exec("BEGIN IMMEDIATE");
            try
            {
                int version = (int)db.ScalarLong("PRAGMA user_version");
                if (version > SupportedSchemaVersion) throw new StorageVersionTooNewException(version, SupportedSchemaVersion);
                if (version == 0)
                {
                    if (db.ScalarLong("SELECT count(*) FROM sqlite_master") > 0)
                        throw new StorageCorruptedException("file is an SQLite database but not a SpatialLife store");
                    CreateVersion1(db);
                    version = BaseSchemaVersion;
                }
                var context = new MigrationContext(db);
                while (version < SupportedSchemaVersion)
                {
                    var migration = _migrations[version - BaseSchemaVersion];
                    try
                    {
                        migration.Apply(context);
                    }
                    catch (Exception e)
                    {
                        throw new StorageMigrationException(version, e);
                    }
                    version++;
                    db.Exec("PRAGMA user_version = " + version.ToString(CultureInfo.InvariantCulture));
                }
                db.Exec("COMMIT");
            }
            catch
            {
                Rollback(db);
                throw;
            }
        }

        private void CreateVersion1(SqliteDb db)
        {
            db.Exec(SqliteSchema.Version1);
            using (var insert = db.Prepare("INSERT INTO meta (key, value) VALUES (?1, ?2)"))
            {
                insert.Bind(1, SqliteSchema.MetaNodeId).Bind(2, _ids.NewId().ToString()).Run();
                insert.Reset().Bind(1, SqliteSchema.MetaCreatedAtMs).Bind(2, _clock.UtcNowMs.ToString(CultureInfo.InvariantCulture)).Run();
            }
            db.Exec("PRAGMA user_version = " + BaseSchemaVersion.ToString(CultureInfo.InvariantCulture));
        }

        private static void Rollback(SqliteDb db)
        {
            try
            {
                db.Exec("ROLLBACK");
            }
            catch (StorageException)
            {
                // No transaction left to roll back (SQLite may already have rolled it back).
            }
        }

        private sealed class MigrationContext : IStorageMigrationContext
        {
            private readonly SqliteDb _db;

            public MigrationContext(SqliteDb db) => _db = db;

            public void Execute(string sql) => _db.Exec(sql);
        }
    }
}
