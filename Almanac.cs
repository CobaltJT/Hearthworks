using Godot;
using Hearth;
using System;
using System.Linq;
using System.Collections.Generic;
using V = Godot.Vector2;

public partial class Main
{
    string section = "Overview", paint = "", crop = "wheat", resource = "all";
    int index, seed = 231, keep;
    bool demand, confirmNew;
    Cell? pin, corner;
    Worker? follow;
    bool plant = true, reap = true, repeat = true;
    readonly string[] managementGroups = { "Settlement", "People", "Work", "Land", "Factions" };
    readonly string[][] managementPages = {
        new[] { "Overview", "Rooms", "Goods", "Council" },
        new[] { "Profile", "Skills", "Gear", "Relations", "Homes" },
        new[] { "Works", "Plans" },
        new[] { "Land", "Fields", "Groves", "Gardens" },
        new[] { "Factions" }
    };
    int Group => Array.FindIndex(managementPages, pages => pages.Contains(section));
    public string ActiveManagementGroup() => tab == "Manage" && Group >= 0 ? managementGroups[Group] : "";
    void OpenGroup(int group) => Manage(managementPages[group][0]);
    void CycleManagement() => OpenGroup(tab == "Manage" && Group >= 0 ? (Group + 1) % managementGroups.Length : 0);
    string[] Goods = { "bread", "meal", "greens", "berry", "shirt", "soap" };

    void Manage(string name)
    {
        choosingSite = false;
        tab = "Manage"; section = name; index = 0; paint = ""; corner = null; confirmNew = false;
        if (name == "Goods") { showReturns = false; goodsPage = 0; }
        if (name == "Works") { workPosts = false; workSite = null; }
        if (name == "Plans") showProposals = false;
        if (name == "Factions") { factionHistory = false; factionHistoryPage = 0; }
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
    void Note(int y, string label) => TextAt(950, y, FitLabel(label, 311, 14), 14, Muted);
    void Almanac()
    {
        if (section == "World") { GameMenu(); return; }
        if (Group < 0) { Manage("Overview"); }
        TextAt(950, 32, "MANAGEMENT", 17, Gold);
        Button(1171, 8, 90, $"{Controls.Hint(Controls.Cancel)}  ×", () => { tab = "Craft"; paint = ""; corner = null; choosingSite = false; }, false, 32);
        for (int i = 0; i < managementGroups.Length; i++)
        {
            int g = i;
            Button(950 + i % 3 * 105, 50 + i / 3 * 37, 100, managementGroups[i], () => OpenGroup(g), Group == i, 33);
        }
        TextAt(1170, 110, Controls.Hint(Controls.ManagementNext) + "  →", 13, Muted);
        Box(950, 128, 311, 1, "507067");
        var tabs = managementPages[Group];
        for (int i = 0; Group != 4 && i < tabs.Length; i++)
        {
            string key = tabs[i];
            string label = key switch { "Profile" => "Profile", "Homes" => "Home", "Works" => "Sites", "Land" => "Designate", "Council" => "Rules", "Relations" => "Relations", _ => key };
            Button(950 + i % 3 * 105, 140 + i / 3 * 37, 100, label, () => Manage(key), section == key, 33);
        }
        Box(950, 244, 311, 1, "507067");
        if (Group == 1) { CharacterPage(); return; }
        if (Group == 4) { FactionPage(); return; }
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
            case "Works": WorksPage(); break;
            case "Overview": SettlementOverview(); break;
            case "Goods": StockPage(); break;
            case "Rooms": RoomsPage(); break;
            case "Plans": ConstructionPage(); break;
            case "Council": Council(); break;
            case "Gardens": GardenPage(); break;
        }
    }

