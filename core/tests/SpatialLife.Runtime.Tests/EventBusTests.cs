using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Infrastructure.Runtime;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Runtime.Tests;

/// <summary>S02-AC-11: write-then-dispatch bus (S02-Q10), batch append, duplicate handling, isolation of handlers.</summary>
public class EventBusTests
{
    private readonly ManualClock _clock = new();
    private readonly DeterministicIdGenerator _ids = new();
    private readonly RecordingLog _log = new();
    private readonly IStorage _storage;
    private readonly BatchRecordingLog _events;

    public EventBusTests()
    {
        _storage = new InMemoryStorageFactory(_ids, _clock).Open();
        _events = new BatchRecordingLog(_storage.Events);
    }

    private EventBus NewBus(int max = 256, IEventLog? log = null) => new(log ?? _events, _log, max);
    private EventEnvelope Env(int n, string type = "test.counter_incremented") => Envelopes.Make(_ids, n, type);

    /// <summary>Counts Append calls and their batch sizes; can be told to fail.</summary>
    private sealed class BatchRecordingLog : IEventLog
    {
        private readonly IEventLog _inner;
        public readonly List<int> BatchSizes = new();
        public Func<IReadOnlyList<EventEnvelope>, Exception?>? Fault;
        public BatchRecordingLog(IEventLog inner) => _inner = inner;
        public AppendResult Append(IReadOnlyList<EventEnvelope> batch)
        {
            BatchSizes.Add(batch.Count);
            var fault = Fault?.Invoke(batch);
            if (fault != null) throw fault;
            return _inner.Append(batch);
        }
        public IReadOnlyList<StoredEvent> ReadAfter(long afterSeq, int maxCount) => _inner.ReadAfter(afterSeq, maxCount);
        public StoredEvent? Find(SpatialLife.Abstractions.Ids.Uuid7 id) => _inner.Find(id);
        public long LastSeq => _inner.LastSeq;
        public SpatialLife.Abstractions.Time.HlcTimestamp? MaxHlc => _inner.MaxHlc;
    }

    [Fact]
    public void Ac11_PublishOnlyQueuesAndPumpWritesOneBatchBeforeDispatching()
    {
        var bus = NewBus();
        var seenLastSeqAtDispatch = new List<long>();
        bus.Subscribe("", e => seenLastSeqAtDispatch.Add(_events.LastSeq));
        for (int i = 1; i <= 5; i++) bus.Publish(Env(i));
        Assert.Equal(0, _events.LastSeq);                       // nothing written yet
        Assert.Empty(seenLastSeqAtDispatch);

        Assert.Equal(5, bus.Pump());

        Assert.Equal(new[] { 5 }, _events.BatchSizes);          // one append for the whole batch
        Assert.Equal(new long[] { 5, 5, 5, 5, 5 }, seenLastSeqAtDispatch);   // all written before the first dispatch
    }

