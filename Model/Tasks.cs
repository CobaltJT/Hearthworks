using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public enum Step { Idle, Gather, Collect, Craft, Deliver, Pickup, Build, Farm }

public partial class Worker
{
    public Step Step;
    public Cell Target, Store;
    public Cell? Waypoint;
    internal Stack<Cell>? Trail;
    internal Cell? Destination;
    public Job? Job;
    public int[] Priorities = { 2, 2, 2, 2, 2 };
    public Craft? Action;
    public float Retry, Delay, Score;
    public int Priority(Role role) => (int)role < Priorities.Length ? Priorities[(int)role] : 0;
}

public partial class World
{
    public HashSet<Cell> Gathering = new();
    public const float WalkSpeed = 1.8f, RunSpeed = 3.6f;

    // Route to an adjacent interaction tile, or to an exact walkable destination.
    public Cell? Route(Cell from, Cell target, Stack<Cell>? trail = null, bool exact = false)
    {
        using var sample = Metrics.Navigate.Measure();
        var approaches = exact ? null : ApproachTiles(target).ToHashSet();
        var queue = new Queue<Cell>();
        var previous = new Dictionary<Cell, Cell> { { from, from } };
        queue.Enqueue(from);
        Cell FirstStep(Cell c)
        {
            if (c == from) return from;
            while (previous[c] != from)
            {
                trail?.Push(c);
                c = previous[c];
            }
            return c;
        }
        while (queue.TryDequeue(out var c))
        {
            if (exact ? c == target : approaches!.Contains(c) && Open(c)) return FirstStep(c);
            foreach (var n in c.Neighbors())
            {
                if (Open(n) && previous.TryAdd(n, c)) queue.Enqueue(n);
            }
        }
        return null;
    }

    bool Arrived(Worker w, Cell goal, float dt, bool exact = false, float speed = WalkSpeed)
    {
        var here = Cell.At(w.Position);
        if (w.Waypoint == null && Vector2.DistanceSquared(w.Position, here.Center) > .0001f)
            w.Waypoint = here;
        if (w.Waypoint == null)
        {
            if (w.Destination != goal) w.Trail?.Clear();
            w.Destination = goal;
            var next = w.Trail != null && w.Trail.TryPop(out var pointOnPath) ? pointOnPath : Route(here, goal, w.Trail, exact);
            if (next == null) { Fail(w, "Route blocked"); return false; }
            if (next == here) return true;
            w.Waypoint = next;
        }
        var point = w.Waypoint.Value;
        if (!Open(point)) { w.Trail?.Clear(); Fail(w, "Route blocked"); return false; }
        var delta = point.Center - w.Position;
        float stride = dt * speed;
        if (delta.Length() <= stride)
        {
            w.Position = point.Center;
            w.Waypoint = null;
        }
        else Move(w, Vector2.Normalize(delta) * stride);
        return false;
    }

    public float Elapsed, BusySeconds, PopulationSeconds;
    public int Produced;
    void Release(Worker w)
    {
        ReleaseSite(w.Target);
        ReleaseSite(w.Store);
        w.Job = null;
        w.Step = Step.Idle;
        w.Action = null;
        w.Waypoint = null;
        w.Retry = .12f;
    }

    void Fail(Worker w, string reason)
    {
        Log?.Add(Elapsed, "failure", w, reason);
        if (w.Leisure != null) { FinishLeisure(w, false, reason); return; }
        if (w.Intent != null) { EndIntent(w, reason); return; }
        if (w.Step != Step.Idle) Release(w);
        else { w.Personal = null; w.ScheduledNight = null; w.Waypoint = null; w.CheckNeeds = 1; }
        w.Failure = reason; w.Retry = .5f;
    }

    void Assign(Worker w)
    {
        var here = Cell.At(w.Position);
        using var sample = Metrics.Assign.Measure();
        bool cargo = w.Bag.Items.Count > 0;
        var candidates = cargo ? w.Bag.Items.SelectMany(p => ToStorage(here, p.Key, p.Value, Step.Deliver)) : Jobs();
        float Score(Job j) => w.Priority(j.Role) * 50 + (j.Role == w.Stats.Favorite ? 9 : 0) + Speed(w, j.Role) * 10 + ProfessionalFit(w, j) + j.Bonus -
            Vector2.Distance(w.Position, j.From.Center) - Vector2.Distance(j.From.Center, j.To.Center);
        w.Reason = "Idle"; w.Failure = ""; w.Score = 0;
        foreach (var j in candidates.Where(j => !SiteLocked(j.To) && (cargo || (!SiteLocked(j.From) && w.Priority(j.Role) > 0))).OrderByDescending(Score))
        {
            if ((Chests.ContainsKey(j.From) && !cargo && !Shared(j.From)) ||
                (j.Kind == Step.Craft && !Access(w, j.From))) continue;
            if (!cargo && (Vector2.Distance(w.Position, j.From.Center) + Vector2.Distance(j.From.Center, j.To.Center) > TravelLimit))
            { w.Failure = "Trip exceeds distance limit"; continue; }
            if (SiteLocked(j.To) || (!cargo && SiteLocked(j.From))) continue;
            if (Route(here, j.To) == null || (!cargo && Route(here, j.From) == null))
            { Log?.Add(Elapsed, "navigationFailure", w, j.Item); w.Failure = "No route to " + j.Item; continue; }
            var resource = j.Kind == Step.Gather ? Data.Resources[At(j.From)!] : null;
            if (resource?.Tool is string tool && !w.Stats.Equipped.ContainsValue(tool)) { w.Failure = "Equip " + tool; continue; }
            w.Score = Score(j); Log?.Add(Elapsed, "decision", w, $"{j.Kind} {j.Item} score {w.Score:F1}");
            w.Delay = resource?.Seconds ?? (j.Kind == Step.Build ? BuildSeconds(j.Item) : j.Kind == Step.Farm ? .5f : 0);
            w.Job = j;
            w.Target = cargo ? j.To : j.From;
            w.Store = j.To;
            ReserveSite(w.Store);
            ReserveSite(w.Target);
            w.Step = j.Kind;
            w.Reason = cargo ? "Return cargo" : j.Role + " priority " + w.Priority(j.Role);
            Choose(w, w.Mind.Workplace != null ? "Work at post" : "Practice " + j.Role, w.Reason);
            w.Failure = "";
            if (j.Recipe != null && j.Kind == Step.Craft) w.Action = new(j.Recipe, j.From, Stations[j.From]);
            return;
        }
        if (cargo) w.Failure = "No storage for cargo";
    }

