using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Gear(string Slot, float Bonus);
public record Rules(float DaySeconds, float Practice, int AttributeMax);
public class Profile
{
    public string Race = "Human", Origin = "Free Marches", Faction = "Free Marches", Existence = "Living", Interest = "Laborer";
    public float LeaveAt, RetryInvite, Culture = 50, UnhappySince = -1;
    public string Concern = "";
    public Mind Mind = new();
    public Dictionary<Guid, Bond> Bonds = new();
    public int Strength = 1, Dexterity = 1, Endurance = 1;
    public float[] Skills = new float[5];
    public Role? Favorite;
    public Dictionary<string, string> Equipped = new();
    public float Comfort = 50, Clothing = 100, Household = 100;
    public float LastRest, LastMeal;
    public string Name = "Founder";
}

public partial class World
{
    public HashSet<Cell> Unclaimed = new();
    public void Train(Actor a, Role role) => a.Stats.Skills[(int)role] = Math.Min(10, a.Stats.Skills[(int)role] + Data.Rules.Practice);
    public float Bonus(Actor a, string slot) => a.Stats.Equipped.TryGetValue(slot, out var id) ? Data.Gear[id].Bonus : 0;
    public float Speed(Actor a, Role role)
    {
        var s = a.Stats;
        float skill = s.Skills[(int)role] * .04f;
        float attribute = ((role is Role.Haul or Role.Gather ? s.Strength : s.Dexterity) - 1) * .04f;
        return 1 + skill + attribute + (s.Comfort - 50) * .002f + Bonus(a, "clothing") + (role == Role.Build ? Bonus(a, "building") : 0);
    }
    public bool Equip(Actor actor, string id) => Equip(actor, actor, id);
    public bool Equip(Actor actor, Actor a, string id)
    {
        if (!IsControlled(actor) || !Data.Gear.TryGetValue(id, out var gear) || (a != actor && (a is not Worker w || !Residents.Contains(w) || w.Step != Step.Idle || !actor.Near(Cell.At(w.Position))))) return false;
        var slots = a.Stats.Equipped;
        var old = slots.GetValueOrDefault(gear.Slot);
        if (old == id)
        {
            int reduce = gear.Slot == "carrying" ? (int)gear.Bonus : 0;
            if (a.Bag.Free < reduce + (a == actor ? 1 : 0) || actor.Bag.Free < 1 || !actor.Bag.Add(id, 1)) return false;
            slots.Remove(gear.Slot); a.Bag.Capacity -= reduce;
            return true;
        }
        if (!actor.Bag.Remove(id, 1)) return false;
        if (old != null) actor.Bag.Add(old, 1);
        slots[gear.Slot] = id;
        if (gear.Slot == "carrying") a.Bag.Capacity += (int)gear.Bonus;
        return true;
    }
    Worker Guest(Cell spawn, int n)
    {
        var random = new Random(unchecked((Seed ?? 1) + n * 113));
        int Roll() => random.Next(1, Data.Rules.AttributeMax + 1);
        var w = new Worker(spawn.Center);
        w.Stats = new()
        {
            Name = new[] { "Ada", "Finn", "Ivo", "Luz", "Noa", "Rue" }[n % 6] + " " + (n + 1),
            Strength = Roll(),
            Dexterity = Roll(),
            Endurance = Roll(),
            Favorite = (Role)(n % 5)
        };
        w.Stats.Skills[n % 5] = 1 + random.Next(3);
        return w;
    }
}
