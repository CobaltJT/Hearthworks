using Godot;
using Hearth;
using System;
using System.Linq;
using System.Collections.Generic;
using V = Godot.Vector2;

public partial class Main
{
    string section = "People", paint = "", crop = "wheat", resource = "all";
    int index, seed = 231, keep;
    bool demand, confirmNew;
    Cell? pin, corner;
    Worker? follow;
    bool plant = true, reap = true, repeat = true;
    string[] Sections = { "People", "Land", "Fields", "Groves", "Works", "Goods", "Rooms", "Plans", "Gear", "Alerts", "World", "Timing" };
    string[] Goods = { "bread", "meal", "greens", "berry", "shirt", "soap" };

    void Manage(string name)
    {
        choosingSite = false;
        tab = "Manage"; section = name; index = 0; paint = ""; corner = null; confirmNew = false;
    }
    void Locate(Cell c)
    {
        follow = null; pin = c;
        Say($"Waypoint   {XY(c)}   ·   {Controls.Hint(Controls.Cancel)} clears");
    }
    void TargetSite(Cell c)
    {
        Locate(c);
        if (world.NearSite(LocalActor, c)) Interact(c);
    }

    void Paint(Cell c)
    {
        if (!World.Inside(c)) return;
        if (corner is not Cell a) { corner = c; Say("Select the opposite corner"); return; }
        if (paint == "Garden") { world.Gardens.Add(new(a, c)); world.EvaluateTown(); Manage("Gardens"); index = world.Gardens.Count - 1; return; }
        if (paint == "Grove")
        {
            world.Groves.Add(new(a, c, resource, true, keep));
            Manage("Groves"); index = world.Groves.Count - 1;
        }
        else
        {
            int added = 0;
            for (int x = Math.Min(a.X, c.X); x <= Math.Max(a.X, c.X); x++)
                for (int y = Math.Min(a.Y, c.Y); y <= Math.Max(a.Y, c.Y); y++)
                {
                    Cell site = new(x, y);
                    if (!world.Designate(site, crop)) continue;
                    var field = world.Fields[site];
                    field.AutoPlant = plant; field.AutoHarvest = reap; field.Repeat = repeat; added++;
                }
            Say(added + " plots added on fertile soil");
            Manage("Fields"); index = Math.Max(0, world.Fields.Count - 1);
        }
    }

