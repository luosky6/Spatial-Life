using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpatialLife.Abstractions.Config;
using SpatialLife.Infrastructure.Config;

namespace SpatialLife.Runtime.Tests;

/// <summary>Locations in the repository.</summary>
public static class Repo
{
    public static readonly string CoreDir = FindCoreDir();
    public static readonly string RootDir = Path.GetDirectoryName(CoreDir)!;
    public static string ConfigFixtures => Path.Combine(CoreDir, "tests", "fixtures", "config-invalid");

    private static string FindCoreDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "module-dependencies.json")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("core/module-dependencies.json not found");
    }
}

/// <summary>The repository's real config, with the local layer replaced by test text (or removed).</summary>
public sealed class RepoConfigSource : IConfigSource
{
    private readonly FileSystemConfigSource _inner = new(Repo.RootDir);
    private readonly ConfigDocument? _local;

    public RepoConfigSource(string? localYaml = null, string localName = "local.yaml")
    {
        _local = localYaml == null ? null : new ConfigDocument(localName, localYaml);
    }

    public IReadOnlyList<ConfigDocument> Defaults() => _inner.Defaults();
    public ConfigDocument? Profile(string name) => _inner.Profile(name);
    public ConfigDocument? Local() => _local;
    public string? Schema(string section) => _inner.Schema(section);
}

public static class Envelopes
{
    public const string Node = "01936f3c-7000-7000-8000-000000000001";

    public static SpatialLife.Abstractions.Events.EventEnvelope Make(
        SpatialLife.Abstractions.Ids.IIdGenerator ids, int n, string type = "test.counter_incremented") =>
        new(ids.NewId(), type, 1, new SpatialLife.Abstractions.Time.HlcTimestamp(1_700_000_000_000 + n, 0), Node,
            SpatialLife.Abstractions.Events.EventSource.Simulated, SpatialLife.Abstractions.Events.StateDomain.System,
            "{\"n\":" + n + "}");
}

/// <summary>Polls a condition while pumping, bounded by a generous cap (thread scheduling only; no time-based assertions).</summary>
public static class Spin
{
    /// <summary>Waits for an event with an upper bound so a broken test fails instead of hanging.</summary>
    public static void Wait(System.Threading.ManualResetEventSlim e)
    {
        if (!e.Wait(20_000)) throw new TimeoutException("event not signalled");
    }

    /// <summary>Waits for tasks without the blocking calls xUnit's analyzer forbids; rethrows the first failure.</summary>
    public static void Join(params System.Threading.Tasks.Task[] tasks)
    {
        Until(() => tasks.All(t => t.IsCompleted));
        foreach (var t in tasks) if (t.IsFaulted) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(t.Exception!.InnerException!).Throw();
    }

    public static void Until(Func<bool> condition, Action? step = null, int capMs = 20_000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            step?.Invoke();
            if (sw.ElapsedMilliseconds > capMs) throw new TimeoutException("condition not reached");
            System.Threading.Thread.Yield();
        }
    }
}

public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "spatiallife-s02-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
