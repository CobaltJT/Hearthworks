using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Policy
{
    public int Priority = 1;
    public Dictionary<string, int> Limits = new();
    public int Room(Inventory bag, string id) => System.Math.Min(bag.Free, Limits.GetValueOrDefault(id, bag.Capacity) - bag[id]);
}

public class Station
{
    public Inventory Input = new(64), Output = new(64);
    public bool Empty => Input.Items.Count + Output.Items.Count == 0;
}
public enum Role { Gather, Haul, Craft, Build, Farm }
public record Job(Step Kind, Role Role, Cell From, Cell To, string Item, int Count, Recipe? Recipe = null, int Bonus = 0, bool Blueprint = false);

public partial class World
{
    public Dictionary<Cell, Policy> Policies = new();
    public Dictionary<Cell, Station> Stations = new();
    public bool IsStation(string? id) => id != null && Data.Recipes.Any(r => r.Station == id);
    public int RoomFor(Cell c, string id) => Policies[c].Room(Chests[c], id);
    public bool SetLimit(Actor actor, Cell c, string id, int limit)
    {
        c = AnchorAt(c);
        if (!IsControlled(actor) || !Access(actor, c) || !NearObject(actor, c) || Locked.Contains(c) || !Policies.ContainsKey(c) || limit < 0) return false;
        Policies[c].Limits[id] = limit; return true;
    }

    public bool Transfer(Actor actor, Cell c, string id, bool deposit, int n)
    {
        if (!IsControlled(actor) || Shops.ContainsKey(c) || !Access(actor, c) || !NearObject(actor, c) || Locked.Contains(c) || !Chests.TryGetValue(c, out var chest)) return false;
        return deposit ? RoomFor(c, id) >= n && actor.Bag.Transfer(chest, id, n) : chest.Transfer(actor.Bag, id, n);
    }

    public bool Unload(Actor actor, Cell c)
    {
        c = AnchorAt(c);
        if (!IsControlled(actor) || !Access(actor, c) || !NearObject(actor, c) || Locked.Contains(c) || !Stations.TryGetValue(c, out var station)) return false;
        foreach (var bag in new[] { station.Output, station.Input })
            foreach (var (id, n) in bag.Items.ToArray())
                if (bag.Transfer(actor.Bag, id, System.Math.Min(n, actor.Bag.Free))) return true;
        return false;
    }

    IEnumerable<Job> ToStorage(Cell source, string item, int count, Step kind)
    {
        foreach (var c in Chests.Keys)
        {
            if (Locked.Contains(c) || !Shared(c)) continue;
            int amount = System.Math.Min(RoomFor(c, item), count);
            if (amount < 1 || (kind == Step.Gather && amount < count)) continue;
            yield return new(kind, kind == Step.Gather ? Role.Gather : Role.Haul, source, c, item, amount,
                Bonus: Policies[c].Priority * 10 + (InRoom(c, "Storage room") ? 5 : 0) + (kind == Step.Pickup ? 25 : 0));
        }
    }

    IEnumerable<Job> Jobs()
    {
        foreach (var (site, s) in Stations)
            foreach (var (id, n) in s.Output.Items)
                foreach (var j in ToStorage(site, id, n, Step.Pickup)) yield return j;
        foreach (var (site, r) in Schedule())
        {
            var s = Stations[site];
            if (s.Input.Has(r.Input))
            {
                if (s.Output.Free >= r.Output.Values.Sum())
                    yield return new(Step.Craft, Role.Craft, site, site, r.Product, 1, r);
                continue;
            }
            foreach (var (id, n) in r.Input)
                foreach (var (c, b) in Chests)
                {
                    int take = System.Math.Min(b[id], n - s.Input[id]);
                    if (take > 0 && s.Input.Free >= take)
                        yield return new(Step.Collect, Role.Haul, c, site, id, take, r);
                }
        }
        // Skip the resource × chest scan when every receiving endpoint is reserved or full.
        if (Chests.Any(pair => Shared(pair.Key) && !Locked.Contains(pair.Key) && pair.Value.Free >= 8))
            foreach (var c in HarvestSites().Distinct())
            {
                var r = Data.Resources[At(c)!];
                foreach (var j in ToStorage(c, r.Item, r.Count, Step.Gather)) yield return j;
            }
        foreach (var j in FarmJobs()) yield return j;
        foreach (var j in BuildingJobs()) yield return j;
    }
}
