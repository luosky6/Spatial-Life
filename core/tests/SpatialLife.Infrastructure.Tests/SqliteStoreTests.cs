using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SpatialLife.Abstractions.Storage;
using SpatialLife.Infrastructure.Storage;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>SQLite-only behaviour: triggers, schema version and migrations, corruption, locking.</summary>
public class SqliteStoreTests : IDisposable
{
    private readonly ManualClock _clock = new(1_734_500_000_000);
    private readonly DeterministicIdGenerator _ids;
    private readonly TempDir _dir = new();
    private readonly string _db;

    public SqliteStoreTests()
    {
        _ids = new DeterministicIdGenerator(21, _clock);
        _db = _dir.File("store.db");
    }

    public void Dispose() => _dir.Dispose();

    private SqliteStorageFactory Factory(IStorageMigration[]? migrations = null, int busyMs = 5000, IntegrityCheckMode check = IntegrityCheckMode.Quick) =>
        new(new SqliteStorageOptions(_db, SqliteSynchronous.Full, busyMs, check, 3), _ids, _clock, migrations);

    private void CreateWithEvents(int count)
    {
        long wall = _clock.UtcNowMs;
        using var s = Factory().Open();
        for (int done = 0; done < count; done += 50)
            s.Events.Append(Envelopes.Batch(_ids, ref wall, Math.Min(50, count - done), done));
    }

    // Review fix 7 (AGENTS.md rule 6): every storage option comes from config; no hidden defaults.
    [Fact]
    public void StorageOptionsHaveNoDefaultValues()
    {
        var parameters = typeof(SqliteStorageOptions).GetConstructors().Single().GetParameters();
        Assert.All(parameters, p => Assert.False(p.HasDefaultValue, p.Name + " has a default value"));
    }

    // S01-AC-11
    [Fact]
    public void Ac11_DirectUpdateAndDeleteOnEventsFail()
    {
        CreateWithEvents(5);
        using (var raw = new RawDb(_db))
        {
            Assert.NotEqual(0, raw.TryExec("UPDATE events SET type = 'x.y' WHERE seq = 1"));
            Assert.NotEqual(0, raw.TryExec("DELETE FROM events WHERE seq = 2"));
            Assert.NotEqual(0, raw.TryExec("DELETE FROM events"));
            // REPLACE deletes the old row without firing DELETE triggers (review fix 3).
            string id1 = raw.Scalar("SELECT id FROM events WHERE seq = 1");
            Assert.NotEqual(0, raw.TryExec("INSERT OR REPLACE INTO events (seq, id, type, schema_version, hlc_wall_ms, hlc_counter, node, source, domain, payload) " +
                "SELECT seq, id, 'x.y', schema_version, hlc_wall_ms, hlc_counter, node, source, domain, '{}' FROM events WHERE seq = 1"));
            Assert.NotEqual(0, raw.TryExec("REPLACE INTO events (id, type, schema_version, hlc_wall_ms, hlc_counter, node, source, domain, payload) " +
                $"VALUES ('{id1}', 'x.y', 1, 0, 0, 'n', 'observed', 'system', '{{}}')"));
            Assert.NotEqual(0, raw.TryExec("REPLACE INTO events (seq, id, type, schema_version, hlc_wall_ms, hlc_counter, node, source, domain, payload) " +
                "VALUES (2, '01936f3c-7a10-7c3e-9a4b-1f2e3d4c5b6a', 'x.y', 1, 0, 0, 'n', 'observed', 'system', '{}')"));
            Assert.NotEqual(0, raw.TryExec("UPDATE OR REPLACE events SET seq = 1 WHERE seq = 3"));
            Assert.Equal(5, raw.Long("SELECT count(*) FROM events"));
            Assert.Equal("test.counter_incremented", raw.Scalar("SELECT type FROM events WHERE seq = 1"));
            Assert.Equal(id1, raw.Scalar("SELECT id FROM events WHERE seq = 1"));
            Assert.Equal("5", raw.Scalar("SELECT max(seq) FROM events"));
        }
        using var s = Factory().Open();
        Assert.Equal(5, s.Events.LastSeq);
    }

