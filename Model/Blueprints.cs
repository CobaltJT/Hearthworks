using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Blueprint(string id, IReadOnlyDictionary<string, int> cost, Cell size, int rotation = 0)
{
    public string Item => id;
    public Cell Size => size;
    public int Rotation => rotation;
    public Inventory Materials = new(cost.Values.Sum());
    public bool Ready => cost.All(p => Materials[p.Key] >= p.Value);
    public IEnumerable<KeyValuePair<string, int>> Missing =>
        cost.Where(p => Materials[p.Key] < p.Value).Select(p => new KeyValuePair<string, int>(p.Key, p.Value - Materials[p.Key]));
}
public partial class World
{
    public Dictionary<Cell, Blueprint> Plans = new();

    // Structure definitions and inventory goods share the catalog. For built-in
    // structures the bill of materials replaces a packaged object.
    public IReadOnlyDictionary<string, int> BuildCost(string id) =>
        Data.Items[id].BuildMaterials ?? new Dictionary<string, int> { [id] = 1 };
    public float BuildSeconds(string id) => Data.Items[id].BuildSeconds;
    Blueprint NewPlan(string id, int rotation = 0, Cell? size = null) =>
        new(id, BuildCost(id), size ?? FootprintSize(id, rotation), rotation & 3);

    public bool CanPlan(Actor actor, Cell c, string id, int rotation = 0)
    {
        if (!IsControlled(actor) || !Data.Items.TryGetValue(id, out var item) || item.Layer == null) return false;
        return PlacementTiles(c, id, rotation).All(tile =>
            Inside(tile) && May(actor, tile, Permit.Modify) && Ground(tile) != "water" && !Fields.ContainsKey(tile) &&
            !Locked.Contains(tile) && PlanAt(tile) == null &&
            (item.Layer == "floor" ? !Floors.Contains(tile) && !Natural(tile) : At(tile) == null));
    }
    public bool Plan(Actor actor, Cell c, string id, int rotation = 0) =>
        CanPlan(actor, c, id, rotation) && Plans.TryAdd(c, NewPlan(id, rotation));

    // Material delivery for legacy/manual clients; the founder no longer needs
    // this extra step before starting construction.
    public bool Supply(Actor actor, Cell c)
    {
        c = PlanAnchorAt(c);
        if (!IsControlled(actor) || !NearPlan(actor, c) || SiteLocked(c) || !Plans.TryGetValue(c, out var p) || !PlanTiles(c).All(tile => May(actor, tile, Permit.Modify))) return false;
        bool supplied = false;
        foreach (var (id, missing) in p.Missing.ToArray())
        {
            int amount = System.Math.Min(missing, actor.Bag[id]);
            if (amount > 0) supplied |= actor.Bag.Transfer(p.Materials, id, amount);
        }
        return supplied;
    }
    public bool Unplan(Actor actor, Cell c)
    {
        c = PlanAnchorAt(c);
        if (!IsControlled(actor) || SiteLocked(c) || !Plans.TryGetValue(c, out var p) || !PlanTiles(c).All(tile => May(actor, tile, Permit.Modify))) return false;
        if (p.Materials.Items.Count > 0)
        {
            if (!NearPlan(actor, c) || actor.Bag.Free < p.Materials.Items.Values.Sum()) return false;
            foreach (var (id, count) in p.Materials.Items.ToArray()) p.Materials.Transfer(actor.Bag, id, count);
        }
        ResolveProject(c, null);
        return Plans.Remove(c);
    }

    bool BuildAvailable(Actor a, Cell c, Blueprint p) =>
        NearPlan(a, c) && (!IsControlled(a) || PlanTiles(c).All(tile => May(a, tile, Permit.Modify))) &&
        Plans.TryGetValue(c, out var current) && current == p && FreeSite(c, p.Item, p.Size) &&
        p.Missing.All(m => a.Bag[m.Key] >= m.Value);

    public bool CanStartBuild(Actor actor, Cell c)
    {
        c = PlanAnchorAt(c);
        return IsControlled(actor) && !Uses.ContainsKey(actor) && CraftFor(actor) == null && !SiteLocked(c) &&
            Plans.TryGetValue(c, out var p) && BuildAvailable(actor, c, p);
    }

    Interaction BuildAction(Actor a, Cell c, Blueprint p) => new("Build " + p.Item,
        BuildSeconds(p.Item) / Speed(a, Role.Build), () => BuildAvailable(a, c, p), () => Complete(a, c));
    public bool StartBuild(Actor actor, Cell c) =>
        CanStartBuild(actor, c) && Begin(actor, PlanAnchorAt(c), "Build " + PlanAt(c)!.Item);

    public bool Complete(Actor a, Cell c)
    {
        c = PlanAnchorAt(c);
        if (SiteLocked(c) || !Plans.TryGetValue(c, out var p) || !BuildAvailable(a, c, p)) return false;
        foreach (var (id, missing) in p.Missing.ToArray()) a.Bag.Remove(id, missing);
        foreach (var (id, count) in p.Materials.Items.ToArray()) p.Materials.Remove(id, count);
        Plans.Remove(c);
        Install(c, p.Item, p.Size, p.Rotation);
        Train(a, Role.Build);
        ResolveProject(c, a);
        return true;
    }
    IEnumerable<Job> BuildingJobs()
    {
        foreach (var (site, p) in Plans)
        {
            if (p.Ready)
            {
                if (FreeSite(site, p.Item, p.Size)) yield return new(Step.Build, Role.Build, site, site, p.Item, 1);
                continue;
            }
            foreach (var (id, missing) in p.Missing)
                foreach (var (c, b) in Chests)
                    if (b[id] > 0) yield return new(Step.Collect, Role.Haul, c, site, id, System.Math.Min(b[id], missing), Blueprint: true);
        }
    }
}
