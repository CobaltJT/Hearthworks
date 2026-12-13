using System;
using System.Linq;
using System.Numerics;

namespace Hearth;

public partial class Worker
{
    public Guid Id = Guid.NewGuid();
    public string Reason = "Available", Failure = "";
    public Cell? Personal;
    public string Activity = "";
    public float CheckNeeds;
    public bool Urgent => Hunger >= 80 || Fatigue >= 85;
    public float Efficiency => Hunger >= 80 || Fatigue >= 85 ? .45f : 1;
}

public partial class World
{
    public int Food => Stock("meal") + Stock("berry");
    bool PersonalTime(Worker w, float dt)
    {
        w.Hunger = Math.Min(100, w.Hunger + dt * .65f);
        w.Fatigue = Math.Min(100, w.Fatigue + dt * .45f);
        w.CheckNeeds -= dt;
        if (Uses.ContainsKey(w)) return true;
        if (w.Personal is Cell goal)
        {
            if (!Locked.Contains(goal))
            {
                if (!Arrived(w, goal, dt)) return true;
                if (Begin(w, goal, w.Activity)) { w.Personal = null; return true; }
            }
            w.Personal = null;
            w.Waypoint = null;
            w.CheckNeeds = 1;
            w.Failure = "Need target unavailable";
        }
        if (w.CheckNeeds <= 0 && w.Urgent) return Seek(w, true);
        return false;
    }

    bool Seek(Worker w, bool urgent)
    {
        if (w.CheckNeeds > 0) return false;
        var here = Cell.At(w.Position);
        bool Available(Cell c) => (!Locked.Contains(c) || (w.Step != Step.Idle && (w.Store == c || w.Target == c))) &&
            Route(here, c) != null;
        if (w.Hunger >= (urgent ? 80 : 45))
        {
            foreach (var c in Chests.Keys.OrderBy(c => Vector2.DistanceSquared(c.Center, w.Position)))
            {
                var food = Chests[c]["meal"] > 0 ? "meal" : "berry";
                if (Chests[c][food] == 0 || !Available(c)) continue;
                w.Personal = c; w.Activity = "Eat " + food; break;
            }
        }
        if (w.Personal == null && w.Fatigue >= (urgent ? 85 : 55) && w.Bed is Cell bed && Available(bed))
        {
            w.Personal = bed; w.Activity = "Sleep";
        }
        if (w.Personal == null)
        {
            w.CheckNeeds = 2;
            if (urgent) w.Failure = "Food or bed unavailable";
            return false;
        }
        if (w.Step != Step.Idle) Release(w);
        w.Reason = urgent ? "Urgent need" : "Rest between jobs";
        return true;
    }
}
