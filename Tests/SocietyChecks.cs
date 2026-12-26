using Hearth;
using System;
using System.Linq;
using System.Numerics;

static class SocietyChecks
{
    static readonly Cell bench = new(21, 16), store = new(24, 16), stall = new(22, 19), center = new(22, 17);
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception(detail);
    }
    static void RunFor(World w, float seconds)
    {
        for (int i = 0; i < seconds * 10; i++) w.Tick(.1f);
    }
    static void Put(World w, Cell c, string item)
    {
        foreach (var (material, count) in w.BuildCost(item)) Check(w.Founder.Bag.Add(material, count), "fixture material");
        Check(w.Place(w.Founder, c, item, legacy: true), "Install " + item + " " + c);
    }
    static void Audit(World w)
    {
        Check(w.Money.Accounts.Values.Sum(a => (long)a.Balance) == w.Money.Issued &&
            w.Money.Accounts.Values.All(a => a.Balance >= 0) && w.AvailableFunds >= 0, "money conservation");
        Check(w.Residents.All(r => r.Mind.History.Count <= 12) && w.Money.Journal.Count <= 100, "bounded histories");
        Check(w.Petitions.Select(p => p.Site).Distinct().Count() == w.Petitions.Count, "unique sites");
    }
    static World Village(Catalog data)
    {
        var w = new World(data);
        Put(w, bench, "bench"); Put(w, store, "chest"); Put(w, stall, "chest");
        w.Chests[store].Add("wood", 20);
        w.Chests[stall].Add("bread", 12);
        w.Chests[stall].Add("hammer", 1);
        Check(w.Shared(stall) && !w.Market(w.Founder, stall, true), "shared stock");
        w.Residents.Add(new(center.Center));
        return w;
    }
    static void Endurance(Catalog data)
    {
        foreach (string name in new[] { "employed", "shortage", "jobless", "unequal", "homeless", "broken", "competition" })
        {
            var w = Village(data);
            w.Residents.Add(new(center.Center));
            if (name != "jobless") w.Offer(w.Founder, bench, "Carpenter", 2, 2, true);
            if (name != "shortage") w.Chests[store].Add("berry", 40);
            if (name == "unequal") w.TransferFunds(w.Founder, w.Residents[0], 60);
            if (name == "broken") w.Chests[store].Remove("wood", 20);
            if (name == "competition")
            {
                w.Chests[store].Add("plank", 4);
                Check(w.Commission(w.Founder, new(21, 18), "wall") && w.Commission(w.Founder, new(23, 18), "wall"), "two commissions");
                Check(!w.Commission(w.Founder, new(23, 18), "wall"), "no duplicate");
            }
            if (name != "homeless")
            {
                w.Gather(w.Founder, new(20, 17)); w.Founder.Position = new(22, 17.5f);
                for (int x = 20; x <= 23; x++) for (int y = 17; y <= 19; y++)
                    {
                        if (y == 18 && x is 21 or 22 || new Cell(x, y) == stall || w.At(new(x, y)) != null || w.Plans.ContainsKey(new(x, y))) continue;
                        Put(w, new(x, y), y == 17 && x is 21 or 22 ? "door" : "wall");
                    }
                if (name != "competition") { Put(w, new(21, 18), "bed"); Put(w, new(22, 18), "bed"); }
            }
            w.Configure(w.Founder, bench, data.Recipes[1], 20, true);
            int changes = 0;
            string previous = "";
            for (int i = 0; i < 80; i++)
            {
                RunFor(w, 15);
                Audit(w);
                Check(w.Petitions.Count <= 24 && w.Orders.Count <= 1, "bounded plans");
                if (i == 16)
                {
                    if (name == "shortage") w.Chests[store].Add("berry", 20);
                    if (name == "broken") w.Chests[store].Add("wood", 20);
                    if (name == "jobless") w.Offer(w.Founder, bench, "Carpenter", 2, 2, true);
                }
                if (i == 40) w = World.Load(data, w.Save());
                var role = w.Residents[0].Mind.Profession;
                if (previous != role) { changes++; previous = role; }
            }
            Check(changes <= 15, "occupation thrashing");
            Check(w.Stock("plank") == 20 && w.Stock("wood") == 10, name + " resource balance");
            Check(w.Chests[stall]["bread"] + w.Stock("berry") + w.Eaten == (name == "shortage" ? 32 : 52), name + " food balance");
            if (name == "competition") Check(w.At(new(21, 18)) == "wall" && w.At(new(23, 18)) == "wall" && w.Plans.Count == 0, "competing projects");
            if (name == "homeless") Check(w.Residents.All(a => a.Bed == null), "no phantom housing");
            if (name == "jobless") Check(w.Residents.Any(a => a.Mind.Workplace == bench), "later hires");
            w.Policy.Mode = Control.Managed;
            RunFor(w, 25);
            Check(w.Locked.SetEquals(w.Uses.Values.Where(u => u.Action.Exclusive).Select(u => u.Site)), name + " unreleased locks");
            Console.WriteLine("PASS 1200s " + name);
        }
    }
    public static void Run(Catalog data)
    {
        // Fixed population workload intentionally runs without housing.
        Endurance(data with { Culture = data.Culture with { Grace = 1500 } });
        var controlled = Village(data);
        controlled.Policy.Recruit = false;
        controlled.Policy.Mode = Control.Managed;
        controlled.Offer(controlled.Founder, bench, "Carpenter", 1, 2, true);
        RunFor(controlled, 55);
        Check(controlled.Residents.First().Mind.Workplace == null, "managed behavior");
        controlled.Policy.Mode = Control.Mixed;
        RunFor(controlled, 30);
        Check(controlled.Residents.First().Mind.Workplace == bench, "mixed job search");
        var old = ActorChecks.Legacy(controlled, 2);
        old.Remove("Society");
        foreach (var actor in old["Residents"]!.AsArray())
        {
            actor!["Stats"]!.AsObject().Remove("Mind");
            actor["Stats"]!.AsObject().Remove("Bonds");
        }
        var migrated = World.Load(data, old.ToJsonString());
        Check(migrated.Money.Issued == data.Society.Treasury &&
            migrated.Residents.First().Mind.Workplace == null && migrated.Stock("bread") == 12, "legacy conversion");
        Audit(World.Load(data, migrated.Save()));
        Console.WriteLine("PASS managed and mixed work, v2 migration and zero starting treasury");
        var oldEconomy = Village(data);
        var formerOwner = oldEconomy.Residents.Single();
        oldEconomy.Owners[store] = formerOwner.Id;
        oldEconomy.Unclaimed.Add(stall);
        oldEconomy.Grants.Add(new(store, Guid.Empty, Permit.Use));
        oldEconomy.Shops[stall] = new();
        oldEconomy.Shops[stall].Prices["bread"] = 3;
        oldEconomy.Openings[bench] = new(bench, "Carpenter", 7, 1, false);
        oldEconomy.Money.Get(World.TownId).Balance = 29;
        oldEconomy.Money.Get(formerOwner.Id).Balance = 5;
        oldEconomy.Money.Issued = 34;
        var shared = World.Load(data, oldEconomy.Save());
        Check(shared.AvailableFunds == 29 && shared.Shared(store) && shared.Shared(stall) &&
              shared.Owners.Count == 0 && shared.Unclaimed.Count == 0 && shared.Grants.Count == 0 &&
              shared.Shops.Count == 0 && shared.Stock("bread") == 12 && shared.Stock("wood") == 20 &&
              shared.Openings[bench].Wage == 0, "legacy economy goods and treasury migrate");
        shared.Audit();
        var poor = Village(data with { Society = data.Society with { Treasury = 0 } });
        poor.Price(poor.Founder, stall, "wood", 2, true);
        poor.Founder.Bag.Add("wood", 1);
        Check(!poor.Trade(poor.Founder, stall, "wood", false) && poor.Founder.Bag["wood"] == 1, "no debt");
        Check(!poor.TransferFunds(poor.Founder, null, 5), "no transfers");
        poor.Policy.PublicFood = false;
        poor.Chests[store].Add("berry", 2);
        var hungry = poor.Residents[0];
        hungry.Hunger = 93;
        Check(!poor.Allowed(hungry, store, "berry"), "distribution policy");
        RunFor(poor, 35);
        Check(poor.Eaten == 1, "emergency access");
        Audit(poor);
        Console.WriteLine("PASS treasury-independent work, public policy and emergency access");

        var business = Village(data);
        business.Chests[store].Add("plank", 4);
        business.Offer(business.Founder, bench, "Carpenter", 1, 2, false);
        for (int i = 0; i < 110 && !business.Petitions.Any(); i++) RunFor(business, 1);
        var bid = business.Petitions.Single();
        Check(bid.Item == "chest" && !bid.Approved, "operator proposal");
        Check(business.Reject(bid) && !business.Orders.Any(), "decline without side effects");
        business.Policy.Budget = 2;
        business.Policy.Budget = 5;
        Check(business.Commission(business.Founder, new(23, 18), "chest") && business.Orders[bench].Recipe.Product == "chest", "commission production");
        for (int i = 0; i < 75 && business.At(new(23, 18)) == null; i++) RunFor(business, 1);
        Check(business.At(new(23, 18)) == "chest" && business.Stock("plank") == 0 && !business.Petitions.Any(), "commission completion");
        Audit(business);
        Console.WriteLine("PASS professional proposal, rejection, public production and construction without funding");

        var w = Village(data with { Culture = data.Culture with { Grace = 500 } });
        var employee = w.Residents.Single();
        Check(w.Offer(w.Founder, bench, "Carpenter", 2, 3, true) && w.Configure(w.Founder, bench, data.Recipes[1], 10, false), "unpaid post");
        RunFor(w, 45);
        Check(employee.Mind.Workplace == bench && w.Openings[bench].Wage == 0 && w.Wallet(employee).Wages == 0 && w.Stock("plank") == 10, "productive unpaid role");
        employee.Hunger = 89;
        RunFor(w, 26);
        Check(w.Eaten == 1 && employee.Hunger < 15, "shared meal");
        Audit(w);
        w = World.Load(w.Data, w.Save());
        employee = w.Residents.Single();
        Check(employee.Mind.Workplace == bench && w.Openings[bench].Wage == 0 && w.Shops.Count == 0, "unpaid post persistence");
        var stranger = new Worker(employee.Position);
        w.Residents.Add(stranger);
        Check(w.Shared(store) && w.Access(stranger, store) && w.Join(stranger, employee), "shared property and family");
        Check(w.Meet(employee, stranger) && !w.Meet(employee, stranger), "social cooldown");
        stranger.Position = w.Founder.Position;
        w.Founder.Bag.Add("soap", 1);
        Check(w.Meet(w.Founder, stranger, "soap") && stranger.Effects["soap"] == 1, "personal gift");
        var copy = World.Load(data, w.Save());
        Check(copy.Residents[1].Effects["soap"] == 1 && copy.Residents[1].Stats.Bonds.ContainsKey(Guid.Empty), "goods and bonds persisted");

        var projects = new World(data);
        Put(projects, store, "chest");
        projects.Chests[store].Add("chair", 1);
        projects.Chests[store].Add("bed", 1);
        projects.Chests[store].Add("berry", 10);
        projects.Gather(projects.Founder, new(24, 18));
        projects.Founder.Position = new(22.9f, 17.9f);
        for (int x = 21; x <= 24; x++) for (int y = 16; y <= 19; y++)
            {
                Cell c = new(x, y);
                if (c == store) continue;
                if (x == 21 || x == 24 || y == 16 || y == 19) Put(projects, c, c == new Cell(23, 16) ? "door" : "wall");
            }
        projects.Founder.Position = center.Center;
        Put(projects, new(22, 18), "bed");
        var guest = projects.Visit()!; guest.Stats.Faction = "Free Marches"; guest.Position = center.Center;
        Check(projects.Invite(projects.Founder, guest), "invite proposer");
        for (int i = 0; i < 120 && !projects.Petitions.Any(); i++) RunFor(projects, 1);
        Check(projects.Petitions.Count == 1 && !projects.Plans.Any(), "proposal awaits consent");
        var request = projects.Petitions.Single();
        Check(projects.Approve(request, new(23, 18)) && !projects.Approve(request), "approval once");
        projects = World.Load(data, projects.Save());
        for (int i = 0; i < 75 && projects.At(new(23, 18)) == null; i++) RunFor(projects, 1);
        Check(projects.At(new(23, 18)) == "chair" && !projects.Petitions.Any() && projects.Stock("chair") == 0, "construction from proposal");
        Check(projects.Wallet(projects.Residents.First()).Balance == 0, "project fee");
        Audit(projects);
        Console.WriteLine("PASS consent, relocation, approved project persistence and physical completion");
    }
}
