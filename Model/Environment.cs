using System;
using System.Collections.Generic;
using System.Linq;
namespace Hearth;

public record Garden(Cell A, Cell B)
{
    public IEnumerable<Cell> Tiles()
    {
        for (int x = Math.Min(A.X, B.X); x <= Math.Max(A.X, B.X); x++)
            for (int y = Math.Min(A.Y, B.Y); y <= Math.Max(A.Y, B.Y); y++) yield return new(x, y);
    }
}
public record Furnishing(Dictionary<string, int> Materials, int Total, int Value, int Comfort, int Decor, string[] Equipment);
public partial class World
{
    public List<Garden> Gardens = new();
    public Dictionary<Cell, int> Green = new();
    public Dictionary<Room, Furnishing> Furniture = new();
    readonly Dictionary<int, int> housingScores = new();
    readonly Dictionary<Cell, Room> interiors = new();
    readonly Dictionary<Cell, int> levels = new();
    public Furnishing Inspect(Room room)
    {
        var all = room.Contents.Values.Where(id => Data.Items.GetValueOrDefault(id)?.Material != null).ToArray();
        var types = all.Distinct().Select(id => Data.Items[id]).ToArray();
        return new(all.GroupBy(id => Data.Items[id].Material!).ToDictionary(g => g.Key, g => g.Count()),
            all.Sum(id => Data.Items[id].Value), types.Sum(i => i.Value), types.Sum(i => i.Comfort), types.Sum(i => i.Decor),
            all.Distinct().Where(id => Data.Items[id].Supports != null).ToArray());
    }
    public int Specialization(Cell c)
    {
        if (!interiors.TryGetValue(c, out var room) || At(c) is not string station) return 0;
        int points = Furniture[room].Equipment.Sum(id => Data.Items[id].Supports!.GetValueOrDefault(station));
        return Data.Culture.Levels.Count(n => n <= points) - 1;
    }
    public int Level(Cell c) => levels.GetValueOrDefault(AnchorAt(c));
    public float Boost(Cell c) => 1 + .15f * Level(c);
    public bool Ready(Cell c, Recipe r) => Level(c) >= r.Level && (r.Tool == null ||
        interiors.TryGetValue(c, out var room) && Furniture[room].Equipment.Contains(r.Tool));
    void Survey()
    {
        housingScores.Clear(); Furniture.Clear(); interiors.Clear(); levels.Clear();
        foreach (var room in Rooms)
        {
            Furniture[room] = Inspect(room);
            housingScores[room.Id] = Evaluate(room).Value;
            foreach (var c in room.Cells) interiors[c] = room;
        }
        foreach (var site in Stations.Keys) levels[site] = Specialization(site);
        LandscapeReview();
    }
    int Leaves(Cell c) => At(c) is string id ? id is "tree" or "bush" or "oak" ? 2 : Data.Items.GetValueOrDefault(id)?.Nature ?? 0 : 0;
    public int GardenScore(Garden area)
    {
        var outside = area.Tiles().Where(c => Inside(c) && !interiors.ContainsKey(c) && Ground(c) != "water" &&
            (At(c) == null || Data.Items.GetValueOrDefault(At(c)!)?.Layer != "boundary")).ToArray();
        int open = outside.Count(Open);
        if (open < Data.Culture.GardenOpen || outside.Length < Data.Culture.GardenArea) return 0;
        var plants = outside.Where(c => Leaves(c) > 0).ToArray();
        if (plants.Length < Data.Culture.GardenPlants) return 0;
        return Math.Min(100, Math.Min(25, open * 4) + Math.Min(35, plants.Length * 80 / outside.Length)
            + Math.Min(30, plants.Select(At).Distinct().Count() * 10) + Math.Min(10, outside.Sum(c => Data.Items.GetValueOrDefault(At(c) ?? "")?.Decor ?? 0)));
    }
    public void LandscapeReview()
    {
        Green.Clear();
        foreach (var garden in Gardens)
        {
            int score = GardenScore(garden);
            if (score > 0) foreach (var c in garden.Tiles().Where(c => Open(c) && !interiors.ContainsKey(c)))
                    Green[c] = Math.Max(score, Green.GetValueOrDefault(c));
        }
    }
    public (int Nature, int Garden) Surroundings(Cell center)
    {
        int radius = Data.Culture.Radius, nature = 0, garden = 0;
        for (int x = -radius; x <= radius; x++) for (int y = -radius; y <= radius; y++)
            {
                if (x * x + y * y > radius * radius) continue;
                Cell c = new(center.X + x, center.Y + y);
                if (Stations.ContainsKey(c)) nature -= 4;
                if (!interiors.ContainsKey(c)) nature += Leaves(c) * 2;
                if (Green.TryGetValue(c, out int score) && score > garden && Accessible(c, center)) garden = score;
            }
        return (Math.Clamp(nature + garden / 2, 0, 100), garden);
    }
}