    // S01-AC-15: new file
    [Fact]
    public void Ac15_NewFileGetsVersion1AndNodeId()
    {
        Assert.False(File.Exists(_db));
        using var s = Factory().Open();
        Assert.Equal(1, s.Info.SchemaVersion);
        Assert.True(s.Info.NodeId.IsValid);
        Assert.Equal(_clock.UtcNowMs, s.Info.CreatedAtMs);
    }

    // S01-AC-15: version 1 reopens with the same node id
    [Fact]
    public void Ac15_Version1ReopensWithSameNodeId()
    {
        StorageInfo first;
        using (var s = Factory().Open()) first = s.Info;
        using (var raw = new RawDb(_db)) Assert.Equal(1, raw.Long("PRAGMA user_version"));
        using (var s = Factory().Open())
        {
            Assert.Equal(1, s.Info.SchemaVersion);
            Assert.Equal(first.NodeId, s.Info.NodeId);
        }
    }

    // S01-AC-15: newer version is refused and the file is untouched
    [Fact]
    public void Ac15_NewerVersionIsRefusedWithoutTouchingFile()
    {
        CreateWithEvents(10);
        using (var raw = new RawDb(_db)) raw.Exec("PRAGMA user_version = 9");
        var before = Files.Sha256(_db);
        var filesBefore = Files.List(_dir.Path);
        var ex = Assert.Throws<StorageVersionTooNewException>(() => Factory().Open());
        Assert.Equal(9, ex.FileVersion);
        Assert.Equal(1, ex.SupportedVersion);
        Assert.Equal(before, Files.Sha256(_db));
        Assert.Equal(filesBefore, Files.List(_dir.Path)); // no -wal / -shm left behind (review fix 2)
    }

