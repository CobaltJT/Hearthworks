using Hearth;
using System;
using System.Linq;
using System.Numerics;

static class RoutineChecks
{
    static void Check(bool ok, string detail) { if (!ok) throw new Exception(detail); }
    static World Lab(Catalog data)
    {
        var world = Scenarios.Build(data, new Setup("lab", 231));
        world.Policy.Proposals = false;
        world.AutoVisits = false;
        return world;
    }
    static Worker Local(World w, Cell at, int sociable=3, int ambition=3)
    {
        w.Command("resident Free");
        var a = w.Residents.Last();
        a.Position = at.Center;
        a.Mind.Sociability = sociable;
        a.Mind.Ambition = ambition;
        a.Mind.NextSocial = 0;
        a.Stats.Endurance = 1;
        a.Hunger = a.Fatigue = 0;
        return a;
    }
    static void TickUntil(World world, Func<bool> test, float cap, string message)
    {
        for (int i = 0; i < cap * 10 && !test(); i++)
        {
            world.Tick(.1f);
            world.Audit();
        }
        Check(test(), message);
    }
    public static void Run(Catalog data)
    {
        var fixture = Lab(data);
        fixture.Command("place chair 22 18");
        var subject = Local(fixture, new(22,17), 1);
        var partner = Local(fixture, new(25,17));
        partner.Mind.LastBreak = 0; // same available partner in both copies
        partner.Priorities = new[] {0,0,0,0,0};
        fixture.Elapsed = 60; // midday
        var quiet = World.Load(data, fixture.Save());
        var social = World.Load(data, fixture.Save());
        var q = quiet.Residents[0];
        var s = social.Residents[0];
        var p = social.Residents[1];
        s.Mind.Sociability = 5;
        quiet.Tick(.1f); social.Tick(.1f);
        Check(q.Leisure?.Kind == LeisureKind.Sit && s.Leisure?.Kind == LeisureKind.Conversation,
            "sociability changes real choices with otherwise identical scene");
        Check(quiet.Locked.Contains(new(22,18)) && p.Leisure == s.Leisure, "seat reservation and both conversation participants");
        Check(!s.Stats.Bonds.ContainsKey(p.Id), "no relationship credit before conversation");
        TickUntil(social, () => s.Leisure == null, 25, "conversation completes");
        Check(s.Stats.Bonds[p.Id].Familiarity == 4 && p.Stats.Bonds[s.Id].Familiarity == 4 && p.Leisure == null && s.Mind.LastBreak == 0,
            "autonomous conversation changes both bonds exactly once");
        TickUntil(quiet, () => q.Leisure == null, 25, "seated rest completes");
        Check(q.Stats.LastRest > 60 && q.Mind.LastBreak == 0 && quiet.Locked.Count == 0, "relaxation completes and releases seat");
        var resumed = World.Load(data, quiet.Save());
        resumed.Tick(.1f);
        Check(resumed.Residents[0].Mind.LastBreak == 0 && resumed.Residents[0].Leisure == null,
            "completed break not repeated after save");

        var interrupted = World.Load(data, fixture.Save());
        var a = interrupted.Residents[0]; a.Mind.Sociability = 5;
        var b = interrupted.Residents[1];
        interrupted.Tick(.1f);
        Check(a.Leisure?.Kind == LeisureKind.Conversation, "conversation started");
        a.Hunger = 100;
        interrupted.Tick(.1f);
        Check(a.Leisure == null && b.Leisure == null && !a.Stats.Bonds.ContainsKey(b.Id), "urgent hunger interrupts both before reward");
        interrupted.Audit();

        var walk = Lab(data);
        var walker = Local(walk, new(22,17));
        walk.Command("template garden 18 10");
        walk.Elapsed = 60;
        var start = walker.Position;
        walk.Tick(.1f);
        Check(walker.Leisure?.Kind == LeisureKind.Walk, "walking without reachable chair/partner");
        TickUntil(walk, () => walker.Leisure == null, 25, "walk completes");
        Check(Vector2.Distance(start, walker.Position) > .5f && walker.Mind.LastBreak == 0, "walking is actual movement");
        // Even a completely undeveloped settlement gets a walking break.
        var meadow = Lab(data);
        var alone = Local(meadow, new(22,17));
        meadow.Elapsed = 60; meadow.Tick(.1f);
        Check(alone.Leisure?.Kind == LeisureKind.Walk, "empty meadow fallback");

        var work = Lab(data);
        work.Command("place chest 24 16");
        Cell tree = new(20,17);
        work.Objects[tree] = "tree"; work.RebuildRooms(); work.Gathering.Add(tree);
        var worker = Local(work, new(22,17));
        work.Elapsed = 60;
        work.Tick(.1f);
        Check(worker.Leisure?.Kind == LeisureKind.Walk && work.Objects.ContainsKey(tree), "scheduled break is not merely idle time");
        TickUntil(work, () => worker.Leisure == null, 25, "work break completes");
        TickUntil(work, () => work.Stock("wood") > 0, 30, "work resumes after break");
        work.Elapsed = 132; // evening break, 18:33
        work.Tick(.1f);
        Check(worker.Leisure != null, "second daily break");
        TickUntil(work, () => worker.Leisure == null, 25, "second break completes");
        Check(worker.Mind.LastBreak == 1, "two distinct daily windows");

        var delayed = Lab(data);
        delayed.Command("place chest 24 16");
        delayed.Objects[tree] = "tree"; delayed.RebuildRooms(); delayed.Gathering.Add(tree);
        var busy = Local(delayed, new(22,17));
        delayed.Elapsed = 40;
        delayed.Tick(.1f);
        Check(busy.Job != null, "long job starts before break");
        busy.Delay = 100;
        delayed.Elapsed = 80;
        delayed.Tick(.1f);
        Check(busy.Leisure != null && busy.Job == null && delayed.At(tree) == "tree" && busy.Bag.Items.Count == 0,
            "overdue break safely releases an unfinished empty-handed job");
        delayed.Audit();

        var night = Lab(data);
        night.Command("template bedroom 19 10");
        var sleeper = Local(night, new(21,14));
        Check(night.AssignBedroom(sleeper, new(20,11)), "fixed bedroom");
        sleeper.Fatigue = 35; night.Elapsed = 180; // 22:24
        night.Tick(.1f);
        TickUntil(night, () => night.Uses.TryGetValue(sleeper, out var u) && u.Action.Name == "Sleep", 12, "goes to assigned bed at night without emergency fatigue");
        Check(night.Uses[sleeper].Site == sleeper.Bed && night.Uses[sleeper].Action.Duration >= 40, "substantial nighttime sleep");
        TickUntil(night, () => sleeper.Mind.LastNight == 0, 55, "night sleep completes");
        Check(sleeper.Fatigue < 1 && sleeper.Bed == new Cell(20,11), "night sleep restores fatigue and retains assigned bed");
        var nightCopy = World.Load(data, night.Save()); nightCopy.Tick(.1f);
        Check(nightCopy.Residents[0].Mind.LastNight == 0, "night marker persists");
        Console.WriteLine("PASS daily breaks, sociability, mutual timed conversations, seat locks, walking, urgent interruption, work and night sleep");
    }
}
