using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Infrastructure.Ids;
using SpatialLife.Infrastructure.Storage;
using SpatialLife.Infrastructure.Time;
using SpatialLife.StorageKillHarness;
using Xunit;
using Xunit.Abstractions;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>
/// S01-AC-13 / AC-14: a real child process (SpatialLife.StorageKillHarness) writes to SQLite and is killed
/// with SIGKILL (Process.Kill) at a random moment; the parent then reopens the store and checks it.
/// Iteration count is a test parameter; override with S01_KILL_ITERATIONS. This checks process kills, not power loss.
/// </summary>
[Collection("kill")]
public class KillTests : IDisposable
{
    private const int BatchSize = 25;
    private const int SnapshotBytes = 2 * 1024 * 1024;
    private readonly ITestOutputHelper _out;
    private readonly TempDir _dir = new();

    public KillTests(ITestOutputHelper output) => _out = output;

    public void Dispose() => _dir.Dispose();

    private static int Iterations(int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable("S01_KILL_ITERATIONS"), out var n) && n > 0 ? n : fallback;

    // S01-AC-13
    [Theory]
    [InlineData(20)]
    public void Ac13_KilledDuringAppendKeepsWholeCommittedBatches(int iterations)
    {
        iterations = Iterations(iterations);
        var rng = new Random(13);
        long committedRounds = 0;
        for (int i = 0; i < iterations; i++)
        {
            // A fresh file per round keeps the full re-check cheap; AC-14 covers reopening a growing store.
            var db = _dir.File($"append-{i}.db");
            long reported = RunAndKill(rng, "append", db, BatchSize.ToString(CultureInfo.InvariantCulture), out var lastLine);
            AssertIntegrity(db);
            using var s = Open(db);
            long count = CountEventsCheckingIndex(s.Events);
            _out.WriteLine($"#{i}: reported {reported}, stored {count} ({lastLine})");
            Assert.Equal(0, count % BatchSize);
            Assert.True(count >= reported, $"stored {count} < reported committed {reported}");
            Assert.Equal(count, s.Events.LastSeq);
            Assert.Equal(Workloads.Replay(s.Events, 0, 0), ExpectedSum(count));
            if (count > 0) committedRounds++;
        }
        Assert.True(committedRounds > 0, "the child never committed anything; raise the kill delay");
    }

    // S01-AC-14
    [Theory]
    [InlineData(20)]
    public void Ac14_KilledDuringSnapshotKeepsPreviousOrCompleteNewSnapshot(int iterations)
    {
        iterations = Iterations(iterations);
        var db = _dir.File("snapshot.db");
        var rng = new Random(14);
        long lastReportedAtSeq = 0;
        int snapshotsSeen = 0;
        for (int i = 0; i < iterations; i++)
        {
            long reportedAtSeq = RunAndKill(rng, "snapshot", db, "5", out var lastLine, SnapshotBytes.ToString(CultureInfo.InvariantCulture));
            if (reportedAtSeq > 0) lastReportedAtSeq = reportedAtSeq;
            AssertIntegrity(db);
            using var s = Open(db);
            long full = Workloads.Replay(s.Events, 0, 0);
            long recovered = Workloads.Recover(s, out var latest); // throws if the snapshot is incomplete
            _out.WriteLine($"#{i}: reported at_seq {reportedAtSeq}, latest at_seq {latest?.AtSeq}, events {s.Events.LastSeq} ({lastLine})");
            Assert.Equal(full, recovered);
            Assert.Equal(ExpectedSum(s.Events.LastSeq), full);
            if (latest != null)
            {
                snapshotsSeen++;
                Assert.True(latest.AtSeq >= lastReportedAtSeq, $"latest snapshot at_seq {latest.AtSeq} older than reported {lastReportedAtSeq}");
                Assert.Equal(SnapshotBytes, latest.Payload.Length);
                Assert.True(s.Snapshots.LoadAll(Workloads.Component).Count <= 3);
            }
        }
        Assert.True(snapshotsSeen > 0, "the child never saved a snapshot; raise the kill delay");
    }

