using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public enum LeisureKind { Conversation, Sit, Walk }

// Transient, like a work task: a saved game restores the resident's routine
// markers, not an interrupted interaction or a reservation.
public sealed class Leisure(Worker leader, LeisureKind kind, Cell target, float duration, float deadline, Worker? partner = null)
{
    public Worker Leader { get; } = leader;
    public LeisureKind Kind { get; } = kind;
    public Cell Target = target;
    public Worker? Partner { get; } = partner;
    public float Duration = duration, Deadline = deadline, Left = duration;
    public bool Arrived;
    public int? LeaderBreak, PartnerBreak;
    public string Label => Kind switch { LeisureKind.Conversation => "Talking", LeisureKind.Sit => "Relaxing", _ => "Walking" };
}
public partial class Worker
{
    public Leisure? Leisure;
    internal int? ScheduledNight;
    internal float RoutineRetry;
    public Cell? LeisureSeat => Leisure is { Kind: LeisureKind.Sit, Arrived: true } rest ? rest.Target : null;
}

public partial class World
{
    // Time windows on the simulation clock, staggered by existing character
    // traits. Finishing a delivery takes precedence over a nonurgent break.
    float ClockHours => 8 + Elapsed * 24 / Data.Rules.DaySeconds;
    float Bedtime(Worker w) => 21.3f + .3f * Math.Clamp(w.Mind.Ambition, 1, 5);
    int? NightDue(Worker w)
    {
        if (!Independent || w.Bed == null) return null;
        float start = Bedtime(w);
        int night = (int)MathF.Floor((ClockHours - start) / 24);
        float offset = ClockHours - (start + night * 24);
        return offset < 7 && night != w.Mind.LastNight ? night : null;
    }
    int? BreakDue(Worker w)
    {
        int day = (int)MathF.Floor(ClockHours / 24);
        float hour = ClockHours - day * 24;
        float shift = .24f * Math.Clamp(w.Mind.Ambition, 1, 5);
        var key = hour >= 11.5f + shift && hour < 16 ? day * 2 :
                  hour >= 17f + shift && hour < 21 ? day * 2 + 1 : -1;
        return key >= 0 && key != w.Mind.LastBreak ? key : null;
    }
    public string RoutineLabel(Worker w) =>
        Uses.TryGetValue(w, out var use) && use.Action.Name == "Sleep" ? "Sleeping" :
        w.ScheduledNight != null ? "Going to bed" :
        w.Leisure is Leisure leisure ? leisure.Label :
        !Independent ? "Managed" : NightDue(w) != null ? "Bedtime" : BreakDue(w) != null ? "Break due" : "Work / daily needs";

    void ResetTravel(Worker w)
    {
        w.Waypoint = null; w.Destination = null;
        w.Trail ??= new(); w.Trail.Clear();
    }

    bool TryRoutine(Worker w)
    {
        if (!Independent || w.Urgent || w.Leisure != null || Elapsed < w.RoutineRetry || w.Bag.Items.Count > 0) return false;
        int? night = NightDue(w);
        int? pause = BreakDue(w);
        if (night == null && pause == null) return false;
        // Give a current job time to finish. A long-running empty-handed job
        // may be postponed after twenty simulation seconds; never drop cargo.
        if (w.Step != Step.Idle)
        {
            float shift = .24f * Math.Clamp(w.Mind.Ambition, 1, 5);
            float dueAt = night is int n2 ? n2 * 24 + Bedtime(w) :
                (pause!.Value / 2) * 24 + (pause.Value % 2 == 0 ? 11.5f : 17f) + shift;
            if (w.Step == Step.Deliver || (ClockHours - dueAt) * Data.Rules.DaySeconds / 24 < 20) return false;
        }
        if (w.Hunger >= Worker.MealThreshold && Seek(w, false)) return true;
        if (night is int n && w.Bed is Cell bed && !SiteLocked(bed) && Accessible(Cell.At(w.Position), bed))
        {
            if (w.Step != Step.Idle) Release(w);
            w.Personal = bed; w.Activity = "Sleep"; w.ScheduledNight = n; ResetTravel(w);
            Choose(w, "Sleep", "Night routine");
            return true;
        }
        if (pause != null && StartLeisure(w)) return true;
        w.RoutineRetry = Elapsed + 2;
        return false;
    }

