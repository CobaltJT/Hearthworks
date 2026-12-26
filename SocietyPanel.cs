using Godot;
using Hearth;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    int goods, partner, profession, slots = 1;
    bool meals;
    int homeIndex;
    public int ManualBedroomCount() => world.Residents.Count(w => w.Mind.AssignedBedroom != null);
    Cell? commission;
    string Merchandise => InventoryItems.ElementAt(goods % InventoryItems.Length).Key;
    string Who(Guid id) => id == World.TownId ? "Town" : world.Actors.FirstOrDefault(a => a.Id == id)?.Stats.Name ?? "Former member";
    void Action(bool ok, string error = "Check access, distance or reservations") => Say(ok ? "Done" : error);
    void Pair(int y, string left, Action a, string right, Action b, bool leftActive = false, bool rightActive = false)
    {
        Button(950, y, 152, left, a, leftActive); Button(1108, y, 153, right, b, rightActive);
    }
    void ItemPicker(int y)
    {
        int n = InventoryItems.Length;
        Pair(y, "<   " + NameOf(Merchandise), () => goods = (goods + n - 1) % n, "Next item   >", () => goods = (goods + 1) % n);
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
    void JobsPanel(Cell site)
    {
        var careers = world.Data.Society.Careers.Where(k => k.Value.Site == null || k.Value.Site == world.At(site)).Select(k => k.Key).ToArray();
        profession %= careers.Length;
        Row(408, "Offer    " + careers[profession] + "   >", () => profession = (profession + 1) % careers.Length);
        Pair(455, "Seats " + slots, () => slots = slots % 8 + 1, "Meal benefit " + meals, () => meals = !meals);
        Pair(502, "Publish", () => Action(world.Offer(LocalActor, site, careers[profession], slots, 0, meals)), "Close", () => Action(world.Offer(LocalActor, site, "Laborer", 0, 0, false)));
        if (world.Openings.TryGetValue(site, out var job))
        {
            Note(567, $"{job.Career}    {job.Seats} posts · Meal benefit {job.Meals}");
            int y = 598;
            foreach (var employee in world.Residents.Where(w => w.Mind.Workplace == site).Take(6))
            { Note(y, employee.Stats.Name); y += 24; }
        }
        else Note(567, "Stand beside a shared station to post a job.");
    }
    void Visit(Worker w)
    {
        var bond = LocalActor.Stats.Bonds.GetValueOrDefault(w.Id);
        Note(380, $"Familiar {bond?.Familiarity ?? 0}   Like {bond?.Affinity ?? 0}   Trust {bond?.Trust ?? 0}");
        Row(408, "Talk nearby", () => Action(world.Meet(LocalActor, w), "Move closer or wait four seconds"));
        if (world.Residents.Contains(w))
        {
            ItemPicker(460);
            Row(515, "Give one " + NameOf(Merchandise), () => Action(world.Meet(LocalActor, w, Merchandise), "Check distance, stock and cooldown"));
        }
        Note(590, "Strongest connections");
        int y = 624;
        foreach (var (id, b) in w.Stats.Bonds.OrderByDescending(pair => pair.Value.Affinity).Take(5))
        {
            Note(y, Who(id) + $"   {b.Familiarity} / {b.Affinity} / {b.Trust}"); y += 28;
        }
    }
    void ProjectsPanel()
    {
        Row(262, "Choose tile for public " + NameOf(selected), () => { commission = null; choosingSite = true; });
        Note(320, commission is Cell target ? "Site " + XY(target) : $"Select a part with {Controls.Hint(Controls.Plan)}, then a map tile.");
        Row(332, "Commission at marked tile", () => Action(commission is Cell c && world.Commission(LocalActor, c, selected, planRotation), "Check proximity, space and supply"));
        if (world.Petitions.Count == 0) { Note(420, "No requests yet"); return; }
        index %= world.Petitions.Count;
        Pair(400, "< Previous", () => index = (index + world.Petitions.Count - 1) % world.Petitions.Count, $"Next {index + 1}/{world.Petitions.Count} >", () => index = (index + 1) % world.Petitions.Count);
        var p = world.Petitions[index];
        Row(461, Who(p.Sponsor) + "   ·   " + XY(p.Site), () => Locate(p.Site));
        Note(531, p.Benefit);
        Note(561, BuildMaterials(p.Item));
        if (p.Approved) { Note(610, world.Plans.TryGetValue(p.Site, out var plan) ? (plan.Ready ? "Awaiting builder" : "Awaiting delivery") : "Completed"); return; }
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
        Row(470, "Resident proposals   " + p.Proposals, () => p.Proposals = !p.Proposals, p.Proposals);
        Row(520, "Public leisure   " + p.Facilities, () => p.Facilities = !p.Facilities, p.Facilities);
        Row(575, "Maximum trip   " + world.TravelLimit, () => world.TravelLimit = world.TravelLimit % 80 + 10);
        Note(713, "Projects consume materials, not money.");
        Note(745, "Explicit orders work in all modes.");
    }
}
