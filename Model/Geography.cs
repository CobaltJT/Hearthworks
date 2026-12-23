using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public record Resource(string Item, int Count, float Regrow, string? Tool, float Seconds = 1);
public record ReturnSite(string Id, float Due);
public record Grove(Cell A, Cell B, string Kind, bool Enabled = true, int Preserve = 0)
{
    public bool Contains(Cell c) => c.X >= Math.Min(A.X, B.X) && c.X <= Math.Max(A.X, B.X)
        && c.Y >= Math.Min(A.Y, B.Y) && c.Y <= Math.Max(A.Y, B.Y);
}
public partial class World
{
    public int? Seed;
    public Dictionary<Cell, string> Landscape = new();
    public Dictionary<Cell, ReturnSite> Depleted = new();
    public List<Grove> Groves = new();
    public string Ground(Cell c) => Landscape.GetValueOrDefault(c, "grass");
    public bool Natural(Cell c) => At(c) is string id && Data.Resources.ContainsKey(id);
    internal float GatherSpeed(Actor a, string item) =>
        Speed(a, Role.Gather) + (item == "stone" ? Bonus(a, "mining") : item == "wood" ? Bonus(a, "logging") : 0);
    public float Hour => (Elapsed / Data.Rules.DaySeconds * 24 + 8) % 24;

    public static World Generate(Catalog data, int seed)
    {
        var world = new World(data) { Seed = seed };
        world.Objects.Clear();
        var random = new Random(seed);
        // Keep a connected meadow around spawn. Water occurs in isolated ponds.
        foreach (var type in new[] { "forest", "forest", "rocky", "soil", "water" })
            for (int i = 0; i < 5; i++)
            {
                int x = random.Next(2, Width - 2), y = random.Next(2, Height - 2);
                int radius = type == "water" ? 2 : random.Next(3, 6);
                for (int dx = -radius; dx <= radius; dx++)
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        Cell c = new(x + dx, y + dy);
                        if (Inside(c) && dx * dx + dy * dy <= radius * radius && Vector2.Distance(c.Center, world.Player.Position) > 6)
                            world.Landscape[c] = type;
                    }
            }
        foreach (var (c, ground) in world.Landscape)
        {
            double r = random.NextDouble();
            string? id = ground switch
            {
                "forest" when r < .06 => "oak",
                "forest" when r < .34 => "tree",
                "forest" when r < .44 => "bush",
                "rocky" when r < .05 => "vein",
                "rocky" when r < .36 => "rock",
                "soil" when r < .1 => "bush",
                _ => null
            };
            if (id != null) world.Objects[c] = id;
        }
        world.Landscape[new(17, 14)] = "forest";
        world.Landscape[new(26, 16)] = "rocky";
        world.Objects[new(20, 17)] = "tree";
        world.Objects[new(24, 18)] = "rock";
        world.Objects[new(22, 13)] = "bush";
        for (int x = 19; x <= 21; x++) for (int y = 13; y <= 15; y++) world.Landscape[new(x, y)] = "soil";
        for (int i = 0; i < 6; i++) world.Objects[new(17, 14 + i)] = i == 0 ? "oak" : "tree";
        world.Objects[new(26, 16)] = "vein";
        Cell cache = new(32, 17);
        for (int x = 27; x <= 33; x++)
        {
            var c = new Cell(x, 17); world.Landscape.Remove(c); world.Objects.Remove(c);
        }
        world.Objects[cache] = "chest"; world.Chests[cache] = new(100); world.Policies[cache] = new();
        world.Chests[cache].Add("hammer", 1); world.Chests[cache].Add("cloth", 3);
        world.Unclaimed.Add(cache);
        world.Changed();
        return world;
    }

    void Regenerate()
    {
        foreach (var (c, site) in Depleted.ToArray())
        {
            if (site.Due > Elapsed || At(c) != null || Floors.Contains(c) || Plans.ContainsKey(c) || Fields.ContainsKey(c) ||
                Locked.Contains(c) || Touches(Player.Position, c) || Residents.Concat(Visitors).Any(w => Touches(w.Position, c))) continue;
            dirtyPaths = true;
            Objects[c] = site.Id; Depleted.Remove(c);
            foreach (var room in Rooms.Where(r => r.Cells.Contains(c))) room.Contents[c] = site.Id;
        }
    }
    IEnumerable<Cell> HarvestSites()
    {
        Gathering.RemoveWhere(c => !Natural(c));
        foreach (var c in Gathering) yield return c;
        foreach (var area in Groves.Where(g => g.Enabled))
            foreach (var pair in Objects.Where(p => area.Contains(p.Key) && Natural(p.Key) &&
                (area.Kind == "all" || area.Kind == p.Value)).Skip(area.Preserve))
                yield return pair.Key;
    }
}