    float BreakDuration(Worker w) => 16 - Math.Clamp(w.Mind.Ambition, 1, 5);
    Cell? WalkPoint(Worker w, Cell? avoid = null)
    {
        var here = Cell.At(w.Position);
        int area = Component(here);
        if (area == 0) return null;
        float Value(Cell c)
        {
            float dist = Vector2.Distance(c.Center, w.Position);
            return (Green.ContainsKey(c) ? 18 + Green[c] * .1f : 0) + (Ground(c) == "grass" ? 2 : 0)
                - Math.Abs(dist - 5) * 2 + ((c.X * 17 + c.Y * 31 + w.Mind.Sociability * 7 + (int)Elapsed) % 13) * .1f;
        }
        var nearby = new List<Cell>();
        // Fixed local search rather than a scan of the entire world.
        for (int dx = -7; dx <= 7; dx++) for (int dy = -7; dy <= 7; dy++)
        {
            var c = new Cell(here.X + dx, here.Y + dy);
            int distance = Math.Abs(dx) + Math.Abs(dy);
            if (distance is < 2 or > 9 || !Inside(c) || c == avoid || !Open(c) || Fields.ContainsKey(c) ||
                interiors.ContainsKey(c) || Component(c) != area) continue;
            nearby.Add(c);
        }
        return nearby.OrderByDescending(Value).Cast<Cell?>().FirstOrDefault();
    }

    bool CanTalk(Worker a, Worker b)
    {
        if (a == b || b.Urgent || b.Leisure != null || b.Personal != null || b.Intent != null ||
            Uses.ContainsKey(b) || b.Bag.Items.Count > 0 || NightDue(b) != null ||
            b.Step != Step.Idle && BreakDue(b) == null || Elapsed < b.Mind.NextSocial) return false;
        var distance = Vector2.Distance(a.Position, b.Position);
        return distance <= 10 && Component(Cell.At(a.Position)) != 0 &&
            Component(Cell.At(a.Position)) == Component(Cell.At(b.Position));
    }

    bool StartLeisure(Worker w)
    {
        var here = Cell.At(w.Position);
        var options = new List<(LeisureKind Kind, Cell Site, Worker? Partner, float Score)>();
        if (Policy.Facilities)
        {
            using var social = Metrics.Social.Measure();
            if (Elapsed >= w.Mind.NextSocial)
                foreach (var b in Residents.Where(b => CanTalk(w, b)))
                {
                    float affinity = Math.Min(8, (w.Stats.Bonds.GetValueOrDefault(b.Id)?.Affinity ?? 0) * .25f);
                    options.Add((LeisureKind.Conversation, Cell.At(b.Position), b, 18 + w.Mind.Sociability * 7 + affinity - Vector2.Distance(w.Position, b.Position) * .5f));
                }
            foreach (var (c, id) in Objects)
            {
                if (id is not ("chair" or "seat") || SiteLocked(c) || !Access(w, c)) continue;
                float distance = Vector2.Distance(w.Position, c.Center);
                if (distance > 10 || !Accessible(here, c)) continue;
                interiors.TryGetValue(c, out var room);
                var resident = room == null ? null : BedroomOwner(room);
                if (resident != null && resident != w) continue;
                float preference = resident == w ? 6 : room?.Inn == true || room?.Roles.Contains("Common room") == true || Green.ContainsKey(c) ? 4 : 0;
                options.Add((LeisureKind.Sit, c, null, 42 - w.Mind.Sociability * 4 + preference - distance * .5f));
            }
        }
        if (WalkPoint(w) is Cell point)
            options.Add((LeisureKind.Walk, point, null, 31 + (w.Stats.Endurance - 1) * 2 - Math.Abs(w.Mind.Sociability - 3)));
        w.Mind.Scores.Clear();
        foreach (var option in options.OrderByDescending(o => o.Score))
        {
            string label = option.Kind switch { LeisureKind.Conversation => "Talk", LeisureKind.Sit => "Relax", _ => "Walk" };
            if (!w.Mind.Scores.ContainsKey(label)) w.Mind.Scores[label] = option.Score;
        }
        foreach (var option in options.OrderByDescending(o => o.Score))
        {
            if (option.Kind == LeisureKind.Sit && !ReserveSite(option.Site)) continue;
            if (w.Step != Step.Idle) Release(w);
            var plan = new Leisure(w, option.Kind, option.Site, BreakDuration(w), Elapsed + BreakDuration(w) + 22, option.Partner);
            plan.LeaderBreak = BreakDue(w);
            w.Leisure = plan; ResetTravel(w);
            Choose(w, plan.Label, "Scheduled break");
            if (plan.Partner is Worker other)
            {
                // Both participants stop at a safe boundary. A carried delivery
                // is never interrupted by a social invitation.
                if (other.Step != Step.Idle) Release(other);
                plan.PartnerBreak = BreakDue(other);
                other.Leisure = plan; ResetTravel(other);
                Choose(other, plan.Label, "Company of " + w.Stats.Name);
            }
            Log?.Add(Elapsed, "leisureStart", w, plan.Kind.ToString());
            return true;
        }
        return false;
    }

