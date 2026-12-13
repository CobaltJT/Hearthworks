using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public record Room(int Id, HashSet<Cell> Cells, Dictionary<Cell, string> Contents)
{
    public int Size => Cells.Count;
    public bool Bedroom => Contents.ContainsValue("bed");
    public bool Workshop => Contents.ContainsValue("bench");
    public string Label => (Bedroom, Workshop) switch
    {
        (true, true) => "Bedroom + workshop",
        (true, false) => "Bedroom",
        (false, true) => "Workshop",
        _ => "Unassigned"
    };
}

public partial class Worker(Vector2 spawn) : Actor(spawn)
{
    public Cell? Bed;
}

public partial class World
{
    public List<Room> Rooms { get; private set; } = new();
    public HashSet<Cell> Beds = new();
    float arrival;

    partial void Changed()
    {
        Rooms = new RoomDetector(this).Detect();
        Beds.Clear();
        foreach (var room in Rooms)
            foreach (var (cell, id) in room.Contents)
                if (id == "bed") Beds.Add(cell);
        foreach (var worker in Residents)
            if (worker.Bed is Cell b && !Beds.Contains(b)) worker.Bed = null;
        if (Beds.Count <= Residents.Count) arrival = 0;
        UpdateOrders();
    }

    partial void UpdateOrders();
    partial void Work(float dt)
    {
        var vacant = new HashSet<Cell>(Beds);
        foreach (var w in Residents)
            if (w.Bed is Cell b) vacant.Remove(b);
        foreach (var w in Residents)
            if (w.Bed == null && vacant.Count > 0)
            {
                w.Bed = vacant.First();
                vacant.Remove(w.Bed.Value);
            }
        if (vacant.Count > 0 && (arrival += dt) >= Data.ArrivalSeconds)
        {
            var bed = vacant.First();
            // Arrive beside the bed, preferring a clear interior tile.
            var room = Rooms.First(r => r.Cells.Contains(bed));
            var spawn = room.Cells.Concat(bed.Neighbors()).Where(Open)
                .OrderBy(c => Vector2.DistanceSquared(c.Center, bed.Center)).Cast<Cell?>().FirstOrDefault();
            if (spawn.HasValue)
                Residents.Add(new(spawn.Value.Center) { Bed = bed });
            arrival = 0;
        }
        RunTasks(dt);
    }
    partial void RunTasks(float dt);
}

internal class RoomDetector(World world)
{
    bool Boundary(Cell c) => world.At(c) is string id && world.Data.Items.GetValueOrDefault(id)?.Layer == "boundary";

    public List<Room> Detect()
    {
        var rooms = new List<Room>();
        var seen = new HashSet<Cell>();
        for (int y = 0; y < World.Height; y++)
            for (int x = 0; x < World.Width; x++)
            {
                Cell first = new(x, y);
                if (Boundary(first) || !seen.Add(first)) continue;
                var cells = new HashSet<Cell>();
                var queue = new Queue<Cell>();
                queue.Enqueue(first);
                bool outside = false;
                while (queue.TryDequeue(out var c))
                {
                    cells.Add(c);
                    foreach (var n in c.Neighbors())
                    {
                        if (!World.Inside(n)) outside = true;
                        else if (!Boundary(n) && seen.Add(n)) queue.Enqueue(n);
                    }
                }
                if (outside) continue;
                var contents = cells.Where(world.Objects.ContainsKey).ToDictionary(c => c, c => world.Objects[c]);
                rooms.Add(new(y * World.Width + x, cells, contents));
            }
        return rooms;
    }
}
