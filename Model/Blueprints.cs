using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Blueprint(string id)
{
    public string Item => id;
    public Inventory Materials = new(1);
    public bool Ready => Materials[id] == 1;
}
public partial class World
{
    public Dictionary<Cell, Blueprint> Plans = new();

    public bool CanPlan(Cell c, string id)
    {
        if (!Player.Near(c) || !Inside(c) || Ground(c) == "water" || Fields.ContainsKey(c) || Locked.Contains(c) || !Data.Items.TryGetValue(id, out var item) ||
            item.Layer == null || At(c) != null || (item.Layer == "floor" && Floors.Contains(c))) return false;
        return !Plans.ContainsKey(c);
    }
    public bool Plan(Cell c, string id) => CanPlan(c, id) && Plans.TryAdd(c, new(id));
    public bool Supply(Cell c) => Player.Near(c) && !Locked.Contains(c) && Plans.TryGetValue(c, out var p) &&
        Player.Bag.Transfer(p.Materials, p.Item, 1);
    public bool Unplan(Cell c)
    {
        if (!Player.Near(c) || Locked.Contains(c) || !Plans.TryGetValue(c, out var p)) return false;
        if (p.Ready && !p.Materials.Transfer(Player.Bag, p.Item, 1)) return false;
        ResolveProject(c, null);
        return Plans.Remove(c);
    }
    public bool Complete(Actor a, Cell c)
    {
        if (!a.Near(c) || Locked.Contains(c) || !Plans.TryGetValue(c, out var p) || !p.Ready) return false;
        if (!FreeSite(c, p.Item)) return false;
        Train(a, Role.Build);
        Plans.Remove(c);
        if (!Install(c, p.Item, p.Materials)) return false;
        ResolveProject(c, a);
        return true;
    }
    IEnumerable<Job> BuildingJobs()
    {
        foreach (var (site, p) in Plans)
        {
            if (p.Ready)
            {
                if (FreeSite(site, p.Item)) yield return new(Step.Build, Role.Build, site, site, p.Item, 1);
                continue;
            }
            foreach (var (c, b) in Chests)
                if (b[p.Item] > 0) yield return new(Step.Collect, Role.Haul, c, site, p.Item, 1);
        }
    }
}
