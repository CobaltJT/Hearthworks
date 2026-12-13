using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public class Bond
{
    public int Familiarity, Affinity, Trust;
    public float Last = -10;
}

public partial class World
{
    public bool Meet(Actor a, Actor b, string gift = "")
    {
        if (a == b || Vector2.Distance(a.Position, b.Position) > 2.6f) return false;
        Guid left = Identity(a), right = Identity(b);
        var known = a.Stats.Bonds.GetValueOrDefault(right);
        if (known != null && Elapsed - known.Last < 4) return false;
        if (gift != "" && !Personal(a).Transfer(Personal(b), gift, 1)) return false;
        void Record(Actor person, Guid other)
        {
            if (!person.Stats.Bonds.TryGetValue(other, out var link)) person.Stats.Bonds[other] = link = new();
            link.Familiarity = Math.Min(100, link.Familiarity + 4);
            link.Affinity = Math.Min(100, link.Affinity + (gift == "" ? 2 : 5));
            link.Trust = Math.Min(100, link.Trust + (gift == "" ? 1 : 3));
            link.Last = Elapsed;
            person.Stats.Mind.NextSocial = Elapsed + Data.Society.SocialInterval;
            person.Stats.Mind.Note(Elapsed, (gift == "" ? "Talk with " : "Gift " + gift + " · ") + (person == a ? b : a).Stats.Name);
        }
        Record(a, right); Record(b, left);
        return true;
    }

    void Friendship(Worker w, List<Option> options)
    {
        using var sample = Metrics.Social.Measure();
        if (!Policy.Facilities || w.Urgent || Elapsed < w.Mind.NextSocial || Residents.Count < 2) return;
        // A rotating window keeps large communities from comparing all pairs.
        int offset = (int)(Elapsed / Data.Society.Interval) % Residents.Count;
        for (int i = 0; i < Math.Min(8, Residents.Count); i++)
        {
            var other = Residents[(i + offset) % Residents.Count];
            if (w == other || other.Step != Step.Idle || other.Personal != null || other.Intent != null ||
                other.Urgent || Uses.ContainsKey(other) || Elapsed < other.Mind.NextSocial) continue;
            var bond = w.Stats.Bonds.GetValueOrDefault(other.Id);
            float distance = Vector2.Distance(w.Position, other.Position);
            if (distance > 12) continue;
            float score = 22 + w.Mind.Sociability * 5 + Math.Min(8, (bond?.Affinity ?? 0) * .25f) - distance;
            options.Add(new("Friendship", score, "Company of " + other.Stats.Name, Cell.At(other.Position), "Conversation", other.Id));
        }
    }
}
