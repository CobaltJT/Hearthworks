using System.Collections.Generic;
using Godot;
using Hearth;
using System;
using System.Linq;

public partial class Main
{
    Recipe[] Products => world.Data.Recipes.Where(r => r.Station == world.At(context)).ToArray();
    KeyValuePair<string, Item>[] InventoryItems => world.Data.Items.Where(p => p.Value.BuildMaterials == null).ToArray();
    string BuildMaterials(string id) => string.Join(" + ", world.BuildCost(id).Select(p => $"{p.Value} × {NameOf(p.Key)}"));
    const string Gold = "efbb71", Muted = "a5c1b6";
    string Prompt()
    {
        if (world.Uses.TryGetValue(LocalActor, out var use)) return $"{use.Action.Name}  {use.Left:0.0}s  ·  {Controls.Hint(Controls.Cancel)} cancel";
        if (world.CraftFor(LocalActor) is Craft craft) return $"Crafting   {craft.Remaining:0.0}s   ·   {batches} queued";
        if (notice > 0) return message;
        if (!(tab == "Manage" && section is "Land" or "Gardens" && paint != "") && KeyboardFocus() is InteractionFocus focus)
        {
            if (focus.Person == null && world.Plans.TryGetValue(focus.Cell, out var focusedPlan))
            {
                var missing = world.BuildCost(focusedPlan.Item).Where(m => Bag[m.Key] + focusedPlan.Materials[m.Key] < m.Value)
                    .Select(m => $"{m.Value - Bag[m.Key] - focusedPlan.Materials[m.Key]} × {NameOf(m.Key)}").ToArray();
                return Controls.Hint(Controls.Interact) + "  " + InteractionHint(focus) + (missing.Length > 0 ? "   ·   Need " + string.Join(", ", missing) : $"   ·   {world.BuildSeconds(focusedPlan.Item):0.#}s");
            }
            return Controls.Hint(Controls.Interact) + "  " + InteractionHint(focus) + $"   ·   {Controls.MovementHint} walk";
        }
        if (tab == "Build") return $"Plan {NameOf(selected)}   ·   {Controls.Hint(Controls.Primary)} tile   ·   {Controls.Hint(Controls.Interact)} builds nearby plan";
        if (Mouse.X >= 928) return $"{Controls.Hint(Controls.Interact)} Interact   {Controls.Hint(Controls.Craft)} Craft   {Controls.Hint(Controls.Plan)} Plan   {Controls.Hint(Controls.Town)} Town";
        if (world.PlanAt(Target) is Blueprint plan) return $"Build {NameOf(plan.Item)} · {BuildMaterials(plan.Item)} · {world.BuildSeconds(plan.Item):0.#}s";
        if (tab == "Manage" && section == "Land") return $"{world.Ground(Target)}  {XY(Target)}   {paint}   " + (corner == null ? "Select start" : "Select end");
        if (world.Fields.TryGetValue(Target, out var field)) return $"{field.Crop}   {world.FarmAction(field)}   stage {world.Stage(field)}";
        if (world.Natural(Target)) return "Gather " + world.At(Target) + "   ·   Tool " + (world.Data.Resources[world.At(Target)!].Tool ?? "optional");
        var id = world.At(Target);
        if (world.IsStation(id)) return $"{Controls.Hint(Controls.Primary)} for orders   ·   {Controls.Hint(Controls.Craft)} to craft nearby";
        if (id != null && !world.NearSite(LocalActor, Target)) return $"Walk closer with {Controls.MovementHint}";
        return id switch
        {
            "tree" or "rock" or "bush" => $"{Controls.Hint(Controls.Primary)} to gather   ·   {Controls.Hint(Controls.MarkHarvest)} to mark for a worker",
            "chair" or "seat" or "door" or "bed" => world.Actions(LocalActor, world.ResolveSite(Target)).FirstOrDefault() is Interaction action ? Controls.Hint(Controls.Primary) + " to " + action.Name : "Unavailable",
            "chest" => $"{Controls.Hint(Controls.Primary)} to open storage",
            _ => $"{Controls.MovementHint} walk   {Controls.Hint(Controls.Run)} run   {Controls.Hint(Controls.Interact)} interact   {Controls.Hint(Controls.Inspect)} actions   {Controls.Hint(Controls.Plan)} plans"
        };
    }

