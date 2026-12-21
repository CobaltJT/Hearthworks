using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public enum VisitPhase { Walking, ToInn, Resting, Leaving }
public record InnStop(Cell Seat, Cell Approach, int Room);
public record VisitorTour(Cell Entry, Cell? Target, InnStop? Inn, VisitPhase Phase, float ResumeAt = 0);

public partial class Worker
{
    internal VisitorTour? Tour;
    public VisitPhase VisitActivity => Tour?.Phase ?? VisitPhase.Walking;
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

    void ReviewInns()
    {
        if (!Policy.Facilities)
        {
            innStops = Array.Empty<InnStop>(); PublicInns = 0; return;
        }
        var rooms = Rooms.Where(r => !r.Bedroom && r.Roles.Contains("Dining room") &&
            r.Contents.Any(o => o.Value == "table" && Shared(o.Key))).ToArray();
        if (rooms.Length == 0)
        {
            innStops = Array.Empty<InnStop>(); PublicInns = 0; return;
        }
        var reachable = Border.Select(Component).Where(g => g != 0).ToHashSet();
        innStops = (from r in rooms
                    from o in r.Contents
                    where (o.Value is "chair" or "seat") && Shared(o.Key)
                    from c in o.Key.Neighbors()
                    where r.Cells.Contains(c) && reachable.Contains(Component(c))
                    orderby r.Id, o.Key.Y, o.Key.X, c.Y, c.X
                    select new InnStop(o.Key, c, r.Id)).ToArray();
        PublicInns = innStops.Select(s => s.Room).Distinct().Count();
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
        InnStop? inn = stops.Length > 0 && rng.NextSingle() < Data.Culture.InnStopChance ? stops[rng.Next(stops.Length)] : null;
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
        if (tour.Phase == VisitPhase.Resting)
        {
            if (Elapsed >= tour.ResumeAt)
            {
                if (tour.Inn is InnStop inn && innStops.Contains(inn)) w.Stats.LastRest = Elapsed;
                LeaveArea(w);
            }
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
        if (!Arrived(w, target, dt, exact: true, speed: 2.8f)) return;
        switch (tour.Phase)
        {
            case VisitPhase.Walking:
                if (tour.Inn is InnStop inn && innStops.Contains(inn))
                    StartPhase(w, tour with { Phase = VisitPhase.ToInn, Target = inn.Approach });
                else LeaveArea(w);
                break;
            case VisitPhase.ToInn:
                if (tour.Inn is InnStop stop && innStops.Contains(stop) && Begin(w, stop.Seat, "Sit"))
                {
                    Log?.Add(Elapsed, "innStop", w, w.Stats.Faction);
                    StartPhase(w, tour with { Phase = VisitPhase.Resting, ResumeAt = Elapsed + 7 });
                }
                else LeaveArea(w);
                break;
            case VisitPhase.Leaving:
                Depart(w);
                break;
        }
    }
}
