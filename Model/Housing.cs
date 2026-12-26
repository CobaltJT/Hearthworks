using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public partial class World
{
    // Keep an interior coordinate, not the volatile room ID. A temporarily
    // open or merged room suspends the reservation rather than moving its owner.
    public Room? AssignedRoom(Worker w) => w.Mind.AssignedBedroom is Cell anchor ? interiors.GetValueOrDefault(anchor) : null;
    public Worker? BedroomOwner(Room room) => Residents.FirstOrDefault(w => w.Mind.AssignedBedroom is Cell anchor && room.Cells.Contains(anchor));

    public bool VacantBed(Cell bed, Worker? except = null) =>
        Beds.Contains(bed) && !Locked.Contains(bed) &&
        interiors.TryGetValue(bed, out var room) && BedroomOwner(room) == null &&
        !Residents.Any(w => w != except && w.Bed == bed);

    public bool AssignBedroom(Worker w, Cell site)
    {
        if (!Residents.Contains(w) || !interiors.TryGetValue(site, out var room) || !room.Bedroom ||
            Residents.Any(other => other != w && other.Mind.AssignedBedroom is Cell anchor && room.Cells.Contains(anchor))) return false;
        var bed = Beds.Where(room.Cells.Contains).Where(c => Access(w, c) && Accessible(Cell.At(w.Position), c))
            .OrderBy(c => c != AnchorAt(site)).ThenBy(c => c.Y).ThenBy(c => c.X).Select(c => (Cell?)c).FirstOrDefault();
        if (bed == null) return false;
        w.Mind.AssignedBedroom = bed; w.Mind.Stay = true;
        w.Mind.Note(Elapsed, $"Assigned bedroom {bed.Value.X},{bed.Value.Y}");
        ReconcileHousing(false);
        return true;
    }

    public bool UnassignBedroom(Worker w)
    {
        if (!Residents.Contains(w) || w.Mind.AssignedBedroom == null && !w.Mind.Stay) return false;
        w.Mind.AssignedBedroom = null; w.Mind.Stay = false;
        ReconcileHousing(false);
        return true;
    }

    void ChangeBed(Worker w, Cell? bed)
    {
        if (w.Bed == bed) return;
        // A sleeping resident must not complete a stale sleep in a different
        // room; other work and personal intentions need not be interrupted.
        if (Uses.TryGetValue(w, out var use) && use.Action.Name == "Sleep") Cancel(w);
        w.ScheduledNight = null;
        if (w.Personal != null && w.Activity == "Sleep")
        {
            w.Personal = null; w.Waypoint = null; w.Trail?.Clear(); w.Destination = null;
        }
        w.Bed = bed;
    }

    bool HousingValid(Worker w)
    {
        if (w.Bed is not Cell bed) return true;
        if (!interiors.TryGetValue(bed, out var room)) return false;
        var owner = BedroomOwner(room);
        return w.Mind.AssignedBedroom != null ? AssignedRoom(w) == room && owner == w : owner == null;
    }

    void ReconcileHousing(bool allocate)
    {
        var assigned = new Dictionary<Room, Worker>();
        foreach (var w in Residents)
        {
            // Previous releases supported a "Stay" checkbox on an auto bed.
            if (w.Mind.Stay && w.Mind.AssignedBedroom == null && w.Bed is Cell old && Beds.Contains(old))
                w.Mind.AssignedBedroom = old;
            if (AssignedRoom(w) is Room room) assigned.TryAdd(room, w);
        }
        var vacant = new HashSet<Cell>(Beds);
        foreach (var w in Residents)
        {
            if (w.Bed is not Cell bed) continue;
            bool valid = Beds.Contains(bed) && interiors.TryGetValue(bed, out var room) &&
                (w.Mind.AssignedBedroom != null ? AssignedRoom(w) == room && assigned.GetValueOrDefault(room) == w : !assigned.ContainsKey(room));
            if (!valid || !vacant.Remove(bed)) ChangeBed(w, null);
        }
        foreach (var w in Residents)
        {
            if (w.Bed != null) continue;
            if (w.Mind.AssignedBedroom != null)
            {
                if (AssignedRoom(w) is not Room room || !room.Bedroom || assigned.GetValueOrDefault(room) != w) continue;
                var bed = vacant.Where(room.Cells.Contains).Where(c => Access(w,c) && Accessible(Cell.At(w.Position),c))
                    .OrderBy(c => c != w.Mind.AssignedBedroom).ThenBy(c => c.Y).ThenBy(c => c.X).Cast<Cell?>().FirstOrDefault();
                if (bed != null) { ChangeBed(w, bed); vacant.Remove(bed.Value); }
            }
            else if (allocate)
            {
                var bed = vacant.Where(c => !assigned.ContainsKey(interiors[c]) && !Locked.Contains(c) &&
                    Access(w,c) && Accessible(Cell.At(w.Position),c)).Cast<Cell?>().FirstOrDefault();
                if (bed != null) { ChangeBed(w, bed); vacant.Remove(bed.Value); }
            }
        }
    }
}