    bool Browse(int count, string title)
    {
        if (count == 0) { TextAt(950, 300, "No entries yet", 16, Muted); return false; }
        index = (index + count) % count;
        Button(950, 262, 44, "<", () => index = (index + count - 1) % count);
        TextAt(1005, 287, $"{title}   {index + 1} / {count}", 15, Gold);
        Button(1217, 262, 44, ">", () => index = (index + 1) % count);
        return true;
    }
    void Row(int y, string label, Action action, bool on = false) => Button(950, y, 311, label, action, on);
    void Note(int y, string label) => TextAt(950, y, label, 14, Muted);
    void Almanac()
    {
        if (IdentityTabs.Contains(section)) { IdentityPage(); return; }
        bool society = societyPages.Contains(section);
        var tabs = society ? societyPages : Sections;
        Button(950, 9, 204, society ? $"{Controls.Hint(Controls.People)}   Settlement" : $"{Controls.Hint(Controls.Society)}   Society", () => Manage(society ? "People" : "Goals"), true, 32);
        Button(1171, 9, 90, $"{Controls.Hint(Controls.Cancel)}   ×", () => tab = "Craft", false, 32);
        for (int i = 0; i < tabs.Length; i++)
        {
            string key = tabs[i];
            Button(950 + i % 3 * 105, 55 + i / 3 * 45, 100, key, () => Manage(key), section == key);
        }
        Box(950, 244, 311, 1, "507067");
        if (society) { SocietyPage(); return; }
        switch (section)
        {
            case "Land":
                Note(285, "Select two map corners for a rectangle.");
                Note(309, "Crops need brown soil and real seed.");
                var types = world.Data.Crops.Keys.ToArray();
                Row(330, "Crop   /   " + crop, () => crop = types[(Array.IndexOf(types, crop) + 1) % types.Length]);
                Row(375, "Auto plant   " + plant, () => plant = !plant, plant);
                Row(420, "Auto harvest   " + reap, () => reap = !reap, reap);
                Row(465, "Repeat   " + repeat, () => repeat = !repeat, repeat);
                Row(510, "Draw fields", () => { paint = "Field"; corner = null; }, paint == "Field");
                var kinds = world.Data.Resources.Keys.Prepend("all").ToArray();
                Row(580, "Gather   /   " + resource, () => resource = kinds[(Array.IndexOf(kinds, resource) + 1) % kinds.Length]);
                Row(625, "Leave standing   " + keep, () => keep = (keep + 1) % 6);
                Row(670, "Draw gathering area", () => { paint = "Grove"; corner = null; }, paint == "Grove");
                Note(750, $"Gold switches are on. {Controls.Hint(Controls.Cancel)} cancels.");
                break;
            case "Fields":
                if (!Browse(world.Fields.Count, "Field")) break;
                var (site, f) = world.Fields.ElementAt(index);
                var def = world.Data.Crops[f.Crop];
                Row(325, f.Crop + "   ·   " + XY(site), () => Locate(site));
                Note(395, $"{world.FarmAction(f)}   stage {world.Stage(f)}/{def.Stages}");
                Note(423, $"Seed {def.Seed}   ·   staged {f.Supply[def.Seed]}");
                Note(451, f.Sown is float start ? $"Ripe in {Math.Max(0, def.Seconds - world.Elapsed + start):0}s" : "Growth time " + def.Seconds + "s");
                Row(475, "Auto plant   " + f.AutoPlant, () => f.AutoPlant = !f.AutoPlant, f.AutoPlant);
                Row(520, "Auto harvest   " + f.AutoHarvest, () => f.AutoHarvest = !f.AutoHarvest, f.AutoHarvest);
                Row(565, "Repeat   " + f.Repeat, () => f.Repeat = !f.Repeat, f.Repeat);
                Row(608, "Harvest up to   " + (f.StockTarget == 0 ? "unlimited" : f.StockTarget.ToString()), () => f.StockTarget = (f.StockTarget + 10) % 60);
                Row(654, "Remove empty plot", () =>
                {
                    if (!world.Locked.Contains(site) && f.Sown == null && f.Supply.Items.Count == 0) world.Fields.Remove(site);
                    else Say("Harvest or use staged seed first");
                });
                Note(725, "Click nearby field to work it yourself.");
                break;
            case "Groves":
                if (!Browse(world.Groves.Count, "Area")) break;
                var area = world.Groves[index];
                Row(320, $"{area.Kind}   {XY(area.A)} to {XY(area.B)}", () => Locate(area.A));
                Row(370, "Enabled   " + area.Enabled, () => world.Groves[index] = area with { Enabled = !area.Enabled }, area.Enabled);
                Row(420, "Leave standing   " + area.Preserve, () => world.Groves[index] = area with { Preserve = (area.Preserve + 1) % 6 });
                Row(470, "Remove area", () => world.Groves.RemoveAt(index));
                Note(540, "Regeneration within area");
                int y = 570;
                foreach (var (cell, r) in world.Depleted.Where(x => area.Contains(x.Key)).Take(6))
                { Note(y, $"{r.Id}   {XY(cell)}   {Math.Max(0, r.Due - world.Elapsed):0}s"); y += 28; }
                break;
            case "Gear": case "People": CharacterPage(); break;
            case "Works": WorksPage(); break;
            case "Goods":
                Browse(Goods.Length, "Distribution");
                string item = Goods[index];
                TextAt(950, 345, $"{NameOf(item)}   /   {world.Stock(item)} shared", 18);
                Note(385, "Population demand   " + world.Expected(item));
                Note(415, "Consumed   " + world.Consumed.GetValueOrDefault(item));
                Row(450, "Allow consumption   " + !world.Restricted.Contains(item), () =>
                {
                    if (!world.Restricted.Add(item)) world.Restricted.Remove(item);
                }, !world.Restricted.Contains(item));
                Row(500, "Reserve   " + world.Reserve.GetValueOrDefault(item), () => world.Reserve[item] = (world.Reserve.GetValueOrDefault(item) + 1) % 21);
                Note(575, "Reserve protects shared personal use.");
                Note(605, "Demand orders add reserve and needs");
                Note(630, "to the requested quantity.");
                break;
            case "Rooms":
                if (!Browse(world.Rooms.Count, "Room")) break;
                var room = world.Rooms[index]; var rating = world.Evaluate(room);
                Row(325, $"Locate  #{room.Id}   ·   quality {rating.Value}", () => Locate(room.Cells.First()));
                Note(395, $"{room.Size} tiles   /   {world.Beds.Count} beds in town");
                int ry = 435;
                foreach (var role in room.Roles) { Note(ry, role); ry += 25; }
                TextAt(950, 625, rating.Reasons, 12);
                Note(670, "Lamp, cabinet and flooring add comfort.");
                break;
            case "Plans":
                if (!Browse(world.Plans.Count, "Plan")) break;
                var plan = world.Plans.ElementAt(index);
                Row(330, NameOf(plan.Value.Item) + "   " + XY(plan.Key), () => Locate(plan.Key));
                Note(400, plan.Value.Ready ? "Supplied · waiting for builder" : "Materials needed:");
                int materialY = 430;
                foreach (var (id, count) in world.BuildCost(plan.Value.Item))
                {
                    Note(materialY, $"{NameOf(id)}   {plan.Value.Materials[id]}/{count} delivered");
                    materialY += 25;
                }
                break;
            case "Alerts":
                var messages = Alerts().GroupBy(x => x.Text).ToArray();
                if (messages.Length == 0) { Note(320, "No active alerts"); break; }
                Browse(messages.Length, "Issue");
                var group = messages[index]; var issue = group.First();
                Note(345, issue.Text + "  ×" + group.Count());
                Row(380, "Inspect   " + issue.Section, () =>
                {
                    Manage(issue.Section); if (issue.Site is Cell c)
                    {
                        Locate(c);
                        if (issue.Section == "Works") index = Array.IndexOf(world.Stations.Keys.Concat(world.Chests.Keys).ToArray(), c);
                        if (issue.Section == "People") index = world.Residents.FindIndex(w => Cell.At(w.Position) == c) + 1;
                        if (issue.Section == "Residents") index = Math.Max(0, world.Residents.FindIndex(w => Cell.At(w.Position) == c));
                    }
                });
                break;
            case "World":
                Note(295, "Playing   " + (world.Seed?.ToString() ?? "Test meadow"));
                Row(330, "Next seed   " + seed + "   (+1)", () => { seed++; confirmNew = false; });
                Row(378, "Previous seed", () => { seed--; confirmNew = false; });
                Row(430, confirmNew ? "Confirm replace unsaved world" : "New world", () =>
                {
                    if (!confirmNew) { confirmNew = true; return; }
                    if (lab != null) { scenarioIndex = 0; StartScenario(); return; }
                    world = World.Generate(world.Data, seed);
                    ResetView();
                }, confirmNew);
                Note(505, $"{Controls.Hint(Controls.Save)} saves before starting over.");
                Row(550, "Maximum trip   " + world.TravelLimit, () => world.TravelLimit = world.TravelLimit % 80 + 10);
                Note(630, "Blue water blocks travel. Brown soil");
                Note(658, "supports crops. Look east for ruins.");
                break;
            case "Timing":
                int line = 302;
                var m = world.Metrics;
                foreach (var (label, meter) in new[] { ("Tick", m.Tick), ("Assign", m.Assign), ("Route", m.Navigate), ("Rooms", m.Detect), ("Planner", m.Plan) })
                {
                    Note(line, $"{label}   {meter.Calls}   ·   {meter.Milliseconds / Math.Max(1, meter.Calls):0.000} ms avg"); line += 44;
                }
                Note(585, $"{Engine.GetFramesPerSecond()} FPS   ·   {world.Elapsed:0}s simulated");
                Note(620, $"{world.Depleted.Count} depleted sites");
                break;
        }
    }

