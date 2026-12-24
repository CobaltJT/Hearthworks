using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;

namespace Hearth;

[Flags]
public enum Permit { None = 0, Use = 1, Modify = 2, Transfer = 4 }
public record Grant(Cell Site, Guid Holder, Permit Rights);

public partial class World
{
    public List<Grant> Grants = new();
    public Guid Identity(Actor a) => a.Id;
    public Guid Family(Worker w) => w.Mind.Family == Guid.Empty ? w.Id : w.Mind.Family;
    public bool Join(Worker w, Worker host)
    {
        if (!Residents.Contains(w) || !Residents.Contains(host)) return false;
        w.Mind.Family = Family(host);
        return true;
    }
    public bool May(Actor a, Cell c, Permit right)
    {
        c = AnchorAt(c);
        using var sample = Metrics.Rights.Measure();
        if (Unclaimed.Contains(c)) return false;
        var actor = Identity(a);
        if (Grants.Any(g => g.Site == c && g.Holder == actor && g.Rights.HasFlag(right))) return true;
        if (!Owners.TryGetValue(c, out var owner))
            return IsControlled(a) || right == Permit.Use && (Policy.Facilities || At(c) != "chair");
        if (actor == owner) return true;
        return right == Permit.Use && a is Worker w && Residents.Any(h => h.Id == owner && Family(h) == Family(w));
    }
    public bool TransferTitle(Actor actor, Cell site, Guid? newOwner)
    {
        site = AnchorAt(site);
        if (!NearObject(actor, site) || !May(actor, site, Permit.Transfer)) return false;
        return ChangeTitle(site, newOwner);
    }
    public bool GrantTo(Actor actor, Cell c, Guid holder, Permit rights)
    {
        c = AnchorAt(c);
        if (!IsControlled(actor) || !NearObject(actor, c) || Locked.Contains(c) || !May(actor, c, Permit.Transfer) || !controlledActors.Any(a => a.Id == holder) && !Residents.Any(w => w.Id == holder)) return false;
        Grants.RemoveAll(g => g.Site == c && g.Holder == holder);
        if (rights != Permit.None) Grants.Add(new(c, holder, rights));
        return true;
    }
    public bool MoveHome(Worker w, Cell bed, bool manual)
    {
        bed = AnchorAt(bed);
        if (!Beds.Contains(bed) || Residents.Any(a => a != w && a.Bed == bed) || Locked.Contains(bed) ||
            w.Bed is Cell old && Locked.Contains(old) || Route(Cell.At(w.Position), bed) == null) return false;
        Log?.Add(Elapsed, "decision", w, $"Bed {bed.X},{bed.Y} manual={manual}");
        w.Bed = bed; w.Mind.Stay = manual; w.Mind.Note(Elapsed, $"Moved to {bed.X},{bed.Y}"); return true;
    }
    void ReviewHousing(Worker w)
    {
        if (w.Mind.Stay || Elapsed < w.Mind.NextMove) return;
        w.Mind.NextMove = Elapsed + 60;
        float Value(Cell bed)
        {
            var room = Rooms.First(r => r.Cells.Contains(bed));
            float value = housingScores[room.Id] - Vector2.Distance(bed.Center, w.Mind.Workplace?.Center ?? w.Position) * .5f;
            if (Log?.Detailed == true) Log.Add(Elapsed, "decision", w, $"Home {bed.X},{bed.Y} quality {housingScores[room.Id]} fit {value:F1}");
            return value;
        }
        var best = w.Bed is Cell current ? Value(current) + 6 : -1;
        foreach (var c in Beds.Where(c => !Residents.Any(other => other.Bed == c)).Take(12).OrderByDescending(Value))
            if (Value(c) > best && MoveHome(w, c, false)) return;
    }
}
