using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public partial class World
{
    // One authoritative object and its inventories are stored at the north-west
    // anchor. Unspecified sizes belong to legacy 1x1 structures and direct
    // terrain fixtures; only concrete placement creates a larger footprint.
    readonly Dictionary<Cell, (string Item, Cell Size, int Rotation)> objectFootprints = new();
    int maxFootprintSide;
    int MaxFootprintSide => maxFootprintSide > 0 ? maxFootprintSide :
        (maxFootprintSide = Data.Items.Values.Select(i => Math.Max(i.Width, i.Height)).DefaultIfEmpty(1).Max());

    public Cell FootprintSize(string id, int rotation = 0)
    {
        if (!Data.Items.TryGetValue(id, out var item)) return new(1, 1);
        return (rotation & 1) == 1 ? new(item.Height, item.Width) : new(item.Width, item.Height);
    }
    static bool Covers(Cell anchor, Cell size, Cell tile) =>
        tile.X >= anchor.X && tile.Y >= anchor.Y && tile.X < anchor.X + size.X && tile.Y < anchor.Y + size.Y;
    public static IEnumerable<Cell> FootprintTiles(Cell anchor, Cell size)
    {
        for (int y = 0; y < size.Y; y++) for (int x = 0; x < size.X; x++) yield return new(anchor.X + x, anchor.Y + y);
    }
    public IEnumerable<Cell> PlacementTiles(Cell anchor, string id, int rotation = 0) => FootprintTiles(anchor, FootprintSize(id, rotation));

    internal void RememberFootprint(Cell anchor, string id, Cell size, int rotation)
    {
        if (size == new Cell(1, 1)) objectFootprints.Remove(anchor);
        else objectFootprints[anchor] = (id, size, rotation & 3);
    }
    Cell AnchorSize(Cell anchor) =>
        objectFootprints.TryGetValue(anchor, out var info) && Objects.GetValueOrDefault(anchor) == info.Item ? info.Size : new(1, 1);
    public Cell AnchorAt(Cell tile)
    {
        if (Objects.ContainsKey(tile)) return tile;
        if (objectFootprints.Count == 0) return tile;
        for (int y = 0; y < MaxFootprintSide; y++) for (int x = 0; x < MaxFootprintSide; x++)
        {
            if (x + y == 0) continue;
            Cell candidate = new(tile.X - x, tile.Y - y);
            if (objectFootprints.ContainsKey(candidate) && Covers(candidate, AnchorSize(candidate), tile)) return candidate;
        }
        return tile;
    }
    public Cell ObjectSize(Cell tile) => AnchorSize(AnchorAt(tile));
    public int ObjectRotation(Cell tile)
    {
        var anchor = AnchorAt(tile);
        return objectFootprints.TryGetValue(anchor, out var info) && Objects.GetValueOrDefault(anchor) == info.Item ? info.Rotation : 0;
    }
    public IEnumerable<Cell> ObjectTiles(Cell tile)
    {
        var anchor = AnchorAt(tile);
        return FootprintTiles(anchor, AnchorSize(anchor));
    }
    public Cell PlanAnchorAt(Cell tile)
    {
        if (Plans.ContainsKey(tile)) return tile;
        if (Plans.Count == 0) return tile;
        for (int y = 0; y < MaxFootprintSide; y++) for (int x = 0; x < MaxFootprintSide; x++)
        {
            if (x + y == 0) continue;
            Cell candidate = new(tile.X - x, tile.Y - y);
            if (Plans.TryGetValue(candidate, out var plan) && Covers(candidate, plan.Size, tile)) return candidate;
        }
        return tile;
    }
    public Blueprint? PlanAt(Cell tile) => Plans.GetValueOrDefault(PlanAnchorAt(tile));
    public Cell PlanSize(Cell tile) => PlanAt(tile)?.Size ?? new(1, 1);
    public IEnumerable<Cell> PlanTiles(Cell tile)
    {
        var anchor = PlanAnchorAt(tile);
        return FootprintTiles(anchor, Plans.GetValueOrDefault(anchor)?.Size ?? new(1, 1));
    }
    public Cell ResolveSite(Cell tile) => PlanAt(tile) != null ? PlanAnchorAt(tile) : AnchorAt(tile);

    // If a floor blueprint sits beneath existing furniture, reserving either
    // operation protects both the plan and all occupied cells of the object.
    IEnumerable<Cell> SiteTiles(Cell tile)
    {
        var objectTiles = ObjectTiles(tile);
        return PlanAt(tile) == null ? objectTiles : PlanTiles(tile).Concat(objectTiles).Distinct();
    }
    public bool NearSite(Actor actor, Cell tile) => NearSite(actor, tile, 2.6f);
    public bool NearSite(Actor actor, Cell tile, float reach) => SiteTiles(tile).Any(c => Vector2.DistanceSquared(actor.Position, c.Center) <= reach * reach);
    bool NearPlan(Actor actor, Cell tile) => PlanTiles(tile).Any(actor.Near);
    public bool NearObject(Actor actor, Cell tile) => ObjectTiles(tile).Any(actor.Near);
    IEnumerable<Cell> ApproachTiles(Cell tile)
    {
        var occupied = SiteTiles(tile).ToHashSet();
        return occupied.SelectMany(c => c.Neighbors()).Where(c => !occupied.Contains(c)).Distinct();
    }
    bool ReserveSite(Cell tile)
    {
        var tiles = SiteTiles(tile).ToArray();
        if (tiles.Any(Locked.Contains)) return false;
        foreach (var c in tiles) Locked.Add(c);
        return true;
    }
    void ReleaseSite(Cell tile)
    {
        foreach (var c in SiteTiles(tile)) Locked.Remove(c);
    }
    bool SiteLocked(Cell tile) => SiteTiles(tile).Any(Locked.Contains);
}
