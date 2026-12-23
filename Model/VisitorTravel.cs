using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public enum VisitPhase { Walking, ToInn, Resting, Leaving, Eating }
public record InnStop(Cell Seat, Cell Approach, int Room, Cell? Chest = null);
public record VisitorTour(Cell Entry, Cell? Target, InnStop? Inn, VisitPhase Phase, float ResumeAt = 0, string? Food = null);

public partial class Worker
{
    internal VisitorTour? Tour;
    public VisitPhase VisitActivity => Tour?.Phase ?? VisitPhase.Walking;
    public Cell? VisitSeat => Tour?.Phase is VisitPhase.Eating or VisitPhase.Resting ? Tour.Inn?.Seat : null;
}

public partial class World
{
    // Dimensionless progress lets construction affect the next visit immediately,
    // without replacing a countdown or giving the first arrival special treatment.
    double visitProgress;
    int visitRoll;
    float visitThreshold;
    float VisitThreshold() => visitThreshold > 0 ? visitThreshold :
        visitThreshold = .8f + new Random(unchecked((Seed ?? 11) * 317 + visitRoll * 7919)).NextSingle() * .4f;

    static readonly Cell[] Border = Enumerable.Range(0, Width).SelectMany(x => new[] { new Cell(x, 0), new Cell(x, Height - 1) })
        .Concat(Enumerable.Range(1, Height - 2).SelectMany(y => new[] { new Cell(0, y), new Cell(Width - 1, y) })).ToArray();
    static readonly Cell MapCenter = new(Width / 2, Height / 2);
    InnStop[] innStops = Array.Empty<InnStop>();
    public int PublicInns { get; private set; }

    bool SharedInnSeat(Room r, Cell seat) => r.Inn && Shared(seat) &&
        r.Contents.GetValueOrDefault(seat) == "chair" &&
        seat.Neighbors().Any(n => r.Contents.GetValueOrDefault(n) == "counter" && Shared(n)) &&
        r.Contents.Any(o => o.Value == "barrel" && Shared(o.Key));

    string? InnFood(Cell chest) => Shared(chest) && Chests.TryGetValue(chest, out var storage)
        ? new[] { "meal", "bread", "greens", "berry" }.FirstOrDefault(f => storage[f] > 0) : null;

    void ReviewInns()
    {
        var rooms = Rooms.Where(r => r.Inn).ToArray();
        if (!Policy.Facilities || rooms.Length == 0)
        {
            innStops = Array.Empty<InnStop>(); PublicInns = 0; return;
        }
        var reachable = Border.Select(Component).Where(g => g != 0).ToHashSet();
        innStops = (from r in rooms
                    from o in r.Contents
                    where SharedInnSeat(r, o.Key)
                    from c in o.Key.Neighbors()
                    where r.Cells.Contains(c) && reachable.Contains(Component(c))
                    from chest in r.Contents.Where(p => p.Value == "chest").Select(p => p.Key)
                    where InnFood(chest) != null && chest.Neighbors().Any(n => r.Cells.Contains(n) && Component(n) == Component(c))
                    orderby r.Id, o.Key.Y, o.Key.X, c.Y, c.X, chest.Y, chest.X
                    select new InnStop(o.Key, c, r.Id, chest)).ToArray();
        PublicInns = innStops.Select(s => s.Room).Distinct().Count();
    }

    bool ValidInnSeat(InnStop stop) => Policy.Facilities && Rooms.Any(r =>
        r.Id == stop.Room && SharedInnSeat(r, stop.Seat) && r.Cells.Contains(stop.Approach));

    bool StartInnUse(Worker w, VisitorTour tour)
    {
        if (tour.Inn is not InnStop stop || !ValidInnSeat(stop) || Locked.Contains(stop.Seat)) return false;
        bool eating = tour.Phase == VisitPhase.Eating;
        bool Available() => ValidInnSeat(stop) && (!eating ||
            stop.Chest is Cell c && tour.Food is string f && Shared(c) && Chests.TryGetValue(c, out var chest) && chest[f] > 0);
        bool Finish()
        {
            if (eating)
            {
                if (!ConsumeInnMeal(w, stop.Chest!.Value, tour.Food!)) return false;
                w.Stats.LastMeal = Elapsed;
                StartPhase(w, tour with { Phase = VisitPhase.Resting, ResumeAt = Elapsed + MealSeconds, Food = null });
            }
            else
            {
                w.Stats.LastRest = Elapsed;
                LeaveArea(w);
            }
            return true;
        }
        var action = new Interaction(eating ? "Eat at inn" : "Rest at inn",
            Math.Max(0, tour.ResumeAt - Elapsed), Available, Finish);
        if (!CanUse(w, stop.Seat, action)) return false;
        Uses[w] = new(stop.Seat, action); Locked.Add(stop.Seat);
        return AdvanceUse(w, 0);
    }

