using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;
using SpatialLife.Infrastructure.Events;
using SpatialLife.Infrastructure.Storage;
using SpatialLife.Infrastructure.Time;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>
/// Storage contract (AC-05, AC-08..AC-10, AC-12), run once per implementation so the Mock keeps
/// behaving like SQLite (AGENTS.md rule 5). Each test gets a fresh store; <see cref="Factory"/> reopens the same one.
/// </summary>
public abstract class StorageContract : IDisposable
{
    protected readonly ManualClock Clock = new(1_734_500_000_000);
    protected readonly DeterministicIdGenerator Ids;
    protected readonly TempDir Dir = new();
    private IStorageFactory? _factory;

    protected StorageContract()
    {
        Ids = new DeterministicIdGenerator(11, Clock);
    }

    protected virtual int SnapshotsKept => 3;

    protected abstract IStorageFactory CreateFactory(int snapshotsKept);

    protected IStorageFactory Factory => _factory ??= CreateFactory(SnapshotsKept);

    public void Dispose() => Dir.Dispose();

    private static List<StoredEvent> ReadAll(IEventLog log)
    {
        var all = new List<StoredEvent>();
        long seq = 0;
        while (true)
        {
            var page = log.ReadAfter(seq, 7);
            if (page.Count == 0) return all;
            all.AddRange(page);
            seq = page[^1].Seq;
        }
    }

    // S01-AC-08
    [Fact]
    public void Ac08_BatchesReadBackInOrderWithAllFields()
    {
        var written = new List<EventEnvelope>();
        long wall = Clock.UtcNowMs;
        using (var s = Factory.Open())
        {
            Assert.Equal(0, s.Events.LastSeq);
            Assert.Null(s.Events.MaxHlc);
            foreach (int size in new[] { 1, 5, 3, 10 })
            {
                var batch = Envelopes.Batch(Ids, ref wall, size, written.Count + 1);
                var r = s.Events.Append(batch);
                Assert.All(r.Outcomes, o => Assert.Equal(AppendOutcome.Appended, o));
                written.AddRange(batch);
                Assert.Equal(written.Count, r.LastSeq);
            }
            var e = new EventEnvelope(Ids.NewId(), "life.need_changed", 3, new HlcTimestamp(wall, 9), "node-b",
                EventSource.Inferred, StateDomain.Life, "{\"need\":\"rest\",\"v\":[1,2]}", 4, "branch-x", "corr-9");
            s.Events.Append(new[] { e });
            written.Add(e);
        }
        using (var s = Factory.Open())
        {
            var all = ReadAll(s.Events);
            Assert.Equal(written.Count, all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                Assert.Equal(i + 1, all[i].Seq);
                Assert.Equal(written[i], all[i].Envelope);
                Assert.Equal(written[i].PayloadJson, all[i].Envelope.PayloadJson);
                Assert.Equal(written[i].LeaseEpoch, all[i].Envelope.LeaseEpoch);
                Assert.Equal(written[i].BranchId, all[i].Envelope.BranchId);
                Assert.Equal(written[i].CorrelationId, all[i].Envelope.CorrelationId);
            }
            Assert.Equal(written.Count, s.Events.LastSeq);
            Assert.Equal(written[^1], s.Events.Find(written[^1].Id)!.Envelope);
            Assert.Null(s.Events.Find(Ids.NewId()));
            Assert.Equal(new HlcTimestamp(wall, 9), s.Events.MaxHlc);
            Assert.Equal(3, s.Events.ReadAfter(5, 3).Count);
            Assert.Equal(6, s.Events.ReadAfter(5, 3)[0].Seq);
            Assert.Empty(s.Events.ReadAfter(written.Count, 10));
        }
    }

