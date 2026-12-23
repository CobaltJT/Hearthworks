using Hearth;
using System;
using System.Linq;
using System.Text.Json.Nodes;

static class BuildChecks
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }
    static World Empty(Catalog data) => new(data) { AutoVisits = false };
    static void Advance(World w, float seconds)
    {
        for (int i = 0; i < seconds * 50; i++) w.Tick(.02f);
    }

    public static void Run(Catalog data)
    {
        var world = Empty(data);
        var founder = world.Founder;
        Cell site = new(21, 17), far = new(0, 0), chair = new(22, 18);
        Check(new[] { "wall", "brick", "door", "floor" }.All(id =>
            data.Items[id].BuildMaterials != null && !data.Recipes.Any(r => r.Output.ContainsKey(id))), "structure is not recipe output");
        Check(world.BuildSeconds("wall") > world.BuildSeconds("chair"), "walls slower to build than furniture");
        Check(world.Plan(world.Founder, far, "wall") && world.Open(far) && world.Unplan(world.Founder, far), "remote free planning and cancellation");
        Check(!world.Plan(world.Founder, new(-1, 0), "wall") && !world.Plan(world.Founder, new(20, 17), "wall"), "invalid new plan");
        Check(founder.Bag.Add("plank", 2) && world.Plan(world.Founder, Cell.At(founder.Position), "wall") &&
            !world.StartBuild(world.Founder, Cell.At(founder.Position)) && world.Unplan(world.Founder, Cell.At(founder.Position)) &&
            founder.Bag.Remove("plank", 2), "occupied plan can be drawn but not built");
        Check(world.Plan(world.Founder, site, "wall") && world.Open(site) && !world.StartBuild(world.Founder, site), "blueprint free without materials");
        Check(founder.Bag.Add("plank", 2) && world.StartBuild(world.Founder, site) && world.Locked.Contains(site), "start timed wall");
        var duration = world.Uses[founder].Action.Duration;
        Advance(world, duration / 2);
        Check(world.Open(site) && founder.Bag["plank"] == 2 && !world.StartBuild(world.Founder, site) && !world.Unplan(world.Founder, site), "no early construction and exclusive reservation");
        world.Cancel(founder);
        Check(world.Open(site) && founder.Bag["plank"] == 2 && !world.Locked.Contains(site) && world.Plans.ContainsKey(site), "cancel construction without cost");
        Check(world.StartBuild(world.Founder, site), "restart after cancel");
        founder.Hunger = 100;
        Advance(world, duration);
        Check(world.Open(site) && world.Uses[founder].Left > 0, "starvation slows construction");
        founder.Hunger = 0;
        Advance(world, duration);
        Check(!world.Open(site) && founder.Bag["plank"] == 0 && !world.Plans.ContainsKey(site), "consume at finish");
        Check(world.Remove(world.Founder, site) && founder.Bag["plank"] == 2 && founder.Bag["wall"] == 0, "demolish to materials");

        // One plank has already been delivered; only the missing plank is consumed.
        Check(world.Plan(world.Founder, site, "wall") && world.Plans[site].Materials.Add("plank", 1) &&
            founder.Bag.Remove("plank", 1) && world.StartBuild(world.Founder, site), "partial delivery and player supply");
        var restored = World.Load(data, world.Save());
        restored.AutoVisits = false;
        Check(restored.Open(site) && restored.Plans[site].Materials["plank"] == 1 &&
            restored.Founder.Bag["plank"] == 1 && !restored.Locked.Any() && !restored.Uses.Any(), "save cancels active work without losing staged materials");
        Check(restored.StartBuild(restored.Founder, site), "resume partial blueprint");
        Advance(restored, 4);
        Check(restored.At(site) == "wall" && restored.Founder.Bag["plank"] == 0, "combine delivered and carried materials");
        Check(restored.Plan(restored.Founder, chair, "chair") && !restored.StartBuild(restored.Founder, chair) && restored.Founder.Bag.Add("chair", 1) &&
            restored.StartBuild(restored.Founder, chair), "furniture uses packaged crafted item");
        Advance(restored, 1);
        Check(restored.At(chair) == "chair" && restored.Founder.Bag["chair"] == 0, "furniture installed after shorter work");

        var settlement = Empty(data);
        var chest = new Cell(24, 16);
        Check(settlement.Founder.Bag.Add("chest", 1) && settlement.Place(settlement.Founder, chest, "chest"), "worker fixture");
        Check(settlement.Chests[chest].Add("plank", 2) && settlement.Founder.Bag.Add("plank", 2) &&
            settlement.Plan(settlement.Founder, site, "wall") && settlement.StartBuild(settlement.Founder, site), "founder can reserve work before residents");
        var resident = new Worker(new Cell(24, 17).Center);
        settlement.Residents.Add(resident);
        Advance(settlement, .5f);
        Check(settlement.Locked.Contains(site) && resident.Job?.To != site && settlement.Chests[chest]["plank"] == 2, "resident respects founder lock");
        settlement.Cancel(settlement.Founder);
        for (int i = 0; i < 1000 && resident.Step != Step.Build; i++) settlement.Tick(.02f);
        Check(resident.Step == Step.Build && settlement.Plans[site].Ready && settlement.Locked.Contains(site) &&
            !settlement.StartBuild(settlement.Founder, site) && settlement.Open(site), "NPC hauling and timed build reserves site");
        Check(resident.Delay == settlement.BuildSeconds("wall"), "NPC uses same base construction time");
        Advance(settlement, 10);
        Check(settlement.At(site) == "wall" && settlement.Founder.Bag["plank"] == 2 && settlement.Stock("plank") == 0, "resident builds using supplied materials");
        settlement.Audit();
        Check(settlement.Chests[chest].Add("plank", 1) && settlement.Plan(settlement.Founder, chest, "floor"), "floor plan under chest");
        Advance(settlement, 10);
        Check(settlement.Floors.Contains(chest) && settlement.At(chest) == "chest" &&
            settlement.Chests[chest]["plank"] == 0, "floor material delivery targets plan, not chest");
        settlement.Audit();
        settlement.Founder.Position = new Cell(24, 17).Center;
        Check(settlement.Market(settlement.Founder, chest, true) && !settlement.Price(settlement.Founder, chest, "wall", 1) &&
            !settlement.Price(settlement.Founder, chest, "brick", 1, true), "structure is not an inventory good");

        // Modification permission is independent of permission to use a facility.
        var rights = Empty(data);
        Check(rights.Founder.Bag.Add("chair", 1) && rights.Place(rights.Founder, chair, "chair"), "permission fixture");
        var owner = new Worker(new Cell(24, 17).Center);
        rights.Residents.Add(owner);
        rights.Owners[chair] = owner.Id;
        Check(!rights.Plan(rights.Founder, chair, "floor"), "cannot plan under privately owned object");
        rights.Grants.Add(new(chair, Guid.Empty, Permit.Modify));
        Check(rights.Plan(rights.Founder, chair, "floor") && rights.Founder.Bag.Add("plank", 1) && rights.StartBuild(rights.Founder, chair), "modify-only grant allows construction");
        Advance(rights, 2);
        Check(rights.Floors.Contains(chair) && rights.At(chair) == "chair" && rights.Owners[chair] == owner.Id &&
            rights.Grants.Any(g => g.Site == chair && g.Holder == Guid.Empty), "floor preserves owner and grants");

        // Restore a prior snapshot containing obsolete stock and a packed wall blueprint.
        var old = Empty(data);
        Cell bench = new(21, 16);
        Check(old.Founder.Bag.Add("bench", 1) && old.Place(old.Founder, bench, "bench") && old.Plan(old.Founder, site, "wall"), "legacy fixture");
        var snapshot = ActorChecks.Legacy(old, 4);
        snapshot["Player"]!["Bag"] = new JsonObject { ["Capacity"] = 2,
            ["Items"] = new JsonObject { ["wall"] = 2 } };
        snapshot["Plans"]![0]!["Materials"] = new JsonObject { ["Capacity"] = 1,
            ["Items"] = new JsonObject { ["wall"] = 1 } };
        snapshot["Orders"] = new JsonArray(new JsonObject { ["Site"] = new JsonObject { ["X"] = bench.X, ["Y"] = bench.Y },
            ["Product"] = "brick", ["Target"] = 4, ["Remaining"] = 3, ["Maintain"] = false, ["Auto"] = false });
        var migrated = World.Load(data, snapshot.ToJsonString());
        Check(migrated.Founder.Bag["plank"] == 2 && migrated.Founder.Bag["wall"] == 0 &&
            migrated.LostAndFound["plank"] == 2 && migrated.Plans[site].Materials["plank"] == 2 &&
            migrated.Plans[site].Ready && migrated.Orders.Count == 0, "legacy packed structures refund exact materials, preserving capacity");
        migrated.Audit();
        Console.WriteLine("PASS free plans, timed player and resident construction, cancellation, materials, save recovery and legacy migration");
    }
}
