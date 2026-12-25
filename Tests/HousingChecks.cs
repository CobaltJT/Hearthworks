using Hearth;
using System;
using System.Linq;

static class HousingChecks
{
    static void Check(bool ok, string detail) { if (!ok) throw new Exception(detail); }
    public static void Run(Catalog data)
    {
        var world = Scenarios.Build(data, new Setup("lab", 231));
        world.Command("clear player");
        var first = Layout.Create("bedroom");
        first.Parts[new(3,1)] = "bed"; // two beds in one enclosed room
        world.Stamp(first, new(11,10));
        world.Stamp(Layout.Create("bedroom"), new(17,10));
        world.Command("resident Free");
        world.Command("resident Free");
        var owner = world.Residents[0];
        var other = world.Residents[1];
        var firstBed = new Cell(12,11);
        var secondBed = new Cell(14,11);
        var separateBed = new Cell(18,11);
        Check(world.MoveHome(other, secondBed, false), "automatic bed in first room");
        Check(world.AssignBedroom(owner, firstBed), "manual bedroom assignment");
        Check(owner.Bed == firstBed && owner.Mind.AssignedBedroom == firstBed && other.Bed == null, "assigned room displaced unassigned occupant");
        Check(!world.AssignBedroom(other, secondBed) && !world.VacantBed(secondBed), "other bed in assigned room reserved");
        world.Tick(.1f);
        Check(other.Bed == separateBed, "other resident uses separate bedroom");
        world = World.Load(data, world.Save());
        owner = world.Residents[0]; other = world.Residents[1];
        Check(owner.Bed == firstBed && owner.Mind.AssignedBedroom == firstBed && world.BedroomOwner(world.AssignedRoom(owner)!) == owner, "assignment survives save");
        var wall = new Cell(13,10);
        world.Founder.Position = new Cell(13,9).Center;
        Check(world.Remove(world.Founder, wall), "open bedroom");
        Check(owner.Bed == null && owner.Mind.AssignedBedroom == firstBed, "missing room suspends assignment");
        world.Tick(.1f);
        Check(owner.Bed == null && other.Bed == separateBed, "no forced reassignment on demolition");
        Check(world.Place(world.Founder, wall, "wall") && owner.Bed == firstBed, "rebuilding restores assigned room");
        Check(world.UnassignBedroom(owner) && world.VacantBed(secondBed), "unassign releases room");
        world.Audit();
        Console.WriteLine("PASS manual room assignment, exclusive use, save, demolition, rebuild and unassign");
    }
}