    void CharacterPage()
    {
        Browse(world.Residents.Count + 1, "Character");
        Worker? w = index == 0 ? null : world.Residents[index - 1];
        Actor a = w ?? LocalActor;
        var s = a.Stats;
        Row(315, s.Name + "   /   Locate", () => { Locate(Cell.At(a.Position)); follow = w; });
        Note(380, $"Strength {s.Strength}   Dexterity {s.Dexterity}   Endurance {s.Endurance}");
        if (section == "Gear")
        {
            int y = 400;
            foreach (var (id, gear) in world.Data.Gear)
            {
                bool worn = s.Equipped.ContainsValue(id);
                Row(y, $"{NameOf(id)}   {gear.Slot}  +{gear.Bonus:0.##}", () =>
                {
                    if (!world.Equip(LocalActor, a, id)) Say("Need gear, free space and idle wearer nearby");
                }, worn); y += 46;
            }
            Note(690, "Gold means equipped. Click to toggle.");
            Note(720, $"Bag space {a.Bag.Free}/{a.Bag.Capacity}");
            return;
        }
        Note(411, $"Comfort {s.Comfort:0}   ·   Likes {s.Favorite?.ToString() ?? "any"}");
        Note(438, $"Clothing {s.Clothing:0}   ·   Household {s.Household:0}");
        foreach (Role role in Enum.GetValues<Role>())
        {
            int n = (int)role;
            string label = $"{role}   {s.Skills[n]:0.0} xp   ×{world.Speed(a, role):0.00}";
            if (w == null) Note(480 + n * 43, label);
            else Row(455 + n * 43, label + "   priority " + w.Priority(role), () => w.Priorities[n] = (w.Priority(role) + 1) % 4, w.Priority(role) > 0);
        }
        if (w != null)
        {
            Note(700, $"{w.Step}   score {w.Score:0.0}   ·   {w.Reason}");
            Note(730, w.Failure);
            if (w.Job is Job job) Note(753, $"{job.Item}   {XY(job.From)} to {XY(job.To)}");
            if (w.Bed is Cell b) Note(778, "Assigned bed   " + XY(b));
        }
    }