    void GameMenu()
    {
        TextAt(950, 35, "GAME / WORLD", 18, Gold);
        Row(65, "Back to management", () => Manage("Overview"));
        Row(115, Controls.Hint(Controls.Save) + "  Save game", () => { if (lab != null) DevCommand("capture"); else SaveGame(false); });
        Row(160, Controls.Hint(Controls.Load) + "  Load game", () => { if (lab != null) DevCommand("restore"); else SaveGame(true); });
        Note(295, "Playing   " + (world.Seed?.ToString() ?? "Test meadow"));
        Pair(330, "Seed −", () => { seed--; confirmNew = false; }, "Seed +", () => { seed++; confirmNew = false; });
        Note(400, "Next world seed   " + seed);
        Row(430, confirmNew ? "Confirm replace unsaved world" : "New world", () =>
        {
            if (!confirmNew) { confirmNew = true; return; }
            if (lab != null) { scenarioIndex = 0; StartScenario(); return; }
            world = World.Generate(world.Data, seed); ResetView();
        }, confirmNew);
        Note(505, "Save before starting over.");
        Note(630, "Blue water blocks travel. Brown soil");
        Note(658, "supports crops. Look east for ruins.");
    }

    int alertPage;
    void SettlementOverview()
    {
        float mins = Math.Max(1, world.Elapsed) / 60;
        TextAt(950, 280, "SETTLEMENT", 18, Gold);
        Button(1150, 259, 111, Controls.Hint(Controls.World) + "  Game", () => Manage("World"), height: 30);
        Note(310, $"Residents {world.Residents.Count} · Beds {world.Beds.Count} · Rooms {world.Rooms.Count}");
        Note(338, $"Food {world.Food} · Consumed {world.Eaten / mins:0.0}/min");
        Note(366, $"Production {world.Produced / mins:0.0}/min · Busy {world.BusySeconds / Math.Max(1, world.PopulationSeconds):P0}");
        Note(394, $"Orders {world.Orders.Values.Count(o => world.Demand(o) > 0)} · Plans {world.Plans.Count} · Inns {world.PublicInns}");
        TextAt(950, 432, $"Treasury   {world.AvailableFunds} crowns", 17, Gold);
        Note(458, "Inn meals: Berry 2 · Greens 3 · Bread 4 · Meal 5");
        int y = 486;
        foreach (var entry in world.Money.Journal.AsEnumerable().Reverse().Take(2))
        { Note(y, $"{entry.Time:0}s  {entry.Purpose} {entry.Item}  +{entry.Amount}"); y += 24; }
        var messages = Alerts().GroupBy(x => x.Text).ToArray();
        TextAt(950, 556, $"ALERTS  ·  {messages.Length}", 17, Gold);
        if (messages.Length == 0) { Note(590, "No active alerts"); return; }
        alertPage %= (messages.Length + 2) / 3;
        for (int i = 0; i < 3 && alertPage * 3 + i < messages.Length; i++)
        {
            var group = messages[alertPage * 3 + i]; var issue = group.First();
            Row(572 + i * 44, issue.Text + (group.Count() > 1 ? $" ×{group.Count()}" : ""), () => OpenIssue(issue));
        }
        if (messages.Length > 3) Row(721, $"More alerts   {alertPage + 1}/{(messages.Length + 2) / 3} >", () => alertPage = (alertPage + 1) % ((messages.Length + 2) / 3));
    }

    void OpenIssue((string Text, string Section, Cell? Site) issue)
    {
        Manage(issue.Section);
        if (issue.Section == "Plans") showProposals = true;
        if (issue.Section == "Goods") selectedGood = "meal";
        if (issue.Site is not Cell c) return;
        Locate(c);
        if (issue.Section == "Works") workSite = c;
        if (issue.Section == "Profile")
        {
            var worker = world.Residents.FirstOrDefault(w => Cell.At(w.Position) == c);
            if (worker != null) OpenPerson(worker);
        }
    }

