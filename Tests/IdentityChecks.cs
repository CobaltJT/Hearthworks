using Hearth;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;

static class IdentityChecks
{
    const string March = "Free Marches", Green = "Verdant Covenant", Iron = "Iron Compact", Ash = "Ashen Dominion";
    static Cell saw = new(14, 13), bed = new(11, 11), store = new(9, 8);
    static void Check(bool ok, string detail) { if (!ok) throw new Exception(detail); }
    static World Scenario(Catalog data, char kind)
    {
        var w = new World(data);
        w.Objects.Clear();
        void Put(Cell c, string id)
        {
            w.Objects[c] = id;
            if (w.IsStation(id)) w.Stations[c] = new();
        }
        void House(int x, int y, int width, int height)
        {
            for (int i = 0; i < width + 2; i++) for (int j = 0; j < height + 2; j++)
                    if (i == 0 || j == 0 || i == width + 1 || j == height + 1)
                        Put(new(x + i, y + j), i == 2 && j == 0 ? "door" : "wall");
            Put(new(x + 1, y + 1), "bed");
        }
        House(10, 10, kind is 'A' or 'B' or 'E' ? 2 : 5, kind is 'A' or 'B' or 'E' ? 2 : 5);
        Put(new(11, 12), "chair"); Put(new(8, 10), "bench");
        Put(store, "chest"); w.Chests[store] = new(100); w.Policies[store] = new();
        if (kind != 'E') w.Chests[store].Add("bread", 30);
        else w.Residents.Add(new(new Cell(12, 9).Center) { Bed = bed, Hunger = 98 });
        if (kind is 'B' or 'F')
        {
            w.Gardens.Add(new(new(9, 7), new(13, 9)));
            Put(new(10, 7), "planter"); Put(new(11, 8), "tree"); Put(new(13, 8), "bush"); Put(new(13, 7), "hedge");
        }
        if (kind is 'C' or 'F')
        {
            Put(saw, "saw"); Put(new(15, 13), "rack"); Put(new(14, 14), "jig"); Put(new(15, 14), "kit");
            Put(new(14, 15), "mason");
            w.Openings[saw] = new(saw, "Woodworker", 1, 1, false);
            w.Openings[new(14, 15)] = new(new(14, 15), "Mason", 3, 1, false);
        }
        if (kind is 'D' or 'F')
        {
            Put(new(11, 13), "ornate"); Put(new(12, 12), "rug");
            Put(new(6, 9), "mason"); Put(new(6, 10), "saw"); Put(new(6, 11), "stove");
            w.Openings[new(6, 10)] = new(new(6, 10), "Woodworker", 8, 3, false);
        }
        if (kind == 'F')
        {
            House(20, 10, 2, 2); House(24, 10, 2, 2); House(28, 10, 2, 2);
            Put(new(21, 12), "table"); w.Gardens.Add(new(new(19, 7), new(22, 9)));
            Put(new(20, 8), "tree"); Put(new(21, 8), "planter"); Put(new(22, 8), "hedge");
        }
        w.RebuildRooms(); w.EvaluateTown(); w.Player.Position = new Cell(12, 9).Center;
        return w;
    }
    static Worker Candidate(World w, string key, string role = "Laborer")
    {
        var v = w.Visit()!;
        v.Position = w.Player.Position;
        v.Stats.Faction = v.Stats.Origin = key; v.Stats.Interest = role;
        return v;
    }
    public static void Run(Catalog data)
    {
        var towns = "ABCDEF".ToDictionary(k => k, k => Scenario(data, k));
        var rng = new Random(171);
        foreach (var (scenario, w) in towns)
        {
            var observed = w.Probability.Keys.ToDictionary(k => k, k => 0);
            for (int i = 0; i < 50000; i++) observed[w.Sample(rng.NextDouble())]++;
            foreach (var (key, count) in observed) Check(count > 0 && Math.Abs(count / 50000f - w.Probability[key]) < .01, "sample " + key);
            Console.WriteLine($"{scenario} {w.Interval:0.0}s " + string.Join(" ", observed.Select(p => $"{w.Probability[p.Key]:P1}/{p.Value / 50000f:P1}")));
        }
        var a = towns['A']; var b = towns['B']; var c = towns['C']; var d = towns['D']; var e = towns['E']; var mixed = towns['F'];
        Check(a.Probability[March] > .5 && a.Interval < e.Interval && a.Appeal[March] > e.Appeal[March], "starter");
        Check(b.Probability[Green] > a.Probability[Green] && c.Probability[Iron] > a.Probability[Iron] && d.Probability[Ash] > a.Probability[Ash], "development");
        var visitor = Candidate(a, March);
        visitor.Stats.Race = "Dwarf";
        var old = a.Probability[March];
        a.Adjust(March, -500, "test", visitor);
        Check(a.Probability[March] < old && !a.Invite(visitor), "trust");
        a.Adjust(March, 500, "recover", visitor);
        Check(!a.Invite(visitor), "cooldown");
        a = World.Load(data, a.Save()); visitor = a.Visitors.Single();
        Check(visitor.Stats.RetryInvite > 0 && visitor.Stats.Race == "Dwarf" && visitor.Stats.Origin == March && a.Events.Count == 2, "guest persistence");
        a.Elapsed += 6;
        Check(a.Invite(visitor) && a.Residents.Single() == visitor && !a.Visitors.Any(), "same identity");
        Check(!a.Invite(Candidate(a, March)), "occupied bed");
        var legacy = JsonNode.Parse(a.Save())!.AsObject(); legacy["Version"] = 3; legacy.Remove("Culture");
        legacy["Residents"]![0]!["Stats"]!.AsObject().Remove("Race");
        Check(World.Load(data, legacy.ToJsonString()).Residents.Single().Stats.Race == "Human", "v3 migration");
        Check(b.Green.Count > 0 && b.Invite(Candidate(b, Green)), "garden house");
        b = World.Load(data, b.Save());
        var elf = b.Residents.Single();
        b.ReviewCulture(elf);
        float happy = elf.Stats.Culture;
        b.Gardens.Clear(); b.EvaluateTown(); b.ReviewCulture(elf);
        Check(elf.Stats.Culture < happy && elf.Stats.UnhappySince >= 0, "garden lost");
        var recipe = data.Recipes.Single(r => r.Product == "ornate");
        Check(c.Level(saw) == 3 && c.Level(new(14, 15)) == 2 && c.Ready(saw, recipe) && c.Boost(saw) > 1, "equipment compatibility");
        c.Player.Position = new Cell(13, 13).Center;
        foreach (var (id, n) in recipe.Input) c.Player.Bag.Add(id, n);
        c.Start(recipe, saw);
        c.Tick(recipe.Seconds * .9f);
        Check(c.Player.Bag["ornate"] == 1 && c.Current == null, "faster advanced craft");
        c.Player.Position = new Cell(12, 9).Center;
        Check(!c.Invite(Candidate(c, Iron, "Cook")) && c.Invite(Candidate(c, Iron, "Woodworker")) && c.Slots(saw) == 0, "job fit");
        c.Objects[new(14, 14)] = "rack"; c.RebuildRooms();
        c.Orders[saw] = new(recipe, 1, false);
        Check(!c.Ready(saw, recipe) && !c.Schedule().Any() && c.Orders[saw].Status.Contains("jig"), "removed required jig");
        c.Objects.Remove(new(15, 14)); c.RebuildRooms(); Check(c.Level(saw) == 1, "duplicate rack");
        Check(d.Invite(Candidate(d, Ash)), "valuable housing");
        var poor = Scenario(data, 'C');
        foreach (var tile in poor.Rooms.Single().Cells.Where(t => poor.At(t) == null && t.X != 12)) poor.Objects[tile] = "chair";
        poor.RebuildRooms();
        var rich = Candidate(poor, Ash); poor.Adjust(Ash, 50, "test", rich);
        Check(!poor.Invite(rich) && poor.Assess(rich).Reason.Contains("value"), "spam and reputation bypass");
        foreach (var name in new[] { Ash, Green, Iron, March }) Check(mixed.Invite(Candidate(mixed, name, name == Iron ? "Woodworker" : "Laborer")), "mixed " + name);
        mixed = World.Load(data, mixed.Save());
        Check(mixed.Residents.Count == 4 && mixed.Level(saw) == 3 && mixed.Gardens.Count == 2 && mixed.Reputation.Count == 4, "mixed save");
        foreach (var member in mixed.Residents) mixed.ReviewCulture(member);
        Check(mixed.Residents.All(w => w.Stats.UnhappySince < 0), "four suitable homes");
        var resident = e.Residents.Single();
        resident.Bag.Add("stone", 2); resident.Effects.Add("berry", 1); e.TransferFunds(e.Player, resident, 2);
        e.Owners[store] = resident.Id;
        e.ReviewCulture(resident); e.Elapsed += data.Culture.Grace - 1; e.ReviewCulture(resident);
        Check(e.Residents.Count == 1, "grace");
        e = World.Load(data, e.Save()); resident = e.Residents.Single(); e.Elapsed += 2; e.ReviewCulture(resident);
        Check(e.Residents.Count == 0 && e.Shared(store) && e.Wallet(resident).Balance == 2 && e.LostAndFound["berry"] == 1 && e.LostAndFound["stone"] == 2, "departure settlement");
        var empty = new World(data);
        for (int i = 0; i < 70; i++) empty.Tick(.1f);
        var guest = empty.Visitors.Single();
        Check(guest.Stats.LeaveAt > empty.Elapsed && !empty.Actions(guest, new(20, 17)).Any(), "visitor permissions");
        Check(!empty.Residents.Any() && guest.Step == Step.Idle && guest.Stats.LeaveAt > 0, "independent arrivals");
        for (int i = 0; i < 200; i++) empty.Tick(.1f);
        Check(empty.Player.Near(Cell.At(guest.Position)) && empty.Meet(empty.Player, guest), "visitor walked to founder");
        guest.Stats.LeaveAt = empty.Elapsed; empty.Tick(.1f);
        Check(!empty.Visitors.Contains(guest) && empty.Locked.Count == 0 && empty.Reputation[guest.Stats.Faction] == 1, "expiry");
        Console.WriteLine("PASS identity A-F, distributions, recruitment, equipment, departure and migration");
    }
    public static void Measure(Catalog data)
    {
        var w = Scenario(data, 'F');
        var visitor = Candidate(w, Iron, "Woodworker");
        var room = w.Rooms.First();
        var resident = new Worker(w.Player.Position) { Bed = new(21, 11) };
        w.Residents.Add(resident);
        void Time(string name, Action action)
        {
            for (int i = 0; i < 30; i++) action();
            var timer = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) action();
            Console.WriteLine($"{name} {timer.Elapsed.TotalMilliseconds:F3} us/call");
        }
        Time("Attraction", w.EvaluateTown); Time("Environment", () => w.Surroundings(bed)); Time("Furniture", () => w.Inspect(room));
        Time("Equipment", () => w.Specialization(saw)); Time("Invite evaluation", () => w.Assess(visitor)); Time("Satisfaction", () => w.ReviewCulture(resident));
    }
}