    void Hud()
    {
        buttons.Clear();
        Box(18, 18, 259, 59, "16292aec");
        TextAt(35, 44, "HEARTHWORKS", 19, Gold);
        TextAt(35, 65, $"{world.Residents.Count} settlers    /    {world.Beds.Count} beds    /    {world.Rooms.Count} rooms", 14);
        Box(18, 84, 259, 52, "16292aec");
        float nutrition = LocalActor.Nutrition;
        string foodColor = nutrition <= 0 ? "ef715b" : nutrition < 10 ? "ffba67" : "9fce95";
        TextAt(35, 105, $"Food {nutrition:0}%{(nutrition <= 0 ? " • Starving" : nutrition < 10 ? " • Hungry" : "")}", 14, foodColor);
        Box(35, 114, 139, 9, "263c3a");
        Box(35, 114, 139 * nutrition / 100, 9, foodColor);
        Button(181, 91, 82, "Eat", () =>
        {
            var food = World.Foods.FirstOrDefault(id => Bag[id] > 0);
            if (food == null || !world.BeginEat(LocalActor, food)) Say("No food in pack or already busy");
        }, World.Foods.Any(id => Bag[id] > 0), 35);
        Box(18, 738, 570, 44, "16292aec");
        TextAt(34, 766, Prompt());
        Box(610, 738, 300, 44, "16292aec");
        TextAt(624, 765, (paused ? "Paused" : speed + "×") + $"  {Controls.Hint(Controls.Pause)} / {Controls.Hint(Controls.Speed)}    {Controls.Hint(Controls.Save)} save    {Controls.Hint(Controls.Load)} load", 14, Gold);
        if (debug)
        {
            Box(18, 145, 259, 32, "16292aec");
            TextAt(34, 167, $"ROOMS    /    {Controls.Hint(Controls.Rooms)} to hide", 14, Gold);
        }
        Box(928, 0, 352, 800, "17292c");
        Box(928, 0, 3, 800, "e3a860");
        Box(300, 18, 420, 40, "16292aec");
        TextAt(315, 44, $"{(int)world.Hour:00}:{(int)(world.Hour % 1 * 60):00}    {Controls.Hint(Controls.People)} Town   {Controls.Hint(Controls.Society)} Society   {Controls.Hint(Controls.Land)} Land   {Controls.Hint(Controls.Visitors)} Visitors", 15, Gold);
        if (world.NoticeUntil > world.Elapsed) { Box(300, 94, 420, 32, "16292aec"); TextAt(315, 116, world.Notice, 14, Gold); }
        if (Alerts().FirstOrDefault().Text is string alert)
        { Box(300, 58, 420, 30, "16292aec"); TextAt(315, 79, $"{Controls.Hint(Controls.People)} / Alerts    " + alert, 14); }
        if (tab == "Manage") { Almanac(); return; }
        TextAt(950, 37, "TRAVEL PACK", 17, Gold);
        TextAt(1170, 37, $"{Bag.Capacity - Bag.Free} / {Bag.Capacity}", 15, Muted);
        int i = 0;
        Button(1080, 10, 75, "More", () => packPage = (packPage + 1) % ((InventoryItems.Length + 9) / 10), false, 31);
        foreach (var (id, item) in InventoryItems.Skip(packPage * 10).Take(10))
        {
            int x = 950 + i % 2 * 161, y = 69 + i / 2 * 26;
            if (World.Foods.Contains(id) && Bag[id] > 0)
                Button(x, y - 17, 151, $"{item.Name} ×{Bag[id]} · Eat", () => { if (!world.BeginEat(LocalActor, id)) Say("Already busy or missing food"); }, height: 23);
            else
            {
                TextAt(x, y, item.Name, 15, Bag[id] > 0 ? "fff3d3" : Muted);
                TextAt(x + 105, y, Bag[id].ToString(), 15, Gold);
            }
            i++;
        }
        Button(950, 201, 99, $"{Controls.Hint(Controls.Craft)}   Craft", () => tab = "Craft", tab == "Craft");
        Button(1056, 201, 99, $"{Controls.Hint(Controls.Plan)}   Plan", () => tab = "Build", tab == "Build");
        Button(1162, 201, 99, $"{Controls.Hint(Controls.Town)}   Town", () => tab = "Town", tab == "Town");
        TextAt(950, 277, (tab == "Build" ? "PLAN" : tab.ToUpperInvariant()), 17, Gold);
        switch (tab)
        {
            case "Craft":
                int recipePages = (world.Data.Recipes.Length + 5) / 6;
                Button(1110, 247, 151, $"Recipes {craftPage + 1}/{recipePages}  >", () => craftPage = (craftPage + 1) % recipePages);
                int y = 294;
                foreach (var r in world.Data.Recipes.Skip(craftPage * 6).Take(6))
                {
                    bool ok = r.CanMake(Bag) && (r.Station == null || Nearby(r) != null);
                    Button(950, y, 311, string.Join(" + ", r.Output.Select(q => $"{q.Value} {NameOf(q.Key)}")), () => QueueCraft(r), ok, 42);
                    TextAt(950, y + 57, string.Join(", ", r.Input.Select(p => $"{p.Value} {p.Key}")) +
                        (r.Station != null ? "  • " + NameOf(r.Station) + (r.Level > 0 ? $" L{r.Level} {r.Tool}" : "") : ""), 13, ok ? Gold : Muted);
                    y += 63;
                }
                TextAt(950, 683, $"{Controls.Hint(Controls.Bulk)} + {Controls.Hint(Controls.Primary)} queues five batches", 15, Muted);
                TextAt(950, 721, "Start with wood from a tree.", 15);
                TextAt(950, 747, $"Craft a bench, {Controls.Hint(Controls.Plan)} to plan, {Controls.Hint(Controls.Interact)} to build.", 15);
                TextAt(950, 773, "Stand nearby to make planks.", 15);
                break;
            case "Build":
                int row = 0;
                Button(1110, 247, 151, "More parts  >", () => buildPage = (buildPage + 1) % ((world.Data.Items.Values.Count(it => it.Layer != null) + 5) / 6));
                foreach (var (id, item) in world.Data.Items.Where(p => p.Value.Layer != null).Skip(buildPage * 6).Take(6))
                {
                    int yPlan = 294 + row++ * 54;
                    var size = world.FootprintSize(id, id == selected ? planRotation : 0);
                    Button(950, yPlan, 311, $"{item.Name}   ·   {size.X}×{size.Y}   ·   {world.BuildSeconds(id):0.#}s", () => { selected = id; planRotation = 0; }, id == selected, 32);
                    bool stocked = world.BuildCost(id).All(p => Bag[p.Key] >= p.Value);
                    TextAt(960, yPlan + 48, BuildMaterials(id), 13, stocked ? Gold : Muted);
                }
                var currentSize = world.FootprintSize(selected, planRotation);
                if (currentSize.X != currentSize.Y)
                    Button(950, 635, 311, $"{Controls.Hint(Controls.Rotate)}   Rotate {currentSize.X}×{currentSize.Y}   •   {planRotation * 90}°", RotatePlan, height: 34);
                else TextAt(950, 650, $"Plan: {NameOf(selected)} • {Controls.Hint(Controls.Primary)} tile", 15);
                TextAt(950, 691, $"Approach a plan, {Controls.Hint(Controls.Interact)} to build.", 15, Gold);
                TextAt(950, 716, $"{Controls.Hint(Controls.Secondary)} cancels or recovers.", 15, Muted);
                TextAt(950, 742, "Floors are optional.", 15, Muted);
                TextAt(950, 768, $"{Controls.Hint(Controls.Cancel)} returns to interaction.", 15, Muted);
                break;
            case "Actions": ActionList(); break;
            case "Chest": Storage(); break;
            case "Orders": Production(); break;
            case "Town": Town(); break;
        }
    }

