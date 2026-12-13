using Godot;
using Hearth;
using System;
using System.Linq;

public partial class Main
{
    Recipe[] Products => world.Data.Recipes.Where(r => r.Station == "bench").ToArray();
    const string Gold = "efbb71", Muted = "a5c1b6";
    string Prompt()
    {
        if (notice > 0) return message;
        if (world.Current != null) return $"Crafting   {world.Current.Remaining:0.0}s   ·   {batches} queued";
        if (tab == "Build") return $"Place {NameOf(selected)}   ·   Right click to recover   ·   Esc to exit";
        if (Mouse.X >= 928) return "C  Craft      B  Build      T  Town      R  Rooms";
        var id = world.At(Target);
        if (id != null && !world.Player.Near(Target)) return "Walk closer with WASD";
        return id switch
        {
            "tree" or "rock" => "Click to gather   ·   G to mark for a worker",
            "bench" => "Click for orders   ·   C to craft nearby",
            "chest" => "Click to open storage",
            _ => "WASD  Walk     Click  Interact     G  Mark harvest     R  Rooms"
        };
    }

    void Hud()
    {
        buttons.Clear();
        Box(18, 18, 259, 59, "16292aec");
        TextAt(35, 44, "HEARTHWORKS", 19, Gold);
        TextAt(35, 65, $"{world.Residents.Count} settlers    /    {world.Beds.Count} beds    /    {world.Rooms.Count} rooms", 14);
        Box(18, 738, 570, 44, "16292aec");
        TextAt(34, 766, Prompt());
        if (debug)
        {
            Box(18, 85, 259, 32, "16292aec");
            TextAt(34, 107, "ROOMS    /    R to hide", 14, Gold);
        }
        Box(928, 0, 352, 800, "17292c");
        Box(928, 0, 3, 800, "e3a860");
        TextAt(950, 37, "TRAVEL PACK", 17, Gold);
        TextAt(1170, 37, $"{Bag.Capacity - Bag.Free} / {Bag.Capacity}", 15, Muted);
        int i = 0;
        foreach (var (id, item) in world.Data.Items)
        {
            int x = 950 + i % 2 * 161, y = 69 + i / 2 * 26;
            TextAt(x, y, item.Name, 15, Bag[id] > 0 ? "fff3d3" : Muted);
            TextAt(x + 105, y, Bag[id].ToString(), 15, Gold);
            i++;
        }
        Button(950, 201, 99, "C   Craft", () => tab = "Craft", tab == "Craft");
        Button(1056, 201, 99, "B   Build", () => tab = "Build", tab == "Build");
        Button(1162, 201, 99, "T   Town", () => tab = "Town", tab == "Town");
        TextAt(950, 277, tab.ToUpperInvariant(), 17, Gold);
        switch (tab)
        {
            case "Craft":
                TextAt(1034, 277, Bench == null ? "Hand only" : "Bench in reach", 14, Muted);
                int y = 294;
                foreach (var r in world.Data.Recipes)
                {
                    bool ok = r.CanMake(Bag) && (r.Station == null || Bench != null);
                    Button(950, y, 311, $"{r.Output[r.Product]}  {NameOf(r.Product)}", () => QueueCraft(r), ok, 38);
                    TextAt(1090, y + 24, string.Join(", ", r.Input.Select(p => $"{p.Value} {p.Key}")) +
                        (r.Station != null ? "  • bench" : ""), 13, ok ? "23393b" : Muted);
                    y += 52;
                }
                TextAt(950, 683, "Shift + click queues five batches", 15, Muted);
                TextAt(950, 721, "Start with wood from a tree.", 15);
                TextAt(950, 747, "Craft a bench, then press B to place.", 15);
                TextAt(950, 773, "Stand nearby to make planks.", 15);
                break;
            case "Build":
                int row = 0;
                foreach (var (id, item) in world.Data.Items.Where(p => p.Value.Layer != null))
                    Button(950, 300 + row++ * 52, 311, $"{item.Name}   × {Bag[id]}", () => selected = id, id == selected);
                TextAt(950, 646, "Enclose a bed with walls and a door.", 15);
                TextAt(950, 673, "Floors are optional. Press R to inspect.", 15);
                TextAt(950, 716, "Green tiles allow placement.", 15, Muted);
                TextAt(950, 742, "Right click recovers the top item.", 15, Muted);
                TextAt(950, 768, "Esc returns to interaction.", 15, Muted);
                break;
            case "Chest": Storage(); break;
            case "Orders": Production(); break;
            case "Town": Town(); break;
        }
    }

