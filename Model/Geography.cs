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
        world.ScatterTerrain(seed);
        // A compact, guaranteed starter ring while leaving the building
        // clearing and paths between food, wood, stone and soil open.
        // The small starter grove is spaced out, rather than a solid row.
        Cell[] grove = { new(17, 14), new(15, 14), new(16, 17), new(14, 18), new(15, 21), new(18, 20) };
        for (int x = 14; x <= 18; x++)
            for (int y = 13; y <= 21; y++)
                if (Math.Abs(x - 16) + Math.Abs(y - 17) <= 5 && Vector2.DistanceSquared(new Cell(x, y).Center, Starter.Center) <= 64)
                    world.Landscape[new(x, y)] = "forest";
        foreach (var c in grove)
        {
            world.Landscape[c] = "forest";
            world.Objects[c] = c == grove[0] ? "oak" : "tree";
        }
        world.Landscape[new(26, 16)] = "rocky";
        world.Objects[new(20, 17)] = "tree";
        world.Objects[new(24, 18)] = "rock";
        world.Objects[new(22, 13)] = "bush";
        for (int x = 19; x <= 21; x++) for (int y = 13; y <= 15; y++) world.Landscape[new(x, y)] = "soil";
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

    void ScatterTerrain(int seed)
    {
        var random = new Random(seed);

        // A handful of larger, irregular groves and rocky outcrops, rather
        // than uniformly scattered deposits. Most land is deliberately empty.
        void Patch(string type, int copies, int minRadius, int maxRadius)
        {
            for (int i = 0; i < copies; i++)
            {
                int x = random.Next(3, Width - 3), y = random.Next(3, Height - 3);
                int rx = random.Next(minRadius, maxRadius + 1), ry = random.Next(minRadius, maxRadius + 1);
                float phase = random.NextSingle() * MathF.Tau;
                for (int dx = -rx - 2; dx <= rx + 2; dx++)
                    for (int dy = -ry - 2; dy <= ry + 2; dy++)
                    {
                        Cell c = new(x + dx, y + dy);
                        if (!Inside(c) || Vector2.DistanceSquared(c.Center, Starter.Center) <= 64) continue;
                        float fx = (float)dx / rx, fy = (float)dy / ry;
                        float angle = MathF.Atan2(fy, fx);
                        float edge = 1 + .16f * MathF.Sin(3 * angle + phase) + .09f * MathF.Cos(5 * angle - phase);
                        if (fx * fx + fy * fy <= edge * edge) Landscape[c] = type;
                    }
            }
        }
        Patch("forest", 5, 6, 9);
        Patch("rocky", 3, 5, 8);
        Patch("soil", 4, 5, 7);
        Patch("water", 4, 3, 4);
        foreach (var (c, ground) in Landscape)
        {
            double r = random.NextDouble() / .93; // retain patch mix, slightly lower occupancy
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
            if (id != null) Objects[c] = id;
        }
    }

    // Older maps used the top-left 44×34 region. Never regenerate it.
    // Seeded natural worlds get new terrain only beyond the old boundary;
    // a flat test/lab world stays flat. Explicit water bounds stay closed.
    void ExtendTerrain(int oldWidth, int oldHeight)
    {
        if (oldWidth == Width && oldHeight == Height) return;
        int? edgeX = Enumerable.Range(0, oldWidth)
            .Where(x => Enumerable.Range(0, oldHeight).All(y => Ground(new(x, y)) == "water"))
            .Cast<int?>().FirstOrDefault();
        int? edgeY = Enumerable.Range(0, oldHeight)
            .Where(y => Enumerable.Range(0, oldWidth).All(x => Ground(new(x, y)) == "water"))
            .Cast<int?>().FirstOrDefault();
        if (Seed is int seed && Landscape.Values.Contains("forest") && Landscape.Values.Contains("rocky"))
        {
            var extension = new World(Data);
            extension.Objects.Clear();
            extension.ScatterTerrain(seed);
            bool NewCell(Cell c) => (c.X >= oldWidth || c.Y >= oldHeight) &&
                !(edgeX is int x && c.X >= x) && !(edgeY is int y && c.Y >= y) &&
                At(c) == null && !Floors.Contains(c) && PlanAt(c) == null && !Fields.ContainsKey(c) && !Depleted.ContainsKey(c);
            foreach (var (c, ground) in extension.Landscape)
                if (NewCell(c)) Landscape.TryAdd(c, ground);
            foreach (var (c, id) in extension.Objects)
                if (NewCell(c) && Ground(c) != "water") Objects.TryAdd(c, id);
        }
        if (edgeX != null || edgeY != null)
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if ((x >= oldWidth || y >= oldHeight) && (edgeX is int bx && x >= bx || edgeY is int by && y >= by))
                        Landscape[new(x, y)] = "water";
    }

    void Regenerate()
    {
        foreach (var (c, site) in Depleted.ToArray())
        {
            if (site.Due > Elapsed || At(c) != null || Floors.Contains(c) || PlanAt(c) != null || Fields.ContainsKey(c) ||
                Locked.Contains(c) || Occupied(c)) continue;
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