    // S01-AC-09
    [Fact]
    public void Ac09_DuplicateIsSkippedAndConflictRejectsWholeBatch()
    {
        long wall = Clock.UtcNowMs;
        using var s = Factory.Open();
        var e = Envelopes.Batch(Ids, ref wall, 1)[0];
        s.Events.Append(new[] { e });

        var dup = s.Events.Append(new[] { e });
        Assert.Equal(new[] { AppendOutcome.Duplicate }, dup.Outcomes);
        Assert.Equal(1, s.Events.LastSeq);

        // Same content rebuilt as a new object is still a duplicate; a duplicate inside one batch too.
        var fresh = Envelopes.Batch(Ids, ref wall, 1)[0];
        var mixed = s.Events.Append(new[] { Envelopes.With(e), fresh, fresh });
        Assert.Equal(new[] { AppendOutcome.Duplicate, AppendOutcome.Appended, AppendOutcome.Duplicate }, mixed.Outcomes);
        Assert.Equal(2, s.Events.LastSeq);

        var conflicting = Envelopes.With(e, payload: "{\"n\":999}");
        var other = Envelopes.Batch(Ids, ref wall, 1)[0];
        var ex = Assert.Throws<EventIdConflictException>(() => s.Events.Append(new[] { other, conflicting }));
        Assert.Equal(e.Id, ex.Id);
        Assert.Equal(2, s.Events.LastSeq);
        Assert.Null(s.Events.Find(other.Id));

        // Conflict between two members of the same batch.
        var twin = Envelopes.With(other, payload: "{\"n\":-1}");
        Assert.Throws<EventIdConflictException>(() => s.Events.Append(new[] { other, twin }));
        Assert.Equal(2, s.Events.LastSeq);
    }

    // S01-AC-09 (review fix 1): payloads are canonicalized before storing and comparing, so the same
    // event rebuilt with other whitespace or escapes, or after a Serialize -> Deserialize round trip, is a duplicate.
    [Theory]
    [InlineData("{ \"a\" : 1.10 , \"b\":1e2, \"c\": 3.14159265358979323846264338327950288419716939937510, \"s\": \"caf\\u00e9 \\\"q\\\" \\/\" , \"l\": [ 1 , -0.5E-3 , null ] }",
                "{\"a\":1.10,\"b\":1e2,\"c\":3.14159265358979323846264338327950288419716939937510,\"s\":\"café \\\"q\\\" /\",\"l\":[1,-0.5E-3,null]}")]
    [InlineData("{\"t\":\"\\t\\u0001\\ud83d\\ude00\"}", "{ \"t\" : \"\\u0009\\u0001😀\" }")]
    public void Ac09_SemanticallyEqualPayloadIsDuplicate(string payload, string sameContentOtherSpelling)
    {
        long wall = Clock.UtcNowMs;
        using var s = Factory.Open();
        var e = Envelopes.With(Envelopes.Batch(Ids, ref wall, 1)[0], payload: payload);
        Assert.Equal(new[] { AppendOutcome.Appended }, s.Events.Append(new[] { e }).Outcomes);
        var stored = s.Events.Find(e.Id)!.Envelope.PayloadJson;
        Assert.Equal(CanonicalJson.Canonicalize(payload), stored);
        Assert.Equal(stored, CanonicalJson.Canonicalize(stored));

        var serializer = new JsonEventSerializer();
        var roundTripped = serializer.Deserialize(serializer.Serialize(e));
        Assert.Equal(stored, roundTripped.PayloadJson);
        var outcomes = s.Events.Append(new[] { roundTripped, Envelopes.With(e, payload: sameContentOtherSpelling), e }).Outcomes;
        Assert.Equal(new[] { AppendOutcome.Duplicate, AppendOutcome.Duplicate, AppendOutcome.Duplicate }, outcomes);
        Assert.Equal(1, s.Events.LastSeq);

        Assert.Throws<EventIdConflictException>(() => s.Events.Append(new[] { Envelopes.With(e, payload: "{\"a\":1.1}") }));
        Assert.Equal(1, s.Events.LastSeq);
    }

    // S01-AC-10
    [Theory]
    [InlineData("bad_type")]
    [InlineData("life_without_lease")]
    [InlineData("payload_array")]
    [InlineData("payload_broken")]
    [InlineData("schema_version_zero")]
    [InlineData("empty_id")]
    public void Ac10_InvalidEnvelopeRejectsWholeBatch(string violation)
    {
        long wall = Clock.UtcNowMs;
        using var s = Factory.Open();
        s.Events.Append(Envelopes.Batch(Ids, ref wall, 2));
        var batch = Envelopes.Batch(Ids, ref wall, 3);
        var e = batch[1];
        batch[1] = violation switch
        {
            "bad_type" => Envelopes.With(e, type: "NotDotted"),
            "life_without_lease" => Envelopes.With(e, domain: StateDomain.Life, clearLease: true),
            "payload_array" => Envelopes.With(e, payload: "[1,2]"),
            "payload_broken" => Envelopes.With(e, payload: "{\"n\":"),
            "schema_version_zero" => new EventEnvelope(e.Id, e.Type, 0, e.Hlc, e.Node, e.Source, e.Domain, e.PayloadJson),
            "empty_id" => Envelopes.With(e, id: default(Uuid7)),
            _ => throw new ArgumentException(violation),
        };
        var ex = Assert.Throws<EnvelopeValidationException>(() => s.Events.Append(batch));
        Assert.Equal(1, ex.BatchIndex);
        Assert.Equal(2, s.Events.LastSeq);
        Assert.Null(s.Events.Find(batch[0].Id));
    }