    // S01-AC-15 / review fix 2: the immutable pre-check works for paths with spaces, '#', '%' and non-ASCII.
    [Fact]
    public void Ac15_RefusedOpenLeavesNoFilesForUnusualPaths()
    {
        var dir = Path.Combine(_dir.Path, "a b#c%20 存档");
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "x y.db");
        using (new SqliteStorageFactory(new SqliteStorageOptions(db, SqliteSynchronous.Full, 5000, IntegrityCheckMode.Quick, 3), _ids, _clock).Open()) { }
        using (var raw = new RawDb(db)) raw.Exec("PRAGMA user_version = 5");
        var filesBefore = Files.List(dir);
        Assert.Throws<StorageVersionTooNewException>(() =>
            new SqliteStorageFactory(new SqliteStorageOptions(db, SqliteSynchronous.Full, 5000, IntegrityCheckMode.Quick, 3), _ids, _clock).Open());
        Assert.Equal(filesBefore, Files.List(dir));
    }

    // S01-AC-15: registered migration 1 -> 2 runs
    [Fact]
    public void Ac15_MigrationRaisesVersion()
    {
        CreateWithEvents(3);
        var factory = Factory(new IStorageMigration[] { new TestMigration(1, "CREATE TABLE extra (x INTEGER)") });
        Assert.Equal(2, factory.SupportedSchemaVersion);
        using (var s = factory.Open())
        {
            Assert.Equal(2, s.Info.SchemaVersion);
            Assert.Equal(3, s.Events.LastSeq);
        }
        using var raw = new RawDb(_db);
        Assert.Equal(2, raw.Long("PRAGMA user_version"));
        Assert.Equal(1, raw.Long("SELECT count(*) FROM sqlite_master WHERE name = 'extra'"));
    }

    // S01-AC-15: failing migration rolls back
    [Fact]
    public void Ac15_FailingMigrationRollsBack()
    {
        CreateWithEvents(3);
        var factory = Factory(new IStorageMigration[] { new TestMigration(1, "CREATE TABLE extra (x INTEGER)", fail: true) });
        var ex = Assert.Throws<StorageMigrationException>(() => factory.Open());
        Assert.Equal(1, ex.FromVersion);
        using (var raw = new RawDb(_db))
        {
            Assert.Equal(1, raw.Long("PRAGMA user_version"));
            Assert.Equal(0, raw.Long("SELECT count(*) FROM sqlite_master WHERE name = 'extra'"));
        }
        using var s = Factory().Open();
        Assert.Equal(1, s.Info.SchemaVersion);
        Assert.Equal(3, s.Events.LastSeq);
    }

    // S01-AC-16
    [Theory]
    [InlineData("header")]
    [InlineData("truncated")]
    [InlineData("garbage")]
    public void Ac16_CorruptedFileIsRefusedWithoutTouchingIt(string damage)
    {
        CreateWithEvents(400);
        byte[] bytes = File.ReadAllBytes(_db);
        Assert.True(bytes.Length > 8 * 4096, "test store should span many pages");
        switch (damage)
        {
            case "header":
                for (int i = 0; i < 16; i++) bytes[i] = 0xAB;
                break;
            case "truncated":
                Array.Resize(ref bytes, bytes.Length / 2);
                break;
            case "garbage":
                new Random(5).NextBytes(bytes);
                break;
        }
        File.WriteAllBytes(_db, bytes);
        var before = Files.Sha256(_db);
        var filesBefore = Files.List(_dir.Path);
        Assert.Throws<StorageCorruptedException>(() => Factory().Open());
        Assert.Equal(before, Files.Sha256(_db));
        Assert.Equal(filesBefore, Files.List(_dir.Path)); // no -wal / -shm left behind (review fix 2)
    }

    // S01-AC-16 / review fix 6: an empty main file with a non-empty -wal is damage, not a new store.
    [Fact]
    public void Ac16_EmptyMainFileWithWalIsRefused()
    {
        File.WriteAllBytes(_db, Array.Empty<byte>());
        var wal = new byte[8192];
        new Random(6).NextBytes(wal);
        File.WriteAllBytes(_db + "-wal", wal);
        var filesBefore = Files.List(_dir.Path);
        var walBefore = Files.Sha256(_db + "-wal");
        Assert.Throws<StorageCorruptedException>(() => Factory().Open());
        Assert.Equal(0, new FileInfo(_db).Length);
        Assert.Equal(walBefore, Files.Sha256(_db + "-wal"));
        Assert.Equal(filesBefore, Files.List(_dir.Path));
    }

    // An empty main file without a -wal is still a new store.
    [Fact]
    public void EmptyMainFileWithoutWalBecomesNewStore()
    {
        File.WriteAllBytes(_db, Array.Empty<byte>());
        using var s = Factory().Open();
        Assert.Equal(1, s.Info.SchemaVersion);
    }

    // Review fix 5: an unreadable file is an I/O error, not corruption. (Unix permissions; skipped on Windows.)
    [Fact]
    public void UnreadableFileIsAnIoErrorNotCorruption()
    {
        if (OperatingSystem.IsWindows()) return;
        CreateWithEvents(3);
        var before = Files.Sha256(_db);
        File.SetUnixFileMode(_db, UnixFileMode.None);
        try
        {
            if (CanRead(_db)) return; // running as root: permissions are not enforced
            Assert.Throws<StorageIOException>(() => Factory().Open());
        }
        finally
        {
            File.SetUnixFileMode(_db, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        Assert.Equal(before, Files.Sha256(_db));
    }

    private static bool CanRead(string path)
    {
        try { using (File.OpenRead(path)) return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // Spec §7: a store locked by another connection fails with a typed error after busy_timeout_ms.
    [Fact]
    public void LockedStoreThrowsBusyAfterTimeout()
    {
        CreateWithEvents(1);
        using var s = Factory(busyMs: 200).Open();
        using var raw = new RawDb(_db);
        raw.Exec("BEGIN EXCLUSIVE");
        long wall = _clock.UtcNowMs + 1000;
        var sw = Stopwatch.StartNew();
        Assert.Throws<StorageBusyException>(() => s.Events.Append(Envelopes.Batch(_ids, ref wall, 1)));
        Assert.InRange(sw.ElapsedMilliseconds, 150, 5000);
        raw.Exec("ROLLBACK");
        Assert.Single(s.Events.Append(Envelopes.Batch(_ids, ref wall, 1)).Outcomes);
    }

    private sealed class TestMigration : IStorageMigration
    {
        private readonly string _sql;
        private readonly bool _fail;

        public TestMigration(int from, string sql, bool fail = false)
        {
            FromVersion = from;
            _sql = sql;
            _fail = fail;
        }

        public int FromVersion { get; }

        public void Apply(IStorageMigrationContext context)
        {
            context.Execute(_sql);
            if (_fail) throw new InvalidOperationException("test migration failure");
        }
    }
}