    int actionPage;
    void ActionList()
    {
        var ops = world.Actions(LocalActor, context).ToArray();
        var pages = Math.Max(1, (ops.Length + 8) / 9);
        actionPage %= pages;
        int y = 300;
        foreach (var op in ops.Skip(actionPage * 9).Take(9))
        {
            bool available = world.CanUse(LocalActor, context, op) && !world.Locked.Contains(context);
            Button(950, y, 311, $"{op.Name}   {op.Duration:0.#}s", () =>
            {
                if (!world.Begin(LocalActor, context, op.Name)) Say("Busy or missing requirements");
            }, available);
            y += 44;
        }
        if (pages > 1) Button(950, 705, 311, "Next actions  >", () => actionPage = (actionPage + 1) % pages);
        TextAt(950, 770, $"Gold actions are available. {Controls.Hint(Controls.Cancel)} cancels.", 14, Muted);
    }

    void Storage()
    {
        if (!world.Chests.TryGetValue(context, out var chest)) return;
        TextAt(1075, 277, $"{chest.Free} space free", 15, Muted);
        int y = 298;
        var rules = world.Policies[context];
        foreach (var (id, item) in InventoryItems.Skip(storePage * 7).Take(7))
        {
            void MoveStack(bool deposit)
            {
                int count = Controls.Held(Controls.Bulk) ? Math.Min(10, (deposit ? Bag : chest)[id]) : 1;
                if (!world.Transfer(LocalActor, context, id, deposit, count)) Say("Check stock, reservations and space");
            }
            if (World.Foods.Contains(id) && chest[id] > 0)
                Button(950, y, 122, $"{item.Name} {chest[id]} · Eat", () => { if (!world.Begin(LocalActor, context, "Eat " + id)) Say("Unavailable or busy"); });
            else TextAt(950, y + 24, $"{item.Name}  {chest[id]}", 15);
            int limit = rules.Limits.GetValueOrDefault(id, 100);
            Button(1075, y, 57, limit == 0 ? "Off" : limit.ToString(), () => { if (!world.SetLimit(LocalActor, context, id, limit switch { 100 => 0, 0 => 10, 10 => 30, _ => 100 })) Say("Storage reserved"); });
            Button(1137, y, 64, "Store", () => MoveStack(true));
            Button(1206, y, 55, "Take", () => MoveStack(false));
            y += 46;
        }
        Button(950, 630, 145, "More items  >", () => storePage = (storePage + 1) % ((InventoryItems.Length + 6) / 7));
        Button(1100, 630, 161, "Priority " + rules.Priority, () => rules.Priority = (rules.Priority + 1) % 4);
        TextAt(950, 701, "Click a limit to change it or filter out.", 15);
        TextAt(950, 737, $"{Controls.Hint(Controls.Bulk)} moves up to 10 units.", 15, Muted);
        TextAt(950, 765, $"{Controls.Hint(Controls.Cancel)} closes storage.", 15, Muted);
    }