    void FinishLeisure(Worker w, bool complete, string reason = "")
    {
        if (w.Leisure is not Leisure plan) return;
        if (plan.Kind == LeisureKind.Sit) ReleaseSite(plan.Target);
        if (complete && plan.Partner is Worker partner) complete = Meet(plan.Leader, partner);
        void End(Worker participant)
        {
            if (participant.Leisure != plan) return;
            participant.Leisure = null; ResetTravel(participant); participant.Retry = 0;
            participant.RoutineRetry = Elapsed + (complete ? 2 : 4);
            if (complete)
            {
                if ((participant == plan.Leader ? plan.LeaderBreak : plan.PartnerBreak) is int key) participant.Mind.LastBreak = key;
                participant.Stats.LastRest = Elapsed;
                participant.Fatigue = Math.Max(0, participant.Fatigue - 4);
                participant.Mind.Note(Elapsed, "Completed " + plan.Label);
                Log?.Add(Elapsed, "leisureComplete", participant, plan.Kind.ToString());
            }
            else participant.Mind.Note(Elapsed, "Break interrupted: " + reason);
        }
        End(plan.Leader);
        if (plan.Partner is Worker other) End(other);
    }

    void RunLeisure(Worker w, float dt)
    {
        var plan = w.Leisure!;
        if (!Independent || w.Urgent || !Policy.Facilities && plan.Kind != LeisureKind.Walk ||
            Elapsed >= plan.Deadline || plan.Partner is Worker b && (!Residents.Contains(b) || b.Urgent || b.Leisure != plan))
        { FinishLeisure(w, false, "Needs, policy or route"); return; }
        if (w != plan.Leader) return;
        if (plan.Kind == LeisureKind.Walk)
        {
            plan.Left -= dt;
            if (plan.Left <= 0) { FinishLeisure(w, true); return; }
            if (!Open(plan.Target) || Component(Cell.At(w.Position)) != Component(plan.Target))
            { FinishLeisure(w, false, "Walk blocked"); return; }
            if (Arrived(w, plan.Target, dt, exact: true) && WalkPoint(w, plan.Target) is Cell next)
            { plan.Target = next; ResetTravel(w); }
            return;
        }
        if (plan.Kind == LeisureKind.Sit && (At(plan.Target) is not ("chair" or "seat") || !Access(w, plan.Target)))
        { FinishLeisure(w, false, "Seat unavailable"); return; }
        if (!plan.Arrived)
        {
            if (plan.Partner is Worker other)
            {
                if (Vector2.Distance(w.Position, other.Position) > 2.6f && !Arrived(w, Cell.At(other.Position), dt)) return;
            }
            else if (!Arrived(w, plan.Target, dt)) return;
            plan.Arrived = true;
        }
        if (plan.Partner is Worker friend && Vector2.Distance(w.Position, friend.Position) > 2.6f)
        { FinishLeisure(w, false, "Partner moved"); return; }
        if ((plan.Left -= dt) <= 0) FinishLeisure(w, true);
    }
}
