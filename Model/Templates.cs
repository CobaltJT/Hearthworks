using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Layout(string Name, int Width, int Height, Dictionary<Cell, string> Parts, bool Building = true, Dictionary<Cell, int>? Rotations = null)
{
    public IEnumerable<Cell> Tiles()
    {
        for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) yield return new(x, y);
    }
    public static readonly string[] Names = { "bedroom", "luxury", "workshop", "bench", "saw", "mason", "stove", "kitchen", "inn", "storage", "garden", "farm", "shop" };
    public int RotationAt(Cell site) => Rotations?.GetValueOrDefault(site) ?? 0;
    public static Layout Create(string name, int turns = 0, Catalog? catalog = null)
    {
        int width = 6, height = 5;
        bool indoor = name is not ("garden" or "farm");
        Dictionary<Cell, string> parts = new();
        Dictionary<Cell, int> rotations = new();
        void Add(int x, int y, string id) => parts.Add(new(x, y), id);
        switch (name)
        {
            case "bedroom": width = 5; height = 4; Add(1, 1, "bed"); Add(3, 1, "chair"); break;
            case "luxury": Add(1, 1, "bed"); Add(2, 2, "rug"); Add(4, 1, "ornate"); Add(4, 2, "lamp"); Add(3, 1, "seat"); break;
            case "workshop": Add(1, 1, "bench"); Add(4, 1, "chest"); Add(3, 1, "rack"); break;
            case "bench":
            case "saw":
            case "mason":
            case "stove":
                Add(1, 1, name); Add(1, 3, "chest"); Add(4, 3, "chest");
                Add(name == "bench" ? 1 : 2, name == "bench" ? 2 : 1, "rack"); Add(3, 1, "kit"); Add(4, 1, name is "bench" or "saw" ? "jig" : "wheel"); break;
            case "kitchen": Add(1, 1, "stove"); Add(4, 1, "chest"); Add(3, 2, "table"); Add(4, 2, "chair"); break;
            case "inn": Add(2, 1, "counter"); Add(2, 2, "chair"); Add(4, 1, "barrel"); Add(4, 2, "chest"); break;
            case "storage": case "shop": Add(1, 1, "chest"); Add(4, 1, name == "shop" ? "table" : "chest"); break;
            case "garden": width = 5; height = 3; Add(0, 0, "tree"); Add(4, 0, "bush"); Add(1, 0, "planter"); Add(0, 2, "seat"); Add(4, 2, "hedge"); break;
            case "farm": width = 4; height = 3; break;
            case "dorm":
                width = 36; height = 26;
                for (int y = 1; y <= 24; y += 3) for (int x = 1; x <= 34; x++) if (x != 2) Add(x, y, "bed");
                break;
            default: throw new ArgumentException("Unknown template " + name);
        }
        if (indoor) for (int x = 0; x < width; x++) for (int y = 0; y < height; y++)
                    if (x == 0 || x == width - 1 || y == 0 || y == height - 1) Add(x, y, x == 2 && y == height - 1 ? "door" : "wall");
        if (turns is < 0 or > 3) throw new ArgumentException("Rotation must be 0..3");
        Cell Size(string id, int rotation)
        {
            var d = catalog?.Items.GetValueOrDefault(id);
            int w = d?.Width ?? (id == "bench" ? 2 : 1), h = d?.Height ?? (id == "bed" ? 2 : 1);
            return (rotation & 1) == 1 ? new(h, w) : new(w, h);
        }
        for (int i = 0; i < turns; i++)
        {
            Dictionary<Cell, string> rotated = new();
            Dictionary<Cell, int> updated = new();
            foreach (var (site, id) in parts)
            {
                int rotation = rotations.GetValueOrDefault(site);
                Cell size = Size(id, rotation);
                Cell anchor = new(height - site.Y - size.Y, site.X);
                rotated.Add(anchor, id);
                if (size.X != 1 || size.Y != 1) updated.Add(anchor, (rotation + 1) & 3);
            }
            parts = rotated;
            rotations = updated;
            (width, height) = (height, width);
        }
        return new(name, width, height, parts, indoor, rotations);
    }
}

public partial class World
{
    internal static Cell Offset(Cell anchor, Cell delta) => new(anchor.X + delta.X, anchor.Y + delta.Y);
    public bool FitsLayout(Layout layout, Cell anchor)
    {
        if (!layout.Tiles().Select(t => Offset(anchor, t)).All(c =>
            Inside(c) && At(c) == null && !Floors.Contains(c) && PlanAt(c) == null && !Fields.ContainsKey(c) &&
            !Locked.Contains(c) && Ground(c) != "water" && !Occupied(c))) return false;
        var used = new HashSet<Cell>();
        return layout.Parts.All(p => PlacementTiles(p.Key, p.Value, layout.RotationAt(p.Key)).All(tile =>
            tile.X >= 0 && tile.Y >= 0 && tile.X < layout.Width && tile.Y < layout.Height && used.Add(tile)));
    }

    internal void Stamp(Layout layout, Cell anchor, string crop = "wheat")
    {
        if (!FitsLayout(layout, anchor)) throw new ArgumentException($"Blocked {layout.Name} at {anchor.X},{anchor.Y}");
        if (!Data.Crops.ContainsKey(crop)) throw new ArgumentException("Unknown crop " + crop);
        foreach (var id in layout.Parts.Values) if (!Data.Items.ContainsKey(id) && !Data.Resources.ContainsKey(id)) throw new ArgumentException("Unknown object " + id);
        foreach (var tile in layout.Tiles())
        {
            var c = Offset(anchor, tile);
            if (layout.Building) Floors.Add(c);
            if (layout.Name == "farm")
            {
                Landscape[c] = Data.Crops[crop].Terrain;
                Designate(c, crop); Fields[c].Prepared = true;
            }
            if (!layout.Parts.TryGetValue(tile, out var id)) continue;
            Objects.Add(c, id);
            RememberFootprint(c, id, FootprintSize(id, layout.RotationAt(tile)), layout.RotationAt(tile));
            if (IsStation(id)) Stations.Add(c, new());
            if (id == "chest")
            {
                Chests.Add(c, new(100)); Policies.Add(c, new());
                if (layout.Name == "inn") Chests[c].Add("meal", 12);
                if (layout.Name == "shop")
                {
                    Shops[c] = new(); Shops[c].Prices["bread"] = 2; Chests[c].Add("bread", 20);
                }
            }
        }
        if (layout.Name == "garden") Gardens.Add(new(anchor, Offset(anchor, new(layout.Width - 1, layout.Height - 1))));
        Changed(); EvaluateTown();
    }
}
