using System;
using System.Collections.Generic;
using System.Globalization;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;
using SpatialLife.Infrastructure.Events;

namespace SpatialLife.Infrastructure.Storage
{
    /// <summary>
    /// An open SQLite store. One connection, one lock (single writer); each append batch and each snapshot
    /// save is one transaction, so a killed process leaves either all of it or none of it.
    /// Payloads are never logged (spec §6).
    /// </summary>
    internal sealed class SqliteStorage : IStorage, IEventLog, ISnapshotStore
    {
        private const string EventColumns =
            "seq, id, type, schema_version, hlc_wall_ms, hlc_counter, node, source, domain, lease_epoch, branch_id, correlation_id, payload";

        private const string SnapshotColumns =
            "id, component, branch_id, schema_version, at_seq, hlc_wall_ms, hlc_counter, lease_epoch, payload";

        private readonly object _gate = new object();
        private readonly SqliteDb _db;
        private readonly int _snapshotsKept;
        private readonly SqliteStatement _insertEvent;
        private readonly SqliteStatement _findEvent;
        private readonly SqliteStatement _readAfter;
        private readonly SqliteStatement _insertSnapshot;
        private readonly SqliteStatement _pruneSnapshots;
        private readonly SqliteStatement _loadSnapshots;
        private long _lastSeq;
        private HlcTimestamp? _maxHlc;
        private HlcTimestamp? _maxSnapshotHlc;
        private bool _disposed;

        public SqliteStorage(SqliteDb db, int snapshotsKept)
        {
            _db = db;
            _snapshotsKept = snapshotsKept;
            Info = ReadInfo(db);
            _lastSeq = db.ScalarLong("SELECT coalesce(max(seq), 0) FROM events");
            using (var s = db.Prepare("SELECT hlc_wall_ms, hlc_counter FROM events ORDER BY hlc_wall_ms DESC, hlc_counter DESC LIMIT 1"))
            {
                if (s.Step()) _maxHlc = new HlcTimestamp(s.Long(0), (int)s.Long(1));
            }
            _maxSnapshotHlc = ReadMaxSnapshotHlc();
            _insertEvent = db.Prepare(
                "INSERT INTO events (id, type, schema_version, hlc_wall_ms, hlc_counter, node, source, domain, lease_epoch, branch_id, correlation_id, payload) " +
                "VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10, ?11, ?12)");
            _findEvent = db.Prepare("SELECT " + EventColumns + " FROM events WHERE id = ?1");
            _readAfter = db.Prepare("SELECT " + EventColumns + " FROM events WHERE seq > ?1 ORDER BY seq LIMIT ?2");
            _insertSnapshot = db.Prepare(
                "INSERT INTO snapshots (id, component, branch_id, schema_version, at_seq, hlc_wall_ms, hlc_counter, lease_epoch, payload) " +
                "VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9)");
            _pruneSnapshots = db.Prepare(
                "DELETE FROM snapshots WHERE component = ?1 AND branch_id IS ?2 AND local_seq NOT IN " +
                "(SELECT local_seq FROM snapshots WHERE component = ?1 AND branch_id IS ?2 ORDER BY local_seq DESC LIMIT ?3)");
            _loadSnapshots = db.Prepare(
                "SELECT " + SnapshotColumns + " FROM snapshots WHERE component = ?1 AND branch_id IS ?2 ORDER BY local_seq DESC LIMIT ?3");
        }

        public StorageInfo Info { get; }

        public IEventLog Events => this;

        public ISnapshotStore Snapshots => this;

        public long LastSeq
        {
            get { lock (_gate) { CheckOpen(); return _lastSeq; } }
        }

        // IEventLog.MaxHlc: events only.
        public HlcTimestamp? MaxHlc
        {
            get { lock (_gate) { CheckOpen(); return _maxHlc; } }
        }

        // IStorage.MaxHlc: events and retained snapshots (review fix 8).
        HlcTimestamp? IStorage.MaxHlc
        {
            get
            {
                lock (_gate)
                {
                    CheckOpen();
                    if (!_maxSnapshotHlc.HasValue) return _maxHlc;
                    if (!_maxHlc.HasValue) return _maxSnapshotHlc;
                    return _maxHlc.Value > _maxSnapshotHlc.Value ? _maxHlc : _maxSnapshotHlc;
                }
            }
        }

