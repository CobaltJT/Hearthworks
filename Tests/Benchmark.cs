using System;
using System.Diagnostics;
using System.Linq;
using Hearth;

static class Benchmark
{
    public static void Run(Catalog data)
    {
        Console.WriteLine("NPC tick-ms p95-ms assign-ms nav-ms room-ms planner-ms allocated-MiB");
        foreach (int n in new[] { 10, 25, 50, 100 })
        {
            var w = World.Workload(data, n);
            for (int i = 0; i < 30; i++) w.Tick(1f / 30);
            var m = w.Metrics = new();
            var ticks = new double[300];
            long mem = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks.Length; i++)
            {
                long t = Stopwatch.GetTimestamp();
                w.Tick(1f / 30);
                ticks[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            double mb = (GC.GetAllocatedBytesForCurrentThread() - mem) / 1048576d;
            for (int i = 0; i < 10; i++) w.RebuildRooms();
            Console.WriteLine($"{n} {ticks.Average():F3} {ticks.Order().ElementAt(284):F3} {m.Assign.Milliseconds:F2} {m.Navigate.Milliseconds:F2} {m.Detect.Milliseconds / 10:F3} {m.Plan.Milliseconds:F2} {mb:F1}");
        }
    }
}
