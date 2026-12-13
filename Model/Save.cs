using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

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
    record Person(Guid Id, Vector2 Position, Pack Bag, float Hunger, float Fatigue, Cell? Bed, int[] Priorities);
    record Structure(Cell Site, string Id, Pack? Storage, Policy? Rules, Pack? Input, Pack? Output);
    record Pending(Cell Site, string Product, int Target, int Remaining, bool Maintain, bool Auto);
    record Drawing(Cell Site, string Item, Pack Materials);
    record Snapshot(int Version, Structure[] Objects, Cell[] Floors, Cell[] Closed, Cell[] Gathering,
        Person Player, Person[] Residents, Pending[] Orders, Drawing[] Plans,
        float Arrival, float Elapsed, float Busy, float Population, int Produced, int Eaten);
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };

    public string Save()
    {
        Person Capture(Actor a) => new((a as Worker)?.Id ?? Guid.Empty, a.Position, Pack.Capture(a.Bag),
            a.Hunger, a.Fatigue, (a as Worker)?.Bed, (a as Worker)?.Priorities ?? Array.Empty<int>());
        var structures = Objects.Select(pair =>
        {
            Cell c = pair.Key;
            Stations.TryGetValue(c, out var s);
            return new Structure(c, pair.Value, Chests.TryGetValue(c, out var b) ? Pack.Capture(b) : null,
                Policies.GetValueOrDefault(c), s == null ? null : Pack.Capture(s.Input), s == null ? null : Pack.Capture(s.Output));
        }).ToArray();
        var orders = Orders.Select(p => new Pending(p.Key, p.Value.Recipe.Product, p.Value.Target,
            p.Value.Remaining, p.Value.Maintain, p.Value.Auto)).ToArray();
        var plans = Plans.Select(p => new Drawing(p.Key, p.Value.Item, Pack.Capture(p.Value.Materials))).ToArray();
        return JsonSerializer.Serialize(new Snapshot(1, structures, Floors.ToArray(), Closed.ToArray(), Gathering.ToArray(),
            Capture(Player), Residents.Select(Capture).ToArray(), orders, plans, arrival, Elapsed, BusySeconds, PopulationSeconds, Produced, Eaten), Options);
    }

    // Only durable state survives. Carried goods are returned by the normal recovery job.
    public static World Load(Catalog catalog, string json)
    {
        var save = JsonSerializer.Deserialize<Snapshot>(json, Options);
        if (save?.Version != 1) throw new InvalidDataException("Unsupported save version");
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
            if (obj.Storage != null) { w.Chests[c] = obj.Storage.Restore(); w.Policies[c] = obj.Rules!; }
            if (obj.Input != null) w.Stations[c] = new() { Input = obj.Input.Restore(), Output = obj.Output!.Restore() };
        }
        var p = save.Player;
        w.Player = new(p.Position) { Bag = p.Bag.Restore(), Hunger = p.Hunger, Fatigue = p.Fatigue };
        foreach (var a in save.Residents)
            w.Residents.Add(new(a.Position) { Id = a.Id, Bag = a.Bag.Restore(), Hunger = a.Hunger, Fatigue = a.Fatigue, Bed = a.Bed, Priorities = a.Priorities });
        foreach (var o in save.Orders)
        {
            var r = catalog.Recipes.Single(r => r.Product == o.Product && r.Station == w.At(o.Site));
            w.Orders[o.Site] = new(r, o.Target, o.Maintain, o.Auto) { Remaining = o.Remaining };
        }
        foreach (var b in save.Plans) w.Plans[b.Site] = new(b.Item) { Materials = b.Materials.Restore() };
        w.Changed();
        w.arrival = save.Arrival;
        return w;
    }
}
