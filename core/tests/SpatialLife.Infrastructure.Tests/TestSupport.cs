using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SpatialLife.Abstractions.Events;
using SpatialLife.Abstractions.Ids;
using SpatialLife.Abstractions.Time;
using SQLitePCL;

namespace SpatialLife.Infrastructure.Tests;

/// <summary>Locations in the repository and a per-test temporary directory.</summary>
public static class Repo
{
    public static readonly string CoreDir = FindCoreDir();
    public static readonly string RootDir = Path.GetDirectoryName(CoreDir)!;
    public static string EnvelopeFixtures => Path.Combine(RootDir, "schema", "events", "fixtures", "envelope");

    /// <summary>Where AC-07 writes C#-built envelopes for scripts/check_envelopes.py --generated.</summary>
    public static string GeneratedEnvelopes => Path.Combine(CoreDir, "artifacts", "envelope-samples");

    private static string FindCoreDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "module-dependencies.json")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("core/module-dependencies.json not found");
    }
}

public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "spatiallife-s01-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public static class Envelopes
{
    public const string Node = "01936f3c-7000-7000-8000-000000000001";

    public static EventEnvelope Counter(IIdGenerator ids, HlcTimestamp hlc, int n, StateDomain domain = StateDomain.System) =>
        new(ids.NewId(), "test.counter_incremented", 1, hlc, Node, EventSource.Simulated, domain, "{\"n\":" + n + "}",
            leaseEpoch: domain == StateDomain.Life ? 1 : null);

    public static List<EventEnvelope> Batch(IIdGenerator ids, ref long wallMs, int count, int startN = 1)
    {
        var list = new List<EventEnvelope>();
        for (int i = 0; i < count; i++) list.Add(Counter(ids, new HlcTimestamp(wallMs++, 0), startN + i));
        return list;
    }

    public static EventEnvelope With(EventEnvelope e, string? type = null, string? payload = null, StateDomain? domain = null,
        long? leaseEpoch = null, bool clearLease = false, Uuid7? id = null) =>
        new(id ?? e.Id, type ?? e.Type, e.SchemaVersion, e.Hlc, e.Node, e.Source, domain ?? e.Domain, payload ?? e.PayloadJson,
            clearLease ? null : leaseEpoch ?? e.LeaseEpoch, e.BranchId, e.CorrelationId);
}

/// <summary>Direct SQLite access that bypasses the store API (AC-11, AC-15, AC-16, kill tests).</summary>
public sealed class RawDb : IDisposable
{
    private static readonly object InitGate = new();
    private static bool _initialized;
    private readonly sqlite3 _db;

    public RawDb(string path)
    {
        lock (InitGate)
        {
            if (!_initialized) { raw.SetProvider(new SQLite3Provider_e_sqlite3()); _initialized = true; }
        }
        int rc = raw.sqlite3_open_v2(path, out _db, raw.SQLITE_OPEN_READWRITE, null);
        if (rc != raw.SQLITE_OK) throw new InvalidOperationException("open failed: " + rc);
        raw.sqlite3_busy_timeout(_db, 5000);
    }

    /// <summary>Returns the SQLite result code; does not throw.</summary>
    public int TryExec(string sql) => raw.sqlite3_exec(_db, sql);

    public void Exec(string sql)
    {
        int rc = TryExec(sql);
        if (rc != raw.SQLITE_OK) throw new InvalidOperationException(sql + " failed: " + raw.sqlite3_errmsg(_db).utf8_to_string());
    }

    public string Scalar(string sql)
    {
        raw.sqlite3_prepare_v2(_db, sql, out var stmt);
        using (stmt)
        {
            if (raw.sqlite3_step(stmt) != raw.SQLITE_ROW) return "";
            return raw.sqlite3_column_text(stmt, 0).utf8_to_string() ?? "";
        }
    }

    public long Long(string sql) => long.Parse(Scalar(sql));

    public void Dispose() => raw.sqlite3_close_v2(_db);
}

public static class Files
{
    /// <summary>Names of the files in a directory, sorted.</summary>
    public static string[] List(string dir) =>
        Directory.GetFiles(dir).Select(System.IO.Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray()!;

    public static string Sha256(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s));
    }
}