    void Production()
    {
        var products = Products;
        for (int i = 0; i < products.Length; i++)
        {
            int n = i;
            Button(950 + 156 * (i % 2), 288 + 31 * (i / 2), 152, NameOf(products[i].Product), () => productIndex = n, n == productIndex, 28);
        }
        Button(950, 460, 150, "Maintain stock", () => maintain = true, maintain);
        Button(1110, 460, 151, "Make once", () => { maintain = false; demand = false; }, !maintain);
        Button(950, 515, 54, "−5", () => amount = Math.Max(1, amount - 5));
        Button(1010, 515, 45, "−", () => amount = Math.Max(1, amount - 1));
        TextAt(1085, 540, amount.ToString(), 18);
        Button(1150, 515, 45, "+", () => amount = Math.Min(999, amount + 1));
        Button(1201, 515, 60, "+5", () => amount = Math.Min(999, amount + 5));
        void Set(int n)
        {
            Say(world.Configure(LocalActor, context, products[productIndex], n, maintain, automatic, demand)
                ? (n == 0 ? "Order cleared" : "Order scheduled") : "Wait until the worker returns");
        }
        Button(950, 575, 180, "Apply order", () => Set(amount), true);
        Button(1140, 575, 121, "Cancel", () => Set(0));
        TextAt(950, 650, world.Orders.TryGetValue(context, out var o) ? Describe(o) : "No active order", 15, Gold);
        Button(950, 414, 152, "Dependencies", () => automatic = !automatic, automatic, 33);
        Button(1106, 414, 152, "Per capita", () => { demand = !demand; if (demand) maintain = true; }, demand, 33);
        TextAt(950, 675, o?.Status ?? "", 14, Muted);
        var station = world.Stations[context];
        TextAt(950, 701, "In   " + Stacks(station.Input), 14);
        TextAt(950, 726, "Out   " + Stacks(station.Output), 14);
        Button(950, 743, 311, "Recover one station stack", () => { if (!world.Unload(LocalActor, context)) Say("Station busy, empty or pack full"); });
    }
    string Describe(Order o) => NameOf(o.Recipe.Product) + (o.Maintain ?
        $"   keep {world.Goal(o)}  ·  stored {world.Stock(o.Recipe.Product)}" : $"   make {o.Remaining} more");