    private static long ExpectedSum(long count)
    {
        long sum = 0;
        for (long i = 0; i < count; i++) sum += Workloads.Increment(i);
        return sum;
    }

    private static IStorage Open(string db)
    {
        var clock = new SystemClock();
        return new SqliteStorageFactory(new SqliteStorageOptions(db, SqliteSynchronous.Full, 5000, IntegrityCheckMode.Full, 3), new Uuid7Generator(clock), clock).Open();
    }

    private static void AssertIntegrity(string db)
    {
        using var raw = new RawDb(db);
        Assert.Equal("ok", raw.Scalar("PRAGMA integrity_check"));
    }

    /// <summary>Counts events and checks each one: the child writes index i as the (i+1)-th event, so index == seq - 1 (review fix 9).</summary>
    private static long CountEventsCheckingIndex(IEventLog log)
    {
        long count = 0, seq = 0;
        while (true)
        {
            var page = log.ReadAfter(seq, 1000);
            if (page.Count == 0) return count;
            foreach (var e in page)
            {
                Assert.Equal(e.Seq - 1, Workloads.ReadField(e.Envelope.PayloadJson, "index"));
                Assert.Equal(seq + 1, e.Seq);
                seq = e.Seq;
                count++;
            }
        }
    }

    /// <summary>Start the harness, wait for READY plus 50..500 ms, SIGKILL it. Returns the last reported seq.</summary>
    private long RunAndKill(Random rng, string mode, string db, string batch, out string lastLine, string? extra = null)
    {
        var psi = new ProcessStartInfo(DotnetHost())
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(HarnessDll());
        psi.ArgumentList.Add(mode);
        psi.ArgumentList.Add(db);
        psi.ArgumentList.Add(batch);
        if (extra != null) psi.ArgumentList.Add(extra);

        long reported = 0;
        string last = "";
        var ready = new ManualResetEventSlim();
        var gate = new object();
        using var p = new Process { StartInfo = psi };
        var stderr = new System.Text.StringBuilder();
        p.OutputDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (gate)
            {
                last = e.Data;
                if (e.Data == "READY") ready.Set();
                var parts = e.Data.Split(' ');
                if (parts.Length >= 2 && (parts[0] == "COMMITTED" || parts[0] == "SNAPSHOT")) reported = long.Parse(parts[1], CultureInfo.InvariantCulture);
            }
        };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (gate) stderr.AppendLine(e.Data); };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        if (!ready.Wait(TimeSpan.FromSeconds(30)))
        {
            try { p.Kill(true); } catch (InvalidOperationException) { }
            throw new Xunit.Sdk.XunitException("harness did not become ready: " + stderr);
        }
        Thread.Sleep(rng.Next(50, 501));
        Assert.False(p.HasExited, "harness exited early: " + stderr);
        p.Kill(entireProcessTree: true);
        p.WaitForExit();
        lock (gate)
        {
            lastLine = last;
            return reported;
        }
    }

    /// <summary>The dotnet host running the tests (DOTNET_HOST_PATH, set by dotnet test), else "dotnet" from PATH (review fix 11).</summary>
    private static string DotnetHost()
    {
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        return !string.IsNullOrEmpty(host) && File.Exists(host) ? host : "dotnet";
    }

    private static string HarnessDll()
    {
        // core/artifacts/bin/SpatialLife.Infrastructure.Tests/<config>/ -> .../SpatialLife.StorageKillHarness/<config>/
        var testDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var path = Path.Combine(testDir.Parent!.Parent!.FullName, "SpatialLife.StorageKillHarness", testDir.Name, "SpatialLife.StorageKillHarness.dll");
        if (!File.Exists(path)) throw new FileNotFoundException("build the harness first", path);
        return path;
    }
}
