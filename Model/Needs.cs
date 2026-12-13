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
    public int Food => Foods.Sum(Stock);
    bool PersonalTime(Worker w, float dt)
    {
        w.Hunger = Math.Min(100, w.Hunger + dt * .65f);
        w.Fatigue = Math.Min(100, w.Fatigue + dt * .45f / (1 + .08f * (w.Stats.Endurance - 1)));
        AdjustComfort(w, dt);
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
                var food = Foods.FirstOrDefault(f => Allowed(w, c, f));
                if (food == null || !Available(c)) continue;
                w.Personal = c; w.Activity = "Eat " + food; break;
            }
        }
        if (w.Personal == null && w.Fatigue >= (urgent ? 85 : 55) && w.Bed is Cell bed && Available(bed))
        {
            w.Personal = bed; w.Activity = "Sleep";
        }
        if (!urgent && w.Personal == null)
        {
            foreach (var id in new[] { "shirt", "soap" })
            {
                if ((id == "shirt" ? w.Stats.Clothing : w.Stats.Household) > 35) continue;
                foreach (var c in Chests.Keys)
                    if (Allowed(w, c, id) && Available(c)) { w.Personal = c; w.Activity = "Use " + id; break; }
                if (w.Personal != null) break;
            }
            if (w.Personal == null && Elapsed - w.Stats.LastRest > 60)
                foreach (var room in Rooms.Where(r => r.Roles.Contains("Common room") || r.Roles.Contains("Dining room")))
                    foreach (var (site, id) in room.Contents)
                        if (id == "chair" && Available(site)) { w.Personal = site; w.Activity = "Sit"; break; }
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