    // S01-AC-05
    [Fact]
    public void Ac05_HlcAfterReopenExceedsStoredMaxEvenIfClockWentBack()
    {
        HlcTimestamp max;
        using (var s = Factory.Open())
        {
            var hlc = new HybridLogicalClock(Clock, 60_000);
            var batch = new List<EventEnvelope>();
            for (int i = 0; i < 20; i++) batch.Add(Envelopes.Counter(Ids, hlc.Now(), i));
            s.Events.Append(batch);
            max = batch[^1].Hlc;
        }
        Clock.Advance(-3_600_000); // clock rolled back an hour while "restarting"
        using (var s = Factory.Open())
        {
            Assert.Equal(max, s.Events.MaxHlc);
            Assert.Equal(max, s.MaxHlc);
            var hlc = new HybridLogicalClock(Clock, 60_000);
            hlc.Seed(s.MaxHlc!.Value);
            Assert.True(hlc.Now() > max);
        }
    }

    // S01-AC-05 / review fix 8: the HLC floor also counts snapshots, whose HLC can exceed every event's.
    [Fact]
    public void Ac05_HlcFloorIncludesSnapshotHlc()
    {
        HlcTimestamp snapshotHlc;
        using (var s = Factory.Open())
        {
            Assert.Null(s.MaxHlc);
            var hlc = new HybridLogicalClock(Clock, 60_000);
            s.Events.Append(new[] { Envelopes.Counter(Ids, hlc.Now(), 1), Envelopes.Counter(Ids, hlc.Now(), 2) });
            Assert.Equal(s.Events.MaxHlc, s.MaxHlc);
            Clock.Advance(3_600_000);
            snapshotHlc = hlc.Now();
            s.Snapshots.Save(new Snapshot(Ids.NewId(), "counter", 1, s.Events.LastSeq, snapshotHlc, new byte[] { 3 }));
            Assert.Equal(snapshotHlc, s.MaxHlc);
        }
        Clock.Advance(-7_200_000); // back to before the events
        using (var s = Factory.Open())
        {
            Assert.True(s.Events.MaxHlc < snapshotHlc);
            Assert.Equal(snapshotHlc, s.MaxHlc);
            var hlc = new HybridLogicalClock(Clock, 60_000);
            hlc.Seed(s.MaxHlc!.Value);
            Assert.True(hlc.Now() > snapshotHlc);
        }
    }

    // S01-AC-12
    [Fact]
    public void Ac12_SnapshotPlusReplayEqualsFullReplay()
    {
        const int n = 60, k = 23;
        var hlc = new HybridLogicalClock(Clock, 60_000);
        long expected = 0;
        using (var s = Factory.Open())
        {
            for (int i = 1; i <= n; i++)
            {
                s.Events.Append(new[] { Envelopes.Counter(Ids, hlc.Now(), i) });
                expected += i;
                if (i == k)
                    s.Snapshots.Save(new Snapshot(Ids.NewId(), "counter", 1, s.Events.LastSeq, hlc.Now(), Encoding.UTF8.GetBytes(expected.ToString())));
            }
        }
        using (var s = Factory.Open())
        {
            long full = Sum(s.Events, 0, 0);
            var snap = s.Snapshots.LoadLatest("counter");
            Assert.NotNull(snap);
            Assert.Equal(k, snap!.AtSeq);
            long fromSnapshot = Sum(s.Events, snap.AtSeq, long.Parse(Encoding.UTF8.GetString(snap.Payload)));
            Assert.Equal(full, fromSnapshot);
            Assert.Equal(expected, full);
            Assert.Null(s.Snapshots.LoadLatest("other"));
            Assert.Null(s.Snapshots.LoadLatest("counter", "branch-a"));
        }
    }