    static int TileGap(Cell a, Cell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    Cell SettlementFocus() => Objects.Where(p => Data.Items.GetValueOrDefault(p.Value)?.Layer != null)
        .Select(p => p.Key).Where(c => !interiors.ContainsKey(c))
        .OrderBy(c => TileGap(c, MapCenter)).ThenBy(c => c.Y).ThenBy(c => c.X)
        .Cast<Cell?>().FirstOrDefault() ?? MapCenter;

    Cell? VisitorEntrance(Random rng)
    {
        var focus = SettlementFocus();
        var innAreas = innStops.Select(s => Component(s.Approach)).ToHashSet();
        var entries = Border.Where(Open).OrderByDescending(c => innAreas.Contains(Component(c)))
            .ThenBy(c => TileGap(c, focus)).ThenBy(c => c.Y).ThenBy(c => c.X).Take(12).ToArray();
        return entries.Length == 0 ? null : entries[rng.Next(entries.Length)];
    }

    void PlanVisit(Worker w, Cell entry, Random rng)
    {
        Cell here = Cell.At(w.Position);
        int area = Component(here);
        var stops = innStops.Where(s => Component(s.Approach) == area && !Locked.Contains(s.Seat))
            .GroupBy(s => s.Seat).Select(g => g.First()).ToArray();
        InnStop? inn = stops.Length > 0 ? stops[rng.Next(stops.Length)] : null;
        Cell focus = inn?.Approach ?? SettlementFocus();
        // One destination each trip keeps tour lengths short on winding maps.
        // Points are exterior, in the same component, and selected independently of the founder.
        var points = Enumerable.Range(1, Width - 2).SelectMany(x => Enumerable.Range(1, Height - 2).Select(y => new Cell(x, y)))
            .Where(c => TileGap(c, here) >= 5 && Component(c) == area && area != 0 && !interiors.ContainsKey(c))
            .OrderBy(c => TileGap(c, focus)).ThenBy(c => c.Y).ThenBy(c => c.X).Take(12).ToArray();
        Cell? target = points.Length > 0 ? points[rng.Next(points.Length)] : null;
        StartPhase(w, new(entry, target, inn, VisitPhase.Walking));
    }

    void StartPhase(Worker w, VisitorTour tour)
    {
        w.Tour = tour;
        w.Trail ??= new(); w.Trail.Clear();
        w.Destination = null; w.Waypoint = null; w.Retry = 0; w.Failure = "";
    }

    void LeaveArea(Worker w)
    {
        var tour = w.Tour!;
        var here = Cell.At(w.Position);
        var area = Component(here);
        var exit = Border.Where(c => area != 0 && Component(c) == area)
            .OrderBy(c => c == tour.Entry).ThenBy(c => TileGap(c, here)).ThenBy(c => c.Y).ThenBy(c => c.X)
            .Cast<Cell?>().FirstOrDefault();
        StartPhase(w, tour with { Phase = VisitPhase.Leaving, Target = exit });
    }

    void AdvanceVisit(Worker w, float dt)
    {
        if (Elapsed >= w.Stats.LeaveAt) { Depart(w); return; } // failsafe if the exit becomes blocked
        if (w.Tour == null)
        {
            // Old saves had no itinerary. Finish those visits on a normal outward route.
            w.Tour = new(Cell.At(w.Position), null, null, VisitPhase.Leaving);
            LeaveArea(w);
        }
        var tour = w.Tour!;
        if (Uses.ContainsKey(w) || (w.Retry -= dt) > 0) return;
        if (tour.Phase is VisitPhase.Eating or VisitPhase.Resting)
        {
            // Resume an interrupted or loaded timed action from its saved phase deadline.
            if (!StartInnUse(w, tour)) LeaveArea(w);
            return;
        }
        var here = Cell.At(w.Position);
        int area = Component(here);
        if (tour.Target is not Cell target || area == 0 || Component(target) != area)
        {
            if (tour.Phase == VisitPhase.Leaving && tour.Target == null) { Depart(w); return; }
            LeaveArea(w);
            return;
        }
        if (!Arrived(w, target, dt, exact: true, speed: WalkSpeed)) return;
        switch (tour.Phase)
        {
            case VisitPhase.Walking:
                if (tour.Inn is InnStop inn && innStops.Contains(inn))
                    StartPhase(w, tour with { Phase = VisitPhase.ToInn, Target = inn.Approach });
                else LeaveArea(w);
                break;
            case VisitPhase.ToInn:
                if (tour.Inn is InnStop stop && stop.Chest is Cell chest && InnFood(chest) is string food && ValidInnSeat(stop))
                {
                    var meal = tour with { Phase = VisitPhase.Eating, ResumeAt = Elapsed + MealSeconds, Food = food };
                    StartPhase(w, meal);
                    if (StartInnUse(w, meal)) Log?.Add(Elapsed, "innStop", w, w.Stats.Faction);
                    else LeaveArea(w);
                }
                else LeaveArea(w);
                break;
            case VisitPhase.Leaving:
                Depart(w);
                break;
        }
    }
}