    [Fact]
    public void Ac11_EachHandlerSeesItsOwnEventsInPublishOrderWithTheStoredSeq()
    {
        var bus = NewBus();
        var all = new List<(long seq, string type)>();
        var a = new List<int>();
        var b = new List<int>();
        bus.Subscribe("", e => all.Add((e.Seq, e.Envelope.Type)));
        bus.Subscribe("test.a", e => a.Add((int)e.Seq));
        bus.Subscribe("test.b", e => b.Add((int)e.Seq));
        var types = new[] { "test.a_x", "test.b_x", "test.a_y", "test.c", "test.b_y" };
        for (int i = 0; i < types.Length; i++) bus.Publish(Env(i + 1, types[i]));
        bus.Pump();

        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, all.Select(x => (int)x.seq));
        Assert.Equal(new[] { 1, 3 }, a);
        Assert.Equal(new[] { 2, 5 }, b);
    }

    [Fact]
    public void Ac11_AThrowingHandlerIsLoggedAndDoesNotAffectOthersOrTheStoredEvent()
    {
        var bus = NewBus();
        var before = new List<int>();
        var after = new List<int>();
        bus.Subscribe("", e => before.Add((int)e.Seq));
        bus.Subscribe("", _ => throw new InvalidOperationException("handler boom"));
        bus.Subscribe("", e => after.Add((int)e.Seq));
        bus.Publish(Env(1));
        bus.Publish(Env(2));
        bus.Pump();

        Assert.Equal(new[] { 1, 2 }, before);
        Assert.Equal(new[] { 1, 2 }, after);
        Assert.Equal(2, _events.LastSeq);                        // not rolled back
        Assert.Equal(2, _log.Entries.Count(e => e.Level == LogLevel.Error && e.Error?.Message == "handler boom"));
    }

    [Fact]
    public void Ac11_ADuplicateIsDispatchedOnlyOnce_InTheSameBatchAndAcrossPumps()
    {
        var bus = NewBus();
        var seen = new List<long>();
        bus.Subscribe("", e => seen.Add(e.Seq));
        var one = Env(1);
        var two = Env(2);
        bus.Publish(one);
        bus.Publish(one);          // same batch
        bus.Publish(two);
        bus.Pump();
        bus.Publish(two);          // later pump
        bus.Publish(Env(3));
        bus.Pump();

        Assert.Equal(new long[] { 1, 2, 3 }, seen);
        Assert.Equal(3, _events.LastSeq);
    }

    [Fact]
    public void Ac11_EventsPublishedDuringAPumpWaitForTheNextPump()
    {
        var bus = NewBus();
        var seen = new List<string>();
        bus.Subscribe("", e =>
        {
            seen.Add(e.Envelope.Type);
            if (e.Envelope.Type == "test.first") bus.Publish(Env(2, "test.second"));
        });
        bus.Publish(Env(1, "test.first"));
        Assert.Equal(1, bus.Pump());
        Assert.Equal(new[] { "test.first" }, seen);
        Assert.True(bus.HasPending);
        Assert.Equal(1, bus.Pump());
        Assert.Equal(new[] { "test.first", "test.second" }, seen);
        Assert.False(bus.HasPending);
    }

    [Fact]
    public void Ac11_PumpHandlesAtMostMaxEventsAndKeepsOrderAcrossPumps()
    {
        var bus = NewBus(max: 2);
        var seen = new List<long>();
        bus.Subscribe("", e => seen.Add(e.Seq));
        for (int i = 1; i <= 5; i++) bus.Publish(Env(i));
        Assert.Equal(2, bus.Pump());
        Assert.Equal(2, bus.Pump());
        Assert.Equal(1, bus.Pump());
        Assert.Equal(0, bus.Pump());
        Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, seen);
        Assert.Equal(new[] { 2, 2, 1 }, _events.BatchSizes);
    }

    [Fact]
    public void Ac11_UnsubscribeStopsDelivery()
    {
        var bus = NewBus();
        var n = 0;
        var sub = bus.Subscribe("", _ => n++);
        bus.Publish(Env(1));
        bus.Pump();
        sub.Dispose();
        bus.Publish(Env(2));
        bus.Pump();
        Assert.Equal(1, n);
    }

    // ---- append failures must not lose events silently (conservative choices of S02-T07) ----

    [Fact]
    public void AppendIoFailure_KeepsTheBatchQueuedRethrowsAndRetriesInOrder()
    {
        var bus = NewBus();
        var seen = new List<long>();
        bus.Subscribe("", e => seen.Add(e.Seq));
        for (int i = 1; i <= 3; i++) bus.Publish(Env(i));
        _events.Fault = _ => new StorageIOException("disk full");

        Assert.Throws<StorageIOException>(() => bus.Pump());
        Assert.Empty(seen);                                      // nothing dispatched, nothing written
        Assert.Equal(0, _events.LastSeq);
        Assert.True(bus.HasPending);
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error);

        _events.Fault = null;
        bus.Publish(Env(4));
        bus.Pump();
        Assert.Equal(new long[] { 1, 2, 3, 4 }, seen);           // retried, in the original order, exactly once
    }

    [Fact]
    public void IdConflict_RejectsOnlyTheOffendingEventAndRecordsIt()
    {
        var bus = NewBus();
        var seen = new List<string>();
        bus.Subscribe("", e => seen.Add(e.Envelope.PayloadJson));
        var first = Env(1);
        bus.Publish(first);
        bus.Pump();
        // same ID, different payload => conflict for the whole batch in the store
        var conflicting = new EventEnvelope(first.Id, first.Type, 1, first.Hlc, first.Node, first.Source, first.Domain, "{\"n\":999}");
        bus.Publish(Env(2));
        bus.Publish(conflicting);
        bus.Publish(Env(3));
        bus.Pump();

        Assert.Equal(new[] { "{\"n\":1}", "{\"n\":2}", "{\"n\":3}" }, seen);   // the others still went through, in order
        var rejected = Assert.Single(bus.Rejected);
        Assert.Equal(first.Id, rejected.Envelope.Id);
        Assert.IsType<EventIdConflictException>(rejected.Error);
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Error);
    }

    // ---- lifecycle and misuse ----

    [Fact]
    public void Publish_ValidatesAndStopMakesFurtherUseFail()
    {
        var bus = NewBus();
        Assert.Throws<ArgumentNullException>(() => bus.Publish(null!));
        var bad = new EventEnvelope(_ids.NewId(), "Bad Type!", 1, new SpatialLife.Abstractions.Time.HlcTimestamp(1, 0), Envelopes.Node,
            EventSource.Simulated, StateDomain.System, "{}");
        Assert.Throws<EnvelopeValidationException>(() => bus.Publish(bad));
        Assert.False(bus.HasPending);

        bus.Stop();
        Assert.Throws<InvalidOperationException>(() => bus.Publish(Env(1)));
        Assert.Throws<InvalidOperationException>(() => bus.Pump());
    }

    [Fact]
    public void Publish_FromManyThreadsLosesAndDuplicatesNothing()
    {
        for (int round = 0; round < 20; round++)
        {
            var storage = new InMemoryStorageFactory(new DeterministicIdGenerator(round + 100), _clock).Open();
            var bus = new EventBus(storage.Events, _log, 64);
            var seen = new List<string>();
            bus.Subscribe("", e => seen.Add(e.Envelope.Id.ToString()));
            var ids = new DeterministicIdGenerator(round + 7);
            var published = new System.Collections.Concurrent.ConcurrentBag<string>();
            var done = 0;
            var tasks = Enumerable.Range(0, 4).Select(t => Task.Run(() =>
            {
                for (int i = 0; i < 50; i++)
                {
                    EventEnvelope e;
                    lock (ids) e = Envelopes.Make(ids, t * 1000 + i);
                    bus.Publish(e);
                    published.Add(e.Id.ToString());
                }
                Interlocked.Increment(ref done);
            })).ToArray();
            Spin.Until(() => Volatile.Read(ref done) == 4 && !bus.HasPending, () => bus.Pump());
            Task.WaitAll(tasks);
            Assert.Equal(200, seen.Count);
            Assert.Equal(published.OrderBy(x => x), seen.OrderBy(x => x));
            Assert.Equal(200, seen.Distinct().Count());
            Assert.Equal(200, storage.Events.LastSeq);
        }
    }
}