    // S01-AC-12: retention keeps only the newest snapshots_kept per component and branch.
    [Fact]
    public void Ac12_OnlyNewestSnapshotsAreKept()
    {
        using var s = Factory.Open();
        var saved = new List<Snapshot>();
        for (int i = 0; i < SnapshotsKept + 4; i++)
        {
            var snap = new Snapshot(Ids.NewId(), "life", 2, i, new HlcTimestamp(100 + i, 0), new byte[] { (byte)i }, leaseEpoch: 5);
            s.Snapshots.Save(snap);
            saved.Add(snap);
        }
        s.Snapshots.Save(new Snapshot(Ids.NewId(), "spatial", 1, 0, new HlcTimestamp(1, 0), new byte[] { 42 }));
        s.Snapshots.Save(new Snapshot(Ids.NewId(), "life", 1, 0, new HlcTimestamp(1, 0), new byte[] { 43 }, branchId: "branch-a"));

        var kept = s.Snapshots.LoadAll("life");
        Assert.Equal(SnapshotsKept, kept.Count);
        var newest = saved.AsEnumerable().Reverse().Take(SnapshotsKept).ToList();
        for (int i = 0; i < SnapshotsKept; i++)
        {
            Assert.Equal(newest[i].Id, kept[i].Id);
            Assert.Equal(newest[i].AtSeq, kept[i].AtSeq);
            Assert.Equal(newest[i].Hlc, kept[i].Hlc);
            Assert.Equal(newest[i].Payload, kept[i].Payload);
            Assert.Equal(2, kept[i].SchemaVersion);
            Assert.Equal(5, kept[i].LeaseEpoch);
            Assert.Null(kept[i].BranchId);
        }
        Assert.Equal(newest[0].Id, s.Snapshots.LoadLatest("life")!.Id);
        Assert.Single(s.Snapshots.LoadAll("spatial"));
        Assert.Equal(new byte[] { 43 }, s.Snapshots.LoadLatest("life", "branch-a")!.Payload);
    }

    // Review fix 12: callers mutating their byte arrays cannot change stored snapshots.
    [Fact]
    public void SnapshotPayloadIsNotSharedWithCaller()
    {
        using var s = Factory.Open();
        var bytes = new byte[] { 1, 2, 3 };
        s.Snapshots.Save(new Snapshot(Ids.NewId(), "life", 1, 0, new HlcTimestamp(1, 0), bytes));
        bytes[0] = 99;
        var loaded = s.Snapshots.LoadLatest("life")!;
        Assert.Equal(new byte[] { 1, 2, 3 }, loaded.Payload);
        loaded.Payload[1] = 99;
        s.Snapshots.LoadAll("life")[0].Payload[2] = 99;
        Assert.Equal(new byte[] { 1, 2, 3 }, s.Snapshots.LoadLatest("life")!.Payload);
    }

    // Review fix 4: a snapshot needs a valid UUIDv7 id.
    [Fact]
    public void SnapshotWithInvalidIdIsRejected()
    {
        using var s = Factory.Open();
        Assert.Throws<ArgumentException>(() => new Snapshot(default(Uuid7), "life", 1, 0, new HlcTimestamp(1, 0), new byte[] { 1 }));
        Assert.Empty(s.Snapshots.LoadAll("life"));
    }

    [Fact]
    public void StoreInfoIsStableAcrossOpens()
    {
        StorageInfo first;
        using (var s = Factory.Open()) first = s.Info;
        Clock.Advance(10_000);
        using (var s = Factory.Open())
        {
            Assert.Equal(1, s.Info.SchemaVersion);
            Assert.True(s.Info.NodeId.IsValid);
            Assert.Equal(first.NodeId, s.Info.NodeId);
            Assert.Equal(first.CreatedAtMs, s.Info.CreatedAtMs);
        }
    }

    private static long Sum(IEventLog log, long afterSeq, long start)
    {
        long value = start;
        foreach (var e in ReadAll(log).Where(e => e.Seq > afterSeq))
        {
            var p = e.Envelope.PayloadJson;
            value += long.Parse(p.Substring(5, p.Length - 6)); // {"n":<value>}
        }
        return value;
    }
}

public class InMemoryStorageContractTests : StorageContract
{
    protected override IStorageFactory CreateFactory(int snapshotsKept) => new InMemoryStorageFactory(Ids, Clock, snapshotsKept);
}

public class SqliteStorageContractTests : StorageContract
{
    protected override IStorageFactory CreateFactory(int snapshotsKept) =>
        new SqliteStorageFactory(new SqliteStorageOptions(Dir.File("store.db"), SqliteSynchronous.Full, 5000, IntegrityCheckMode.Quick, snapshotsKept), Ids, Clock);
}

public class SqliteStorageContractNormalSyncTests : StorageContract
{
    protected override int SnapshotsKept => 1;

    protected override IStorageFactory CreateFactory(int snapshotsKept) =>
        new SqliteStorageFactory(new SqliteStorageOptions(Dir.File("store.db"), SqliteSynchronous.Normal, 1000, IntegrityCheckMode.Full, snapshotsKept), Ids, Clock);
}
