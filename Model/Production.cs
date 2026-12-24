using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Order(Recipe recipe, int target, bool maintain, bool auto = false)
{
    public Recipe Recipe => recipe;
    public int Target { get; } = target;
    public bool Maintain => maintain;
    public bool Auto => auto;
    public bool ByDemand;
    public int Remaining = target;
    public string Status = "Queued";
}
public partial class World
{
    public Dictionary<Cell, Order> Orders = new();
    public int Stock(string id) => Chests.Where(pair => Shared(pair.Key)).Sum(pair => pair.Value[id]);
    public bool Configure(Actor actor, Cell site, Recipe recipe, int amount, bool maintain, bool auto = false, bool demand = false)
    {
        site = AnchorAt(site);
        if (!IsControlled(actor) || !May(actor, site, Permit.Modify) || !NearObject(actor, site) || Locked.Contains(site) || recipe.Station == null || At(site) != recipe.Station || amount < 0) return false;
        if (amount == 0) Orders.Remove(site);
        else Orders[site] = new(recipe, amount, maintain || demand, auto) { ByDemand = demand };
        return true;
    }
    partial void UpdateOrders()
    {
        foreach (var c in Orders.Keys.ToArray())
            if (At(c) != Orders[c].Recipe.Station) Orders.Remove(c);
    }
    int Incoming(string id) => Stations.Values.Sum(s => s.Output[id]) + Residents.Sum(w => w.Bag[id] +
        (w.Step == Step.Craft ? w.Job!.Recipe!.Output.GetValueOrDefault(id) : 0));
    public int Demand(Order o) => o.Maintain ? Math.Max(0, Goal(o) - Stock(o.Recipe.Product) - Incoming(o.Recipe.Product)) : o.Remaining;

    // A planning pass offers at most one batch per site. It never mutates inventory.
    public Dictionary<Cell, Recipe> Schedule()
    {
        using var sample = Metrics.Plan.Measure();
        var plan = new Dictionary<Cell, Recipe>();
        var upstream = new HashSet<string>();
        foreach (var (site, o) in Orders.OrderBy(pair => pair.Value.Maintain))
        {
            if (Demand(o) == 0) { o.Status = Stock(o.Recipe.Product) >= Goal(o) ? "Satisfied" : "In transit"; continue; }
            var oldStatus = o.Status;
            o.Status = Resolve(site, o.Recipe, o.Auto, new());
            if (o.Status != oldStatus && (o.Status.StartsWith("Missing") || o.Status.StartsWith("Need ") || o.Status.Contains("filtered")))
                Log?.Add(Elapsed, "blocked", null, o.Status);
        }
        return plan;

        string Resolve(Cell site, Recipe r, bool auto, HashSet<string> path)
        {
            if (!Ready(site, r)) return $"Need level {r.Level} {r.Tool}";
            if (!path.Add(r.Product)) return "Cycle " + r.Product;
            if (Locked.Contains(site)) return "In use";
            if (plan.ContainsKey(site)) return "Station queued";
            var s = Stations[site];
            if (s.Output.Free < r.Output.Values.Sum() || r.Output.Any(x => Chests.Keys.Where(Shared).Sum(c => Math.Max(0, RoomFor(c, x.Key))) < x.Value))
                return "Storage full / filtered";
            foreach (var (id, n) in r.Input)
            {
                int missing = n - s.Input[id] - Stock(id);
                if (missing <= 0) continue;
                if (!auto) return "Missing " + id;
                if (path.Contains(id)) return "Cycle " + id;
                if (Incoming(id) > 0 || upstream.Contains(id)) return "Awaiting " + id;
                var source = Stations.Keys.Where(c => Data.Recipes.Any(x => x.Station == At(c) && x.Product == id))
                    .OrderBy(c => !Residents.Any(w => Route(Cell.At(w.Position), c) != null)).ThenBy(c => Locked.Contains(c)).ThenBy(c => c == site ? 1 : 0).Cast<Cell?>().FirstOrDefault();
                if (source is not Cell other) return "Need " + id + " / source";
                var next = Data.Recipes.First(x => x.Station == At(other) && x.Product == id);
                upstream.Add(id);
                return id + " > " + Resolve(other, next, true, path);
            }
            plan[site] = r;
            upstream.Add(r.Product);
            return s.Input.Has(r.Input) ? "Needs operator / path" : "Needs haul / path";
        }
    }
}
