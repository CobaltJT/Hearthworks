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
        var world = new World(data);
        var player = world.Player;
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
        world.Start(bench, null);
        world.Tick(bench.Seconds + .01f);
        Check(world.Current != null && player.Bag["bench"] == 0, "starvation slows crafting");
        world.Current = null;
        player.Bag.Add("bread", 1);
        Check(world.BeginEat("bread") && world.Uses[player].Action.Duration == World.MealSeconds, "eat from pack");
        world.Tick(14);
        Check(player.Bag["bread"] == 1 && player.Nutrition == 0, "food only consumed on completion");
        world.Cancel(player);
        Check(player.Bag["bread"] == 1, "cancel meal retains food");
        Check(world.BeginEat("bread"), "restart meal");
        world.Tick(World.MealSeconds);
        Check(player.Bag["bread"] == 0 && player.Nutrition == 100 && player.WorkFactor == 1, "meal restores nutrition");
        player.Bag.Add("chest", 1);
        var chest = new Cell(23, 16);
        Check(world.Place(chest, "chest"), "meal chest");
        world.Chests[chest].Add("berry", 1);
        player.Hunger = 100;
        Check(world.Begin(player, chest, "Eat berry"), "eat from chest");
        world.Tick(14);
        Check(world.Chests[chest]["berry"] == 1, "chest food unspent mid-meal");
        world.Tick(1);
        Check(world.Chests[chest]["berry"] == 0 && player.Nutrition >= 65, "chest meal completes");
        var copy = World.Load(data, world.Save());
        Check(copy.Player.Hunger == player.Hunger, "nutrition persists");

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
