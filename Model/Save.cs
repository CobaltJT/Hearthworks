using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hearth;

public partial class World
{
    record Pack(int Capacity, Dictionary<string, int> Items)
    {
        public static Pack Capture(Inventory bag) => new(bag.Capacity, new(bag.Items));
        public Inventory Restore()
        {
            Inventory result = new(Capacity);
            foreach (var (id, n) in Items)
                if (!result.Add(id, n)) throw new InvalidDataException("Invalid item stack");
            return result;
        }
    }
    record Person(Guid Id, Vector2 Position, Pack Bag, float Hunger, float Fatigue, Cell? Bed, int[] Priorities, Profile? Stats = null);
    record Structure(Cell Site, string Id, Pack? Storage, Policy? Rules, Pack? Input, Pack? Output, Cell? Size = null, int Rotation = 0);
    record Pending(Cell Site, string Product, int Target, int Remaining, bool Maintain, bool Auto, bool Demand = false);
    record Drawing(Cell Site, string Item, Pack Materials, Cell? Size = null, int Rotation = 0);
    record BedOfSoil(Cell Site, Plot Plot, Pack Supply);
    record Region(int? Seed, KeyValuePair<Cell, string>[] Ground, KeyValuePair<Cell, ReturnSite>[] Depleted,
        List<Grove> Groves, BedOfSoil[] Fields, Cell[] Unclaimed, KeyValuePair<Cell, Guid>[] Owners,
        Dictionary<string, int> Reserve, Dictionary<string, int> Consumed, HashSet<string> Restricted, int TravelLimit, int MapWidth = LegacyWidth, int MapHeight = LegacyHeight);

    Region RegionState() => new(Seed, Landscape.ToArray(), Depleted.ToArray(), Groves,
        Fields.Select(p => new BedOfSoil(p.Key, p.Value, Pack.Capture(p.Value.Supply))).ToArray(),
        Unclaimed.ToArray(), Owners.ToArray(), Reserve, Consumed, Restricted, TravelLimit, Width, Height);

    record Society(Government Policy, Books Money, List<Grant> Grants, List<Proposal> Projects,
        Opening[] Posts, KeyValuePair<Cell, Stall>[] Markets, Dictionary<Guid, Pack> Effects);
    Society SocietyState() => new(Policy, Money, Grants, Petitions, Openings.Values.ToArray(), Shops.ToArray(),
        Residents.ToDictionary(w => w.Id, w => Pack.Capture(w.Effects)));

