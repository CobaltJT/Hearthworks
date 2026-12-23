using System;
using System.Diagnostics;
using System.Linq;
using Hearth;

static class Benchmark
{
    public static void Run(Catalog data)
    {
        foreach (bool active in new[] { false, true }) Measure(data, active);
    }
    static void Measure(Catalog data, bool active)
    {
        Console.WriteLine(active ? "Society workload" : "Original workload");
        Console.WriteLine("NPC tick-ms p95-ms assign-ms nav-ms room-ms planner-ms allocated-MiB goals plans economy social projects rights");
        foreach (int n in new[] { 8, 10, 25, 50, 100 })
        {
            var w = World.Workload(data, n);
            if (active)
            {
                var counter = new Cell(22, 19);
                w.Market(w.Founder, counter, true);
                w.Chests[counter].Add("bread", 80);
                w.Price(w.Founder, counter, "bread", 1);
                w.Offer(w.Founder, new(21, 18), "Carpenter", 3, 2, true);
                foreach (var worker in w.Residents.Take(40)) w.TransferFunds(w.Founder, worker, 2);
            }
            for (int i = 0; i < 30; i++) w.Tick(1f / 30);
            if (active) foreach (var worker in w.Residents)
                {
                    worker.Mind.NextSocial = worker.Mind.NextProject = 1;
                    if (w.Wallet(worker).Balance > 0) worker.Hunger = Worker.MealThreshold;
                }
            var m = w.Metrics = new();
            var ticks = new double[300];
            long mem = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks.Length; i++)
            {
                long t = Stopwatch.GetTimestamp();
                w.Tick(1f / 30);
                ticks[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            if (n == 8) continue; // Exercise the new decision and transaction paths before collecting rows.
            double mb = (GC.GetAllocatedBytesForCurrentThread() - mem) / 1048576d;
            for (int i = 0; i < 10; i++) w.RebuildRooms();
            Console.WriteLine($"{n} {ticks.Average():F3} {ticks.Order().ElementAt(284):F3} {m.Assign.Milliseconds:F2} {m.Navigate.Milliseconds:F2} {m.Detect.Milliseconds / 10:F3} {m.Plan.Milliseconds:F2} {mb:F1} {m.Goals.Milliseconds:F3} {m.Plans.Milliseconds:F3} {m.Markets.Milliseconds:F3} {m.Social.Milliseconds:F3} {m.Projects.Milliseconds:F3} {m.Rights.Milliseconds:F3}");
        }
    }
}
