using System.Collections.Generic;
using Hearth;
using System;
using System.Linq;

public partial class Main
{
    bool factionHistory;
    int factionHistoryPage;
    void FactionPage()
    {
        Pair(180, "Requirements", () => factionHistory = false, "Standing history", () => { factionHistory = true; factionHistoryPage = 0; }, !factionHistory, factionHistory);
        Note(240, $"Visits ~{world.Interval / world.Data.Rules.DaySeconds:0.#}d · {world.Visitors.Count} here");
        if (!Browse(world.Data.Factions.Count, "Faction")) return;
        var (key, f) = world.Data.Factions.ElementAt(index);
        TextAt(950, 335, FitLabel(key + " / " + f.Race, 311, 17), 17, Gold);
        if (factionHistory)
        {
            var history = world.Events.AsEnumerable().Reverse().Where(e => e.Faction == key).ToArray();
            int pages = Math.Max(1, (history.Length + 7) / 8);
            factionHistoryPage %= pages;
            int line = 385;
            foreach (var e in history.Skip(factionHistoryPage * 8).Take(8))
            { Note(line, $"{e.Time:0}s {e.Amount:+0;-0;0} {e.Name} · {e.Reason}"); line += 34; }
            if (history.Length == 0) Note(385, "No reputation events for this faction.");
            if (pages > 1) Row(705, $"More events   {factionHistoryPage + 1}/{pages} >", () => factionHistoryPage = (factionHistoryPage + 1) % pages);
            return;
        }
        Note(362, f.Values);
        Note(390, $"Locals {world.Residents.Count(a => a.Stats.Faction == key)}    Guests {world.Visitors.Count(a => a.Stats.Faction == key)}");
        Note(418, $"Next visitor share   {world.Probability.GetValueOrDefault(key):P1}");
        Note(446, $"Standing {world.Reputation.GetValueOrDefault(key)}   ×{world.Modifier(key):0.00}");
        Note(474, $"Appeal {world.Appeal.GetValueOrDefault(key):0.0}   /   base {f.Base}");
        int y = 505;
        foreach (var (metric, weight) in f.Weights)
        {
            var fraction = world.MetricsTown.GetValueOrDefault(metric);
            Note(y, $"{metric}   {fraction:P0}   × {weight}   = {fraction * weight:+0.0;-0.0;0}"); y += 25;
        }
        Note(670, "Needs food + bed, plus");
        Note(695, f.Minimum.Count == 0 ? "No cultural minimum" : string.Join("   ", f.Minimum.Select(p => $"{p.Key} ≥{p.Value}")));
        Note(725, "Level applies to skilled station jobs.");
    }
    void GardenPage()
    {
        Row(350, "Draw garden   /   two corners", () => { paint = "Garden"; corner = null; }, paint == "Garden");
        Note(425, $"Use {world.Data.Culture.GardenArea}+ outdoor tiles, {world.Data.Culture.GardenPlants} plants and");
        Note(450, $"{world.Data.Culture.GardenOpen} open squares. Mix species and decor.");
        if (!Browse(world.Gardens.Count, "Garden")) return;
        var area = world.Gardens[index];
        Row(480, XY(area.A) + " to " + XY(area.B), () => Locate(area.A));
        Note(550, $"Quality {world.GardenScore(area)} / 100");
        Row(600, "Remove designation", () => { world.Gardens.Remove(area); world.EvaluateTown(); });
    }
}
