using System;
using System.Linq;
using System.Collections.Generic;

namespace Hearth;

public record Scenario(string Id, string Name, string Purpose, int Population, int Seed = 231);
public record Setup(string Scenario, int Seed = 231, int? Population = null, int Width = World.Width, int Height = World.Height, int StartSeconds = 0);
public static class Scenarios
{
    public static readonly Scenario[] All ={
        new("empty","Empty World","Explore, gather and build from scratch",0),
        new("lab","Empty Laboratory","Flat, stocked, arrivals off",0),
        new("starter","Starter Settlement","Recruitment and basic production",3),
        new("agricultural","Agricultural Village","Wheat harvest and baking",10),
        new("industrial","Industrial Settlement","Specialists and active supply chains",20),
        new("natural","Natural Settlement","Covenant gardens and wooden homes",3),
        new("prosperous","Prosperous Settlement","Luxury residences and trade",3),
        new("mixed","Mixed Settlement","Four cultures and varied homes",4),
        new("economic","Economic Settlement","Wage labour, ownership and markets",6),
        new("crisis","Settlement in Crisis","Hunger and housing recovery",6),
        new("stress","Stress Test","Dense housing and busy work queues",100)
    };
    public static World Build(Catalog data, Setup config)
    {
        var spec = All.SingleOrDefault(x => x.Id == config.Scenario) ?? throw new ArgumentException("Unknown scenario " + config.Scenario);
        int n = config.Population ?? spec.Population;
        if (n < 0 || n > 250 || config.Width is < 8 or > World.Width || config.Height is < 8 or > World.Height)
            throw new ArgumentException(spec.Id + $" requires population 0..250 and bounds 8..{World.Width} by 8..{World.Height}");
        var w = spec.Id == "empty" ? World.Generate(data, config.Seed) : new World(data) { Seed = config.Seed };
        if (spec.Id != "empty") w.Objects.Clear();
        else foreach (var c in w.Unclaimed.ToArray()) { w.Objects.Remove(c); w.Chests.Remove(c); w.Policies.Remove(c); w.Unclaimed.Remove(c); }
        for (int x = 0; x < World.Width; x++) for (int y = 0; y < World.Height; y++)
                if (x >= config.Width || y >= config.Height)
                {
                    Cell c = new(x, y); w.Objects.Remove(c); w.Landscape[c] = "water";
                }
        w.Founder.Position = new Cell(Math.Min(22, config.Width / 2), Math.Min(17, config.Height / 2)).Center;
        if (!w.Open(Cell.At(w.Founder.Position))) throw new ArgumentException(spec.Id + " blocked player start");
        if (spec.Id == "lab") { Cell pantry = new(0, 0); w.Objects[pantry] = "chest"; w.Chests[pantry] = new(100); w.Chests[pantry].Add("bread", 12); w.Policies[pantry] = new(); }
        if (spec.Id == "lab")
            foreach (var item in data.Items.Where(p => p.Value.Layer != null))
                foreach (var (material, count) in w.BuildCost(item.Key))
                    w.Founder.Bag.Add(material, 4 * count);
        void Place(string name, int x, int y) => w.Stamp(Layout.Create(name), new(x, y));
        bool stress = spec.Id == "stress", crisis = spec.Id == "crisis";
        if (spec.Id is not ("empty" or "lab"))
        {
            w.Founder.Position = new Cell(20, 27).Center;
            if (stress) Place("dorm", 1, 0);
            else
            {
                int homes = crisis ? 3 : Math.Max(n + 1, 5);
                if (homes > 24) throw new ArgumentException("Use stress for more than 23 residents");
                for (int i = 0; i < homes; i++)
                {
                    int x = 1 + i % 6 * 7, y = 1 + i / 6 * 6;
                    bool luxury = spec.Id == "prosperous" || spec.Id == "mixed" && i is 3 or 4;
                    Place(luxury ? "luxury" : "bedroom", x, y);
                    if ((spec.Id == "natural" || spec.Id == "mixed" && i == 1) && i + 6 >= homes) Place("garden", x, y + 5);
                }
            }
            Place(stress ? "bench" : "workshop", 1, 28);
            Place("storage", 8, 28);
            var store = w.Chests[new(9, 29)];
            store.Add("wood", 45);
            if (!crisis) store.Add("bread", 45);
            w.Orders[new(2, 29)] = new(data.Recipes.First(r => r.Product == "plank" && r.Station == "bench"), 20, true);
            if (spec.Id is "industrial" or "stress" or "mixed" or "prosperous")
            {
                Place("saw", 15, 28); Place("mason", 22, 28);
                w.Chests[new(12, 29)].Add("stone", 40);
                w.Chests[new(12, 29)].Add("plank", 6);
                w.Openings[new(16, 29)] = new(new(16, 29), "Woodworker", 3, 4, true);
                w.Orders[new(16, 29)] = new(data.Recipes.First(r => r.Station == "saw" && r.Product == "plank"), 36, true);
                w.Orders[new(23, 29)] = new(data.Recipes.First(r => r.Product == "block"), 12, true);
            }
            if (spec.Id is "agricultural" or "stress")
            {
                Place("farm", 38, 28); Place("kitchen", 30, 28);
                int i = 0;
                foreach (var field in w.Fields.Values) field.Sown = -((i++ % 4) * 15);
                w.Chests[new(34, 29)].Add("grain", 24);
                w.Orders[new(31, 29)] = new(data.Recipes.First(r => r.Product == "bread"), 12, false, true);
            }
            if (spec.Id is "economic" or "prosperous")
            {
                Place("shop", 30, 28);
                w.Openings[new(2, 29)] = new(new(2, 29), "Carpenter", 3, 2, true);
            }
        }
        if (config.StartSeconds < 0 || config.StartSeconds > 100000) throw new ArgumentException("Start seconds must be 0..100000");
        w.Elapsed = config.StartSeconds;
        foreach (var field in w.Fields.Values) field.Sown += config.StartSeconds;
        w.RebuildRooms();
        var beds = w.Beds.OrderBy(b => b.Y).ThenBy(b => b.X).ToArray();
        for (int i = 0; i < n; i++)
        {
            string key = spec.Id == "mixed" ? data.Factions.Keys.ElementAt(i % 4) : "Free Marches";
            var actor = w.SpawnLocal(key, data.Factions[key].Race, i < beds.Length ? beds[i] : null);
            if (crisis) actor.Hunger = 96;
            if (spec.Id == "economic")
            {
                w.TransferFunds(w.Founder, actor, i + 1);
                if (i == 0) { w.Owners[new(12, 29)] = actor.Id; w.Grants.Add(new(new(12, 29), Guid.Empty, Permit.Use)); }
            }
            if (w.Openings.Count > 0 && (spec.Id == "mixed" ? i == 2 : i < 2)) w.Hire(actor, w.Openings.Keys.First());
        }
        w.EvaluateTown();
        foreach (var wkr in w.Residents) w.ReviewCulture(wkr);
        w.Metrics = new();
        return w;
    }
}
public partial class World
{
    internal Worker SpawnLocal(string key, string race, Cell? bed)
    {
        if (!Data.Factions.ContainsKey(key) || !Data.Races.ContainsKey(race)) throw new ArgumentException("Unknown faction or race");
        var w = Guest(Cell.At(Founder.Position), serial++);
        w.Stats.Race = race; w.Stats.Faction = w.Stats.Origin = key; w.Bed = bed;
        Initialize(w, serial); Residents.Add(w); return w;
    }
    internal void Hire(Worker w, Cell c)
    {
        if (!Residents.Contains(w) || !Openings.TryGetValue(c, out var post) || Slots(c) < 1 || !Access(w, c) || !Accessible(Cell.At(w.Position), c))
            throw new ArgumentException("No accessible vacancy");
        w.Mind.Workplace = c; w.Stats.Interest = w.Mind.Profession = post.Career; w.Mind.ProfessionalUntil = Elapsed + Data.Society.CareerInterval;
    }
}
