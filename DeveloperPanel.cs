using Godot;
using Hearth;
using System;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using V = Godot.Vector2;

public partial class Main
{
    Experiment? lab;
    public int LabMealsEaten() => lab == null ? 0 : world.Eaten;
    public int LabTreasury() => lab == null ? 0 : world.AvailableFunds;
    public string LabRoutine(int n) => lab == null || n < 0 || n >= world.Residents.Count ? "" : world.RoutineLabel(world.Residents[n]);
    public int LabLastBreak(int n) => lab == null || n < 0 || n >= world.Residents.Count ? -1 : world.Residents[n].Mind.LastBreak;
    public int LabGuestCount() => lab == null ? 0 : world.Visitors.Count;
    public string LabStatus() => lab == null ? "off" : $"{lab.Setup.Scenario}:{lab.Ticks}:{world.Rooms.Count}:{world.Residents.Count}";
    bool panel, typing, preview;
    int scenarioIndex, toolPage, templateIndex, turns, helpIndex, popIndex = 2;
    readonly int[] populations = { 25, 50, 100, 250 };
    readonly int[] rates = { 1, 2, 5, 10, 20, 0 };
    readonly string[] pages = { "Scenarios", "Time", "Build", "Actors", "Stock", "Inspect" };
    int rateIndex, inspectMode, inspectResident;
    string input = "", feedback = "Developer panel / command console", filter = "";
    Cell focus = new(22, 17);
    long remaining;
    double credit, period, achieved;
    int completed;
    void OpenLab(string[] args)
    {
        var name = args.FirstOrDefault(a => a.StartsWith("--scenario="))?.Split('=')[1] ?? "lab";
        scenarioIndex = Array.FindIndex(Scenarios.All, s => s.Id == name);
        if (scenarioIndex < 0) throw new ArgumentException("Unknown scenario " + name);
        panel = true; StartScenario();
        if (args.FirstOrDefault(a => a.StartsWith("--snapshot=")) is string file)
        {
            lab!.Restore(System.IO.File.ReadAllText(file[11..])); SyncWorld();
        }
    }
    void StartScenario()
    {
        var s = Scenarios.All[scenarioIndex];
        lab = new(world.Data, new(s.Id, seed, s.Id == "stress" ? populations[popIndex] : null), 256);
        SyncWorld();
    }
    void SyncWorld()
    {
        world = lab!.State; ResetView(); paused = true; remaining = 0; credit = period = achieved = completed = 0;
        focus = Cell.At(LocalActor.Position); preview = typing = false; rateIndex = 0;
        feedback = lab.Setup.Scenario + "   /   paused";
    }
    void DevCommand(string command)
    {
        try
        {
            var args = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (args.FirstOrDefault())
            {
                case "advance":
                    remaining = lab!.Duration(double.Parse(args[1], CultureInfo.InvariantCulture), args[2]); credit = 0; paused = false; feedback = $"{Controls.Hint(Controls.Pause)} cancels"; break;
                case "seed": seed = int.Parse(args[1]); feedback = "Start seed " + seed; break;
                case "events": filter = string.Join(' ', args.Skip(1)); toolPage = 5; feedback = "Filter " + filter; break;
                default:
                    feedback = lab!.Execute(command);
                    if (!ReferenceEquals(world, lab.State)) SyncWorld();
                    ClearMissingFollow();
                    break;
            }
        }
        catch (Exception e) { feedback = e.Message; }
    }
    void RunLab(double delta)
    {
        int rate = rates[rateIndex];
        var start = Stopwatch.GetTimestamp();
        bool unlimited = rate == 0 || remaining > 0;
        if (!unlimited) credit = Math.Min(credit + delta * rate * Experiment.Hz, Experiment.Hz * rate);
        while (unlimited || credit >= 1)
        {
            ProcessBatch(); lab!.Step(); completed++;
            if (!unlimited) credit--;
            if (remaining > 0 && --remaining == 0) { paused = true; feedback = "Advance complete"; break; }
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 12) break;
        }
        period += delta;
        if (period >= .5) { achieved = completed / (period * Experiment.Hz); period = completed = 0; }
    }
    bool DevInput(InputEvent e)
    {
        if (typing)
        {
            if (Controls.Pressed(e, Controls.Cancel)) { typing = false; return true; }
            if (Controls.Pressed(e, Controls.DevConsole)) { typing = false; DevCommand(input); input = ""; return true; }
            if (e is InputEventKey k)
            {
                if (Controls.Pressed(e, Controls.DevBackspace, allowEcho: true))
                {
                    if (input.Length > 0) input = input[..^1];
                }
                else if (k.Pressed && k.Unicode >= 32 && k.Unicode < 127 && input.Length < 180) input += (char)k.Unicode;
                return true; // text entry is not a gameplay shortcut
            }
        }
        if (Controls.Pressed(e, Controls.DevPanel)) { panel = !panel; preview = false; buttons.Clear(); return true; }
        if (Controls.Pressed(e, Controls.Save)) { DevCommand("capture"); return true; }
        if (Controls.Pressed(e, Controls.Load)) { DevCommand("restore"); return true; }
        if (Controls.Pressed(e, Controls.Pause)) { remaining = 0; paused = !paused; return true; }
        if (Controls.Pressed(e, Controls.Speed)) { rateIndex = (rateIndex + 1) % rates.Length; return true; }
        if (Controls.Pressed(e, Controls.DevConsole)) { panel = typing = true; return true; }
        if (panel && Controls.Pressed(e, Controls.Cancel)) { panel = preview = false; buttons.Clear(); return true; }
        if (!panel) return false;
        bool primary = Controls.Pressed(e, Controls.Primary), secondary = Controls.Pressed(e, Controls.Secondary);
        if (!primary && !secondary) return true;
        V point = PointerPosition(e);
        if (point.X >= 928) return false; // allow Main to dispatch sidebar UI clicks
        focus = CellAt(point);
        if (preview && primary) DevCommand($"template {Layout.Names[templateIndex]} {focus.X} {focus.Y} {turns}");
        return true;
    }
    void DrawLab()
    {
        var run = lab!;
        if (preview)
        {
            var layout = Layout.Create(Layout.Names[templateIndex], turns, world.Data);
            var valid = world.FitsLayout(layout, Target);
            foreach (var tile in layout.Tiles())
            {
                var p = Pos(World.Offset(Target, tile));
                DrawRect(new(p - new V(21, 21), new V(42, 42)), Ink(valid ? "76d599a0" : "ee7566a0"));
                if (layout.Parts.TryGetValue(tile, out var id)) TextAt(p.X - 19, p.Y + 4, id, 10, "142829");
            }
            foreach (var (part, id) in layout.Parts)
            {
                var size = world.FootprintSize(id, layout.RotationAt(part));
                if (size.X * size.Y <= 1) continue;
                var bounds = FootprintBounds(World.Offset(Target, part), size).Grow(-1);
                DrawRect(bounds, Ink("142829"), false, 2);
            }
        }
        Box(18, 18, 520, 62, "17292cf5");
        TextAt(32, 43, $"DEV    {run.Setup.Scenario}    seed {run.Setup.Seed}    tick {run.Ticks}    {Controls.Hint(Controls.DevPanel)} panel", 16, Gold);
        TextAt(32, 67, $"{(paused ? "Paused" : remaining > 0 || rates[rateIndex] == 0 ? "Max" : rates[rateIndex] + "×")}    actual {(paused ? 0 : achieved):0.0}×    left {remaining}    {world.Residents.Count} locals    food {world.Food}", 14);
        if (!panel) return;
        buttons.Clear(); Box(928, 0, 352, 800, "17292c");
        for (int i = 0; i < pages.Length; i++)
        {
            int p = i; Button(950 + i % 3 * 105, 18 + i / 3 * 45, 101, pages[i], () => { toolPage = p; preview = false; }, toolPage == p);
        }
        string site = $"{focus.X} {focus.Y}";
        Note(133, "Selected   " + site + "   " + world.At(focus));
        switch (toolPage)
        {
            case 0:
                var s = Scenarios.All[scenarioIndex];
                Pair(155, "< Previous", () => scenarioIndex = (scenarioIndex + Scenarios.All.Length - 1) % Scenarios.All.Length, "Next >", () => scenarioIndex = (scenarioIndex + 1) % Scenarios.All.Length);
                TextAt(950, 230, s.Name, 19, Gold); Note(262, s.Purpose);
                Note(293, $"Population {(s.Id == "stress" ? populations[popIndex] : s.Population)}    44 × 34    default {s.Seed}");
                Pair(314, "Seed −", () => seed--, "Seed +", () => seed++);
                Note(382, $"Seed {seed}   /   {Controls.Hint(Controls.DevConsole)} → seed 42");
                if (s.Id == "stress") Row(400, "Cycle population", () => popIndex = (popIndex + 1) % 4);
                Row(450, "Start selected scenario", StartScenario, true);
                Row(496, "Reload current scenario", () => DevCommand("reload")); break;
            case 1:
                Pair(160, paused ? "Resume" : "Pause / cancel", () => { paused = !paused; remaining = 0; }, "Speed " + (rates[rateIndex] == 0 ? "max" : rates[rateIndex] + "×"), () => rateIndex = (rateIndex + 1) % rates.Length);
                Row(215, "One tick", () => DevCommand("advance 1 ticks"));
                Pair(267, "One hour", () => DevCommand("advance 1 hours"), "One day", () => DevCommand("advance 1 days"));
                Row(325, $"{Controls.Hint(Controls.Save)}   Capture quick snapshot", () => DevCommand("capture"));
                Row(380, $"{Controls.Hint(Controls.Load)}   Restore and pause", () => DevCommand("restore"));
                Row(435, "Delete quick snapshot", () => DevCommand("delete"));
                Note(516, $"{Controls.Hint(Controls.DevConsole)} → advance 3 days"); break;
            case 2:
                Pair(160, "< Previous", () => templateIndex = (templateIndex + Layout.Names.Length - 1) % Layout.Names.Length, "Next >", () => templateIndex = (templateIndex + 1) % Layout.Names.Length);
                Row(225, Layout.Names[templateIndex] + "   /   preview", () => preview = !preview, preview);
                Row(280, $"Rotate   {turns * 90}°", () => turns = (turns + 1) % 4);
                Note(355, "Click green footprint to build.");
                Row(390, "Complete selected blueprint", () => DevCommand("complete " + site));
                Row(446, "Demolish selected object", () => DevCommand("demolish " + site)); break;
            case 3:
                int y = 155;
                foreach (var key in world.Data.Factions.Keys)
                {
                    string group = key.Split(' ')[0]; Row(y, "Visit   /   " + key, () => DevCommand("visitor " + group)); y += 46;
                }
                Pair(350, "Stop arrivals", () => DevCommand("arrivals off"), "Allow arrivals", () => DevCommand("arrivals on"));
                Row(402, "Evaluate settlement", () => DevCommand("evaluate"));
                Row(454, $"Inspect visitors   /   {Controls.Hint(Controls.Visitors)}", () => { panel = false; OpenRoster(Roster.Visitors); });
                Note(532, $"{Controls.Hint(Controls.DevConsole)} → set r0 hunger 95"); break;
            case 4:
                Row(165, "Give player 10 wood", () => DevCommand("items player wood 10"));
                Row(216, "Give treasury 100", () => DevCommand("money town 100"));
                Row(267, "Remove shared food", () => DevCommand("shortage"));
                Row(318, "Supply selected station", () => DevCommand("supply " + site));
                Row(369, "Finish one batch", () => DevCommand("finish " + site));
                Row(420, "Cancel station order", () => DevCommand("cancel " + site));
                Row(471, "Add wood to selected chest", () => DevCommand($"items chest:{focus.X}:{focus.Y} wood 10")); break;
            case 5:
                Button(950, 155, 100, "Trace", () => inspectMode = 0, inspectMode == 0, 32);
                Button(1055, 155, 100, "Timing", () => inspectMode = 1, inspectMode == 1, 32);
                Button(1160, 155, 100, "AI", () => inspectMode = 2, inspectMode == 2, 32);
                if (inspectMode == 1)
                {
                    var metrics = world.Metrics; int row = 211;
                    foreach (var (label, meter) in new[] { ("Tick", metrics.Tick), ("Assign", metrics.Assign), ("Route", metrics.Navigate), ("Rooms", metrics.Detect), ("Planner", metrics.Plan), ("Goals", metrics.Goals), ("Planning", metrics.Plans), ("Social", metrics.Social), ("Projects", metrics.Projects) })
                    {
                        Note(row, $"{label} · {meter.Calls} · {meter.Milliseconds / Math.Max(1, meter.Calls):0.000} ms avg"); row += 27;
                    }
                    Note(480, $"{Engine.GetFramesPerSecond()} FPS · {world.Depleted.Count} depleted sites · {world.Elapsed:0}s");
                }
                else if (inspectMode == 2)
                {
                    if (world.Residents.Count == 0) { Note(220, "No residents"); break; }
                    inspectResident %= world.Residents.Count;
                    var w = world.Residents[inspectResident];
                    Pair(200, "<", () => inspectResident = (inspectResident + world.Residents.Count - 1) % world.Residents.Count,
                        "Next >", () => inspectResident = (inspectResident + 1) % world.Residents.Count);
                    Note(262, w.Stats.Name + " · " + w.Mind.Goal);
                    Note(289, $"Job score {w.Score:0.0} · {w.Mind.Why}");
                    int row = 318;
                    foreach (var (goal, value) in w.Mind.Scores.Take(6)) { Note(row, $"{goal} · {value:0.0}"); row += 27; }
                    Note(500, $"Locks {world.Locked.Count}");
                }
                else
                {
                    Note(211, $"Active {world.Residents.Count(w => w.Job != null)} · Locks {world.Locked.Count} · Made {world.Produced}");
                    Pair(225, "People", () => { panel = false; OpenRoster(Roster.Residents); }, "Factions", () => { panel = false; Manage("Factions"); });
                    int line = 292;
                    foreach (var entry in run.Trace.Events.Reverse().Where(e => $"{e.Category} {e.Character} {e.Faction} {e.Detail}".Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(5))
                    {
                        TextAt(950, line, $"{entry.Time:0}s {entry.Character}   {entry.Category}", 13, Gold);
                        Note(line + 21, entry.Detail); line += 50;
                    }
                }
                break;
        }
        Pair(559, "< Commands", () => helpIndex = (helpIndex + Experiment.Commands.Length - 1) % Experiment.Commands.Length, "Next >", () => helpIndex = (helpIndex + 1) % Experiment.Commands.Length);
        Note(625, Experiment.Commands[helpIndex]);
        Row(642, typing ? "> " + input[Math.Max(0, input.Length - 32)..] + "_" : $"{Controls.Hint(Controls.DevConsole)}   /   command console", () => typing = true, typing);
        TextAt(950, 716, feedback[..Math.Min(40, feedback.Length)], 14, Gold);
        if (feedback.Length > 40) Note(739, feedback[40..Math.Min(80, feedback.Length)]);
        Note(778, $"{Controls.Hint(Controls.DevPanel)} return   •   {Controls.Hint(Controls.Pause)} pause   •   {Controls.Hint(Controls.Speed)} speed");
    }
}
