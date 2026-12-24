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
        using var sample = Metrics.Markets.Measure();
        var tool = Data.Society.Careers[w.Mind.Profession].Tool;
        if (Shops.Count == 0) return;
        bool hungry = w.Hunger >= Worker.MealThreshold;
        bool freeMeal = hungry && Chests.Keys.Take(16).Any(c => Foods.Any(id => Allowed(w, c, id)) && Route(Cell.At(w.Position), c) != null);
        foreach (var (site, stall) in Shops.Take(12))
        {
            float trip = Vector2.Distance(w.Position, site.Center);
            if (trip > TravelLimit || Locked.Contains(site) || w.Mind.BlockedSite == site && Elapsed < w.Mind.SkipUntil) continue;
            foreach (var (item, price) in stall.Prices.Take(20))
            {
                bool food = hungry && !freeMeal && Foods.Contains(item);
                bool gear = item == tool && Data.Gear.TryGetValue(item, out var g) && !w.Stats.Equipped.ContainsKey(g.Slot);
                bool home = item == "shirt" && w.Stats.Clothing < 35 || item == "soap" && w.Stats.Household < 35;
                if (!food && !gear && !home) continue;
                if (Wallet(w).Balance < price || Chests[site][item] == 0 || w.Effects.Free < 1)
                {
                    w.Mind.LastFailure = Wallet(w).Balance < price ? "Cannot afford " + item : w.Effects.Free < 1 ? "Effects full" : "Sold out " + item;
                    stall.Missed++;
                    continue;
                }
                float utility = food ? w.Hunger + 24 : gear ? 50 + 2 * w.Mind.Ambition : 56;
                choices.Add(new(food ? "Eat" : gear ? "Improve tools" : "Household supplies",
                    utility - trip * .5f - price * .25f, $"{item} for {price}, {trip:0} tiles", site, item));
            }
            foreach (var (id, price) in stall.Requests.Take(12))
                if (w.Effects[id] > 0 && AvailableFunds >= price && RoomFor(site, id) > 0)
                    choices.Add(new("Earn money", 45 + w.Mind.Ambition + price - trip, "Sell spare " + id, site, id));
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
        if (plan.Phase == "Travel") { plan.Phase = option.Outcome == "Earn money" ? "Sell" : "Buy"; return; }
        string item = option.Item;
        bool buy = plan.Phase == "Buy";
        if (!Trade(w, site, item, buy)) { EndIntent(w, TradeError); return; }
        EndIntent(w);
        if (buy) UseEffects(w, item);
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
