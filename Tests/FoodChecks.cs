using Hearth;
using System;
using System.Linq;

static class FoodChecks
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }
    public static void Run(Catalog data)
    {
        Check(data.Rules.DaySeconds == 300, "five-minute day");
        var day = new World(data) { AutoVisits = false };
        float initialHour = day.Hour;
        const float tick = 1f / 30;
        int ticksPerDay = (int)(data.Rules.DaySeconds * 30);
        for (int i = 0; i < ticksPerDay / 2; i++) day.Tick(tick);
        Check(Math.Abs(day.Founder.Nutrition - 50) < .03f &&
            Math.Abs(day.Hour - (initialHour + 12) % 24) < .03f, "half day consumes half nutrition");
        for (int i = ticksPerDay / 2; i < ticksPerDay + 1; i++) day.Tick(tick);
        Check(day.Founder.Nutrition < .03f && Math.Abs(day.Hour - initialHour) < .03f,
            "full day consumes full nutrition and returns to same hour");
        day.Founder.Bag.Add("meal", 1);
        Check(day.BeginEat(day.Founder, "meal"), "daily meal");
        day.Tick(World.MealSeconds);
        Check(day.Founder.Nutrition == 100, "one full meal replenishes a day of nutrition");

        var settlement = Scenarios.Build(data, new Setup("lab", 231));
        settlement.Command("template bedroom 1 1");
        settlement.Command("template storage 7 1");
        settlement.Command("items chest:8:2 bread 12");
        settlement.Command("resident Free Human");
        settlement.Command("move r0 8 3");
        settlement.AutoVisits = false;
        for (int i = 0; i < ticksPerDay * 3; i++) settlement.Tick(tick);
        Check(settlement.Residents.Count == 1 && settlement.Eaten == 3,
            $"one full meal per day for human resident, got {settlement.Eaten}");

        var world = new World(data);
        var player = world.Founder;
        world.Tick(2);
        Check(player.Nutrition < 100 && player.Nutrition > 95, "founder nutrition decreases");
        player.Hunger = 91;
        Check(player.WorkFactor < 1 && player.MovementFactor == 1, "hungry work penalty");
        player.Hunger = 100;
        Check(player.WorkFactor < .7f && player.MovementFactor < 1, "starvation penalties");
        float berrySpeed = world.GatherSpeed(player, "berry"), woodSpeed = world.GatherSpeed(player, "wood");
        player.Bag.Add("axe", 1);
        Check(world.Equip(player, "axe") && world.GatherSpeed(player, "wood") > woodSpeed &&
            world.GatherSpeed(player, "berry") == berrySpeed, "axe only speeds logging");
        Check(world.Equip(player, "axe"), "unequip test axe");
        var tree = new Cell(20, 17);
        Check(world.Begin(player, tree, "Gather"), "starving founder can work");
        var gather = world.Uses[player];
        world.Tick(gather.Action.Duration + .01f);
        Check(world.At(tree) == "tree" && world.Uses.ContainsKey(player) && player.Bag["wood"] == 0,
            "starvation slows gathering");
        world.Cancel(player);
        var bench = data.Recipes.First(r => r.Product == "bench");
        foreach (var (item, count) in bench.Input) player.Bag.Add(item, count);
        world.Start(world.Founder, bench, null);
        world.Tick(bench.Seconds + .01f);
        Check(world.CraftFor(world.Founder) != null && player.Bag["bench"] == 0, "starvation slows crafting");
        world.CancelCraft(world.Founder);
        player.Bag.Add("bread", 1);
        Check(world.BeginEat(world.Founder, "bread") && world.Uses[player].Action.Duration == World.MealSeconds, "eat from pack");
        world.Tick(14);
        Check(player.Bag["bread"] == 1 && player.Nutrition == 0, "food only consumed on completion");
        world.Cancel(player);
        Check(player.Bag["bread"] == 1, "cancel meal retains food");
        Check(world.BeginEat(world.Founder, "bread"), "restart meal");
        world.Tick(World.MealSeconds);
        Check(player.Bag["bread"] == 0 && player.Nutrition == 100 && player.WorkFactor == 1, "meal restores nutrition");
        player.Bag.Add("chest", 1);
        var chest = new Cell(23, 16);
        Check(world.Place(world.Founder, chest, "chest"), "meal chest");
        world.Chests[chest].Add("berry", 1);
        player.Hunger = 100;
        Check(world.Begin(player, chest, "Eat berry"), "eat from chest");
        world.Tick(14);
        Check(world.Chests[chest]["berry"] == 1, "chest food unspent mid-meal");
        world.Tick(1);
        Check(world.Chests[chest]["berry"] == 0 && player.Nutrition >= 65, "chest meal completes");
        var copy = World.Load(data, world.Save());
        Check(copy.Founder.Hunger == player.Hunger, "nutrition persists");

        var resident = new Worker(player.Position) { Hunger = 100 };
        world.Residents.Add(resident);
        resident.Effects.Add("bread", 1);
        Check(world.UseEffects(resident, "bread"), "resident personal meal");
        world.Tick(14);
        Check(resident.Effects["bread"] == 1, "resident meals take time");
        world.Tick(1);
        Check(resident.Effects["bread"] == 0 && resident.Nutrition > 90, "resident meal completed");
        Console.WriteLine("PASS player nutrition, meal timings, cancel, storage and personal effects");
    }
}
