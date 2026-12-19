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
        var entry = Enumerable.Range(0, Width).SelectMany(x => new[] { new Cell(x, 0), new Cell(x, Height - 1) })
            .Concat(Enumerable.Range(1, Height - 2).SelectMany(y => new[] { new Cell(0, y), new Cell(Width - 1, y) }))
            .Where(Open).OrderBy(_ => rng.Next()).Cast<Cell?>().FirstOrDefault(c => Component(c!.Value) == Component(Cell.At(Player.Position)));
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
        Visitors.Add(w); Log?.Add(Elapsed, "arrival", w, s.Faction);
        Announce($"{s.Name} / {s.Faction} visiting   [V]");
        arrival = Interval * (.75f + rng.NextSingle() * .5f);
        return w;
    }
    public bool Invite(Worker w)
    {
        if (!Visitors.Contains(w) || !Player.Near(Cell.At(w.Position)) || Elapsed < w.Stats.RetryInvite || Elapsed >= w.Stats.LeaveAt) return false;
        EvaluateTown();
        var offer = Assess(w, false, true);
        w.Stats.RetryInvite = Elapsed + Data.Culture.Cooldown;
        if (!offer.Accept) { Log?.Add(Elapsed, "rejected", w, offer.Reason); Announce(offer.Reason); return false; }
        Cancel(w); w.Trail = null; w.Waypoint = null; w.Personal = null;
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
        Cancel(w);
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
            if (!developer && (w.Stats.LastRest > 0 || w.Stats.Bonds.ContainsKey(Guid.Empty))) Adjust(w.Stats.Faction, 1, "Public hospitality", w);
        }
        w.Bed = w.Mind.Workplace = null;
        Grants.RemoveAll(g => g.Holder == w.Id);
        foreach (var c in Owners.Where(p => p.Value == w.Id).Select(p => p.Key).ToArray()) Owners.Remove(c);
        Petitions.RemoveAll(p => p.Sponsor == w.Id && !p.Approved);
        foreach (var p in Petitions.Where(p => p.Sponsor == w.Id)) p.Sponsor = Guid.Empty;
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
        if (serial == 0 && arrival == 0) arrival = Data.ArrivalSeconds;
        if (AutoVisits && (arrival -= dt) <= 0)
        {
            if (Visit(NextFaction) == null) arrival = Data.Culture.MinInterval; else NextFaction = null;
            arrival = Math.Clamp(arrival, Data.Culture.MinInterval, Data.Culture.MaxInterval);
        }
        for (int i = Visitors.Count - 1; i >= 0; i--)
        {
            var guest = Visitors[i];
            if (Elapsed >= guest.Stats.LeaveAt) { Depart(guest); continue; }
            if (Uses.ContainsKey(guest) || (guest.Retry -= dt) > 0) continue;
            guest.Trail ??= new();
            if (guest.Personal == null && Green.Count > 0 && Policy.Facilities && guest.Stats.LastRest == 0)
                guest.Personal = Green.Keys.SelectMany(c => c.Neighbors()).Where(c => At(c) is "seat" or "chair" && Shared(c) && Accessible(Cell.At(guest.Position), c)).Cast<Cell?>().FirstOrDefault();
            var target = guest.Personal ?? Cell.At(Player.Position);
            if (!Arrived(guest, target, dt))
            {
                if (guest.Waypoint == null && guest.Failure != "") { guest.Retry = 1; guest.Failure = ""; }
                continue;
            }
            if (guest.Personal != null && Policy.Facilities && Shared(target)) Begin(guest, target, "Sit");
            guest.Personal = null;
            guest.Retry = 2;
        }
    }
}
