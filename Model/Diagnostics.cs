using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record TraceEntry(float Time, string Category, string Character, string Faction, string Detail, int Amount, Guid? ActorId = null);
public class Diagnostics(int limit)
{
    public bool Detailed => limit > 0;
    public double IdleSeconds;
    public Dictionary<string, long> Counts = new();
    public Queue<TraceEntry> Events = new();
    public void Add(float time, string category, Actor? actor = null, string detail = "", int amount = 1)
    {
        string key = category + (detail == "" ? "" : "/" + detail);
        if (category != "decision" && category != "command") Counts[key] = Counts.GetValueOrDefault(key) + amount;
        if (limit <= 0) return;
        if (Events.Count >= limit) Events.Dequeue();
        Events.Enqueue(new(time, category, actor?.Stats.Name ?? "", actor?.Stats.Faction ?? "", detail, amount, actor?.Id));
    }
    public IEnumerable<TraceEntry> Filter(string category = "", string character = "", string faction = "", float since = 0) =>
        Events.Where(e => e.Time >= since && e.Character.Contains(character, StringComparison.OrdinalIgnoreCase) && e.Faction.Contains(faction, StringComparison.OrdinalIgnoreCase) && e.Category.Contains(category, StringComparison.OrdinalIgnoreCase));
}
public partial class World
{
    internal Diagnostics? Log;
    internal bool AutoVisits = true;
    internal string? NextFaction;
    public IEnumerable<Inventory> Inventories()
    {
        foreach (var actor in controlledActors) yield return actor.Bag;
        yield return LostAndFound;
        foreach (var w in Residents.Concat(Visitors)) { yield return w.Bag; yield return w.Effects; }
        foreach (var b in Chests.Values) yield return b;
        foreach (var b in Stations.Values) { yield return b.Input; yield return b.Output; }
        foreach (var p in Fields.Values) yield return p.Supply;
        foreach (var p in Plans.Values) yield return p.Materials;
    }
    public void Audit()
    {
        void Require(bool ok, string detail) { if (!ok) throw new InvalidOperationException("Invariant: " + detail); }
        var actors = Actors.ToArray();
        var workers = Residents.Concat(Visitors).ToArray();
        Require(actors.Select(w => w.Id).Distinct().Count() == actors.Length && actors.All(a => a.Id != TownId), "duplicate identity");
        Require(Residents.Where(w => w.Bed != null).GroupBy(w => w.Bed).All(g => g.Count() == 1 && Beds.Contains(g.Key!.Value)), "invalid or duplicate bed");
        Require(Residents.All(HousingValid), "bed in another resident's reserved room");
        Require(Owners.All(p => Objects.ContainsKey(p.Key) && (controlledActors.Any(a => a.Id == p.Value) || Residents.Any(r => r.Id == p.Value))), "invalid title");
        Require(Grants.All(g => Residents.Any(r => r.Id == g.Holder) || controlledActors.Any(a => a.Id == g.Holder)), "invalid grant");
        Require(Residents.All(w => w.Mind.Workplace == null || Openings.ContainsKey(w.Mind.Workplace.Value)), "missing post");
        Require(Openings.All(p => Stations.ContainsKey(p.Key) && Residents.Count(w => w.Mind.Workplace == p.Key) <= p.Value.Seats), "invalid employment");
        Require(Orders.All(p => Stations.ContainsKey(p.Key) && At(p.Key) == p.Value.Recipe.Station && Data.Recipes.Contains(p.Value.Recipe)), "invalid recipe");
        Require(Money.Accounts.Values.Sum(a => (long)a.Balance) == Money.Issued && Money.Accounts.Values.All(a => a.Balance >= 0) && AvailableFunds >= 0, "currency ledger");
        Require(actors.All(a => Open(Cell.At(a.Position)) && Data.Factions.ContainsKey(a.Stats.Faction) && Data.Races.ContainsKey(a.Stats.Race)), "character location or identity");
        foreach (var bag in Inventories()) Require(bag.Free >= 0 && bag.Items.All(p => p.Value > 0 && Data.Items.TryGetValue(p.Key, out var item) && item.BuildMaterials == null), "inventory stack or capacity");
        foreach (var plan in Plans.Values)
        {
            var cost = BuildCost(plan.Item);
            Require(plan.Materials.Capacity == cost.Values.Sum() && plan.Materials.Items.All(p =>
                cost.ContainsKey(p.Key) && p.Value <= cost[p.Key]), "invalid blueprint supplies");
        }
        var occupiedTiles = new HashSet<Cell>();
        Require(Objects.Keys.All(anchor => ObjectTiles(anchor).All(tile => Inside(tile) && occupiedTiles.Add(tile))), "overlapping or out-of-bounds object footprint");
        var plannedTiles = new HashSet<Cell>();
        Require(Plans.Keys.All(anchor => PlanTiles(anchor).All(tile => Inside(tile) && plannedTiles.Add(tile))), "overlapping or out-of-bounds plans");
        var claims = new HashSet<Cell>();
        bool Claim(Cell site) => SiteTiles(site).All(claims.Add);
        foreach (var w in workers)
        {
            if (w.Job != null)
            {
                Require(Residents.Contains(w) && w.Step != Step.Idle && SiteTiles(w.Target).Concat(SiteTiles(w.Store)).Distinct().All(claims.Add), "duplicate job claim");
                if (w.Step == Step.Deliver) Require(w.Bag[w.Job.Item] >= w.Job.Count, "missing cargo");
            }
            if (w.Leisure is Leisure leisure)
            {
                Require(Residents.Contains(w) && w.Job == null && w.Intent == null && w.Personal == null && !Uses.ContainsKey(w), "conflicting leisure task");
                Require(leisure.Leader.Leisure == leisure && (leisure.Partner == null || leisure.Partner.Leisure == leisure), "orphan leisure participants");
                if (leisure.Leader == w && leisure.Kind == LeisureKind.Sit) Require(Claim(leisure.Target), "duplicate leisure seat claim");
            }
            if (w.Intent?.Choice is { Partner: null, Site: Cell site }) Require(Claim(site), "duplicate counter claim");
        }
        foreach (var (a, use) in Uses) Require(actors.Contains(a) && (!use.Action.Exclusive || Claim(use.Site)), "obsolete interaction");
        foreach (var (actor, craft) in crafts)
            Require(IsControlled(actor) && !Uses.ContainsKey(actor) &&
                (craft.Station is not Cell site || Claim(site)), "obsolete craft or duplicate station claim");
        Require(claims.SetEquals(Locked), "orphan or missing reservation");
    }
}
