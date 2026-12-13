using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public enum Step { Idle, Gather, Collect, Craft, Deliver }

public partial class Worker
{
    public Step Step;
    public Cell Target, Store;
    public Cell? Waypoint;
    public int Space;
    public Craft? Action;
    public float Retry;
}

public partial class World
{
    public HashSet<Cell> Gathering = new();

    // Return the first step to an open tile beside the interaction target.
    public Cell? Route(Cell from, Cell target)
    {
        var queue = new Queue<Cell>();
        var first = new Dictionary<Cell, Cell> { { from, from } };
        queue.Enqueue(from);
        while (queue.TryDequeue(out var c))
        {
            foreach (var n in c.Neighbors())
            {
                if (n == target) return first[c];
                if (Open(n) && first.TryAdd(n, c == from ? n : first[c])) queue.Enqueue(n);
            }
        }
        return null;
    }

    bool Arrived(Worker w, Cell goal, float dt)
    {
        var here = Cell.At(w.Position);
        if (w.Waypoint == null)
        {
            var next = Route(here, goal);
            if (next == null) { Release(w); return false; }
            if (next == here) return true;
            w.Waypoint = next;
        }
        var point = w.Waypoint.Value;
        if (!Open(point)) { Release(w); return false; }
        var delta = point.Center - w.Position;
        float speed = dt * 3.6f;
        if (delta.Length() <= speed)
        {
            w.Position = point.Center;
            w.Waypoint = null;
        }
        else Move(w, Vector2.Normalize(delta) * speed);
        return false;
    }

    void Release(Worker w)
    {
        Locked.Remove(w.Target);
        Locked.Remove(w.Store);
        Chests[w.Store].Release(w.Space);
        w.Space = 0;
        w.Step = Step.Idle;
        w.Action = null;
        w.Waypoint = null;
        w.Retry = .35f;
    }

    // One exclusive chest and work site per trip. Hold output capacity
    // even while the worker is in transit. Cargo survives interrupted jobs.
    bool Claim(Worker w, Cell store, Cell target, int space, Step step)
    {
        if (Locked.Contains(store) || Locked.Contains(target) || Chests[store].Free < space) return false;
        var start = Cell.At(w.Position);
        if (Route(start, store) == null || (target != store && Route(start, target) == null)) return false;
        Chests[store].Hold(space);
        Locked.Add(store);
        Locked.Add(target);
        w.Store = store;
        w.Target = target;
        w.Space = space;
        w.Step = step;
        return true;
    }

    void Assign(Worker w)
    {
        if (w.Bag.Items.Count > 0)
        {
            foreach (var c in Chests.Keys)
                if (Claim(w, c, c, w.Bag.Items.Values.Sum(), Step.Deliver)) return;
            return;
        }
        FindProduction(w);
        if (w.Step != Step.Idle) return;
        Gathering.RemoveWhere(c => At(c) is not ("tree" or "rock"));
        foreach (var c in Gathering)
            foreach (var store in Chests.Keys)
                if (Claim(w, store, c, 8, Step.Gather)) return;
    }

    partial void FindProduction(Worker w);
    partial void Produce(Worker w, float dt);

    partial void RunTasks(float dt)
    {
        foreach (var w in Residents)
        {
            if (w.Step == Step.Idle)
            {
                if ((w.Retry -= dt) <= 0)
                {
                    Assign(w);
                    w.Retry = .6f;
                }
                continue;
            }
            var goal = w.Step is Step.Deliver or Step.Collect ? w.Store : w.Target;
            if (!Arrived(w, goal, dt)) continue;
            switch (w.Step)
            {
                case Step.Gather:
                    if (Gather(w, w.Target))
                    {
                        Gathering.Remove(w.Target);
                        w.Step = Step.Deliver;
                    }
                    else Release(w);
                    break;
                case Step.Deliver:
                    var chest = Chests[w.Store];
                    Release(w);
                    foreach (var (id, n) in w.Bag.Items.ToArray()) w.Bag.Transfer(chest, id, n);
                    break;
                default:
                    Produce(w, dt);
                    break;
            }
        }
    }
}