    string Stacks(Inventory b) => string.Join(" ", b.Items.Select(p => $"{p.Value} {p.Key}"));
    static string XY(Cell c) => $"{c.X},{c.Y}";
    void Town()
    {
        float mins = Math.Max(1, world.Elapsed) / 60;
        var count = world.Residents.Count;
        var lines = world.Orders.Select(p => XY(p.Key) + " " + Describe(p.Value) + " · " + p.Value.Status)
            .Concat(world.Data.Items.Keys.Where(id => world.Stock(id) > 0).Select(id => $"{NameOf(id)}   {world.Stock(id)}"))
            .Concat(world.Rooms.Select(r => $"#{r.Id}   {r.Label}"))
            .Concat(world.Locked.Select(c => "Reserved " + XY(c))).ToArray();
        TextAt(950, 309, $"Food {world.Food}   ·   {world.Eaten / mins:0.0}/min   ·   Beds {count}/{world.Beds.Count}", 15);
        TextAt(950, 333, $"Stations {world.Stations.Count}   ·   {world.Produced / mins:0.0} units/min   ·   Busy {world.BusySeconds / Math.Max(1, world.PopulationSeconds):P0}", 14);
        TextAt(950, 357, $"Open orders {world.Orders.Values.Count(o => world.Demand(o) > 0)}   ·   Harvest {world.Gathering.Count}   ·   Plans {world.Plans.Count}", 14);
        if (count > 0)
        {
            person %= count;
            var w = world.Residents[person];
            Button(950, 375, 311, $"Settler {person + 1}/{count}   ·   Next  >", () => person = (person + 1) % count);
            var active = world.Uses.TryGetValue(w, out var use) ? use.Action.Name : w.Personal != null ? w.Activity : w.Step.ToString();
            TextAt(950, 436, $"{active}   ·   Hunger {w.Hunger:0}   ·   Fatigue {w.Fatigue:0}", 14, Gold);
            TextAt(950, 459, w.Reason + "   " + (w.Bed == null ? "Homeless" : ""), 14);
            TextAt(950, 482, w.Failure.Length > 0 ? w.Failure :
                w.Job is Job j ? $"{j.Count} {j.Item}   {XY(j.From)} → {XY(j.To)}" : Stacks(w.Bag), 14, Muted);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                Button(950 + i % 2 * 157, 496 + i / 2 * 40, 153, $"{(Role)i}   {w.Priorities[i]}", () => w.Priorities[n] = (w.Priorities[n] + 1) % 4, w.Priorities[i] > 0, 34);
            }
        }
        else TextAt(950, 431, $"Bed + {world.Data.FoodPerResident} food   •   {Controls.Hint(Controls.Visitors)} invite visitors.", 15);
        int pages = Math.Max(1, (lines.Length + 5) / 6);
        page %= pages;
        Button(950, 584, 311, $"Orders / stock / rooms / locks   {page + 1}/{pages} >", () => page = (page + 1) % pages);
        int y = 646;
        foreach (var line in lines.Skip(page * 6).Take(6))
        {
            TextAt(950, y, line, 12); y += 24;
        }
    }
}
