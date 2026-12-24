using Godot;
using Hearth;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    readonly string[] societyPages = { "Goals", "History", "Jobs", "Homes", "Rights", "Market", "Social", "Projects", "Council", "Accounts", "Journal", "Monitor" };
    int goods, partner, profession, slots = 1, offerPay = -1, ask = 2, bid = 1;
    bool meals;
    Cell? commission;
    string Merchandise => InventoryItems.ElementAt(goods % InventoryItems.Length).Key;
    string Who(Guid id) => id == World.TownId ? "Town" : world.ControlledActors.FirstOrDefault(a => a.Id == id)?.Stats.Name ??
        world.Residents.FirstOrDefault(w => w.Id == id)?.Stats.Name ?? "Former member";
    void Action(bool ok, string error = "Check access, distance or reservations") => Say(ok ? "Done" : error);
    void Pair(int y, string left, Action a, string right, Action b)
    {
        Button(950, y, 152, left, a); Button(1108, y, 153, right, b);
    }
    void ItemPicker(int y)
    {
        int n = InventoryItems.Length;
        Pair(y, "<   " + NameOf(Merchandise), () => goods = (goods + n - 1) % n, "Next item   >", () => goods = (goods + 1) % n);
    }
    void SocietyPage()
    {
        var list = world.Residents;
        Worker? resident = null;
        if (section is "Goals" or "History" or "Homes" or "Social")
        {
            if (!Browse(list.Count, "Inhabitant")) return;
            resident = list[index];
            Row(310, resident.Stats.Name + "    /    " + resident.Mind.Profession, () => { Locate(Cell.At(resident.Position)); follow = resident; });
        }
        switch (section)
        {
            case "Goals":
                var w = resident!; var mind = w.Mind;
                Note(380, "Goal   " + mind.Goal);
                Note(406, "Reason   " + mind.Why);
                Note(432, "Plan   " + (world.Uses.TryGetValue(w, out var use) ? use.Action.Name : w.PlanText));
                Note(458, "Failure   " + (w.Failure != "" ? w.Failure : mind.LastFailure));
                Note(484, $"Social {mind.Sociability}   Ambition {mind.Ambition}");
                Note(510, mind.Workplace is Cell job && world.Openings.TryGetValue(job, out var post) ?
                    $"Town post {XY(job)}   ·   {post.Wage} / job" : "Independent");
                Note(536, $"Commitment {Math.Max(0, mind.Committed - world.Elapsed):0}s");
                int y = 573;
                foreach (var (goal, value) in mind.Scores.Take(5)) { Note(y, $"{goal}  {value:0.0}"); y += 24; }
                Note(727, "Effects   " + Stacks(w.Effects));
                Note(755, "Transit   " + Stacks(w.Bag));
                break;
            case "History":
                int line = 380;
                foreach (string s in resident!.Mind.History.AsEnumerable().Reverse()) { Note(line, s); line += 31; }
                break;
            case "Homes": Homes(resident!); break;
            case "Jobs": JobsPanel(); break;
            case "Rights": Rights(); break;
            case "Market": Counter(); break;
            case "Social": Visit(resident!); break;
            case "Projects": ProjectsPanel(); break;
            case "Council": Council(); break;
            case "Accounts":
                var accounts = list.Select(a => a.Id).Prepend(Guid.Empty).Prepend(World.TownId).ToArray();
                Browse(accounts.Length, "Account");
                var id = accounts[index]; var balance = world.Money.Get(id);
                TextAt(950, 344, Who(id) + "    " + balance.Balance + " crowns", 18, Gold);
                Note(388, $"In {balance.Income}    Out {balance.Spent}    Wages {balance.Wages}");
                Note(420, $"Bought {balance.Bought}    Sold {balance.Sold}");
                Note(466, $"All grants {world.Money.Issued}   ·   Retired 0");
                Note(496, "Available public funds   " + world.AvailableFunds);
                if (id != Guid.Empty) Row(535, "Give 5 from founder", () => Action(world.TransferFunds(LocalActor, id == World.TownId ? null : list[index - 2], 5)));
                Note(615, "Recipients must be nearby to receive gifts.");
                break;
            case "Journal":
                var journal = world.Money.Journal;
                if (!Browse((journal.Count + 6) / 7, "Recent activity")) break;
                int j = 348;
                foreach (var entry in journal.AsEnumerable().Reverse().Skip(index * 7).Take(7))
                {
                    TextAt(950, j, $"{entry.Time:0}s   {entry.Purpose} {entry.Item}   {entry.Amount}", 14, Gold);
                    Note(j + 23, Who(entry.From) + " → " + Who(entry.To)); j += 62;
                }
                break;
            case "Monitor":
                var m = world.Metrics;
                int at = 300;
                foreach (var (title, meter) in new[] { ("Goals", m.Goals), ("Planning", m.Plans), ("Economy", m.Markets), ("Social", m.Social), ("Projects", m.Projects), ("Permissions", m.Rights) })
                { Note(at, $"{title}    {meter.Calls}   ·   {meter.Milliseconds:0.00} ms total"); at += 46; }
                Note(630, $"Since last load. {Controls.Hint(Controls.People)} → Timing for tick cost.");
                break;
        }
    }

    void PickWorker(int y)
    {
        var list = world.Residents;
        if (list.Count == 0) return;
        partner %= list.Count;
        Row(y, "Member    " + list[partner].Stats.Name + "    >", () => partner = (partner + 1) % list.Count);
    }
    void Homes(Worker w)
    {
        var family = world.Family(w);
        var members = world.Residents.Where(r => world.Family(r) == family).ToArray();
        Note(382, "Household   " + members[0].Stats.Name + "    ·   " + members.Length + " members");
        Note(410, "Food target   " + members.Length * world.Data.FoodPerResident);
        PickWorker(438);
        Pair(487, "Join family", () => Action(world.Join(w, world.Residents[partner])), "Live alone", () => w.Mind.Family = Guid.NewGuid());
        Note(562, w.Bed is Cell b ? "Occupies " + XY(b) : "No housing");
        Row(590, "Move to next vacant bed", () => Action(world.Beds.Any(c => c != w.Bed && world.MoveHome(w, c, true)), "No reachable vacancy"));
        Row(638, "Stay in place   " + w.Mind.Stay, () => w.Mind.Stay = !w.Mind.Stay, w.Mind.Stay);
        Note(717, "Members share access to private chests.");
        Note(745, "Living here does not confer ownership.");
    }
    void JobsPanel()
    {
        if (!Browse(world.Stations.Count, "Workplace")) return;
        var site = world.Stations.Keys.ElementAt(index);
        var careers = world.Data.Society.Careers.Where(k => k.Value.Site == null || k.Value.Site == world.At(site)).Select(k => k.Key).ToArray();
        profession %= careers.Length;
        int pay = offerPay < 0 ? world.Policy.Wage : offerPay;
        Row(315, NameOf(world.At(site)!) + "   " + XY(site), () => Locate(site));
        Row(365, "Offer    " + careers[profession] + "   >", () => profession = (profession + 1) % careers.Length);
        Pair(412, "Seats   " + slots, () => slots = slots % 8 + 1, "Pay per job   " + pay, () => offerPay = (pay + 1) % 11);
        Row(459, "Meal benefit   " + meals, () => meals = !meals, meals);
        Pair(510, "Publish", () => Action(world.Offer(LocalActor, site, careers[profession], slots, pay, meals)), "Close", () => Action(world.Offer(LocalActor, site, "Laborer", 0, 0, false)));
        if (world.Openings.TryGetValue(site, out var job))
        {
            Note(590, $"{job.Career}    {job.Seats} posts    {job.Wage} crowns");
            int y = 620;
            foreach (var employee in world.Residents.Where(w => w.Mind.Workplace == site).Take(6))
            { Note(y, employee.Stats.Name); y += 24; }
        }
        else Note(590, "Stand beside a shared station to hire.");
    }
    void Rights()
    {
        var sites = world.Chests.Keys.Concat(world.Stations.Keys).Concat(world.Beds).Distinct().ToArray();
        if (!Browse(sites.Length, "Property")) return;
        Cell c = sites[index];
        Row(320, NameOf(world.At(c)!) + "   " + XY(c), () => Locate(c));
        Note(390, "Owner   " + world.Owner(c) + (world.Locked.Contains(c) ? "   / reserved" : ""));
        if (world.Residents.Count == 0) return;
        PickWorker(414);
        var w = world.Residents[partner];
        var site = world.Beds.Contains(c) ? world.Rooms.First(r => r.Cells.Contains(c)).Cells.Where(cell => world.At(cell) == null).ToArray() : new[] { c };
        if (site.Length == 0) { Note(500, "No vacant interior cells."); return; }
        foreach (Permit bit in new[] { Permit.Use, Permit.Modify, Permit.Transfer })
        {
            var current = world.Grants.FirstOrDefault(g => g.Site == site[0] && g.Holder == w.Id)?.Rights ?? Permit.None;
            Row(480 + (bit == Permit.Use ? 0 : bit == Permit.Modify ? 50 : 100), bit + "   " + current.HasFlag(bit), () =>
            {
                Action(site.All(cell => world.GrantTo(LocalActor, cell, w.Id, current ^ bit)));
            }, current.HasFlag(bit));
        }
        Note(660, "Grants add rights to normal access.");
        Note(692, "Beds target empty interior tiles.");
        Note(724, $"{Controls.Hint(Controls.People)} → Works assigns ownership.");
    }

    void Counter()
    {
        if (!Browse(world.Chests.Count, "Counter")) return;
        var c = world.Chests.Keys.ElementAt(index);
        var id = Merchandise;
        Row(315, "Chest   " + XY(c) + "   ·   " + world.Owner(c), () => Locate(c));
        if (!world.Shops.TryGetValue(c, out var shop))
        {
            Row(375, "Convert shared chest to town stall", () => Action(world.Market(LocalActor, c, true)));
            Note(452, "Stock before opening, or sell to it.");
            Note(483, "Stall stock leaves the public inventory.");
            return;
        }
        ItemPicker(368);
        Note(435, $"At stall {world.Chests[c][id]}   Pack {Bag[id]}   Funds {world.Wallet(LocalActor).Balance}");
        Pair(457, "Ask    " + ask, () => ask = (ask + 1) % 16, "Bid    " + bid, () => bid = (bid + 1) % 16);
        Row(506, "Set prices   ·   zero disables", () => Action(bid <= ask || ask == 0 ? world.Price(LocalActor, c, id, ask) && world.Price(LocalActor, c, id, bid, true) : false, "Check prices and access"));
        Pair(555, "Buy    " + shop.Prices.GetValueOrDefault(id), () => { if (!world.Trade(LocalActor, c, id, true)) Say(world.TradeError); },
            "Sell    " + shop.Requests.GetValueOrDefault(id), () => { if (!world.Trade(LocalActor, c, id, false)) Say(world.TradeError); });
        Note(625, $"Town funds {world.AvailableFunds}    Missed {shop.Missed}");
        Row(655, "Close and return stock to town", () => Action(world.Market(LocalActor, c, false)));
        Note(735, "Trade and set prices beside the chest.");
    }
    void Visit(Worker w)
    {
        var bond = LocalActor.Stats.Bonds.GetValueOrDefault(w.Id);
        Note(380, $"Familiar {bond?.Familiarity ?? 0}   Like {bond?.Affinity ?? 0}   Trust {bond?.Trust ?? 0}");
        Row(408, "Talk nearby", () => Action(world.Meet(LocalActor, w), "Move closer or wait four seconds"));
        ItemPicker(460);
        Row(515, "Give one " + NameOf(Merchandise), () => Action(world.Meet(LocalActor, w, Merchandise), "Check distance, stock and cooldown"));
        Note(590, "Strongest connections");
        int y = 624;
        foreach (var (id, b) in w.Stats.Bonds.OrderByDescending(pair => pair.Value.Affinity).Take(5))
        {
            Note(y, Who(id) + $"   {b.Familiarity} / {b.Affinity} / {b.Trust}"); y += 28;
        }
    }
    void ProjectsPanel()
    {
        Row(310, "Choose tile for public " + NameOf(selected), () => { commission = null; choosingSite = true; });
        Note(375, commission is Cell target ? "Site   " + XY(target) : $"Select a part with {Controls.Hint(Controls.Plan)}, then a map tile.");
        Row(400, "Commission at marked tile", () => Action(commission is Cell c && world.Commission(LocalActor, c, selected, planRotation), "Check proximity, budget and supply"));
        if (world.Petitions.Count == 0) { Note(485, "No requests yet"); return; }
        Browse(world.Petitions.Count, "Project");
        var p = world.Petitions[index];
        Row(461, Who(p.Sponsor) + "   ·   " + XY(p.Site), () => Locate(p.Site));
        Note(531, p.Benefit);
        Note(561, $"{BuildMaterials(p.Item)}   ·   {p.Fee} crowns");
        if (p.Approved) { Note(610, world.Plans[p.Site].Ready ? "Awaiting builder" : "Awaiting delivery"); return; }
        Pair(598, "Approve", () => Action(world.Approve(p), world.ProjectError), "Reject", () => Action(world.Reject(p)));
        Row(652, "Approve at marked tile", () => Action(commission is Cell c && world.Approve(p, c), "Choose an open tile within policy"));
    }
    bool choosingSite;
    void Council()
    {
        var p = world.Policy;
        Row(270, "Control    " + p.Mode, () => p.Mode = (Hearth.Control)(((int)p.Mode + 1) % 3));
        Row(320, "Recruit   " + p.Recruit, () => p.Recruit = !p.Recruit, p.Recruit);
        Row(370, "Free public food   " + p.PublicFood, () => p.PublicFood = !p.PublicFood, p.PublicFood);
        Row(420, "Emergency stock    " + p.Emergency, () => p.Emergency = (p.Emergency + 1) % 21);
        Row(470, "New job wage    " + p.Wage, () => { p.Wage = (p.Wage + 1) % 11; offerPay = -1; });
        Row(520, "Resident proposals   " + p.Proposals, () => p.Proposals = !p.Proposals, p.Proposals);
        Row(570, "Project cap    " + p.Budget, () => p.Budget = (p.Budget + 1) % 21);
        Row(620, "Public leisure   " + p.Facilities, () => p.Facilities = !p.Facilities, p.Facilities);
        Note(713, "Approved commitments remain funded.");
        Note(745, "Explicit orders work in all modes.");
    }
}
