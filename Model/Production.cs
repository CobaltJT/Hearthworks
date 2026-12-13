using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Order(Recipe recipe, int target, bool maintain)
{
    public Recipe Recipe => recipe;
    public int Target { get; } = target;
    public bool Maintain => maintain;
    public int Remaining = target;
}

public partial class World
{
    public Dictionary<Cell, Order> Orders = new();
    public int Stock(string id) => Chests.Values.Sum(b => b[id]);
    public bool Configure(Cell site, Recipe recipe, int amount, bool maintain)
    {
        if (!Player.Near(site) || Locked.Contains(site) || recipe.Station == null ||
           At(site) != recipe.Station || amount < 0) return false;
        if (amount == 0) Orders.Remove(site);
        else Orders[site] = new(recipe, amount, maintain);
        return true;
    }

    partial void UpdateOrders()
    {
        foreach (var c in Orders.Keys.ToArray())
            if (At(c) != Orders[c].Recipe.Station) Orders.Remove(c);
    }

    public int Demand(Order order)
    {
        if (!order.Maintain) return order.Remaining;
        string id = order.Recipe.Product;
        int incoming = Residents.Sum(w => w.Step is Step.Collect or Step.Craft
            ? Orders[w.Target].Recipe.Output.GetValueOrDefault(id) : w.Bag[id]);
        return System.Math.Max(0, order.Target - Stock(id) - incoming);
    }

    partial void FindProduction(Worker w)
    {
        foreach (var (site, order) in Orders)
        {
            if (Current?.Station == site || Locked.Contains(site) || Demand(order) == 0) continue;
            var recipe = order.Recipe;
            foreach (var (store, bag) in Chests)
            {
                if (!bag.Has(recipe.Input)) continue;
                if (Claim(w, store, site, recipe.Output.Values.Sum(), Step.Collect)) return;
            }
        }
    }

    partial void Produce(Worker w, float dt)
    {
        var order = Orders[w.Target];
        var recipe = order.Recipe;
        var bag = Chests[w.Store];
        if (w.Step == Step.Collect)
        {
            if (!bag.Has(recipe.Input)) { Release(w); return; }
            foreach (var (id, n) in recipe.Input) bag.Transfer(w.Bag, id, n);
            w.Action = new(recipe, w.Target);
            w.Step = Step.Craft;
            return;
        }
        if (!w.Action!.Valid(this, w)) { Release(w); return; }
        if (!w.Action.Advance(this, w, dt)) return;
        if (!order.Maintain)
        {
            order.Remaining = System.Math.Max(0, order.Remaining - recipe.Output[recipe.Product]);
            if (order.Remaining == 0) Orders.Remove(w.Target);
        }
        w.Step = Step.Deliver;
    }

    public bool Transfer(Cell c, string id, bool deposit, int n)
    {
        if (!Player.Near(c) || !Chests.TryGetValue(c, out var chest)) return false;
        if (deposit) return Player.Bag.Transfer(chest, id, n);
        var collector = Residents.FirstOrDefault(w => w.Step == Step.Collect && w.Store == c);
        int reserved = collector == null ? 0 : Orders[collector.Target].Recipe.Input.GetValueOrDefault(id);
        return chest[id] - reserved >= n && chest.Transfer(Player.Bag, id, n);
    }
}
