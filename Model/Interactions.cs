using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Interaction(string Name, float Duration, Func<bool> Available, Func<bool> Finish,
    bool Exclusive = true, float Reach = 2.6f, Dictionary<string, int>? Tools = null,
    Dictionary<string, int>? Cost = null, Dictionary<string, int>? Yield = null, bool Portable = false);

public record Use(Cell Site, Interaction Action)
{
    public float Left = Action.Duration;
}

public partial class World
{
    public HashSet<Cell> Closed = new();
    public Dictionary<Actor, Use> Uses = new();
    public Dictionary<string, List<Func<Actor, Cell, Interaction>>> ExtraActions = new();
    public IEnumerable<Interaction> Actions(Actor a, Cell c)
    {
        c = IsControlled(a) ? ResolveSite(c) : AnchorAt(c);
        if (IsControlled(a) && Plans.TryGetValue(c, out var plan))
        {
            yield return BuildAction(a, c, plan);
            yield break;
        }
        if (!Access(a, c)) yield break;
        if (Fields.TryGetValue(c, out var field) && FarmAction(field) != "Growing")
            yield return new(FarmAction(field), 0, () => true, () => Tend(a, c));
        string? id = At(c);
        if (a.Stats.LeaveAt > 0 && (!Shared(c) || !Policy.Facilities || id is not ("chair" or "seat"))) yield break;
        if (id != null && ExtraActions.TryGetValue(id, out var extras))
            foreach (var create in extras) yield return create(a, c);
        bool Clear() => !Occupied(c);
        if (id == "door")
        {
            if (Closed.Contains(c)) yield return new("Open", 0, () => true, () => DoorState(c, false));
            else yield return new("Close", 0, Clear, () => DoorState(c, true));
        }
        if (id == "bed")
        {
            int? night = (a as Worker)?.ScheduledNight;
            yield return new("Sleep", night != null ? Math.Max(Data.SleepSeconds, Data.Rules.DaySeconds * .15f) : Data.SleepSeconds,
                () => a is not Worker w || w.Bed == c, () =>
                {
                    a.Fatigue = 0;
                    if (a is Worker sleeper && night is int key) { sleeper.Mind.LastNight = key; sleeper.ScheduledNight = null; Log?.Add(Elapsed, "routineSleep", sleeper); }
                    return true;
                });
        }
        if (id is "chair" or "seat") yield return new("Sit", 2, () => true, () => { a.Stats.LastRest = Elapsed; a.Fatigue = Math.Max(0, a.Fatigue - 5); return true; });
        if (id != null && Data.Resources.TryGetValue(id, out var resource))
            yield return new("Gather", resource.Seconds / GatherSpeed(a, resource.Item),
                () => At(c) == id && a.Bag.Free >= resource.Count &&
                    (resource.Tool is not string tool || a.Stats.Equipped.ContainsValue(tool)),
                () => Gather(a, c));
        if (Chests.TryGetValue(c, out var chest))
        {
            foreach (var id2 in Foods.Concat(new[] { "shirt", "soap" }))
                yield return new((Foods.Contains(id2) ? "Eat " : "Use ") + id2, Foods.Contains(id2) ? MealSeconds : 1, () => Allowed(a, c, id2), () => Consume(a, c, id2));
            foreach (var (item, n) in chest.Items)
                yield return new("Take " + item, 0, () => a.Bag.Free > 0 && (IsControlled(a) || Allowed(a, c, item)), () => chest.Transfer(a.Bag, item, 1), false);
            foreach (var (item, n) in a.Bag.Items)
                yield return new("Store " + item, 0, () => RoomFor(c, item) > 0, () => a.Bag.Transfer(chest, item, 1), false);
        }
        foreach (var r in Data.Recipes.Where(r => r.Station != null && r.Station == id))
            yield return new("Make " + r.Product, r.Seconds / Boost(c), () => Ready(c, r) && r.CanMake(a.Bag),
                () => new Craft(r, c).Advance(this, a, float.MaxValue));
    }
    public int Eaten;
    public bool CanUse(Actor actor, Cell site, Interaction action) =>
        (action.Portable || (action.Name.StartsWith("Build ") ? May(actor, site, Permit.Modify) : Access(actor, site)) && NearSite(actor, site, action.Reach)) &&
        (action.Tools == null || actor.Bag.Has(action.Tools)) &&
        (action.Cost == null || actor.Bag.Has(action.Cost)) &&
        actor.Bag.Free + (action.Cost?.Values.Sum() ?? 0) >= (action.Yield?.Values.Sum() ?? 0) && action.Available();

    public bool Begin(Actor a, Cell c, string name)
    {
        c = name.StartsWith("Build ") ? PlanAnchorAt(c) : AnchorAt(c);
        if (!IsPresent(a) || a is Worker { Intent: not null } || a is Worker { Leisure: not null } || a is Worker { Step: not Step.Idle } || Uses.ContainsKey(a) || SiteLocked(c) || CraftFor(a) != null) return false;
        var op = Actions(a, c).FirstOrDefault(x => x.Name == name);
        if (op == null || !CanUse(a, c, op)) return false;
        Uses[a] = new(c, op);
        if (op.Exclusive) ReserveSite(c);
        return AdvanceUse(a, 0);
    }
    public const float MealSeconds = 15;
    public bool BeginEat(Actor actor, string id) => IsControlled(actor) && BeginPortableMeal(actor, actor.Bag, id);
    bool BeginPortableMeal(Actor a, Inventory inventory, string id)
    {
        if (!Foods.Contains(id) || inventory[id] < 1 || Uses.ContainsKey(a) ||
            CraftFor(a) != null || a is Worker { Intent: not null } || a is Worker { Leisure: not null } ||
            a is Worker { Step: not Step.Idle }) return false;
        var site = Cell.At(a.Position);
        var action = new Interaction("Eat " + id, MealSeconds, () => inventory[id] > 0,
            () => inventory.Remove(id, 1) && UseGood(a, id, Cell.At(a.Position)), Exclusive: false, Portable: true);
        Uses[a] = new(site, action);
        return AdvanceUse(a, 0);
    }
    public void Cancel(Actor a)
    {
        CancelCraft(a);
        if (Uses.Remove(a, out var use) && use.Action.Exclusive) ReleaseSite(use.Site);
    }
    bool AdvanceUse(Actor a, float dt)
    {
        var use = Uses[a];
        var op = use.Action;
        if (!CanUse(a, use.Site, op)) { Cancel(a); return false; }
        // Hunger slows manually controlled work, not meals, rest or ordinary usage.
        float factor = IsControlled(a) && (op.Name == "Gather" || op.Name.StartsWith("Make ") || op.Name.StartsWith("Build ")) ? a.WorkFactor : 1;
        if ((use.Left -= dt * factor) > .00001f) return true;
        Cancel(a);
        if (!op.Finish()) return false;
        if (op.Cost != null) foreach (var (id, n) in op.Cost) a.Bag.Remove(id, n);
        if (op.Yield != null) foreach (var (id, n) in op.Yield) a.Bag.Add(id, n);
        return true;
    }
}
