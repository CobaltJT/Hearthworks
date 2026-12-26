using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public partial class World
{
    internal static readonly string[] Help ={
        "visitor faction [race]","resident faction [race]","remove actor","invite actor","move actor x y","set actor stat value","skill actor role value","home actor x y","hire actor x y","goals actor",
        "items target item delta","clear target","money actor|town delta","place id x y [rotation]","demolish x y","complete x y","template name x y [turns] [crop]",
        "order x y product target [fixed]","supply x y","finish x y","cancel x y","rep faction value","evaluate","arrivals on|off","next faction","shortage","audit"
    };
    void Interrupt(Worker w)
    {
        Cancel(w); FinishLeisure(w, false, "Interrupted"); w.ScheduledNight = null;
        if (w.Step != Step.Idle) { Log?.Add(Elapsed, "cancelled", w, w.Step.ToString()); Release(w); }
        EndIntent(w); w.Personal = null; w.Waypoint = null; w.Trail?.Clear();
        w.Retry = w.Mind.Next = w.Mind.Committed = w.Mind.ProfessionalUntil = 0;
    }
    void StopAt(Cell site)
    {
        foreach (var actor in crafts.Where(p => p.Value.Station == site).Select(p => p.Key).ToArray()) CancelCraft(actor);
        foreach (var a in Uses.Where(p => p.Value.Site == site).Select(p => p.Key).ToArray()) Cancel(a);
        foreach (var w in Residents)
            if (w.Job != null && (w.Store == site || w.Target == site) || w.Intent?.Choice.Site == site || w.Leisure is { Kind: LeisureKind.Sit } rest && rest.Target == site) Interrupt(w);
    }
    internal string Command(string command)
    {
        var args = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string A(int i) => i < args.Length ? args[i] : throw new ArgumentException("Missing argument " + i);
        int N(int i, int low = int.MinValue, int high = int.MaxValue) => int.TryParse(A(i), out int n) && n >= low && n <= high ? n : throw new ArgumentException($"Bad number {A(i)}");
        Cell Site(int i) => new(N(i, 0, Width - 1), N(i + 1, 0, Height - 1));
        string Faction() => Data.Factions.Keys.FirstOrDefault(k => k.StartsWith(A(1).Replace('_', ' '), StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException("Use Free, Verdant, Iron or Ashen");
        Worker WorkerAt(string id)
        {
            if (id.Length < 2 || id[0] is not ('v' or 'r') || !int.TryParse(id[1..], out int i)) throw new ArgumentException("Use r0 or v0");
            return (id[0] == 'v' ? Visitors : Residents).ElementAtOrDefault(i) ?? throw new ArgumentException("Unknown actor " + id);
        }
        Actor Person(string id) => id == "player" ? Founder : WorkerAt(id);
        void Need(bool condition, string error) { if (!condition) throw new ArgumentException(error); }
        Inventory Target()
        {
            var key = A(1).Split(':');
            if (key.Length == 1) { var actor = Person(key[0]); Need(actor is not Worker { Job: not null }, "Character has reserved cargo"); return actor.Bag; }
            if (key[0] == "personal" && key.Length == 2) return WorkerAt(key[1]).Effects;
            Need(key.Length == 3, "Use chest:x:y, in:x:y or out:x:y");
            Cell c = AnchorAt(new(int.Parse(key[1]), int.Parse(key[2])));
            Need(!Locked.Contains(c), "Reserved");
            return key[0] switch { "chest" => Chests[c], "in" => Stations[c].Input, "out" => Stations[c].Output, _ => throw new ArgumentException("Unknown inventory") };
        }
        void Change(Inventory bag, string id, int delta)
        {
            Need(Data.Items.TryGetValue(id, out var definition) && definition.BuildMaterials == null && delta != int.MinValue && (delta > 0 ? bag.Add(id, delta) : bag.Remove(id, -delta)), "Check item, amount and capacity");
            Log?.Add(Elapsed, "devItems", null, id, delta);
        }
        string verb = A(0);
        string usage = Help.FirstOrDefault(x => x.Split(' ')[0] == verb) ?? throw new ArgumentException("Unknown command. Try help");
        var tokens = usage.Split(' ');
        Need(args.Length >= tokens.Count(t => !t.StartsWith('[')) && args.Length <= tokens.Length, usage);
        string result = "OK " + verb;
        switch (verb)
        {
            case "visitor":
            case "resident":
                {
                    string key = Faction(), race = args.Length == 3 ? A(2) : Data.Factions[key].Race;
                    Need(Data.Races.ContainsKey(race), "Unknown race");
                    var w = verb == "visitor" ? Visit(key) ?? throw new ArgumentException("No entrance") : SpawnLocal(key, race, null);
                    w.Stats.Race = race;
                    result = w.Stats.Name + " " + w.Stats.Faction;
                    break;
                }
            case "invite":
                {
                    var w = WorkerAt(A(1)); Need(Visitors.Contains(w) && Founder.Near(Cell.At(w.Position)), "Approach a visitor");
                    Need(Elapsed >= w.Stats.RetryInvite, "Invitation on cooldown"); result = Invite(Founder, w) ? "Joined" : Notice; break;
                }
            case "remove":
                {
                    var w = WorkerAt(A(1));
                    foreach (var other in Residents.Where(r => r.Intent?.Choice.Partner == w.Id)) Interrupt(other);
                    Depart(w, true); break;
                }
            case "move":
                {
                    var actor = Person(A(1)); var c = Site(2); Need(Open(c), "Destination blocked");
                    if (actor is Worker w) Interrupt(w); else Cancel(actor);
                    actor.Position = c.Center; break;
                }
            case "home": { var w = WorkerAt(A(1)); Need(Residents.Contains(w) && MoveHome(w, Site(2), true), "Bed unavailable"); break; }
            case "hire": Hire(WorkerAt(A(1)), Site(2)); break;
            case "goals": Interrupt(WorkerAt(A(1))); break;
            case "skill":
                {
                    var a = Person(A(1)); var role = Enum.Parse<Role>(A(2), true); Need(Enum.IsDefined(role), "Bad role");
                    a.Stats.Skills[(int)role] = N(3, 0, 10); break;
                }
            case "set":
                {
                    var a = Person(A(1)); var s = a.Stats;
                    switch (A(2))
                    {
                        case "hunger": a.Hunger = N(3, 0, 100); break;
                        case "fatigue": a.Fatigue = N(3, 0, 100); break;
                        case "comfort": s.Comfort = N(3, 0, 100); break;
                        case "strength": s.Strength = N(3, 1, Data.Rules.AttributeMax); break;
                        case "dexterity": s.Dexterity = N(3, 1, Data.Rules.AttributeMax); break;
                        case "endurance": s.Endurance = N(3, 1, Data.Rules.AttributeMax); break;
                        case "sociability": s.Mind.Sociability = N(3, 1, 5); break;
                        case "ambition": s.Mind.Ambition = N(3, 1, 5); break;
                        case "interest": Need(Data.Society.Careers.ContainsKey(A(3)), "Bad career"); s.Interest = A(3); break;
                        default: throw new ArgumentException("Unknown stat");
                    }
                    break;
                }
            case "items": Change(Target(), A(2), N(3)); break;
            case "clear":
            case "shortage":
                {
                    if (verb == "shortage") foreach (var site in Chests.Keys.Where(c => Shared(c) && Foods.Any(id => Chests[c][id] > 0)).ToArray()) StopAt(site);
                    var bags = verb == "clear" ? new[] { Target() } : Chests.Where(p => Shared(p.Key)).Select(p => p.Value).ToArray();
                    foreach (var bag in bags) foreach (var p in bag.Items.ToArray()) if (verb == "clear" || Foods.Contains(p.Key)) Change(bag, p.Key, -p.Value);
                    break;
                }
            case "money":
                {
                    Need(A(1) == "town", "Only the settlement has currency");
                    Guid id = TownId; int delta = N(2, -10000000, 10000000);
                    var account = Money.Get(id);
                    Need((long)account.Balance + delta <= int.MaxValue && (id == TownId ? AvailableFunds : account.Balance) >= -delta, "Insufficient unreserved balance or overflow");
                    account.Balance += delta; Money.Issued += delta; Money.Record(new(Elapsed, id, id, delta, "Developer", "")); Log?.Add(Elapsed, "devMoney", null, "", delta); break;
                }
            case "template":
                {
                    Need(Layout.Names.Contains(A(1)), "Unknown template");
                    Stamp(Layout.Create(A(1), args.Length >= 5 ? N(4) : 0, Data), Site(2), args.Length == 6 ? A(5) : "wheat"); break;
                }
            case "place":
                {
                    var c = Site(2); string id = A(1); int rotation = args.Length >= 5 ? N(4, 0, 3) : 0;
                    var size = FootprintSize(id, rotation);
                    Need(Data.Items.TryGetValue(id, out var item) && item.Layer != null &&
                        FootprintTiles(c, size).All(tile => !Locked.Contains(tile) && PlanAt(tile) == null) && FreeSite(c, id, size), "Blocked placement");
                    Install(c, id, size, rotation); Log?.Add(Elapsed, "devPlaced", null, id); break;
                }
            case "complete":
                {
                    var c = PlanAnchorAt(Site(1)); var plan = Plans[c]; Need(!SiteLocked(c) && FreeSite(c, plan.Item, plan.Size), "Blocked blueprint");
                    foreach (var (id, count) in plan.Missing.ToArray()) Change(plan.Materials, id, count);
                    Need(Complete(new Actor(c.Center) { Id = Founder.Id }, c), "Completion failed"); break;
                }
            case "demolish":
                {
                    var c = Site(1); var pos = Founder.Position;
                    try { Founder.Position = c.Center; Need(Remove(Founder, c), "Empty/unlock site and make bag space"); }
                    finally { Founder.Position = pos; }
                    break;
                }
            case "order":
            case "finish":
            case "supply":
            case "cancel":
                {
                    var c = AnchorAt(Site(1)); var station = Stations[c];
                    if (verb == "cancel") { StopAt(c); Orders.Remove(c); break; }
                    Need(!Locked.Contains(c), "Station reserved");
                    if (verb == "order")
                    {
                        var recipe = Data.Recipes.FirstOrDefault(r => r.Station == At(c) && r.Product == A(3)) ?? throw new ArgumentException("Incompatible recipe");
                        Need(args.Length == 5 || A(5) == "fixed", usage);
                        Orders[c] = new(recipe, N(4, 1, 1000000), args.Length == 5, true); break;
                    }
                    var o = Orders[c]; var r = o.Recipe;
                    if (verb == "supply")
                    {
                        Need(r.Input.Sum(p => Math.Max(0, p.Value - station.Input[p.Key])) <= station.Input.Free, "Input full");
                        foreach (var (id, n) in r.Input) if (n > station.Input[id]) Change(station.Input, id, n - station.Input[id]);
                        break;
                    }
                    Need(Demand(o) > 0 && new Craft(r, c, station).Advance(this, new Actor(c.Center), float.MaxValue), "Check demand, inputs, tools and output");
                    Produced += r.Output.Values.Sum();
                    if (!o.Maintain && (o.Remaining -= r.Output[r.Product]) <= 0) { Orders.Remove(c); Log?.Add(Elapsed, "completedOrder", null, r.Product); }
                    break;
                }
            case "rep":
                {
                    var key = Faction(); int target = N(2, -Data.Culture.Limit, Data.Culture.Limit);
                    Adjust(key, target - Reputation.GetValueOrDefault(key), "Developer", new Worker(Founder.Position)); break;
                }
            case "next": NextFaction = Faction(); break;
            case "arrivals": Need(A(1) is "on" or "off", usage); AutoVisits = A(1) == "on"; break;
            case "evaluate": EvaluateTown(); foreach (var w in Residents.ToArray()) ReviewCulture(w); break;
            case "audit": Audit(); break;
        }
        EvaluateTown(); Log?.Add(Elapsed, "command", null, command);
        return result;
    }
}
