using System;
using System.Linq;
using System.Text.Json.Nodes;
using Hearth;

static class FootprintChecks
{
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("Footprints: " + detail);
    }
    static World Empty(Catalog data)
    {
        var world = new World(data) { AutoVisits = false };
        world.Objects.Clear();
        return world;
    }
    static void Advance(World world, float seconds)
    {
        for (int i = 0; i < (int)(seconds * 50); i++) world.Tick(.02f);
    }

    public static void Run(Catalog data)
    {
        var world = Empty(data);
        var founder = world.Founder;
        Check(world.FootprintSize("bed") == new Cell(1, 2) &&
              world.FootprintSize("bed", 1) == new Cell(2, 1) &&
              world.FootprintSize("bench") == new Cell(2, 1) &&
              world.FootprintSize("bench", 1) == new Cell(1, 2) &&
              world.FootprintSize("chair", 1) == new Cell(1, 1), "catalog dimensions and quarter-turn rotation");

        var edge = new Cell(World.Width - 1, 3);
        Check(!world.CanPlan(founder, edge, "bench") && world.CanPlan(founder, edge, "bench", 1), "whole footprint stays in bounds");
        var bed = new Cell(24, 17);
        var foot = new Cell(24, 18);
        world.Landscape[foot] = "water";
        Check(!world.CanPlan(founder, bed, "bed"), "secondary tile terrain check");
        world.Landscape.Remove(foot);
        world.Objects[foot] = "tree";
        Check(!world.CanPlan(founder, bed, "bed"), "secondary tile object overlap");
        world.Objects.Remove(foot);
        Check(world.Plan(founder, foot, "chair") && !world.CanPlan(founder, bed, "bed") &&
              world.Unplan(founder, foot), "blueprint overlap");
        Check(world.Plan(founder, bed, "bed") && world.PlanAt(foot) == world.Plans[bed] &&
              world.PlanAnchorAt(foot) == bed && world.PlanTiles(foot).Count() == 2 &&
              world.Open(foot) && !world.CanPlan(founder, foot, "chair"), "one blueprint spans two walkable tiles");
        founder.Position = foot.Center;
        Check(founder.Bag.Add("bed", 1) && !world.StartBuild(founder, bed), "actor prevents building on either cell");
        founder.Position = new Cell(23, 18).Center;
        var second = world.AddControlledActor(Guid.NewGuid(), new Cell(25, 17).Center, "Second");
        Check(world.StartBuild(founder, foot) && world.Locked.SetEquals(new[]{bed, foot}) &&
              second.Bag.Add("bed", 1) && !world.StartBuild(second, bed) && !world.Unplan(second, foot), "both cells reserved while building");
        world.Audit();
        world.Cancel(founder);
        Check(!world.Locked.Any() && founder.Bag["bed"] == 1 && world.Plans.Count == 1, "cancel releases footprint and keeps item");
        Check(world.StartBuild(founder, bed), "restart");
        Advance(world, 1);
        Check(world.At(foot) == "bed" && world.At(bed) == "bed" && world.AnchorAt(foot) == bed &&
              world.Objects.Count == 1 && !world.Open(foot) && !world.Open(bed) &&
              founder.Bag["bed"] == 0 && !world.Plans.Any(), "one bed entity blocks both cells");
        world.Audit();
        Check(world.Begin(founder, foot, "Sleep") && world.Locked.SetEquals(new[]{bed, foot}) &&
              !world.Begin(second, bed, "Sleep") && !world.Remove(second, foot), "sleep on either tile reserves whole bed");
        world.Cancel(founder);
        Check(world.Remove(founder, foot) && world.At(bed) == null && world.At(foot) == null &&
              founder.Bag["bed"] == 1 && !world.Remove(founder, bed), "demolish via secondary tile recovers one bed once");

        // Anchor is out of ordinary manual reach, but the near edge is in range.
        var bench = new Cell(20, 17);
        var worktop = new Cell(21, 17);
        founder.Position = new Cell(23, 17).Center;
        Check(!founder.Near(bench) && founder.Bag.Add("bench", 1) && world.Plan(founder, bench, "bench") &&
              world.NearSite(founder, bench) && world.StartBuild(founder, worktop), "construction considers nearest occupied tile");
        Advance(world, 1);
        Check(world.Stations.Count == 1 && world.Stations.ContainsKey(bench) && world.At(worktop) == "bench", "one workbench station");
        var recipe = data.Recipes.First(r => r.Product == "plank");
        Check(founder.Bag.Add("wood", 2) && second.Bag.Add("wood", 2) &&
              world.Start(founder, recipe, worktop) && world.CraftFor(founder)!.Station == bench &&
              world.Locked.SetEquals(new[]{bench, worktop}) && !world.Start(second, recipe, bench), "craft canonicalizes station and reserves footprint");
        world.Audit();
        world.CancelCraft(founder);
        Check(!world.Locked.Any() && world.Configure(founder, worktop, recipe, 2, false) &&
              world.Orders.ContainsKey(bench), "orders and cancellation canonicalize station");
        Check(world.Route(new Cell(22, 17), bench) == new Cell(22, 17), "NPC may approach secondary edge");
        world.Objects[new(19, 17)] = "wall";
        world.Objects[new(20, 16)] = "wall";
        world.Objects[new(20, 18)] = "wall";
        Check(world.Route(new Cell(22, 17), worktop) == new Cell(22, 17), "route accessible when anchor's other edges are blocked");
        world.Audit();

        // Rotated template entities keep anchors within the transformed layout.
        var rooms = Empty(data);
        var bedroom = new Cell(2, 2);
        rooms.Stamp(Layout.Create("bedroom", 1, data), bedroom);
        var bedAnchor = rooms.Objects.Single(p => p.Value == "bed").Key;
        Check(rooms.ObjectSize(bedAnchor) == new Cell(2, 1) && rooms.ObjectRotation(bedAnchor) == 1 &&
              rooms.Beds.SetEquals(new[]{bedAnchor}) && rooms.Rooms.Single().Contents.Values.Count(id => id == "bed") == 1,
              "rotated template bedroom counts one bed");
        rooms.Stamp(Layout.Create("bench", 3, data), new(10, 2));
        var benchAnchor = rooms.Objects.Single(p => p.Value == "bench").Key;
        Check(rooms.ObjectSize(benchAnchor) == new Cell(1, 2) && rooms.Stations.Count == 1, "rotated workshop counts one station");
        var planAnchor = new Cell(5, 12);
        var planSecond = new Cell(6, 12);
        Check(rooms.Plan(rooms.Founder, planAnchor, "bed", 1), "rotated blueprint fixture");
        rooms.Audit();
        var loaded = World.Load(data, rooms.Save());
        Check(loaded.ObjectSize(bedAnchor) == new Cell(2, 1) && loaded.ObjectRotation(bedAnchor) == 1 &&
              loaded.ObjectSize(benchAnchor) == new Cell(1, 2) && loaded.ObjectRotation(benchAnchor) == 3 &&
              loaded.PlanAt(planSecond)?.Rotation == 1 && loaded.PlanAt(planSecond)?.Size == new Cell(2, 1),
              "save and restore actual dimensions and orientation");
        loaded.Audit();
        var legacy = JsonNode.Parse(rooms.Save())!.AsObject();
        legacy["Version"] = 5;
        foreach (var structure in legacy["Objects"]!.AsArray())
        {
            structure!.AsObject().Remove("Size");
            structure.AsObject().Remove("Rotation");
        }
        foreach (var plan in legacy["Plans"]!.AsArray())
        {
            plan!.AsObject().Remove("Size");
            plan.AsObject().Remove("Rotation");
        }
        var migrated = World.Load(data, legacy.ToJsonString());
        Check(migrated.ObjectSize(bedAnchor) == new Cell(1, 1) &&
              migrated.ObjectSize(benchAnchor) == new Cell(1, 1) && migrated.PlanSize(planAnchor) == new Cell(1, 1) &&
              migrated.Beds.Count == 1 && migrated.Stations.Count == 1, "legacy furniture and plans stay single-cell");
        migrated.Audit();
        Console.WriteLine("PASS furniture footprints, rotation, reservations, NPC approach, room counting, rotated templates and save recovery");
    }
}
