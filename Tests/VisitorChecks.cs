using Hearth;
using System;
using System.Linq;
using System.Text.Json.Nodes;

static class VisitorChecks
{
    static void Check(bool ok, string detail) { if (!ok) throw new Exception(detail); }
    static World Lab(Catalog data, bool inn)
    {
        var world = Scenarios.Build(data, new Setup("lab", 231));
        if (inn) world.Command("template inn 19 10");
        world.EvaluateTown();
        return world;
    }

    static int UntilVisit(World w, int cap)
    {
        for (int i = 1; i <= cap; i++)
        {
            w.Tick(.25f);
            if (w.Visitors.Count > 0) return i;
        }
        throw new Exception("No natural visitor within the seeded interval");
    }

    public static void Run(Catalog data)
    {
        var empty = Lab(data, false);
        var inn = Lab(data, true);
        Check(empty.PublicInns == 0 && inn.PublicInns == 1 && inn.Rooms.Any(r => r.Inn), "inn qualification");
        var dining = Lab(data, false);
        dining.Command("template kitchen 19 10");
        Check(dining.Rooms.Any(r => r.Roles.Contains("Dining room")) && dining.PublicInns == 0, "ordinary dining room is not an inn");
        var unstocked = Lab(data, true);
        unstocked.Chests[new Cell(23, 12)].Remove("meal", 12);
        unstocked.EvaluateTown();
        Check(unstocked.PublicInns == 0, "inn requires stocked food");
        unstocked.Chests[new Cell(23, 12)].Add("meal", 1);
        unstocked.EvaluateTown();
        Check(unstocked.PublicInns == 1, "restocking inn restores qualification");
        var badSeat = Lab(data, true);
        badSeat.Founder.Position = new Cell(21, 13).Center;
        Check(badSeat.Remove(badSeat.Founder, new Cell(21, 12)), "remove adjacent chair");
        badSeat.EvaluateTown();
        Check(badSeat.PublicInns == 0 && !badSeat.Rooms.Any(r => r.Inn), "inn requires adjacent chair");
        Check(empty.Interval / inn.Interval >= 10, "inn is the dominant frequency multiplier");
        var stocked = Lab(data, false);
        float before = stocked.Interval;
        stocked.Command("items chest:0:0 bread -12"); stocked.EvaluateTown();
        Check(stocked.Interval > before, "food affects frequency");
        var privateInn = Lab(data, true);
        float publicInterval = privateInn.Interval;
        privateInn.Policy.Facilities = false; privateInn.EvaluateTown();
        Check(privateInn.PublicInns == 0 && privateInn.Interval > publicInterval * 10, "public access required");
        var locked = Lab(data, true);
        var entrance = new Cell(21, 14);
        locked.Founder.Position = new Cell(21, 15).Center;
        Check(locked.Begin(locked.Founder, entrance, "Close"), "close inn entrance");
        locked.EvaluateTown();
        Check(locked.PublicInns == 0, "inn must be reachable from the edge");
        Check(locked.Begin(locked.Founder, entrance, "Open"), "reopen inn entrance");
        locked.EvaluateTown();
        Check(locked.PublicInns == 1, "inn qualifies when reachable again");

        empty.AutoVisits = inn.AutoVisits = true;
        for (int i = 0; i < 80; i++) { empty.Tick(.25f); inn.Tick(.25f); }
        Check(empty.Visitors.Count == 0 && inn.Visitors.Count == 0, "no scripted initial visitor");
        inn.NextFaction = "Ashen Dominion";
        var resumed = World.Load(data, inn.Save()); resumed.AutoVisits = true; resumed.NextFaction = inn.NextFaction;
        int innTime = UntilVisit(inn, 4400);
        Check(innTime == UntilVisit(resumed, 4400) && inn.Visitors[0].Stats.Faction == "Ashen Dominion", "saved progress and next visitor override");
        int noInnTime = UntilVisit(empty, 55000);
        Check(noInnTime > innTime * 10, "measured no-inn frequency");
        Console.WriteLine($"PASS visitor rate (seed 231: inn {(innTime + 80) / 4f:0.0}s, no inn {(noInnTime + 80) / 4f:0.0}s)");

        var guaranteed = data;
        var first = Lab(guaranteed, true);
        var second = Lab(guaranteed, true);
        second.Founder.Position = new Cell(35, 29).Center;
        Worker a = first.Visit()!, b = second.Visit()!;
        Check(a.Position == b.Position && a.Tour?.Target == b.Tour?.Target, "spawn and itinerary independent of founder");
        var start = a.Position;
        bool rested = false; float eatingAt = -1, restingAt = -1, leftAt = -1;
        for (int i = 0; i < 1800 && first.Visitors.Count != 0; i++)
        {
            first.Tick(.1f); second.Tick(.1f);
            Check(first.Visitors.Count == second.Visitors.Count && a.Position == b.Position, "guests never follow the founder");
            if (a.VisitActivity == VisitPhase.Eating && eatingAt < 0)
            {
                eatingAt = first.Elapsed;
                Check(first.AvailableFunds == 0 && first.Chests[new Cell(23, 12)]["meal"] == 12, "food only consumed at meal completion");
                var restored = World.Load(guaranteed, first.Save());
                Check(restored.Visitors.Single().Tour == a.Tour, "active itinerary persisted");
                for (int j = 0; j < 340; j++) { restored.Tick(.1f); restored.Audit(); }
                Check(restored.AvailableFunds == 5 && restored.Chests[new Cell(23, 12)]["meal"] == 11, "restored guest finishes exactly one meal");
            }
            if (a.VisitActivity == VisitPhase.Resting && restingAt < 0)
            {
                rested = true; restingAt = first.Elapsed;
                Check(first.AvailableFunds == 5 && first.Chests[new Cell(23, 12)]["meal"] == 11, "one guest meal consumed");
                Check(restingAt - eatingAt >= 14.8f, "meal takes fifteen seconds");
            }
            if (a.VisitActivity == VisitPhase.Leaving && leftAt < 0)
            {
                leftAt = first.Elapsed;
                Check(leftAt - restingAt >= 14.8f, "guest rests for fifteen seconds after eating");
            }
        }
        var end = Cell.At(a.Position);
        Check(rested && a.Stats.LastRest > 0 && a.Position != start && first.Visitors.Count == 0, "visit, inn rest, and departure");
        Check((end.X is 0 or World.Width - 1 || end.Y is 0 or World.Height - 1) && first.Elapsed < a.Stats.LeaveAt, "walk out to the map edge before failsafe");
        foreach (var food in new[] { "berry", "greens", "bread", "meal" })
        {
            var paid = Lab(data, true);
            var supply = paid.Chests[new Cell(23, 12)];
            supply.Remove("meal", 12); supply.Add(food, 2);
            paid.EvaluateTown(); var guest = paid.Visit()!;
            for (int i = 0; i < 1800 && guest.VisitActivity != VisitPhase.Eating; i++) paid.Tick(.1f);
            Check(guest.VisitActivity == VisitPhase.Eating && paid.AvailableFunds == 0, "no prepayment");
            var canceled = World.Load(data, paid.Save());
            canceled.Command("remove v0"); canceled.Tick(16);
            Check(canceled.AvailableFunds == 0 && canceled.Chests[new Cell(23, 12)][food] == 2, "canceled visit not charged");
            for (int i = 0; i < 200 && guest.VisitActivity == VisitPhase.Eating; i++) paid.Tick(.1f);
            Check(paid.AvailableFunds == World.InnPrice(food) && supply[food] == 1, "completed meal price " + food);
            var saved = World.Load(data, paid.Save()); saved.Tick(16);
            Check(saved.AvailableFunds == World.InnPrice(food), "paid meal not charged twice after load");
        }
        var ordinary = Lab(data, true);
        int tourists = 0;
        for (int i = 0; i < 24; i++)
        {
            if (ordinary.Visit()!.Tour?.Inn != null) tourists++;
            ordinary.Command("remove v0");
        }
        Check(tourists == 24, "all visitors plan a stop at an available inn");
        var old = JsonNode.Parse(empty.Save())!.AsObject();
        old["Arrival"] = .01;
        old["Culture"]!.AsObject().Remove("VisitProgress");
        old["Culture"]!.AsObject().Remove("VisitRoll");
        old["Culture"]!.AsObject().Remove("Tours");
        var migrated = World.Load(data, old.ToJsonString());
        int originalGuests = migrated.Visitors.Count;
        migrated.Tick(.1f);
        Check(migrated.Visitors.Count <= originalGuests, "legacy fixed countdown ignored");
        Console.WriteLine("PASS visitor itineraries, inn stops, map-edge departure, and save recovery");
    }
}
