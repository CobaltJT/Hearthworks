using System;
using System.Collections.Generic;
using System.Linq;
namespace Hearth;

public partial class World
{
    public List<Worker> Visitors = new();
    public Inventory LostAndFound = new(int.MaxValue);
    int serial;
    float review;
    public string Notice = "";
    public float NoticeUntil;
    void Announce(string text)
    {
        Notice = text; NoticeUntil = Elapsed + 8;
    }

    // Draw from reachable open perimeter cells, never from a bedroom.
    internal Worker? Visit(string? forced = null)
    {
        EvaluateTown();
        var rng = new Random(unchecked((Seed ?? 11) + serial * 997));
        var entry = VisitorEntrance(rng);
        if (entry == null) return null;
        var w = Guest(entry.Value, serial++);
        var s = w.Stats;
        s.Origin = s.Faction = forced ?? Sample(rng.NextDouble());
        var profile = Data.Factions[s.Faction];
        s.Race = rng.Next(6) == 0 ? Data.Races.Keys.ElementAt(rng.Next(Data.Races.Count)) : profile.Race;
        var careers = Data.Society.Careers.Where(p => p.Value.Category == s.Favorite).ToArray();
        if (profile.Minimum.ContainsKey("level") && rng.Next(5) != 0)
            careers = Data.Society.Careers.Where(p => p.Value.Site != null).ToArray();
        if (careers.Length > 0) s.Interest = careers[rng.Next(careers.Length)].Key;
        s.LeaveAt = Elapsed + Data.Culture.Visit;
        Initialize(w, serial);
        PlanVisit(w, entry.Value, rng);
        Visitors.Add(w); Log?.Add(Elapsed, "arrival", w, s.Faction);
        Announce($"{s.Name} / {s.Faction} visiting");
        return w;
    }
    public bool Invite(Actor actor, Worker w)
    {
        if (!IsControlled(actor) || !Visitors.Contains(w) || !actor.Near(Cell.At(w.Position)) || Elapsed < w.Stats.RetryInvite || Elapsed >= w.Stats.LeaveAt) return false;
        EvaluateTown();
        var offer = Assess(w, false, true);
        w.Stats.RetryInvite = Elapsed + Data.Culture.Cooldown;
        if (!offer.Accept) { Log?.Add(Elapsed, "rejected", w, offer.Reason); Announce(offer.Reason); return false; }
        Cancel(w); w.Tour = null; w.Trail = null; w.Waypoint = null; w.Personal = null; w.Destination = null; w.Retry = 0;
        Visitors.Remove(w); Residents.Add(w); Log?.Add(Elapsed, "recruited", w, w.Stats.Faction);
        w.Bed = offer.Home; w.Mind.Workplace = offer.Post;
        w.Mind.Profession = w.Stats.Interest;
        w.Mind.ProfessionalUntil = Elapsed + Data.Society.CareerInterval * Data.Factions[w.Stats.Faction].Commitment;
        w.Stats.LeaveAt = 0; w.Stats.Culture = offer.Score;
        Adjust(w.Stats.Faction, 4, "Joined", w);
        Announce(w.Stats.Name + " joined");
        return true;
    }
    void Depart(Worker w, bool developer = false)
    {
        Cancel(w); FinishLeisure(w, false, "Departed"); w.ScheduledNight = null;
        if (w.Step != Step.Idle) Release(w);
        if (w.Intent != null) EndIntent(w);
        Log?.Add(Elapsed, developer ? "devRemove" : Residents.Contains(w) ? "departure" : "expired", w, w.Stats.Faction);
        if (Residents.Remove(w))
        {
            if (!developer) Adjust(w.Stats.Faction, -6, "Left: " + w.Stats.Concern, w);
            Announce(w.Stats.Name + " left: " + w.Stats.Concern);
        }
        else
        {
            Visitors.Remove(w);
            if (!developer && (w.Stats.LastRest > 0 || controlledActors.Any(a => w.Stats.Bonds.ContainsKey(a.Id)))) Adjust(w.Stats.Faction, 1, "Public hospitality", w);
        }
        w.Bed = w.Mind.Workplace = w.Mind.AssignedBedroom = null; w.Mind.Stay = false;
        Grants.RemoveAll(g => g.Holder == w.Id);
        foreach (var c in Owners.Where(p => p.Value == w.Id).Select(p => p.Key).ToArray()) Owners.Remove(c);
        Petitions.RemoveAll(p => p.Sponsor == w.Id && !p.Approved);
        foreach (var p in Petitions.Where(p => p.Sponsor == w.Id)) p.Sponsor = TownId;
        foreach (var bag in new[] { w.Bag, w.Effects })
            foreach (var (id, count) in bag.Items.ToArray()) bag.Transfer(LostAndFound, id, count);
        foreach (var id in w.Stats.Equipped.Values) LostAndFound.Add(id, 1);
        w.Stats.Equipped.Clear();
        // Closed personal accounts stay in the ledger, with their original balance.
    }
    public void ReviewCulture(Worker w)
    {
        var s = w.Stats;
        var opinion = Assess(w, true, true);
        if (s.Concern != (opinion.Accept ? "" : opinion.Reason)) Log?.Add(Elapsed, "culture", w, opinion.Reason);
        s.Culture = opinion.Score;
        if (opinion.Accept) { s.UnhappySince = -1; s.Concern = ""; return; }
        s.Concern = opinion.Reason;
        if (s.UnhappySince < 0)
        {
            s.UnhappySince = Elapsed;
            Announce($"{s.Name} may leave: {s.Concern}");
        }
        else if (Elapsed - s.UnhappySince >= Data.Culture.Grace) Depart(w);
    }
    void Welcome(float dt)
    {
        if (Elapsed >= review)
        {
            EvaluateTown();
            review = Elapsed + Data.Culture.Review;
            foreach (var w in Residents.ToArray()) ReviewCulture(w);
        }
        if (AutoVisits)
        {
            visitProgress += dt / Interval;
            float threshold = VisitThreshold();
            if (visitProgress >= threshold)
            {
                visitProgress -= threshold;
                visitRoll++; visitThreshold = 0;
                // A failed attempt uses its normal travel interval, not a burst of retries.
                if (Visit(NextFaction) != null) NextFaction = null;
            }
        }
        for (int i = Visitors.Count - 1; i >= 0; i--) AdvanceVisit(Visitors[i], dt);
    }
}