        public AppendResult Append(IReadOnlyList<EventEnvelope> batch)
        {
            if (batch == null) throw new ArgumentNullException(nameof(batch));
            var input = batch;
            var canonical = new EventEnvelope[input.Count];
            for (int i = 0; i < input.Count; i++)
            {
                if (input[i] == null) throw new ArgumentException("batch contains null", nameof(batch));
                var errors = EnvelopeValidator.Validate(input[i]);
                if (errors.Count > 0) throw new EnvelopeValidationException(i, errors);
                canonical[i] = input[i].WithCanonicalPayload(); // same content => same text (review fix 1)
            }
            batch = canonical;
            lock (_gate)
            {
                CheckOpen();
                var outcomes = new AppendOutcome[batch.Count];
                if (batch.Count == 0) return new AppendResult(outcomes, _lastSeq);
                var inBatch = new Dictionary<Uuid7, EventEnvelope>();
                long lastSeq = _lastSeq;
                HlcTimestamp? maxHlc = _maxHlc;
                _db.Exec("BEGIN IMMEDIATE");
                try
                {
                    for (int i = 0; i < batch.Count; i++)
                    {
                        var e = batch[i];
                        EventEnvelope? existing = inBatch.TryGetValue(e.Id, out var earlier) ? earlier : FindLocked(e.Id)?.Envelope;
                        if (existing != null)
                        {
                            if (!existing.Equals(e)) throw new EventIdConflictException(e.Id);
                            outcomes[i] = AppendOutcome.Duplicate;
                            continue;
                        }
                        _insertEvent.Reset()
                            .Bind(1, e.Id.ToString()).Bind(2, e.Type).Bind(3, e.SchemaVersion)
                            .Bind(4, e.Hlc.WallMs).Bind(5, e.Hlc.Counter).Bind(6, e.Node)
                            .Bind(7, JsonEventSerializer.ToWire(e.Source)).Bind(8, JsonEventSerializer.ToWire(e.Domain))
                            .Bind(9, e.LeaseEpoch).Bind(10, e.BranchId).Bind(11, e.CorrelationId).Bind(12, e.PayloadJson)
                            .Run();
                        lastSeq = _db.LastInsertRowId;
                        if (!maxHlc.HasValue || e.Hlc > maxHlc.Value) maxHlc = e.Hlc;
                        inBatch.Add(e.Id, e);
                        outcomes[i] = AppendOutcome.Appended;
                    }
                    _db.Exec("COMMIT");
                }
                catch
                {
                    Rollback();
                    throw;
                }
                _lastSeq = lastSeq;
                _maxHlc = maxHlc;
                return new AppendResult(outcomes, lastSeq);
            }
        }

        public IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount)
        {
            if (maxCount < 0) throw new ArgumentOutOfRangeException(nameof(maxCount));
            lock (_gate)
            {
                CheckOpen();
                var list = new List<StoredEvent>(Math.Min(maxCount, 1024));
                if (maxCount == 0) return list;
                var s = _readAfter.Reset().Bind(1, afterSeq).Bind(2, maxCount);
                try
                {
                    while (s.Step()) list.Add(ReadEvent(s));
                }
                finally
                {
                    s.Reset();
                }
                return list;
            }
        }

        public StoredEvent? Find(Uuid7 id)
        {
            lock (_gate)
            {
                CheckOpen();
                return FindLocked(id);
            }
        }

        public void Save(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            lock (_gate)
            {
                CheckOpen();
                _db.Exec("BEGIN IMMEDIATE");
                try
                {
                    _insertSnapshot.Reset()
                        .Bind(1, snapshot.Id.ToString()).Bind(2, snapshot.Component).Bind(3, snapshot.BranchId)
                        .Bind(4, snapshot.SchemaVersion).Bind(5, snapshot.AtSeq)
                        .Bind(6, snapshot.Hlc.WallMs).Bind(7, snapshot.Hlc.Counter)
                        .Bind(8, snapshot.LeaseEpoch).Bind(9, snapshot.Payload)
                        .Run();
                    _pruneSnapshots.Reset().Bind(1, snapshot.Component).Bind(2, snapshot.BranchId).Bind(3, _snapshotsKept).Run();
                    _db.Exec("COMMIT");
                    _maxSnapshotHlc = ReadMaxSnapshotHlc(); // retention may have removed the previous maximum
                }
                catch
                {
                    Rollback();
                    throw;
                }
            }
        }

