using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public partial class World
{
    void Opportunities(Worker w, List<Option> choices)
    {
        Friendship(w, choices);
        var tool = Data.Society.Careers[w.Mind.Profession].Tool;
        if (tool == null || !Data.Gear.TryGetValue(tool, out var gear) || w.Stats.Equipped.ContainsKey(gear.Slot) || w.Effects.Free == 0) return;
        foreach (var (site, chest) in Chests)
        {
            float trip = Vector2.Distance(w.Position, site.Center);
            if (trip <= TravelLimit && !Locked.Contains(site) && Allowed(w, site, tool))
                choices.Add(new("Improve tools", 50 + 2 * w.Mind.Ambition - trip * .5f, "Shared equipment", site, tool));
        }
    }

    void StartIntent(Worker w, Option choice)
    {
        var site = choice.Site!.Value;
        w.Intent = new(choice, Elapsed + Math.Max(12, TravelLimit * 1.5f));
        if (choice.Partner == null && !ReserveSite(site)) { Log?.Add(Elapsed, "reservationFailed", w, "counter"); w.Intent = null; return; }
        if ((choice.Partner == null || !w.Near(site)) && Route(Cell.At(w.Position), site) == null)
        {
            w.Mind.BlockedSite = site; w.Mind.SkipUntil = Elapsed + Data.Society.Retry * 2;
            EndIntent(w, "No route to " + choice.Item);
        }
    }
    void RunIntent(Worker w, float dt)
    {
        var plan = w.Intent!;
        var option = plan.Choice;
        if (Elapsed > plan.Deadline) { EndIntent(w, "Plan timed out"); return; }
        if (option.Partner is Guid id)
        {
            var partner = Residents.FirstOrDefault(r => r.Id == id);
            if (partner == null || partner.Intent != null || partner.Urgent || partner.Step != Step.Idle || partner.Personal != null || Uses.ContainsKey(partner))
            { EndIntent(w, "Partner busy"); return; }
            if (Vector2.Distance(w.Position, partner.Position) > 2.6f && !Arrived(w, Cell.At(partner.Position), dt)) return;
            EndIntent(w, Meet(w, partner) ? null : "Conversation deferred");
            return;
        }
        var site = option.Site!.Value;
        if (!Arrived(w, site, dt)) return;
        string item = option.Item;
        if (!Chests.TryGetValue(site, out var chest) || !Allowed(w, site, item) || !chest.Transfer(w.Effects, item, 1))
        { EndIntent(w, "Shared equipment unavailable"); return; }
        EndIntent(w);
        UseEffects(w, item);
    }

    public bool UseEffects(Worker w, string item)
    {
        if (w.Effects[item] < 1) return false;
        if (Data.Gear.TryGetValue(item, out var gear) && !w.Stats.Equipped.ContainsKey(gear.Slot) &&
            (item != "shirt" || w.Stats.Clothing >= 35))
        {
            w.Effects.Remove(item, 1);
            w.Stats.Equipped[gear.Slot] = item;
            if (gear.Slot == "carrying") w.Bag.Capacity += (int)gear.Bonus;
            return true;
        }
        if (Foods.Contains(item)) return BeginPortableMeal(w, w.Effects, item);
        if (item is not ("shirt" or "soap")) return false;
        w.Effects.Remove(item, 1);
        return UseGood(w, item, Cell.At(w.Position));
    }
}
