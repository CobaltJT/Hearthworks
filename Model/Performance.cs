using System;
using System.Diagnostics;
using System.Numerics;

namespace Hearth;

public class Meter
{
    public double Milliseconds;
    public int Calls;
    public Sample Measure() => new(this);
    public readonly struct Sample(Meter meter) : IDisposable
    {
        readonly long start = Stopwatch.GetTimestamp();
        public void Dispose()
        {
            meter.Milliseconds += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            meter.Calls++;
        }
    }
}

public class Metrics
{
    public Meter Goals = new(), Plans = new(), Markets = new(), Social = new(), Projects = new(), Rights = new();
    public Meter Assign = new(), Navigate = new(), Plan = new(), Detect = new(), Tick = new();
}
public partial class World
{
    public Metrics Metrics = new();

    public static World Workload(Catalog data, int population)
    {
        var world = Generate(data, 231);
        foreach (var c in new[] { new Cell(21, 16), new Cell(23, 16), new Cell(22, 19) })
        {
            world.Founder.Bag.Add("chest", 1);
            world.Place(world.Founder, c, "chest");
            world.Chests[c].Add("wood", 10);
        }
        Cell bench = new(21, 18);
        world.Founder.Bag.Add("bench", 1); world.Place(world.Founder, bench, "bench");
        world.Configure(world.Founder, bench, data.Recipes[1], 50, true, true);
        world.Groves.Add(new(new(0, 0), new(Width - 1, Height - 1), "all"));
        for (int i = 0; i < population; i++) world.Residents.Add(new(world.Founder.Position));
        return world;
    }
    public void RebuildRooms() => Changed();
}