    record IdentityState(Person[] Guests, Pack[] Personal, List<Garden> Gardens, Dictionary<string, int> Reputation, List<Standing> History, int Serial, Pack Returned, double VisitProgress = 0, int VisitRoll = 0, Dictionary<Guid, VisitorTour>? Tours = null);
    record Snapshot(int Version, Structure[] Objects, Cell[] Floors, Cell[] Closed, Cell[] Gathering,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Person? Player, Person[] Residents, Pending[] Orders, Drawing[] Plans,
        float Arrival, float Elapsed, float Busy, float Population, int Produced, int Eaten, Region? Region = null, Society? Society = null, IdentityState? Culture = null, Person[]? ControlledActors = null);
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };

    public string Save()
    {
        Person Capture(Actor a) => new(a.Id, a.Position, Pack.Capture(a.Bag),
            a.Hunger, a.Fatigue, (a as Worker)?.Bed, (a as Worker)?.Priorities ?? Array.Empty<int>(), a.Stats);
        var structures = Objects.Select(pair =>
        {
            Cell c = pair.Key;
            Stations.TryGetValue(c, out var s);
            return new Structure(c, pair.Value, Chests.TryGetValue(c, out var b) ? Pack.Capture(b) : null,
                Policies.GetValueOrDefault(c), s == null ? null : Pack.Capture(s.Input), s == null ? null : Pack.Capture(s.Output), ObjectSize(c), ObjectRotation(c));
        }).ToArray();
        var orders = Orders.Select(p => new Pending(p.Key, p.Value.Recipe.Product, p.Value.Target,
            p.Value.Remaining, p.Value.Maintain, p.Value.Auto, p.Value.ByDemand)).ToArray();
        var plans = Plans.Select(p => new Drawing(p.Key, p.Value.Item, Pack.Capture(p.Value.Materials), p.Value.Size, p.Value.Rotation)).ToArray();
        return JsonSerializer.Serialize(new Snapshot(6, structures, Floors.ToArray(), Closed.ToArray(), Gathering.ToArray(),
            null, Residents.Select(Capture).ToArray(), orders, plans, 0, Elapsed, BusySeconds, PopulationSeconds, Produced, Eaten, RegionState(), SocietyState(),
            new(Visitors.Select(Capture).ToArray(), Visitors.Select(v => Pack.Capture(v.Effects)).ToArray(), Gardens, Reputation, Events, serial, Pack.Capture(LostAndFound),
                visitProgress, visitRoll, Visitors.Where(v => v.Tour != null).ToDictionary(v => v.Id, v => v.Tour!)), controlledActors.Select(Capture).ToArray()), Options);
    }

    // Only durable state survives. Carried goods are returned by the normal recovery job.
    public static World Load(Catalog catalog, string json)
    {
        var save = JsonSerializer.Deserialize<Snapshot>(json, Options);
        if (save?.Version is not (1 or 2 or 3 or 4 or 5 or 6)) throw new InvalidDataException("Unsupported save version");
        var w = new World(catalog)
        {
            Floors = new(save.Floors),
            Closed = new(save.Closed),
            Gathering = new(save.Gathering),
            Elapsed = save.Elapsed,
            BusySeconds = save.Busy,
            PopulationSeconds = save.Population,
            Produced = save.Produced,
            Eaten = save.Eaten
        };
        w.Objects.Clear();
        foreach (var obj in save.Objects)
        {
            var c = obj.Site;
            w.Objects.Add(c, obj.Id);
            // Legacy saves lack dimensions. Keep their 1x1 furniture unchanged,
            // rather than expanding into occupied cells, walls or actors.
            var size = save.Version >= 6 ? obj.Size ?? new Cell(1, 1) : new Cell(1, 1);
            if (size != new Cell(1, 1) && size != w.FootprintSize(obj.Id, obj.Rotation))
                throw new InvalidDataException("Invalid object footprint");
            w.RememberFootprint(c, obj.Id, size, obj.Rotation);
            if (obj.Storage != null) { w.Chests[c] = obj.Storage.Restore(); w.Policies[c] = obj.Rules!; }
            if (obj.Input != null) w.Stations[c] = new() { Input = obj.Input.Restore(), Output = obj.Output!.Restore() };
        }
        Actor RestoreActor(Person person, Guid id) => new(person.Position)
        { Id = id, Bag = person.Bag.Restore(), Hunger = person.Hunger, Fatigue = person.Fatigue, Stats = person.Stats ?? new() };
        w.controlledActors.Clear();
        if (save.Version < 5)
            w.controlledActors.Add(RestoreActor(save.Player ?? throw new InvalidDataException("Missing legacy founder"), Guid.Empty));
        else
        {
            var actors = save.ControlledActors;
            if (actors == null || actors.Length == 0 || actors[0].Id != Guid.Empty)
                throw new InvalidDataException("Missing controlled actor roster or founder identity");
            foreach (var actor in actors)
            {
                if (actor.Id == TownId || w.controlledActors.Any(a => a.Id == actor.Id))
                    throw new InvalidDataException("Duplicate or reserved controlled actor identity");
                w.controlledActors.Add(RestoreActor(actor, actor.Id));
            }
        }
        foreach (var a in save.Residents)
            w.Residents.Add(new(a.Position) { Id = a.Id, Bag = a.Bag.Restore(), Hunger = a.Hunger, Fatigue = a.Fatigue, Bed = a.Bed, Stats = a.Stats ?? new() { Name = "Settler " + (w.Residents.Count + 1) }, Priorities = a.Priorities.Length == 4 ? a.Priorities.Append(2).ToArray() : a.Priorities });
        foreach (var o in save.Orders)
        {
            // Obsolete structural production orders cannot generate inventory items.
            if (catalog.Items.GetValueOrDefault(o.Product)?.BuildMaterials != null) continue;
            var r = catalog.Recipes.Single(r => r.Product == o.Product && r.Station == w.At(o.Site));
            w.Orders[o.Site] = new(r, o.Target, o.Maintain, o.Auto) { ByDemand = o.Demand, Remaining = o.Remaining };
        }
        foreach (var b in save.Plans)
        {
            var size = save.Version >= 6 ? b.Size ?? new Cell(1, 1) : new Cell(1, 1);
            if (size != new Cell(1, 1) && size != w.FootprintSize(b.Item, b.Rotation))
                throw new InvalidDataException("Invalid blueprint footprint");
            var plan = w.NewPlan(b.Item, save.Version >= 6 ? b.Rotation : 0, size);
            plan.Materials = b.Materials.Restore();
            plan.Materials.Capacity = w.BuildCost(b.Item).Values.Sum();
            w.Plans[b.Site] = plan;
        }
        if (save.Region is Region region)
        {
            w.Seed = region.Seed; w.Landscape = new(region.Ground); w.Depleted = new(region.Depleted);
            w.Groves = region.Groves; // Legacy ownership is intentionally discarded.
            w.Reserve = region.Reserve; w.Consumed = region.Consumed; w.Restricted = region.Restricted; w.TravelLimit = region.TravelLimit;
            foreach (var bed in region.Fields)
            {
                bed.Plot.Supply = bed.Supply.Restore();
                w.Fields[bed.Site] = bed.Plot;
            }
        }
        if (save.Version >= 3)
        {
            var state = save.Society ?? throw new InvalidDataException("Missing society");
            w.Policy = state.Policy; w.Money = state.Money; w.Petitions = state.Projects;
            foreach (var project in w.Petitions) project.Fee = 0;
            w.Openings = state.Posts.ToDictionary(p => p.Site, p => p with { Wage = 0 });
            var treasury = w.Money.Get(TownId);
            w.Money.Accounts.Clear(); w.Money.Accounts[TownId] = treasury; w.Money.Issued = treasury.Balance;
            w.Money.Journal.RemoveAll(e => e.Purpose != "Inn meal" && e.Purpose != "Developer");
            foreach (var worker in w.Residents) worker.Effects = state.Effects[worker.Id].Restore();
            if (w.Money.Accounts.Values.Sum(a => (long)a.Balance) != w.Money.Issued ||
                w.Money.Accounts.Values.Any(a => a.Balance < 0) || w.AvailableFunds < 0)
                throw new InvalidDataException("Inconsistent currency ledger");
        }
        if (save.Version >= 4)
        {
            var state = save.Culture ?? throw new InvalidDataException("Missing identity");
            w.Gardens = state.Gardens; w.Reputation = state.Reputation; w.Events = state.History; w.serial = state.Serial;
            w.LostAndFound = state.Returned.Restore();
            w.visitProgress = state.VisitProgress; w.visitRoll = state.VisitRoll;
            foreach (var (a, pack) in state.Guests.Zip(state.Personal))
                w.Visitors.Add(new(a.Position) { Id = a.Id, Stats = a.Stats!, Bag = a.Bag.Restore(), Effects = pack.Restore(), Hunger = a.Hunger, Fatigue = a.Fatigue, Priorities = a.Priorities, Tour = state.Tours?.GetValueOrDefault(a.Id) });
        }
        int previousWidth = save.Region?.MapWidth ?? LegacyWidth;
        int previousHeight = save.Region?.MapHeight ?? LegacyHeight;
        if (previousWidth is < 1 or > Width || previousHeight is < 1 or > Height)
            throw new InvalidDataException("Unsupported map bounds");
        w.ExtendTerrain(previousWidth, previousHeight);
        if (previousWidth != Width || previousHeight != Height)
            foreach (var visitor in w.Visitors)
            {
                if (visitor.Tour is not VisitorTour tour) continue;
                // Old exit goals may now lie in the interior of the expanded map.
                if (tour.Phase == VisitPhase.Leaving) visitor.Tour = null;
                else if (tour.Inn is InnStop inn)
                    visitor.Tour = tour with { Inn = inn with { Room = inn.Room / previousWidth * Width + inn.Room % previousWidth } };
            }
        // Older saves store prebuilt walls/floors/doors as packaged goods.
        // Return their exact original bill of materials, including staged deliveries.
        // Excess goods go to the reclaimable returned-goods inventory, not into oblivion.
        foreach (var inventory in w.Inventories().Distinct().ToArray())
        {
            foreach (var (id, count) in inventory.Items.ToArray())
            {
                if (catalog.Items.GetValueOrDefault(id)?.BuildMaterials is not { } materials) continue;
                inventory.Remove(id, count);
                foreach (var (material, perUnit) in materials)
                {
                    int total = checked(perUnit * count);
                    int fits = Math.Min(total, inventory.Free);
                    if (fits > 0) inventory.Add(material, fits);
                    if (total > fits) w.LostAndFound.Add(material, total - fits);
                }
            }
        }
        foreach (var station in w.Shops.Values)
            foreach (var id in catalog.Items.Where(p => p.Value.BuildMaterials != null).Select(p => p.Key))
            {
                station.Prices.Remove(id);
                station.Requests.Remove(id);
            }
        var occupiedTiles = new HashSet<Cell>();
        if (w.Objects.Keys.Any(anchor => w.ObjectTiles(anchor).Any(tile => !Inside(tile) || !occupiedTiles.Add(tile))))
            throw new InvalidDataException("Overlapping or invalid furniture footprints");
        var plannedTiles = new HashSet<Cell>();
        if (w.Plans.Keys.Any(anchor => w.PlanTiles(anchor).Any(tile => !Inside(tile) || !plannedTiles.Add(tile))))
            throw new InvalidDataException("Overlapping or invalid blueprint footprints");
        if (w.Actors.Select(a => a.Id).Distinct().Count() != w.Actors.Count() || w.Actors.Any(a => a.Id == TownId))
            throw new InvalidDataException("Duplicate or reserved actor identity");
        foreach (var actor in w.controlledActors) w.Money.Get(actor.Id);
        w.Changed();
        w.EvaluateTown();
        return w;
    }
}
