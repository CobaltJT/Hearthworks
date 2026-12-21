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
        Check(empty.PublicInns == 0 && inn.PublicInns == 1, "inn qualification");
        Check(empty.Interval / inn.Interval >= 10, "inn is the dominant frequency multiplier");
        var stocked = Lab(data, true);
        float before = stocked.Interval;
        stocked.Command("items chest:0:0 bread -12"); stocked.EvaluateTown();
        Check(stocked.Interval > before, "food affects frequency");
        stocked.Policy.Facilities = false; stocked.EvaluateTown();
        Check(stocked.PublicInns == 0 && stocked.Interval > before * 10, "public access required");
        var locked = Lab(data, true);
        var entrance = new Cell(21, 14);
        locked.Player.Position = new Cell(21, 15).Center;
        Check(locked.Begin(locked.Player, entrance, "Close"), "close inn entrance");
        locked.EvaluateTown();
        Check(locked.PublicInns == 0, "inn must be reachable from the edge");
        Check(locked.Begin(locked.Player, entrance, "Open"), "reopen inn entrance");
        locked.EvaluateTown();
        Check(locked.PublicInns == 1, "inn qualifies when reachable again");

        empty.AutoVisits = inn.AutoVisits = true;
        for (int i = 0; i < 80; i++) { empty.Tick(.25f); inn.Tick(.25f); }
        Check(empty.Visitors.Count == 0 && inn.Visitors.Count == 0, "no scripted initial visitor");
        inn.NextFaction = "Ashen Dominion";
        var resumed = World.Load(data, inn.Save()); resumed.AutoVisits = true; resumed.NextFaction = inn.NextFaction;
        int innTime = UntilVisit(inn, 2600);
        Check(innTime == UntilVisit(resumed, 2600) && inn.Visitors[0].Stats.Faction == "Ashen Dominion", "saved progress and next visitor override");
        int noInnTime = UntilVisit(empty, 33000);
        Check(noInnTime > innTime * 10, "measured no-inn frequency");
        Console.WriteLine($"PASS visitor rate (seed 231: inn {(innTime + 80) / 4f:0.0}s, no inn {(noInnTime + 80) / 4f:0.0}s)");

        var guaranteed = data with { Culture = data.Culture with { InnStopChance = 1 } };
        var first = Lab(guaranteed, true);
        var second = Lab(guaranteed, true);
        second.Player.Position = new Cell(35, 29).Center;
        Worker a = first.Visit()!, b = second.Visit()!;
        Check(a.Position == b.Position && a.Tour?.Target == b.Tour?.Target, "spawn and itinerary independent of founder");
        var start = a.Position;
        bool rested = false;
        for (int i = 0; i < 650 && first.Visitors.Count != 0; i++)
        {
            first.Tick(.1f); second.Tick(.1f);
            Check(first.Visitors.Count == second.Visitors.Count && a.Position == b.Position, "guests never follow the founder");
            if (a.VisitActivity == VisitPhase.Resting)
            {
                rested = true;
                var restored = World.Load(guaranteed, first.Save());
                Check(restored.Visitors.Single().Tour == a.Tour, "active itinerary persisted");
            }
        }
        var end = Cell.At(a.Position);
        Check(rested && a.Stats.LastRest > 0 && a.Position != start && first.Visitors.Count == 0, "visit, inn rest, and departure");
        Check((end.X is 0 or World.Width - 1 || end.Y is 0 or World.Height - 1) && first.Elapsed < a.Stats.LeaveAt, "walk out to the map edge before failsafe");
        var ordinary = Lab(data, true);
        int tourists = 0;
        for (int i = 0; i < 24; i++)
        {
            if (ordinary.Visit()!.Tour?.Inn != null) tourists++;
            ordinary.Command("remove v0");
        }
        Check(tourists > 0 && tourists < 24, "not all visitors stop at the inn");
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
