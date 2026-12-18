using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Abstractions.Time;

namespace SpatialLife.StorageKillHarness
{
    /// <summary>
    /// Storage workloads shared by the kill tests and SP10. Only Abstractions types are used here, so the
    /// same code can be driven from a Unity MonoBehaviour on Quest (see README.md). Written in C# 9.
    /// Every line written to <c>report</c> is emitted only after the corresponding commit returned.
    /// </summary>
    public static class Workloads
    {
        public const string Component = "counter";
        public const string EventType = "test.counter_incremented";

        /// <summary>Counter increment carried by the event with this zero-based global index.</summary>
        public static int Increment(long index) => 1 + (int)(index % 7);

        public static EventEnvelope CounterEvent(IIdGenerator ids, IHybridLogicalClock hlc, string node, long index) =>
            new EventEnvelope(ids.NewId(), EventType, 1, hlc.Now(), node, EventSource.Simulated, StateDomain.System,
                "{\"index\":" + index.ToString(CultureInfo.InvariantCulture) + ",\"n\":" + Increment(index).ToString(CultureInfo.InvariantCulture) + "}");

        /// <summary>Counter value after applying the events with <c>seq</c> in (afterSeq, LastSeq].</summary>
        public static long Replay(IEventLog log, long afterSeq, long startValue)
        {
            long value = startValue;
            long seq = afterSeq;
            while (true)
            {
                var page = log.ReadAfter(seq, 1000);
                if (page.Count == 0) return value;
                foreach (var e in page)
                {
                    value += ReadIncrement(e.Envelope.PayloadJson);
                    seq = e.Seq;
                }
            }
        }

        /// <summary>
        /// Append batches of <paramref name="batchSize"/> forever (or <paramref name="maxBatches"/> times).
        /// Reports <c>COMMITTED &lt;lastSeq&gt;</c> after each commit.
        /// </summary>
        public static void AppendLoop(IStorage storage, IIdGenerator ids, IHybridLogicalClock hlc, int batchSize, TextWriter report, long maxBatches = long.MaxValue)
        {
            string node = storage.Info.NodeId.ToString();
            long index = storage.Events.LastSeq;
            for (long b = 0; b < maxBatches; b++)
            {
                var batch = new List<EventEnvelope>(batchSize);
                for (int i = 0; i < batchSize; i++) batch.Add(CounterEvent(ids, hlc, node, index++));
                var result = storage.Events.Append(batch);
                report.WriteLine("COMMITTED " + result.LastSeq.ToString(CultureInfo.InvariantCulture));
                report.Flush();
            }
        }

        /// <summary>
        /// Repeatedly append a small batch, then save a large counter snapshot. Reports
        /// <c>SNAPSHOT &lt;atSeq&gt; &lt;value&gt;</c> after each snapshot commit.
        /// </summary>
        public static void SnapshotLoop(IStorage storage, IIdGenerator ids, IHybridLogicalClock hlc, int batchSize, int snapshotBytes, TextWriter report, long maxRounds = long.MaxValue)
        {
            string node = storage.Info.NodeId.ToString();
            long value = Recover(storage, out _);
            long index = storage.Events.LastSeq;
            for (long r = 0; r < maxRounds; r++)
            {
                var batch = new List<EventEnvelope>(batchSize);
                for (int i = 0; i < batchSize; i++)
                {
                    batch.Add(CounterEvent(ids, hlc, node, index));
                    value += Increment(index++);
                }
                long atSeq = storage.Events.Append(batch).LastSeq;
                storage.Snapshots.Save(new Snapshot(ids.NewId(), Component, 1, atSeq, hlc.Now(), EncodeSnapshot(value, snapshotBytes)));
                report.WriteLine("SNAPSHOT " + atSeq.ToString(CultureInfo.InvariantCulture) + " " + value.ToString(CultureInfo.InvariantCulture));
                report.Flush();
            }
        }

        /// <summary>Counter value from the latest snapshot plus the events after it. Throws if the snapshot is damaged.</summary>
        public static long Recover(IStorage storage, out Snapshot? latest)
        {
            latest = storage.Snapshots.LoadLatest(Component);
            if (latest == null) return Replay(storage.Events, 0, 0);
            return Replay(storage.Events, latest.AtSeq, DecodeSnapshot(latest.Payload));
        }

        /// <summary>Snapshot bytes: 8-byte value, deterministic filler, SHA-256 of everything before it.</summary>
        public static byte[] EncodeSnapshot(long value, int totalBytes)
        {
            int size = Math.Max(totalBytes, 8 + 32);
            var bytes = new byte[size];
            BitConverter.GetBytes(value).CopyTo(bytes, 0);
            var rng = new Random(unchecked((int)value));
            var filler = new byte[size - 8 - 32];
            rng.NextBytes(filler);
            filler.CopyTo(bytes, 8);
            using (var sha = SHA256.Create())
            {
                sha.ComputeHash(bytes, 0, size - 32).CopyTo(bytes, size - 32);
            }
            return bytes;
        }

        public static long DecodeSnapshot(byte[] bytes)
        {
            if (bytes.Length < 40) throw new InvalidDataException("snapshot too short");
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes, 0, bytes.Length - 32);
                for (int i = 0; i < 32; i++)
                {
                    if (hash[i] != bytes[bytes.Length - 32 + i]) throw new InvalidDataException("snapshot checksum mismatch");
                }
            }
            return BitConverter.ToInt64(bytes, 0);
        }

        /// <summary>Write <paramref name="count"/> events in batches, then read them all back in order.</summary>
        public static string Benchmark(IStorage storage, IIdGenerator ids, IHybridLogicalClock hlc, int count, int batchSize)
        {
            string node = storage.Info.NodeId.ToString();
            long index = storage.Events.LastSeq;
            long startSeq = storage.Events.LastSeq;
            var sw = Stopwatch.StartNew();
            for (int written = 0; written < count; written += batchSize)
            {
                int n = Math.Min(batchSize, count - written);
                var batch = new List<EventEnvelope>(n);
                for (int i = 0; i < n; i++) batch.Add(CounterEvent(ids, hlc, node, index++));
                storage.Events.Append(batch);
            }
            double writeMs = sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            long read = 0, seq = startSeq;
            while (true)
            {
                var page = storage.Events.ReadAfter(seq, 1000);
                if (page.Count == 0) break;
                read += page.Count;
                seq = page[page.Count - 1].Seq;
            }
            double readMs = sw.Elapsed.TotalMilliseconds;
            return string.Format(CultureInfo.InvariantCulture,
                "BENCH events={0} batch={1} write_ms={2:F1} read_ms={3:F1} read_count={4}", count, batchSize, writeMs, readMs, read);
        }

        private static long ReadIncrement(string payload) => ReadField(payload, "n");

        /// <summary>
        /// Integer field of a counter payload <c>{"index":&lt;i&gt;,"n":&lt;k&gt;}</c> as written by <see cref="CounterEvent"/>
        /// (no JSON dependency here).
        /// </summary>
        public static long ReadField(string payload, string name)
        {
            string key = "\"" + name + "\":";
            int at = payload.IndexOf(key, StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("unexpected payload");
            int start = at + key.Length, end = start;
            while (end < payload.Length && char.IsDigit(payload[end])) end++;
            return long.Parse(payload.Substring(start, end - start), CultureInfo.InvariantCulture);
        }
    }
}