    bool showReturns;
    int goodsPage;
    string selectedGood = "berry";
    void StockPage()
    {
        Pair(262, "Shared stock", () => { showReturns = false; index = 0; }, "Returns", () => { showReturns = true; index = 0; }, !showReturns, showReturns);
        if (showReturns)
        {
            var returned = world.LostAndFound.Items.ToArray();
            if (returned.Length == 0) { Note(345, "No goods to recover."); return; }
            index %= returned.Length;
            Pair(310, "<", () => index = (index + returned.Length - 1) % returned.Length, "Next >", () => index = (index + 1) % returned.Length);
            var stack = returned[index];
            Note(390, $"{NameOf(stack.Key)}  ×{stack.Value}   ({index + 1}/{returned.Length})");
            Row(420, "Claim one", () => Action(world.LostAndFound.Transfer(Bag, stack.Key, 1), "Pack full"));
            return;
        }
        var items = InventoryItems.Select(p => p.Key).Where(id => world.Stock(id) > 0 || Goods.Contains(id)).ToArray();
        int pages = Math.Max(1, (items.Length + 4) / 5);
        goodsPage %= pages;
        if (!items.Contains(selectedGood)) selectedGood = items.FirstOrDefault() ?? "berry";
        for (int i = 0; i < 5 && goodsPage * 5 + i < items.Length; i++)
        {
            string id = items[goodsPage * 5 + i];
            Button(950, 310 + i * 35, 311, $"{NameOf(id)}   ×{world.Stock(id)}", () => selectedGood = id, selectedGood == id, 32);
        }
        Row(490, $"More stock   {goodsPage + 1}/{pages} >", () => goodsPage = (goodsPage + 1) % pages);
        string item = selectedGood;
        TextAt(950, 557, NameOf(item) + "  ·  " + world.Stock(item) + " shared", 16, Gold);
        if (Goods.Contains(item))
        {
            Note(583, $"Demand {world.Expected(item)} · Consumed {world.Consumed.GetValueOrDefault(item)}");
            Row(606, "Allow consumption   " + !world.Restricted.Contains(item), () =>
            { if (!world.Restricted.Add(item)) world.Restricted.Remove(item); }, !world.Restricted.Contains(item));
            Row(651, "Reserve   " + world.Reserve.GetValueOrDefault(item), () => world.Reserve[item] = (world.Reserve.GetValueOrDefault(item) + 1) % 21);
            Note(725, "Reserve protects shared personal use.");
        }
    }

    void RoomsPage()
    {
        if (!Browse(world.Rooms.Count, "Room")) return;
        var room = world.Rooms[index]; var rating = world.Evaluate(room); var info = world.Furniture[room];
        var center = room.Bedroom ? room.Contents.First(p => p.Value == "bed").Key : room.Cells.First();
        Row(315, $"Locate #{room.Id}   ·   {room.Size} tiles", () => Locate(center));
        TextAt(950, 380, room.Label, 17, Gold);
        Note(409, $"Quality {rating.Value} · Comfort {info.Comfort} · Decor {info.Decor}");
        Note(435, $"Furnishing value {info.Value} · Total {info.Total}");
        Note(461, string.Join("   ", info.Materials.Select(p => p.Key + " " + p.Value)));
        var env = world.Surroundings(center);
        Note(487, $"Nature {env.Nature} · Garden {env.Garden}");
        Note(513, "Tools: " + string.Join(", ", info.Equipment));
        Note(539, rating.Reasons);
        if (room.Bedroom)
        {
            var owner = world.BedroomOwner(room);
            Note(581, owner == null ? "No permanent assignment" : "Reserved for " + owner.Stats.Name);
            Note(607, "Beds: " + room.Contents.Count(p => p.Value == "bed"));
            var occupants = world.Residents.Where(w => w.Bed is Cell b && room.Cells.Contains(b)).ToArray();
            Note(633, "Occupants: " + string.Join(", ", occupants.Select(w => w.Stats.Name)));
            if (owner != null) Row(659, "Open resident's home", () => { OpenPerson(owner); Manage("Homes"); });
            else if (occupants.Length > 0) Row(659, "Open resident's home", () => { OpenPerson(occupants[0]); Manage("Homes"); });
        }
    }

