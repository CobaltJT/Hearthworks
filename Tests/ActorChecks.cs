using System;
using System.Linq;
using System.Text.Json.Nodes;
using Hearth;

static class ActorChecks
{
    static void Check(bool condition, string detail)
    {
        if (!condition) throw new Exception("Controlled actors: " + detail);
    }
    static void Advance(World world, float seconds)
    {
        for (int i = 0; i < (int)(seconds * 50); i++) world.Tick(.02f);
    }

    public static JsonObject Legacy(World world, int version)
    {
        var snapshot = JsonNode.Parse(world.Save())!.AsObject();
        snapshot["Player"] = snapshot["ControlledActors"]![0]!.DeepClone();
        snapshot.Remove("ControlledActors");
        snapshot["Version"] = version;
        return snapshot;
    }
    public static void Run(Catalog data)
    {
        var world = new World(data) { AutoVisits = false };
        var first = world.Founder;
        Guid secondId = new("5e7b0f28-6db4-4fa2-aab8-4f9138f95378");
        var second = world.AddControlledActor(secondId, new Cell(21, 17).Center, "Co-builder");
        Cell tree = new(20, 17), rock = new(24, 18);
        Check(first.Id == Guid.Empty && world.ControlledActors.Count == 2 &&
            world.Identity(second) == secondId && world.IsControlled(second), "unique stable identity");

        // The same resource is exclusive; different resources can be worked on simultaneously.
        Check(world.Begin(first, tree, "Gather") && !world.Begin(second, tree, "Gather"), "resource contention");
        world.Cancel(first);
        Check(world.Begin(second, tree, "Gather") && world.Begin(first, rock, "Gather"), "parallel jobs");
        world.Cancel(first);
        Check(world.Locked.Contains(tree) && !world.Locked.Contains(rock) && !world.Uses.ContainsKey(first), "isolated cancellation");
        Check(world.Begin(first, rock, "Gather"), "restart first actor");
        Advance(world, 3);
        Check(second.Bag["wood"] == data.Resources["tree"].Count && first.Bag["wood"] == 0 &&
            first.Bag["stone"] == data.Resources["rock"].Count && second.Bag["stone"] == 0, "harvest goes to the acting inventory");

        Cell benchA = new(20, 16), benchB = new(23, 15);
        Check(first.Bag.Add("bench", 1) && second.Bag.Add("bench", 1) &&
            world.Place(first, benchA, "bench") && world.Place(second, benchB, "bench", rotation: 1), "two stations");
        Recipe plank = data.Recipes.First(r => r.Product == "plank");
        Check(first.Bag.Add("wood", 6) && world.Start(first, plank, benchA) &&
            !world.Start(second, plank, benchA) && world.Start(second, plank, benchB), "per-actor craft and station reservation");
        world.Audit();
        world.CancelCraft(first);
        Check(!world.Locked.Contains(benchA) && world.Locked.Contains(benchB) && world.CraftFor(second) != null, "cancel only own craft");
        Advance(world, 2);
        Check(first.Bag["wood"] == 6 && first.Bag["plank"] == 0 &&
            second.Bag["plank"] == plank.Output["plank"], "craft goes to correct actor");
        Check(world.Start(first, plank, benchA), "released station is reusable");
        Advance(world, 2);

        Cell wall = new(21, 18), wall2 = new(23, 18);
        Check(world.Plan(first, wall, "wall") && world.Plan(second, wall2, "wall"), "shared plans");
        Check(world.StartBuild(first, wall) && world.StartBuild(second, wall2), "parallel construction");
        world.Audit();
        Advance(world, 4);
        Check(world.At(wall) == "wall" && world.At(wall2) == "wall" &&
            first.Bag["plank"] == 0 && second.Bag["plank"] == 0, "each builder spends own goods");

        // Blocking structures cannot trap or overlap either controlled actor.
        Cell occupied = Cell.At(second.Position);
        Check(first.Bag.Add("plank", 2) && world.Plan(first, occupied, "wall") &&
            !world.StartBuild(first, occupied) && world.Unplan(first, occupied), "other actor occupies blueprint");
        Cell door = new(22, 16);
        Check(first.Bag.Add("plank", 3) && world.Place(first, door, "door"), "door fixture");
        second.Position = door.Center;
        Check(!world.Begin(first, door, "Close"), "other actor blocks closing door");
        second.Position = new Cell(24, 17).Center;
        Check(world.Begin(first, door, "Close") && !world.Open(door), "door closes when clear");

        // Reach, inventory, ownership and wallets all identify the actor, not the founder.
        Cell chest = new(24, 16);
        Check(second.Bag.Add("chest", 1) && world.Place(second, chest, "chest") &&
            second.Bag.Add("berry", 2) && !world.AssignOwner(second, chest, second.Id), "second actor owns a chest");
        Check(world.Transfer(second, chest, "berry", true, 1) && world.Transfer(first, chest, "berry", false, 1),
            "private stock belongs to correct actor");
        Check(world.Owner(chest) == "Settlement" && !world.GrantTo(second, chest, first.Id, Permit.Use), "grant identifies controlled actor");
        Check(!world.TransferFunds(first, second, 1) && world.Wallet(second).Balance == 0, "separate currency accounts");

        first.Hunger = 30; second.Hunger = 80;
        Check(first.Bag.Add("bread", 1) && second.Bag.Add("bread", 1) &&
            world.BeginEat(first, "bread") && world.BeginEat(second, "bread"), "independent meals");
        world.Cancel(first);
        Advance(world, 16);
        Check(first.Hunger > 30 && first.Bag["bread"] == 1 && second.Nutrition > 99 && second.Bag["bread"] == 0,
            "hunger and eating use the corresponding actor");
        Check(world.BeginEat(first, "bread") && world.Start(second, plank, benchB), "save during independent work");
        var loaded = World.Load(data, world.Save());
        var loadedSecond = loaded.ControlledActors.Single(a => a.Id == secondId);
        Check(loaded.Founder.Id == first.Id && loadedSecond.Bag["wood"] == second.Bag["wood"] &&
            loadedSecond.Bag["berry"] == 1 && loadedSecond.Position == second.Position &&
            loadedSecond.Hunger == second.Hunger && loaded.Owner(chest) == "Settlement" &&
            loaded.Wallet(loadedSecond).Balance == 0 && loaded.Access(loaded.Founder, chest), "durable actor state survives save");
        Check(loaded.CraftFor(loadedSecond) == null && loaded.Uses.Count == 0 && loaded.Locked.Count == 0 &&
            loaded.Founder.Bag["bread"] == 1, "interrupted work safe at restore");
        loaded.Audit();
        Check(loadedSecond.Bag.Add("axe", 1) && loaded.Equip(loadedSecond, "axe") &&
            loadedSecond.Stats.Equipped.ContainsValue("axe") && !loaded.Founder.Stats.Equipped.ContainsValue("axe"),
            "equipment uses the actor's own inventory");
        loadedSecond.Hunger = 100;
        Check(loaded.Start(loaded.Founder, plank, benchA) && loaded.Start(loadedSecond, plank, benchB), "independent work factors");
        Advance(loaded, plank.Seconds + .2f);
        Check(loaded.CraftFor(loaded.Founder) == null && loaded.CraftFor(loadedSecond) != null, "starvation slows only the hungry actor");
        loaded.Cancel(loadedSecond);
        loaded.Audit();

        // v4 had just the founding actor. Its original identity and inventory still load.
        var old = new World(data);
        old.Founder.Bag.Add("wood", 3);
        var legacy = Legacy(old, 4);
        var migrated = World.Load(data, legacy.ToJsonString());
        Check(migrated.ControlledActors.Count == 1 && migrated.Founder.Id == Guid.Empty &&
            migrated.Founder.Bag["wood"] == 3, "v4 migration");
        migrated.Audit();
        Console.WriteLine("PASS independent controlled actors, shared reservations, actor-specific inventory, rights, hunger and save recovery");
    }
}
