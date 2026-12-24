using Hearth;
using System;
using System.Linq;
using System.Text.Json.Nodes;

static class WorldGenerationChecks
{
    static void Check(bool value, string reason) { if (!value) throw new Exception(reason); }

    static int LargestClearing(World world)
    {
        var squares = new int[World.Width + 1, World.Height + 1];
        int largest = 0;
        for (int x = 1; x <= World.Width; x++)
            for (int y = 1; y <= World.Height; y++)
            {
                if (!world.Open(new(x - 1, y - 1))) continue;
                squares[x, y] = 1 + Math.Min(squares[x - 1, y - 1], Math.Min(squares[x - 1, y], squares[x, y - 1]));
                largest = Math.Max(largest, squares[x, y]);
            }
        return largest;
    }

    public static void Run(Catalog data)
    {
        Check(World.Width == 88 && World.Height == 68, "doubled world dimensions");
        var seeds = new[] { 18, 51, 92, 93, 123, 231, 342, 555, 12345, 67890 };
        var worlds = seeds.Select(seed => World.Generate(data, seed)).ToArray();
        double density = worlds.Average(w => (double)w.Objects.Count(p => w.Natural(p.Key))) / (World.Width * World.Height);
        // Former ten-seed density was 13.87%; the new map targets half that.
        Check(density is >= .055 and <= .085, $"natural coverage {density:P1}");
        var starter = new Cell(22, 17);
        var guaranteed = new[] { new Cell(20, 17), new(24, 18), new(22, 13), new(17, 14), new(15, 14),
            new(16, 17), new(14, 18), new(15, 21), new(18, 20), new(26, 16) };
        foreach (var w in worlds)
        {
            Check(w.Open(starter) && w.Founder.Position == starter.Center, "starter location remains fixed and usable");
            Check(guaranteed.All(c => w.Natural(c) && w.Route(starter, c) != null), $"reachable materials seed {w.Seed}");
            Check(w.At(new(32, 17)) == "chest" && w.Route(starter, new(32, 17)) != null, "reachable starter cache");
            Check(LargestClearing(w) >= 16, $"large buildable clearing seed {w.Seed}");
            Check(w.Landscape.Any(p => p.Key.X >= 44 && p.Value is "forest" or "rocky") ||
                w.Landscape.Any(p => p.Key.Y >= 34 && p.Value is "forest" or "rocky"), "far landscape has resources");
        }
        Console.WriteLine($"PASS enlarged world with {density:P2} natural coverage and open clearings (10 seeds)");

        var map = worlds[2];
        var tree = new Cell(20, 17);
        var chest = new Cell(23, 16);
        var plan = new Cell(21, 16);
        Check(map.Gather(map.Founder, tree), "legacy resource depleted");
        map.Founder.Bag.Add("chest", 1);
        Check(map.Place(map.Founder, chest, "chest") && map.Plan(map.Founder, plan, "bench"), "legacy settlement state");
        map.Chests[chest].Add("wood", 3);
        var snapshot = JsonNode.Parse(map.Save())!.AsObject();
        var region = snapshot["Region"]!.AsObject();
        region.Remove("MapWidth");
        region.Remove("MapHeight");
        bool Old(Cell c) => c.X < World.LegacyWidth && c.Y < World.LegacyHeight;
        void Truncate(JsonArray array, string key)
        {
            for (int i = array.Count - 1; i >= 0; i--)
            {
                var cell = array[i]![key]!;
                if ((int)cell["X"]! >= World.LegacyWidth || (int)cell["Y"]! >= World.LegacyHeight) array.RemoveAt(i);
            }
        }
        Truncate(snapshot["Objects"]!.AsArray(), "Site");
        Truncate(region["Ground"]!.AsArray(), "Key");
        var migrated = World.Load(data, snapshot.ToJsonString());
        Check(map.Objects.Where(p => Old(p.Key)).OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y)
                .SequenceEqual(migrated.Objects.Where(p => Old(p.Key)).OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y)) &&
            map.Landscape.Where(p => Old(p.Key)).OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y)
                .SequenceEqual(migrated.Landscape.Where(p => Old(p.Key)).OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y)), "legacy tiles unchanged");
        Check(migrated.Plans.ContainsKey(plan) && migrated.Chests[chest]["wood"] == 3 && migrated.Depleted.ContainsKey(tree), "legacy plans, inventory and depleted resources preserved");
        Check(migrated.Objects.Any(p => !Old(p.Key) && migrated.Natural(p.Key)), "seeded expansion offers new resources");
        Check(migrated.Save() == World.Load(data, migrated.Save()).Save(), "expanded map round-trip");
        Console.WriteLine("PASS old map safely expands without replacing the settlement");
    }
}
