using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Hearth;

public record Checkpoint(Setup Setup, string Save, bool Arrivals, string? Next, long Tick);
public sealed class Experiment
{
    public const int Hz = 30;
    public World State { get; private set; }
    public Setup Setup { get; private set; }
    public long Ticks { get; private set; }
    public readonly Diagnostics Trace;
    readonly Dictionary<string, string> slots = new();
    public static readonly string[] Commands = World.Help.Concat(new[] { "capture [name]", "restore [name]", "delete [name]", "reload", "help [verb]" }).ToArray();
    public Experiment(Catalog data, Setup setup, int history = 0)
    {
        Setup = setup; Trace = new(history); State = Scenarios.Build(data, setup);
        State.AutoVisits = setup.Scenario != "lab"; State.Audit(); State.Log = Trace;
    }
    public void Step()
    {
        State.Tick(1f / Hz); Ticks++; State.Elapsed = (float)(Setup.StartSeconds + Ticks / (double)Hz);
    }
    public long Duration(double value, string unit)
    {
        double seconds = unit switch { "days" => value * State.Data.Rules.DaySeconds, "hours" => value * State.Data.Rules.DaySeconds / 24, "seconds" => value, "ticks" => value / Hz, _ => throw new ArgumentException("Use ticks, seconds, hours or days") };
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > 10000000) throw new ArgumentException("Duration out of bounds");
        return Math.Max(1, (long)Math.Round(seconds * Hz));
    }
    public string Snapshot() => JsonSerializer.Serialize(new Checkpoint(Setup, State.Save(), State.AutoVisits, State.NextFaction, Ticks));
    public void Restore(string json)
    {
        var s = JsonSerializer.Deserialize<Checkpoint>(json) ?? throw new ArgumentException("Invalid snapshot");
        var next = World.Load(State.Data, s.Save);
        next.Audit(); next.AutoVisits = s.Arrivals; next.NextFaction = s.Next; next.Log = Trace;
        Setup = s.Setup; State = next; Ticks = s.Tick;
    }
    public string Execute(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string name = words.ElementAtOrDefault(1) ?? "quick";
        switch (words.FirstOrDefault())
        {
            case "capture": slots[name] = Snapshot(); break;
            case "restore": Restore(slots[name]); break;
            case "delete": if (!slots.Remove(name)) throw new ArgumentException("Unknown slot"); break;
            case "reload": State = new Experiment(State.Data, Setup).State; State.Log = Trace; Ticks = 0; break;
            case "help": return string.Join(" | ", Commands.Where(c => words.Length == 1 || c.StartsWith(name)));
            default: return State.Command(text);
        }
        Trace.Add(State.Elapsed, "command", null, text); return "OK " + text;
    }
}
