using System;
using System.Linq;
using Hearth;

public partial class Main
{
    // Character selection belongs to the roster, not the current detail page.
    // Stable actor IDs also prevent a departing visitor from shifting selection.
    enum Roster { Player, Residents, Visitors }
    Roster roster = Roster.Residents;
    readonly Guid?[] selectedActors = new Guid?[3];
    bool profileHistory;
    int historyPage;
    Actor[] RosterActors() => roster switch
    {
        Roster.Player => world.ControlledActors.ToArray(),
        Roster.Residents => world.Residents.Cast<Actor>().ToArray(),
        _ => world.Visitors.Cast<Actor>().ToArray()
    };
    Actor? SelectedCharacter()
    {
        var list = RosterActors();
        return list.FirstOrDefault(a => a.Id == selectedActors[(int)roster]) ?? list.FirstOrDefault();
    }
    public string ActiveCharacter() => tab == "Manage" && Group == 1 ? SelectedCharacter()?.Id.ToString() ?? "" : "";
    public string ActiveRoster() => roster.ToString();
    void OpenRoster(Roster kind)
    {
        roster = kind;
        profileHistory = false; historyPage = 0;
        Manage("Profile");
        if (kind == Roster.Visitors) world.EvaluateTown();
    }
    void OpenPerson(Worker actor)
    {
        OpenRoster(world.Visitors.Contains(actor) ? Roster.Visitors : Roster.Residents);
        selectedActors[(int)roster] = actor.Id;
    }
    void CharacterPage()
    {
        for (int i = 0; i < 3; i++)
        {
            var kind = (Roster)i;
            Button(950 + i * 105, 212, 100, kind.ToString(), () => OpenRoster(kind), roster == kind, 29);
        }
        var list = RosterActors();
        if (roster == Roster.Visitors)
            Note(257, $"Visits ~{world.Interval / world.Data.Rules.DaySeconds:0.#}d · {world.PublicInns} inns");
        if (list.Length == 0)
        {
            Note(310, roster == Roster.Visitors ? "No visitors currently here." : "No residents yet.");
            if (roster == Roster.Visitors && world.PublicInns == 0)
            {
                Note(345, "Inn: counter + adjacent chair, barrel,");
                Note(373, "stocked food chest; public, no bed.");
            }
            return;
        }
        var a = SelectedCharacter()!;
        selectedActors[(int)roster] = a.Id;
        int n = Array.IndexOf(list, a);
        void Change(int step)
        {
            selectedActors[(int)roster] = list[(n + step + list.Length) % list.Length].Id;
            profileHistory = false; historyPage = 0;
            homeIndex = 0;
        }
        Button(950, 267, 44, "<", () => Change(-1), height: 34);
        TextAt(1005, 290, $"{roster}   {n + 1}/{list.Length}", 15, Gold);
        Button(1217, 267, 44, ">", () => Change(1), height: 34);
        Worker? w = a as Worker;
        bool resident = w != null && roster == Roster.Residents;
        Row(310, a.Stats.Name + "   /   Locate", () => { Locate(w == null ? Cell.At(a.Position) : RestSite(w) ?? Cell.At(a.Position)); follow = w; });
        var s = a.Stats;
        switch (section)
        {
            case "Skills":
                Note(380, $"Strength {s.Strength} · Dexterity {s.Dexterity} · Endurance {s.Endurance}");
                Note(410, $"Interest {s.Interest} · Likes {s.Favorite?.ToString() ?? "any"}");
                foreach (Role role in Enum.GetValues<Role>())
                {
                    int r = (int)role;
                    string label = $"{role}  {s.Skills[r]:0.0} xp  ×{world.Speed(a, role):0.00}";
                    if (resident) Row(435 + r * 44, label + $"   P{w!.Priority(role)}", () => w!.Priorities[r] = (w.Priority(role) + 1) % 4, w!.Priority(role) > 0);
                    else Note(455 + r * 44, label);
                }
                Note(700, "Priority 0 disables a job.");
                break;
            case "Gear":
                int y = 365;
                foreach (var (id, gear) in world.Data.Gear)
                {
                    bool worn = s.Equipped.ContainsValue(id);
                    if (roster == Roster.Visitors) Note(y + 25, $"{NameOf(id)}   {gear.Slot} · {(worn ? "equipped" : "not equipped")}");
                    else Row(y, $"{NameOf(id)}   {gear.Slot} +{gear.Bonus:0.##}", () =>
                    { if (!world.Equip(LocalActor, a, id)) Say("Need gear, free space and idle wearer nearby"); }, worn);
                    y += 43;
                }
                Note(710, $"Bag space {a.Bag.Free}/{a.Bag.Capacity}");
                if (w != null) Note(738, "Personal: " + Stacks(w.Effects));
                break;
            case "Relations":
                if (w != null) Visit(w);
                else
                {
                    Note(380, "Strongest connections");
                    int line = 410;
                    foreach (var (id, bond) in a.Stats.Bonds.OrderByDescending(pair => pair.Value.Affinity).Take(10))
                    { Note(line, Who(id) + $"   {bond.Familiarity} / {bond.Affinity} / {bond.Trust}"); line += 29; }
                }
                break;
            case "Homes":
                if (resident) Homes(w!);
                else Note(380, "Bedrooms can be assigned to residents.");
                break;
            case "Profile":
                if (roster == Roster.Visitors) VisitorProfile(w!);
                else if (resident) ResidentProfile(w!);
                else
                {
                    Note(380, s.Race + " · " + s.Faction);
                    Note(410, $"Food {a.Nutrition:0}% · Fatigue {a.Fatigue:0}");
                    Note(440, $"Comfort {s.Comfort:0} · Clothing {s.Clothing:0}");
                    Note(470, "Travel pack: " + Stacks(a.Bag));
                }
                break;
        }
    }