    void WorksPage()
    {
        var sites = world.Stations.Keys.Concat(world.Chests.Keys).ToArray();
        if (!Browse(sites.Length, "Work / storage")) return;
        var c = sites[index];
        Row(325, $"{NameOf(world.At(c)!)}   {XY(c)}   /   Visit", () => TargetSite(c));
        Row(375, "Owner   " + world.Owner(c) + "   >", () =>
        {
            Guid?[] choices = new Guid?[] { null }.Concat(world.ControlledActors.Select(a => (Guid?)a.Id)).Concat(world.Residents.Select(w => (Guid?)w.Id)).ToArray();
            int i = world.Owners.TryGetValue(c, out var id) ? Array.IndexOf(choices, id) : 0;
            if (!world.AssignOwner(LocalActor, c, world.Unclaimed.Contains(c) ? null : choices[(i + 1) % choices.Length])) Say("Move closer and wait for idle");
        });
        if (world.Orders.TryGetValue(c, out var order))
        {
            Note(455, Describe(order)); Note(490, order.Status); Note(525, "Outstanding   " + world.Demand(order));
        }
        else if (world.Chests.TryGetValue(c, out var chest)) Note(455, "Space free   " + chest.Free);
        else Note(455, "No standing order");
        Note(615, "Visit in reach to edit settings.");
        Note(645, "Owner cycles shared / you / residents.");
    }
    IEnumerable<(string Text, string Section, Cell? Site)> Alerts()
    {
        if (world.Petitions.Any(p => !p.Approved)) yield return ("Review proposals", "Projects", null);
        if (world.Food < (world.Residents.Count + 1) * world.Data.FoodPerResident) yield return ("Stock more food", "Goods", null);
        if (world.Beds.Count <= world.Residents.Count) yield return ("Add housing", "Rooms", null);
        foreach (var (c, b) in world.Chests) if (b.Free == 0) yield return ("Full chest", "Works", c);
        foreach (var (c, o) in world.Orders)
            if (o.Status.Contains("Need") || o.Status.Contains("Missing") || o.Status.Contains("filtered") || o.Status.Contains("Cycle"))
                yield return (o.Status, "Works", c);
        foreach (var w in world.Residents)
        {
            if (w.Stats.UnhappySince >= 0) yield return (w.Stats.Name + " • " + w.Stats.Concern, "Residents", Cell.At(w.Position));
            if (w.Failure.Length > 0) yield return (w.Failure, "People", Cell.At(w.Position));
        }
    }
}
