using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Rating(int Value, string Reasons);
public partial class World
{
    public Dictionary<Cell, Guid> Owners = new();
    public Dictionary<string, int> Reserve = new(), Consumed = new();
    public HashSet<string> Restricted = new();
    public static readonly string[] Foods = { "bread", "meal", "greens", "berry" };
    public int TravelLimit = 60;

    public Rating Evaluate(Room room)
    {
        var q = Data.Quality;
        int space = Math.Min(room.Size, 6) * q["Space"];
        int floors = Math.Min(6, room.Cells.Count(Floors.Contains)) * q["Floor"];
        int furnishings = room.Contents.Values.Distinct().Sum(id => q.GetValueOrDefault(id)) + (Furniture.TryGetValue(room, out var f) ? Math.Min(20, (f.Comfort + f.Decor) / 2) : 0);
        int crowd = Math.Max(0, room.Contents.Values.Count(id => id == "bed") - 1) * q["Crowding"];
        return new(Math.Clamp(q["Base"] + space + floors + furnishings - crowd, 0, 100),
            $"Base {q["Base"]} space +{space} floors +{floors} decor +{furnishings} crowd -{crowd}");
    }
    void AdjustComfort(Worker w, float dt)
    {
        var s = w.Stats;
        s.Clothing = Math.Max(0, s.Clothing - dt * .42f);
        s.Household = Math.Max(0, s.Household - dt * .6f);
        float housing = w.Bed is Cell b && interiors.TryGetValue(b, out var room) ? housingScores[room.Id] : 10;
        float target = housing * .55f + (100 - w.Hunger) * .2f + (s.Clothing + s.Household) * .08f +
            (s.LastMeal > 0 && Elapsed - s.LastMeal < 60 ? 6 : 0) + (s.LastRest > 0 && Elapsed - s.LastRest < 60 ? 8 : 0);
        s.Comfort += (Math.Clamp(target + (s.Culture - 50) * .2f, 0, 100) - s.Comfort) * Math.Min(1, dt * .1f);
    }

    public bool Shared(Cell c) => !Shops.ContainsKey(AnchorAt(c)) && !Unclaimed.Contains(AnchorAt(c)) && !Owners.ContainsKey(AnchorAt(c));
    public bool Access(Actor a, Cell c) => May(a, c, Permit.Use);
    public string Owner(Cell c)
    {
        c = AnchorAt(c);
        return Unclaimed.Contains(c) ? "Unclaimed" : !Owners.TryGetValue(c, out var id) ? "Shared" :
            controlledActors.FirstOrDefault(a => a.Id == id)?.Stats.Name ?? Residents.FirstOrDefault(w => w.Id == id)?.Stats.Name ?? "Private";
    }
    // Manually controlled actors can administer town assignments even when a resident has private use.
    public bool AssignOwner(Actor actor, Cell c, Guid? owner) => IsControlled(actor) && NearObject(actor, c) && ChangeTitle(AnchorAt(c), owner);
    bool ChangeTitle(Cell c, Guid? owner)
    {
        if (Shops.ContainsKey(c) || Locked.Contains(c) || (!Chests.ContainsKey(c) && !Stations.ContainsKey(c))) return false;
        if (owner != null && !controlledActors.Any(a => a.Id == owner) && !Residents.Any(w => w.Id == owner)) return false;
        CloseOffice(c); Grants.RemoveAll(g => g.Site == c);
        Unclaimed.Remove(c);
        if (owner == null) Owners.Remove(c); else Owners[c] = owner.Value;
        return true;
    }
    public bool Allowed(Actor a, Cell c, string id)
    {
        if (a.Stats.LeaveAt > 0) return false;
        if (Shops.ContainsKey(c) || !Access(a, c) || Chests[c][id] == 0) return false;
        if (IsControlled(a) && Foods.Contains(id) || !Shared(c)) return true;
        if (Restricted.Contains(id) || Stock(id) <= Reserve.GetValueOrDefault(id)) return false;
        if (!Foods.Contains(id)) return true;
        bool benefit = a is Worker w && w.Mind.Workplace is Cell office && Openings.TryGetValue(office, out var job) && job.Meals;
        return a.Hunger >= 95 || Food > Policy.Emergency && (Policy.PublicFood || benefit);
    }
    bool Consume(Actor a, Cell c, string id)
    {
        if (!Allowed(a, c, id) || !Chests[c].Remove(id, 1)) return false;
        return UseGood(a, id, c);
    }
    public bool ConsumeInnMeal(Actor a, Cell c, string id)
    {
        if (!Foods.Contains(id) || !Shared(c) || !Policy.Facilities ||
            !Chests.TryGetValue(c, out var chest) || !chest.Remove(id, 1)) return false;
        return UseGood(a, id, c);
    }
    bool UseGood(Actor a, string id, Cell c)
    {
        Log?.Add(Elapsed, "consumed", a, id);
        Consumed[id] = Consumed.GetValueOrDefault(id) + 1;
        if (id == "shirt") a.Stats.Clothing = 100;
        else if (id == "soap") a.Stats.Household = 100;
        else
        {
            a.Hunger = Math.Max(0, a.Hunger - (id switch { "bread" or "meal" => 100, "greens" => 75, _ => 65 }) - (InRoom(c, "Dining room") ? 15 : 0));
            if (id is "meal" or "bread") a.Stats.LastMeal = Elapsed;
            Eaten++;
        }
        return true;
    }
    public int Expected(string id) => Residents.Count * (Foods.Contains(id) ? Data.FoodPerResident : 1);
    public int Goal(Order o) => o.ByDemand ? o.Target + Expected(o.Recipe.Product) + Reserve.GetValueOrDefault(o.Recipe.Product) : o.Target;
}
