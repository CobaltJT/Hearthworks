using System.Collections.Generic;
using Hearth;
using System;
using System.Linq;

public partial class Main
{
    readonly string[] IdentityTabs = { "Visitors", "Factions", "Residents", "Gardens", "Interiors", "Tools", "Standing", "Returns", "Objects" };
    void IdentityPage()
    {
        TextAt(950, 34, $"{Controls.Hint(Controls.Visitors)}   /   SETTLEMENT IDENTITY", 17, Gold);
        for (int i = 0; i < IdentityTabs.Length; i++)
        {
            string page = IdentityTabs[i];
            Button(950 + i % 3 * 105, 55 + i / 3 * 45, 100, page, () => Manage(page), section == page);
        }
        Note(217, $"Visits ~{world.Interval / world.Data.Rules.DaySeconds:0.#}d   •   {world.Visitors.Count} here");
        var inn = world.PublicInns == 0 ? "No public inn" : $"Inns {world.PublicInns}";
        Note(240, $"{inn}   •   Food {world.Food}   •   Beds {world.Beds.Count}");
        string Site(Cell? c) => c is Cell site ? XY(site) : "none";
        switch (section)
        {
            case "Factions":
                if (!Browse(world.Data.Factions.Count, "Faction")) return;
                var (key, f) = world.Data.Factions.ElementAt(index);
                TextAt(950, 335, key + "   /   " + f.Race, 17, Gold);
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
                break;
            case "Visitors":
            case "Residents":
                bool visiting = section == "Visitors";
                var roster = visiting ? world.Visitors : world.Residents;
                if (!Browse(roster.Count, section))
                {
                    if (visiting && world.PublicInns == 0)
                    {
                        Note(395, "Inn: counter + adjacent chair, barrel,");
                        Note(419, "stocked food chest; public, no bed.");
                    }
                    return;
                }
                var w = roster[index]; var s = w.Stats;
                Row(315, s.Name + "   /   Locate " + XY(w.VisitSeat ?? Cell.At(w.Position)), () => { Locate(w.VisitSeat ?? Cell.At(w.Position)); follow = w; });
                Note(390, s.Race + "   •   " + s.Faction);
                Note(418, "Interest   " + s.Interest + "    /    " + s.Favorite);
                Note(446, "Gather / Haul / Craft / Build / Farm");
                Note(472, string.Join("     ", s.Skills.Select(n => n.ToString("0.0"))));
                var offer = world.Assess(w, !visiting);
                Note(506, $"Bed {Site(offer.Home)}   Post {Site(offer.Post)}");
                Note(534, $"Fit {offer.Score:0}/100   •   {offer.Reason}");
                Note(560, string.Join("   ", world.Data.Factions[s.Faction].Minimum.Select(p => $"{p.Key} ≥{p.Value}")));
                if (visiting)
                {
                    Note(600, w.VisitActivity switch {
                        VisitPhase.ToInn => "Walking to the inn", VisitPhase.Eating => "Eating at the inn", VisitPhase.Resting => "Resting at the inn",
                        VisitPhase.Leaving => "Leaving the area", _ => "Passing through"
                    });
                    Row(622, s.RetryInvite > world.Elapsed ? "Retry shortly" : "Invite in person", () => Action(world.Invite(LocalActor, w), LocalActor.Near(Cell.At(w.Position)) ? offer.Reason : "Walk closer"), offer.Accept);
                    Row(677, "Greet", () => Action(world.Meet(LocalActor, w)));
                }
                else
                {
                    Note(600, $"Comfort {s.Comfort:0}   Culture {s.Culture:0}");
                    Note(632, "Job   " + w.Mind.Profession);
                    if (s.UnhappySince >= 0)
                    {
                        Note(670, s.Concern);
                        Note(700, $"May leave in {world.Data.Culture.Grace - world.Elapsed + s.UnhappySince:0}s");
                    }
                }
                break;
            case "Gardens":
                Row(350, "Draw garden   /   two corners", () => { paint = "Garden"; corner = null; }, paint == "Garden");
                Note(425, $"Use {world.Data.Culture.GardenArea}+ outdoor tiles, {world.Data.Culture.GardenPlants} plants and");
                Note(450, $"{world.Data.Culture.GardenOpen} open squares. Mix species and decor.");
                if (!Browse(world.Gardens.Count, "Garden")) return;
                var area = world.Gardens[index];
                Row(480, XY(area.A) + " to " + XY(area.B), () => Locate(area.A));
                Note(550, $"Quality {world.GardenScore(area)} / 100");
                Row(600, "Remove designation", () => { world.Gardens.Remove(area); world.EvaluateTown(); });
                break;
            case "Interiors":
                if (!Browse(world.Rooms.Count, "Room")) return;
                var room = world.Rooms[index]; var info = world.Furniture[room];
                var center = room.Contents.FirstOrDefault(p => p.Value == "bed").Key;
                if (!room.Bedroom) center = room.Cells.First();
                Row(320, $"Room {room.Id}   /   {room.Size} tiles", () => Locate(center));
                Note(400, room.Label);
                Note(435, string.Join("   ", info.Materials.Select(p => p.Key + " " + p.Value)));
                Note(470, $"Total {info.Total}   /   distinct value {info.Value}");
                Note(505, $"Comfort {info.Comfort}   Decor {info.Decor}");
                var env = world.Surroundings(center);
                Note(540, $"Nature {env.Nature}   Garden {env.Garden}");
                Note(580, "Tools   " + string.Join(", ", info.Equipment));
                break;
            case "Tools":
                if (!Browse(world.Stations.Count, "Station")) return;
                var c = world.Stations.Keys.ElementAt(index);
                Row(330, NameOf(world.At(c)!) + "   " + XY(c), () => Locate(c));
                Note(410, $"Level {world.Level(c)}    ×{world.Boost(c):0.00} speed");
                Note(445, $"Vacancies {world.Slots(c)}   /   {Controls.Hint(Controls.Society)} to post jobs");
                Note(480, "Compatible tools in this room");
                int line = 520;
                foreach (var pair in world.Data.Items.Where(p => p.Value.Supports?.ContainsKey(world.At(c)!) == true))
                {
                    bool installed = world.Rooms.Any(r => r.Cells.Contains(c) && r.Contents.ContainsValue(pair.Key));
                    Note(line, $"{pair.Value.Name}   +{pair.Value.Supports![world.At(c)!]}   {(installed ? "installed" : "missing")}"); line += 30;
                }
                break;
            case "Objects":
                var items = world.Data.Items.Where(p => p.Value.Material != null).ToArray();
                if (!Browse(items.Length, "Furniture")) return;
                var obj = items[index].Value;
                Note(360, obj.Name + "   /   " + obj.Material);
                Note(395, $"Value {obj.Value}   Comfort {obj.Comfort}");
                Note(430, $"Decor {obj.Decor}   Vegetation {obj.Nature}");
                break;
            case "Standing":
                if (!Browse(world.Events.Count, "Event")) return;
                var e = world.Events[world.Events.Count - 1 - index];
                Note(370, $"{e.Faction}   {e.Amount:+0;-0;0}");
                Note(400, $"{e.Time:0}s   /   {e.Name}");
                Note(430, e.Reason);
                break;
            case "Returns":
                if (!Browse(world.LostAndFound.Items.Count, "Returned")) return;
                var stack = world.LostAndFound.Items.ElementAt(index);
                Row(340, $"Claim one   /   {stack.Value} {stack.Key}", () => Action(world.LostAndFound.Transfer(Bag, stack.Key, 1)));
                break;
        }
    }
}
