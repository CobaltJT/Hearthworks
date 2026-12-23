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
    public const float MealThreshold = 85, UrgentHunger = 90;
    public bool Urgent => Hunger >= UrgentHunger || Fatigue >= 85;
    public float Efficiency => Hunger >= UrgentHunger || Fatigue >= 85 ? .45f : 1;
}

public partial class World
{
    public int Food => Foods.Sum(Stock);
    void AdvanceHunger(Actor actor, float dt) =>
        actor.Hunger = Math.Min(100, actor.Hunger + dt * 100f / Data.Rules.DaySeconds * Data.Races[actor.Stats.Race]);
    bool PersonalTime(Worker w, float dt)
    {
        AdvanceHunger(w, dt);
        w.Fatigue = Math.Min(100, w.Fatigue + dt * 81f / Data.Rules.DaySeconds / (1 + .08f * (w.Stats.Endurance - 1)));
        AdjustComfort(w, dt);
        w.CheckNeeds -= dt;
        if (w.Intent != null) return true;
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
        if (w.Hunger >= (urgent ? Worker.UrgentHunger : Worker.MealThreshold))
        {
            foreach (var food in Foods)
                if (w.Effects[food] > 0)
                {
                    if (w.Step != Step.Idle) { Log?.Add(Elapsed, "cancelled", w, "urgent need"); Release(w); }
                    if (UseEffects(w, food)) { Choose(w, "Eat", "Personal food reserve"); return true; }
                }
        }
        if (w.Hunger >= (urgent ? Worker.UrgentHunger : Worker.MealThreshold))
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
        if (!urgent && w.Personal == null && Independent)
        {
            if (w.Stats.Clothing < 35 && UseEffects(w, "shirt") || w.Stats.Household < 35 && UseEffects(w, "soap"))
            {
                Choose(w, "Household supplies", "Use personal goods"); return true;
            }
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
            if (Policy.Facilities && w.Personal == null && Elapsed - w.Stats.LastRest > 60)
                foreach (var c in Green.Keys.SelectMany(tile => tile.Neighbors()))
                    if (At(c) is "seat" or "chair" && Access(w, c) && Available(c)) { w.Personal = c; w.Activity = "Sit"; break; }
            if (Policy.Facilities && w.Personal == null && Elapsed - w.Stats.LastRest > 60)
                foreach (var room in Rooms.Where(r => r.Roles.Contains("Common room") || r.Roles.Contains("Dining room")))
                    foreach (var (site, id) in room.Contents)
                        if (id is "chair" or "seat" && Available(site)) { w.Personal = site; w.Activity = "Sit"; break; }
        }
        if (urgent && w.Personal == null && Independent && w.Hunger >= Worker.UrgentHunger && Elapsed >= w.Mind.FailedUntil && Shops.Count > 0)
        {
            var options = new System.Collections.Generic.List<Option>();
            Opportunities(w, options);
            var meal = options.Where(option => option.Outcome == "Eat").MaxBy(option => option.Score);
            if (meal != null)
            {
                if (w.Step != Step.Idle) { Log?.Add(Elapsed, "cancelled", w, "urgent need"); Release(w); }
                StartIntent(w, meal);
                Choose(w, "Eat", "Urgent market purchase");
                return true;
            }
        }
        if (w.Personal == null)
        {
            w.CheckNeeds = 2;
            if (urgent) w.Failure = "Food or bed unavailable";
            return false;
        }
        if (w.Step != Step.Idle) { Log?.Add(Elapsed, "cancelled", w, "urgent need"); Release(w); }
        w.Reason = urgent ? "Urgent need" : "Rest between jobs";
        Choose(w, w.Activity, w.Reason);
        return true;
    }
}