    partial void RunTasks(float dt)
    {
        Elapsed += dt;
        PopulationSeconds += dt * Residents.Count;
        int ordinal = 0;
        foreach (var w in Residents)
        {
            Initialize(w, ordinal++);
            if (w.Leisure != null && (w.Urgent || !Independent)) FinishLeisure(w, false, "Urgent need or managed mode");
            if (w.ScheduledNight != null && w.Hunger >= Worker.UrgentHunger)
            {
                if (Uses.TryGetValue(w, out var sleeping) && sleeping.Action.Name == "Sleep") Cancel(w);
                if (w.Activity == "Sleep") w.Personal = null;
                w.ScheduledNight = null; ResetTravel(w);
            }
            if (w.Leisure != null)
            {
                PersonalTime(w, dt);
                if (w.Leisure != null) RunLeisure(w, dt);
                continue;
            }
            if (w.Intent != null && (!Independent || w.Urgent && w.Intent.Choice.Outcome != "Eat" || w.Intent.Choice.Partner != null && !Policy.Facilities)) EndIntent(w, "Interrupted");
            if (w.Intent != null)
            {
                PersonalTime(w, dt);
                if (w.Intent != null) RunIntent(w, dt);
                continue;
            }
            if (PersonalTime(w, dt)) continue;
            if (TryRoutine(w)) continue;
            if (w.Step == Step.Idle)
            {
                if (Log != null) Log.IdleSeconds += dt;
                if ((w.Retry -= dt) <= 0)
                {
                    if (Decide(w)) continue;
                    Assign(w);
                    if (w.Step == Step.Idle) Seek(w, false);
                    w.Retry = .45f;
                }
                continue;
            }
            BusySeconds += dt;
            var j = w.Job!;
            var goal = w.Step == Step.Deliver ? j.To : j.From;
            if (!Arrived(w, goal, dt * w.Efficiency * Speed(w, Role.Haul))) continue;
            if (w.Delay > 0)
            {
                float rate = w.Step == Step.Gather ? GatherSpeed(w, j.Item) : Speed(w, j.Role);
                w.Delay -= dt * rate * w.Efficiency;
                if (w.Delay > 0) continue;
            }
            switch (w.Step)
            {
                case Step.Farm: if (Tend(w, j.From)) { Pay(w); Release(w); } else Fail(w, "Farm changed"); break;
                case Step.Gather:
                    if (Gather(w, j.From)) w.Step = Step.Deliver;
                    else Fail(w, "Harvest failed");
                    break;
                case Step.Collect:
                case Step.Pickup:
                    var source = w.Step == Step.Collect ? Chests[j.From] : Stations[j.From].Output;
                    if (source.Transfer(w.Bag, j.Item, j.Count)) w.Step = Step.Deliver;
                    else Fail(w, "Pickup failed");
                    break;
                case Step.Deliver:
                    Inventory destination = j.Blueprint ? Plans[j.To].Materials : Chests.TryGetValue(j.To, out var chest) ? chest :
                        Fields.TryGetValue(j.To, out var plot) ? plot.Supply : Stations[j.To].Input;
                    if (w.Bag.Transfer(destination, j.Item, j.Count)) { Train(w, Role.Haul); Pay(w); Release(w); }
                    else Fail(w, "Delivery blocked");
                    break;
                case Step.Craft:
                    if (!w.Action!.Valid(this, w)) { Fail(w, "Missing input"); break; }
                    if (!w.Action.Advance(this, w, dt * w.Efficiency * Rate(j.From))) break;
                    Pay(w);
                    Produced += j.Recipe!.Output.Values.Sum();
                    if (Orders.TryGetValue(j.From, out var order) && order.Recipe == j.Recipe && !order.Maintain)
                    {
                        order.Remaining -= j.Recipe.Output[j.Item];
                        if (order.Remaining <= 0) { Orders.Remove(j.From); Log?.Add(Elapsed, "completedOrder", w, j.Item); }
                    }
                    Release(w);
                    break;
                case Step.Build:
                    ReleaseSite(j.From);
                    if (Complete(w, j.From)) Pay(w); else w.Failure = "Occupied construction site";
                    Release(w);
                    break;
            }
        }
    }
}
