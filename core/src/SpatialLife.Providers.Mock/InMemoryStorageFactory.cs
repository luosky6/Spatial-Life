using System;
using System.Collections.Generic;
using System.Linq;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.Providers.Mock
{
    /// <summary>
    /// In-memory store with the same observable behaviour as the SQLite store (validation, duplicate and
    /// conflict handling, snapshot retention), except durability across process kills. The factory plays the
    /// role of the database file: every <see cref="Open"/> sees the same data.
    /// </summary>
    public sealed class InMemoryStorageFactory : IStorageFactory
    {
        private readonly object _gate = new object();
        private readonly IIdGenerator _ids;
        private readonly IClock _clock;
        private readonly int _snapshotsKept;
        private readonly List<StoredEvent> _events = new List<StoredEvent>();
        private readonly Dictionary<Uuid7, StoredEvent> _byId = new Dictionary<Uuid7, StoredEvent>();
        private readonly List<Snapshot> _snapshots = new List<Snapshot>(); // oldest first
        private StorageInfo? _info;

        public InMemoryStorageFactory(IIdGenerator ids, IClock clock, int snapshotsKept = 3)
        {
            if (snapshotsKept < 1) throw new ArgumentOutOfRangeException(nameof(snapshotsKept), snapshotsKept, "must be >= 1");
            _ids = ids ?? throw new ArgumentNullException(nameof(ids));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _snapshotsKept = snapshotsKept;
        }

        public IStorage Open()
        {
            lock (_gate)
            {
                if (_info == null) _info = new StorageInfo(1, _ids.NewId(), _clock.UtcNowMs);
                return new Storage(this, _info);
            }
        }

        private AppendResult Append(IReadOnlyList<EventEnvelope> batch)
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
                // Decide every outcome before changing anything, so a conflict leaves the log untouched.
                var outcomes = new AppendOutcome[batch.Count];
                var pending = new Dictionary<Uuid7, EventEnvelope>();
                for (int i = 0; i < batch.Count; i++)
                {
                    var e = batch[i];
                    EventEnvelope? existing = _byId.TryGetValue(e.Id, out var stored) ? stored.Envelope
                        : pending.TryGetValue(e.Id, out var p) ? p : null;
                    if (existing == null)
                    {
                        pending.Add(e.Id, e);
                        outcomes[i] = AppendOutcome.Appended;
                    }
                    else if (existing.Equals(e))
                    {
                        outcomes[i] = AppendOutcome.Duplicate;
                    }
                    else
                    {
                        throw new EventIdConflictException(e.Id);
                    }
                }
                for (int i = 0; i < batch.Count; i++)
                {
                    if (outcomes[i] != AppendOutcome.Appended) continue;
                    var se = new StoredEvent(_events.Count + 1, batch[i]);
                    _events.Add(se);
                    _byId.Add(se.Envelope.Id, se);
                }
                return new AppendResult(outcomes, _events.Count);
            }
        }

        private IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount)
        {
            if (maxCount < 0) throw new ArgumentOutOfRangeException(nameof(maxCount));
            lock (_gate)
            {
                long start = Math.Max(0, afterSeq);
                if (start >= _events.Count) return Array.Empty<StoredEvent>();
                return _events.Skip((int)start).Take(maxCount).ToArray();
            }
        }

        private StoredEvent? Find(Uuid7 id)
        {
            lock (_gate) return _byId.TryGetValue(id, out var se) ? se : null;
        }

        private long LastSeq
        {
            get { lock (_gate) return _events.Count; }
        }

        private HlcTimestamp? MaxHlc
        {
            get
            {
                lock (_gate)
                {
                    if (_events.Count == 0) return null;
                    var max = _events[0].Envelope.Hlc;
                    foreach (var e in _events) if (e.Envelope.Hlc > max) max = e.Envelope.Hlc;
                    return max;
                }
            }
        }

        private HlcTimestamp? StoreMaxHlc
        {
            get
            {
                lock (_gate)
                {
                    var max = MaxHlc;
                    foreach (var s in _snapshots) if (!max.HasValue || s.Hlc > max.Value) max = s.Hlc;
                    return max;
                }
            }
        }

        private void SaveSnapshot(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            lock (_gate)
            {
                if (_snapshots.Any(s => s.Id == snapshot.Id)) throw new StorageException("snapshot id " + snapshot.Id + " already exists");
                _snapshots.Add(Copy(snapshot));
                var same = _snapshots.Where(s => Matches(s, snapshot.Component, snapshot.BranchId)).ToList();
                for (int i = 0; i < same.Count - _snapshotsKept; i++) _snapshots.Remove(same[i]);
            }
        }

        private IReadOnlyList<Snapshot> LoadAll(string component, string? branchId)
        {
            lock (_gate)
            {
                // Copies, so callers cannot change stored bytes (review fix 12).
                return _snapshots.Where(s => Matches(s, component, branchId)).Reverse().Select(Copy).ToArray();
            }
        }

        private static Snapshot Copy(Snapshot s) =>
            new Snapshot(s.Id, s.Component, s.SchemaVersion, s.AtSeq, s.Hlc, (byte[])s.Payload.Clone(), s.LeaseEpoch, s.BranchId);

        private static bool Matches(Snapshot s, string component, string? branchId) =>
            string.Equals(s.Component, component, StringComparison.Ordinal) && string.Equals(s.BranchId, branchId, StringComparison.Ordinal);

        private sealed class Storage : IStorage, IEventLog, ISnapshotStore
        {
            private readonly InMemoryStorageFactory _owner;
            private bool _disposed;

            public Storage(InMemoryStorageFactory owner, StorageInfo info)
            {
                _owner = owner;
                Info = info;
            }

            public StorageInfo Info { get; }

            public IEventLog Events => this;

            public ISnapshotStore Snapshots => this;

            HlcTimestamp? IStorage.MaxHlc { get { Check(); return _owner.StoreMaxHlc; } }

            public long LastSeq { get { Check(); return _owner.LastSeq; } }

            public HlcTimestamp? MaxHlc { get { Check(); return _owner.MaxHlc; } }

            public AppendResult Append(IReadOnlyList<EventEnvelope> batch) { Check(); return _owner.Append(batch); }

            public IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount) { Check(); return _owner.ReadAfter(afterSeq, maxCount); }

            public StoredEvent? Find(Uuid7 id) { Check(); return _owner.Find(id); }

            public void Save(Snapshot snapshot) { Check(); _owner.SaveSnapshot(snapshot); }

            public Snapshot? LoadLatest(string component, string? branchId = null)
            {
                Check();
                var all = _owner.LoadAll(component, branchId);
                return all.Count > 0 ? all[0] : null;
            }

            public IReadOnlyList<Snapshot> LoadAll(string component, string? branchId = null) { Check(); return _owner.LoadAll(component, branchId); }

            public void Dispose() => _disposed = true;

            private void Check()
            {
                if (_disposed) throw new ObjectDisposedException(nameof(InMemoryStorageFactory));
            }
        }
    }
}