    bool showProposals;
    void ConstructionPage()
    {
        Pair(210, "Blueprints", () => { showProposals = false; index = 0; choosingSite = false; }, "Proposals", () => { showProposals = true; index = 0; }, !showProposals, showProposals);
        if (showProposals) { ProjectsPanel(); return; }
        if (!Browse(world.Plans.Count, "Blueprint")) return;
        var plan = world.Plans.ElementAt(index);
        Row(330, NameOf(plan.Value.Item) + "   " + XY(plan.Key), () => Locate(plan.Key));
        Note(400, plan.Value.Ready ? "Supplied · waiting for builder" : "Materials needed:");
        int materialY = 430;
        foreach (var (id, count) in world.BuildCost(plan.Value.Item))
        { Note(materialY, $"{NameOf(id)}   {plan.Value.Materials[id]}/{count} delivered"); materialY += 25; }
    }

    bool workPosts;
    Cell? workSite;
    void WorksPage()
    {
        var sites = world.Stations.Keys.Concat(world.Chests.Keys).ToArray();
        if (sites.Length == 0) { Note(300, "No work or storage sites yet"); return; }
        index = workSite is Cell remembered ? Math.Max(0, Array.IndexOf(sites, remembered)) : Math.Clamp(index, 0, sites.Length - 1);
        var c = sites[index];
        workSite = c;
        Button(950, 262, 44, "<", () => { workSite = sites[(index + sites.Length - 1) % sites.Length]; workPosts = false; });
        TextAt(1005, 287, $"Site   {index + 1}/{sites.Length}", 15, Gold);
        Button(1217, 262, 44, ">", () => { workSite = sites[(index + 1) % sites.Length]; workPosts = false; });
        Row(310, $"{NameOf(world.At(c)!)}   {XY(c)}   /   Visit", () => TargetSite(c));
        if (world.Chests.TryGetValue(c, out var chest))
        {
            Note(390, $"Storage · {chest.Free} space free");
            Note(420, Stacks(chest));
            Note(460, "Visit in reach to edit storage rules.");
            return;
        }
        Pair(360, "Details", () => workPosts = false, "Job posts", () => workPosts = true, !workPosts, workPosts);
        if (workPosts) { JobsPanel(c); return; }
        if (world.Orders.TryGetValue(c, out var order))
        {
            Note(422, Describe(order)); Note(450, order.Status); Note(478, "Outstanding   " + world.Demand(order));
        }
        else Note(422, "No standing order");
        Note(506, $"Level {world.Level(c)} · ×{world.Boost(c):0.00} speed · Vacancies {world.Slots(c)}");
        int line = 538;
        foreach (var pair in world.Data.Items.Where(p => p.Value.Supports?.ContainsKey(world.At(c)!) == true))
        {
            bool installed = world.Rooms.Any(r => r.Cells.Contains(c) && r.Contents.ContainsValue(pair.Key));
            Note(line, $"{pair.Value.Name} +{pair.Value.Supports![world.At(c)!]} · {(installed ? "installed" : "missing")}"); line += 27;
        }
        Note(695, "Visit in reach to edit production orders.");
    }
    IEnumerable<(string Text, string Section, Cell? Site)> Alerts()
    {
        if (world.Petitions.Any(p => !p.Approved)) yield return ("Review proposals", "Plans", null);
        if (world.Food < (world.Residents.Count + 1) * world.Data.FoodPerResident) yield return ("Stock more food", "Goods", null);
        if (world.Beds.Count <= world.Residents.Count) yield return ("Add housing", "Rooms", null);
        foreach (var (c, b) in world.Chests) if (b.Free == 0) yield return ("Full chest", "Works", c);
        foreach (var (c, o) in world.Orders)
            if (o.Status.Contains("Need") || o.Status.Contains("Missing") || o.Status.Contains("filtered") || o.Status.Contains("Cycle"))
                yield return (o.Status, "Works", c);
        foreach (var w in world.Residents)
        {
            if (w.Stats.UnhappySince >= 0) yield return (w.Stats.Name + " • " + w.Stats.Concern, "Profile", Cell.At(w.Position));
            if (w.Failure.Length > 0) yield return (w.Failure, "Profile", Cell.At(w.Position));
        }
    }
}
