using System;
using System.Globalization;
using SpatialLife.Infrastructure.Ids;
using SpatialLife.Infrastructure.Storage;
using SpatialLife.Infrastructure.Time;

namespace SpatialLife.StorageKillHarness
{
    /// <summary>
    /// Usage:
    ///   append   &lt;db&gt; &lt;batchSize&gt;                [full|normal]   loop forever, print COMMITTED &lt;seq&gt;
    ///   snapshot &lt;db&gt; &lt;batchSize&gt; &lt;snapshotBytes&gt; [full|normal]   loop forever, print SNAPSHOT &lt;atSeq&gt; &lt;value&gt;
    ///   bench    &lt;db&gt; &lt;count&gt; &lt;batchSize&gt;        [full|normal]   print BENCH ... and exit
    /// Prints READY once the store is open. Meant to be killed (SIGKILL) by the test.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length < 3)
            {
                Console.Error.WriteLine("usage: append <db> <batch> | snapshot <db> <batch> <bytes> | bench <db> <count> <batch> [full|normal]");
                return 2;
            }
            string mode = args[0];
            int argCount = mode == "append" ? 3 : 4;
            var sync = args.Length > argCount && args[argCount] == "normal" ? SqliteSynchronous.Normal : SqliteSynchronous.Full;
            var clock = new SystemClock();
            var ids = new Uuid7Generator(clock);
            var hlc = new HybridLogicalClock(clock, 60_000);
            var factory = new SqliteStorageFactory(new SqliteStorageOptions(args[1], sync, 5000, IntegrityCheckMode.Quick, 3), ids, clock);
            using (var storage = factory.Open())
            {
                if (storage.Events.MaxHlc.HasValue) hlc.Seed(storage.Events.MaxHlc.Value);
                Console.Out.WriteLine("READY");
                Console.Out.Flush();
                switch (mode)
                {
                    case "append":
                        Workloads.AppendLoop(storage, ids, hlc, Int(args[2]), Console.Out);
                        return 0;
                    case "snapshot":
                        Workloads.SnapshotLoop(storage, ids, hlc, Int(args[2]), Int(args[3]), Console.Out);
                        return 0;
                    case "bench":
                        Console.Out.WriteLine(Workloads.Benchmark(storage, ids, hlc, Int(args[2]), Int(args[3])));
                        return 0;
                    default:
                        Console.Error.WriteLine("unknown mode " + mode);
                        return 2;
                }
            }
        }

        private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);
    }
}