        public Snapshot? LoadLatest(string component, string? branchId = null)
        {
            var list = Load(component, branchId, 1);
            return list.Count > 0 ? list[0] : null;
        }

        public IReadOnlyList<Snapshot> LoadAll(string component, string? branchId = null) => Load(component, branchId, -1);

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _insertEvent.Dispose();
                _findEvent.Dispose();
                _readAfter.Dispose();
                _insertSnapshot.Dispose();
                _pruneSnapshots.Dispose();
                _loadSnapshots.Dispose();
                _db.Dispose();
            }
        }

        private IReadOnlyList<Snapshot> Load(string component, string? branchId, long limit)
        {
            if (component == null) throw new ArgumentNullException(nameof(component));
            lock (_gate)
            {
                CheckOpen();
                var list = new List<Snapshot>();
                var s = _loadSnapshots.Reset().Bind(1, component).Bind(2, branchId).Bind(3, limit);
                try
                {
                    while (s.Step())
                    {
                        list.Add(new Snapshot(
                            ParseId(s.RequiredText(0)), s.RequiredText(1), (int)s.Long(3), s.Long(4),
                            new HlcTimestamp(s.Long(5), (int)s.Long(6)), s.Blob(8), s.NullableLong(7), s.Text(2)));
                    }
                }
                finally
                {
                    s.Reset();
                }
                return list;
            }
        }

        private HlcTimestamp? ReadMaxSnapshotHlc()
        {
            using (var s = _db.Prepare("SELECT hlc_wall_ms, hlc_counter FROM snapshots ORDER BY hlc_wall_ms DESC, hlc_counter DESC LIMIT 1"))
            {
                return s.Step() ? new HlcTimestamp(s.Long(0), (int)s.Long(1)) : (HlcTimestamp?)null;
            }
        }

        private StoredEvent? FindLocked(Uuid7 id)
        {
            var s = _findEvent.Reset().Bind(1, id.ToString());
            try
            {
                return s.Step() ? ReadEvent(s) : null;
            }
            finally
            {
                s.Reset();
            }
        }

        private static StoredEvent ReadEvent(SqliteStatement s)
        {
            var envelope = new EventEnvelope(
                ParseId(s.RequiredText(1)),
                s.RequiredText(2),
                (int)s.Long(3),
                new HlcTimestamp(s.Long(4), (int)s.Long(5)),
                s.RequiredText(6),
                JsonEventSerializer.ParseSource(s.RequiredText(7)),
                JsonEventSerializer.ParseDomain(s.RequiredText(8)),
                s.RequiredText(12),
                s.NullableLong(9),
                s.Text(10),
                s.Text(11));
            return new StoredEvent(s.Long(0), envelope);
        }

        private static Uuid7 ParseId(string text) =>
            Uuid7.TryParse(text, out var id) ? id : throw new StorageCorruptedException("stored id is not a UUIDv7: " + text);

        private static StorageInfo ReadInfo(SqliteDb db)
        {
            string? node = null, created = null;
            using (var s = db.Prepare("SELECT key, value FROM meta"))
            {
                while (s.Step())
                {
                    if (s.Text(0) == SqliteSchema.MetaNodeId) node = s.Text(1);
                    else if (s.Text(0) == SqliteSchema.MetaCreatedAtMs) created = s.Text(1);
                }
            }
            if (node == null || created == null) throw new StorageCorruptedException("store metadata is missing");
            return new StorageInfo((int)db.ScalarLong("PRAGMA user_version"), ParseId(node), long.Parse(created, CultureInfo.InvariantCulture));
        }

        private void Rollback()
        {
            try
            {
                _db.Exec("ROLLBACK");
            }
            catch (StorageException)
            {
                // Already rolled back by SQLite.
            }
        }

        private void CheckOpen()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SqliteStorage));
        }
    }
}