    void Storage()
    {
        if (!world.Chests.TryGetValue(context, out var chest)) return;
        TextAt(1075, 277, $"{chest.Free} space free", 15, Muted);
        int y = 298;
        foreach (var (id, item) in world.Data.Items)
        {
            void MoveStack(bool deposit)
            {
                int count = KeyDown(Key.Shift) > 0 ? Math.Min(10, (deposit ? Bag : chest)[id]) : 1;
                if (!world.Transfer(context, id, deposit, count)) Say("Check stock, reservations and space");
            }
            TextAt(950, y + 24, $"{item.Name}  {chest[id]}", 15);
            Button(1100, y, 75, "Store", () => MoveStack(true));
            Button(1185, y, 76, "Take", () => MoveStack(false));
            y += 46;
        }
        TextAt(950, 737, "Shift moves up to 10 units.", 15, Muted);
        TextAt(950, 765, "Esc closes storage.", 15, Muted);
    }

    void Production()
    {
        var products = Products;
        for (int i = 0; i < products.Length; i++)
        {
            int n = i;
            Button(950, 300 + 47 * i, 311, NameOf(products[i].Product), () => productIndex = n, n == productIndex);
        }
        Button(950, 460, 150, "Maintain stock", () => maintain = true, maintain);
        Button(1110, 460, 151, "Make once", () => maintain = false, !maintain);
        Button(950, 515, 54, "−5", () => amount = Math.Max(1, amount - 5));
        Button(1010, 515, 45, "−", () => amount = Math.Max(1, amount - 1));
        TextAt(1085, 540, amount.ToString(), 18);
        Button(1150, 515, 45, "+", () => amount = Math.Min(999, amount + 1));
        Button(1201, 515, 60, "+5", () => amount = Math.Min(999, amount + 5));
        void Set(int n)
        {
            Say(world.Configure(context, products[productIndex], n, maintain)
                ? (n == 0 ? "Order cleared" : "Order scheduled") : "Wait until the worker returns");
        }
        Button(950, 575, 180, "Apply order", () => Set(amount), true);
        Button(1140, 575, 121, "Cancel", () => Set(0));
        TextAt(950, 650, world.Orders.TryGetValue(context, out var o) ? Describe(o) : "No active order", 15, Gold);
        TextAt(950, 701, "Workers need a bed and a stocked", 15, Muted);
        TextAt(950, 726, "chest with space for the output.", 15, Muted);
        TextAt(950, 764, "Press C to craft by hand here.", 15);
    }
    string Describe(Order o) => NameOf(o.Recipe.Product) + (o.Maintain ?
        $"   keep {o.Target}  ·  stored {world.Stock(o.Recipe.Product)}" : $"   make {o.Remaining} more");

    void Town()
    {
        TextAt(950, 311, $"{world.Residents.Count} settlers    ·    {Math.Max(0, world.Beds.Count - world.Residents.Count)} vacant beds");
        TextAt(950, 344, $"STORAGE    /    {world.Chests.Count} chests", 15, Gold);
        int i = 0;
        foreach (var (id, item) in world.Data.Items)
        {
            TextAt(950 + 156 * (i % 2), 373 + i / 2 * 24, $"{item.Name}   {world.Stock(id)}", 14);
            i++;
        }
        var lines = world.Residents.Select((w, n) => $"Settler {n + 1}   ·   {w.Step}" + (w.Bed == null ? "   ·   homeless" : ""))
            .Concat(world.Orders.Values.Select(Describe)).ToArray();
        int last = Math.Max(0, (lines.Length - 1) / 6);
        page = Math.Min(page, last);
        TextAt(950, 521, $"WORK    /    {world.Gathering.Count} marked resources", 15, Gold);
        i = 0;
        foreach (var s in lines.Skip(page * 6).Take(6)) TextAt(950, 552 + 26 * i++, s, 15);
        if (last > 0) Button(950, 712, 311, $"Next page    {page + 1} / {last + 1}", () => page = (page + 1) % (last + 1));
        TextAt(950, 778, "Click a workbench to assign orders.", 15, Muted);
    }
}
