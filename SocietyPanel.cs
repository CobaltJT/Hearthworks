using Godot;
using Hearth;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    readonly string[] societyPages = { "Goals", "History", "Jobs", "Homes", "Social", "Projects", "Council", "Treasury", "Journal", "Monitor" };
    int goods, partner, profession, slots = 1;
    bool meals;
    int homeIndex;
    public int ManualBedroomCount() => world.Residents.Count(w => w.Mind.AssignedBedroom != null);
    Cell? commission;
    string Merchandise => InventoryItems.ElementAt(goods % InventoryItems.Length).Key;
    string Who(Guid id) => id == World.TownId ? "Town" : world.ControlledActors.FirstOrDefault(a => a.Id == id)?.Stats.Name ??
        world.Residents.FirstOrDefault(w => w.Id == id)?.Stats.Name ?? "Visitor / former member";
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
                    $"Town post {XY(job)}   ·   {post.Career}" : "Independent");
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
            case "Social": Visit(resident!); break;
            case "Projects": ProjectsPanel(); break;
            case "Council": Council(); break;
            case "Treasury":
                TextAt(950, 344, "Settlement   " + world.AvailableFunds + " crowns", 18, Gold);
                Note(388, "Visitors pay for completed inn meals.");
                Note(420, "Berries 2 · Greens 3 · Bread 4 · Meal 5");
                Note(466, "Currency has no effect yet.");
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
                foreach (var (title, meter) in new[] { ("Goals", m.Goals), ("Planning", m.Plans), ("Social", m.Social), ("Projects", m.Projects) })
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
        var bedrooms = world.Rooms.Where(room => room.Bedroom).ToArray();
        var assigned = world.AssignedRoom(w);
        Note(548, w.Mind.AssignedBedroom is Cell anchor
            ? $"Assigned: {XY(anchor)}" + (w.Bed == null ? " (waiting)" : "")
            : w.Bed is Cell b ? "Auto bed " + XY(b) : "No housing");
        if (bedrooms.Length > 0)
        {
            homeIndex %= bedrooms.Length;
            var room = bedrooms[homeIndex];
            var site = room.Contents.First(p => p.Value == "bed").Key;
            var owner = world.BedroomOwner(room);
            Row(578, $"Bedroom {homeIndex + 1}/{bedrooms.Length} · {XY(site)} >", () => homeIndex = (homeIndex + 1) % bedrooms.Length, assigned == room);
            Note(635, owner == null ? "Unassigned room" : "Reserved for " + owner.Stats.Name);
            Pair(653, "Assign bedroom", () => Action(world.AssignBedroom(w, site), "Room assigned or inaccessible"),
                "Locate room", () => Locate(site));
        }
        else Note(592, "Build an enclosed bedroom first.");
        Row(712, "Unassign / automatic beds", () => Action(world.UnassignBedroom(w), "No manual assignment"), w.Mind.AssignedBedroom != null);
        Note(773, "Room assignment does not confer ownership.");
    }
    void JobsPanel()
    {
        if (!Browse(world.Stations.Count, "Workplace")) return;
        var site = world.Stations.Keys.ElementAt(index);
        var careers = world.Data.Society.Careers.Where(k => k.Value.Site == null || k.Value.Site == world.At(site)).Select(k => k.Key).ToArray();
        profession %= careers.Length;
        Row(315, NameOf(world.At(site)!) + "   " + XY(site), () => Locate(site));
        Row(365, "Offer    " + careers[profession] + "   >", () => profession = (profession + 1) % careers.Length);
        Row(412, "Seats   " + slots, () => slots = slots % 8 + 1);
        Row(459, "Meal benefit   " + meals, () => meals = !meals, meals);
        Pair(510, "Publish", () => Action(world.Offer(LocalActor, site, careers[profession], slots, 0, meals)), "Close", () => Action(world.Offer(LocalActor, site, "Laborer", 0, 0, false)));
        if (world.Openings.TryGetValue(site, out var job))
        {
            Note(590, $"{job.Career}    {job.Seats} posts");
            int y = 620;
            foreach (var employee in world.Residents.Where(w => w.Mind.Workplace == site).Take(6))
            { Note(y, employee.Stats.Name); y += 24; }
        }
        else Note(590, "Stand beside a shared station to hire.");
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
        Row(400, "Commission at marked tile", () => Action(commission is Cell c && world.Commission(LocalActor, c, selected, planRotation), "Check proximity, space and supply"));
        if (world.Petitions.Count == 0) { Note(485, "No requests yet"); return; }
        Browse(world.Petitions.Count, "Project");
        var p = world.Petitions[index];
        Row(461, Who(p.Sponsor) + "   ·   " + XY(p.Site), () => Locate(p.Site));
        Note(531, p.Benefit);
        Note(561, $"{BuildMaterials(p.Item)}");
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
        Row(520, "Resident proposals   " + p.Proposals, () => p.Proposals = !p.Proposals, p.Proposals);
        Row(620, "Public leisure   " + p.Facilities, () => p.Facilities = !p.Facilities, p.Facilities);
        Note(713, "Projects consume materials, not money.");
        Note(745, "Explicit orders work in all modes.");
    }
}