    void ResidentProfile(Worker w)
    {
        var s = w.Stats; var mind = w.Mind;
        Note(374, $"{s.Race} · {s.Faction} · {mind.Profession}");
        Note(400, $"Food {w.Nutrition:0}% · Fatigue {w.Fatigue:0} · Comfort {s.Comfort:0}");
        Note(426, $"Culture {s.Culture:0} · Clothing {s.Clothing:0} · Household {s.Household:0}");
        Note(452, $"Sociability {mind.Sociability} · Ambition {mind.Ambition}");
        Pair(470, "Activity", () => profileHistory = false, "History", () => profileHistory = true, !profileHistory, profileHistory);
        if (profileHistory)
        {
            int y = 535;
            int pages = Math.Max(1, (mind.History.Count + 6) / 7);
            historyPage %= pages;
            foreach (var line in mind.History.AsEnumerable().Reverse().Skip(historyPage * 7).Take(7)) { Note(y, line); y += 26; }
            if (mind.History.Count == 0) Note(535, "No recent events.");
            if (pages > 1) Row(735, $"More history   {historyPage + 1}/{pages} >", () => historyPage = (historyPage + 1) % pages);
            return;
        }
        TextAt(950, 534, FitLabel(world.RoutineLabel(w), 311, 17), 17, Gold);
        Note(560, "Goal: " + mind.Goal);
        Note(586, "Reason: " + mind.Why);
        Note(612, "Activity: " + (world.Uses.TryGetValue(w, out var use) ? use.Action.Name : w.PlanText));
        Note(638, "Work: " + w.Reason);
        if (w.Failure != "" || mind.LastFailure != "") Note(664, "Problem: " + (w.Failure != "" ? w.Failure : mind.LastFailure));
        if (s.UnhappySince >= 0)
        {
            Note(690, s.Concern);
            Note(716, $"May leave in {Math.Max(0, world.Data.Culture.Grace - world.Elapsed + s.UnhappySince):0}s");
        }
        else
        {
            var fit = world.Assess(w, true);
            Note(690, $"Settlement fit {fit.Score:0}/100 · {fit.Reason}");
            Note(716, (mind.Workplace is Cell job ? $"Post {XY(job)}" : "Independent") + " · " + (w.Bed is Cell b ? "Bed " + XY(b) : "No available bed"));
        }
        Note(750, "Carrying: " + Stacks(w.Bag));
    }

    void VisitorProfile(Worker w)
    {
        var s = w.Stats; var offer = world.Assess(w, false);
        Note(380, s.Race + " · " + s.Faction);
        Note(409, $"Interest {s.Interest} · {s.Favorite}");
        Note(438, $"Bed {(offer.Home is Cell b ? XY(b) : "none")} · Post {(offer.Post is Cell p ? XY(p) : "none")}");
        Note(467, $"Fit {offer.Score:0}/100 · {offer.Reason}");
        Note(496, string.Join("   ", world.Data.Factions[s.Faction].Minimum.Select(p => $"{p.Key} ≥{p.Value}")));
        Note(530, w.VisitActivity switch {
            VisitPhase.ToInn => "Walking to the inn", VisitPhase.Eating => "Eating at the inn", VisitPhase.Resting => "Resting at the inn",
            VisitPhase.Leaving => "Leaving the area", _ => "Passing through"
        });
        Row(567, s.RetryInvite > world.Elapsed ? "Retry shortly" : "Invite in person",
            () => { if (world.Invite(LocalActor, w)) { Say("Welcome"); OpenPerson(w); } else Say(LocalActor.Near(Cell.At(w.Position)) ? offer.Reason : "Walk closer"); }, offer.Accept);
        Row(618, "Greet", () => Action(world.Meet(LocalActor, w)));
    }
}
