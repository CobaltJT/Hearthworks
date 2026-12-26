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

}
