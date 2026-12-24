using Hearth;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;

static class Runner
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true };
    static object Summary(World w)
    {
        var people = w.Residents;
        float Mean(Func<Worker, float> f) => people.Select(f).DefaultIfEmpty().Average();
        var storage = w.Chests.Values;
        return new
        {
            w.Elapsed,
            Population = people.Count,
            Visitors = w.Visitors.Count,
            Housing = w.Beds.Count,
            Occupied = people.Count(p => p.Bed != null),
            Objects = w.Objects.Count,
            Active = people.Count(p => p.Job != null),
            Reservations = w.Locked.Count,
            Race = people.GroupBy(p => p.Stats.Race).ToDictionary(g => g.Key, g => g.Count()),
            Factions = w.Data.Factions.Keys.ToDictionary(k => k, k => new
            {
                Residents = people.Count(p => p.Stats.Faction == k),
                Reputation = w.Reputation.GetValueOrDefault(k),
                Appeal = w.Appeal[k],
                Probability = w.Probability[k],
                Satisfaction = people.Where(p => p.Stats.Faction == k).Select(p => p.Stats.Culture).DefaultIfEmpty().Average()
            }),
            Concerns = people.Where(p => p.Stats.Concern != "").GroupBy(p => p.Stats.Concern).ToDictionary(g => g.Key, g => g.Count()),
            Blocking = people.Where(p => p.Failure != "").GroupBy(p => p.Failure).ToDictionary(g => g.Key, g => g.Count()),
            Satisfaction = Mean(p => p.Stats.Comfort),
            Hunger = Mean(p => p.Hunger),
            Fatigue = Mean(p => p.Fatigue),
            w.Food,
            w.Produced,
            w.Eaten,
            Throughput = w.Produced * 60 / Math.Max(.01, w.Elapsed),
            Inventory = w.Inventories().SelectMany(b => b.Items).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => (long)p.Value)),
            StorageUsed = storage.Sum(b => b.Capacity - b.Free),
            StorageCapacity = storage.Sum(b => b.Capacity),
            Orders = w.Orders.Select(p => new { X = p.Key.X, Y = p.Key.Y, p.Value.Recipe.Product, p.Value.Status, p.Value.Remaining }).ToArray(),
            WorkFraction = w.BusySeconds / Math.Max(.01, w.PopulationSeconds),
            NonWorkSeconds = w.PopulationSeconds - w.BusySeconds,
            Currency = w.Money.Issued,
            Treasury = w.Money.Get(World.TownId).Balance,
            Balances = w.Money.Accounts.Values.Select(a => a.Balance).Order().ToArray(),
            Suitability = w.Visitors.Select(v => new { v.Stats.Name, v.Stats.Faction, Offer = w.Assess(v) }).ToArray()
        };
    }
    public static int Run(Catalog data, string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string? Opt(string flag) => args.FirstOrDefault(a => a.StartsWith("--" + flag + "="))?.Split('=', 2)[1];
        int Number(string flag, int fallback) => Opt(flag) is string s ? int.Parse(s) : fallback;
        if (args.Contains("--help"))
        {
            Console.WriteLine(string.Join("\n", Experiment.Commands));
            Console.WriteLine("Scenarios: " + string.Join(" ", Scenarios.All.Select(s => s.Id))); return 0;
        }
        string[] valid = { "scenario", "seed", "days", "hours", "seconds", "ticks", "population", "width", "height", "cmd", "out", "report", "save", "load", "check", "history", "sample", "test", "until", "at", "start" };
        foreach (string arg in args) if (arg is not ("--headless" or "--no-report" or "--invite") && !valid.Any(k => arg.StartsWith("--" + k + "="))) throw new ArgumentException("Unknown option " + arg);
        if (Opt("load") != null && new[] { "population", "seed", "scenario", "start", "width", "height" }.Any(k => Opt(k) != null))
            throw new ArgumentException("A snapshot supplies its own scenario, seed, bounds, clock and population");
        if (new[] { "days", "hours", "seconds" }.Count(k => Opt(k) != null) > 1)
            throw new ArgumentException("Choose one duration unit and an optional tick cap");
        if (Opt("save") is string save && Path.GetFileName(save) == Path.GetFileName(Opt("report") ?? "results.json") && !args.Contains("--no-report"))
            throw new ArgumentException("Choose distinct snapshot and report filenames");
        bool cancel = false;
        void Stop(object? sender, ConsoleCancelEventArgs e) { e.Cancel = true; cancel = true; }
        Console.CancelKeyPress += Stop;
        try
        {
            int status = 0;
            var seeds = (Opt("seed") ?? "231").Split(',').Select(int.Parse).Distinct().ToArray();
            foreach (int seed in seeds)
            {
                if (cancel) return 130;
                var setup = new Setup(Opt("scenario") ?? (Opt("test") is string testId ? Cases.Get(testId).Scenario : "starter"), seed, Opt("population") == null ? null : Number("population", 0), Number("width", World.Width), Number("height", World.Height), Number("start", 0));
                var directory = Opt("out") ?? "reports";
                Directory.CreateDirectory(directory);
                string PathFor(string file) => Path.Combine(directory, (seeds.Length > 1 ? seed + "-" : "") + Path.GetFileName(file));
                var watch = Stopwatch.StartNew();
                Experiment? lab = null; string? error = null;
                long ticks = 0, limit = 0; double maxMs = 0, sumMs = 0;
                var series = new List<object>(); var assertions = new List<string>();
                object? initial = null, final = null;
                int history = Number("history", 0), check = Number("check", 300), sample = Number("sample", 0);
                string reason = "duration";
                string? testDescription = null;
                try
                {
                    if (check < 0 || sample < 0 || history is < 0 or > 100000) throw new ArgumentException("Invalid check/sample/history");
                    lab = new(data, setup, history);
                    if (Opt("load") is string file) { lab.Restore(File.ReadAllText(file)); setup = lab.Setup; }
                    foreach (var op in args.Where(a => a.StartsWith("--cmd="))) lab.Execute(op[6..]);
                    var scheduled = args.Where(a => a.StartsWith("--at=")).Select(a => a[5..].Split(':', 2)).ToLookup(a => long.Parse(a[0]), a => a[1]);
                    var test = Opt("test") is string id ? Cases.Get(id) : null;
                    testDescription = test?.Description;
                    var unit = new[] { "days", "hours", "seconds", "ticks" }.FirstOrDefault(k => Opt(k) != null);
                    limit = unit == null ? test?.Duration ?? 300 : lab.Duration(double.Parse(Opt(unit)!), unit);
                    if (Opt("ticks") != null) limit = Math.Min(limit, lab.Duration(double.Parse(Opt("ticks")!), "ticks"));
                    if (Opt("until") is string condition && condition is not ("empty" or "visitor" or "produced")) throw new ArgumentException("Invalid stop condition");
                    if (scheduled.Any(p => p.Key < 1 || p.Key > limit)) throw new ArgumentException("Scheduled tick outside run");
                    bool invite = args.Contains("--invite");
                    string? until = Opt("until");
                    test?.Run(lab, 0, assertions);
                    initial = Summary(lab.State);
                    bool hungry = false;
                    for (; ticks < limit;)
                    {
                        if (cancel) throw new OperationCanceledException();
                        var start = Stopwatch.GetTimestamp();
                        lab.Step(); ticks++;
                        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        sumMs += ms; maxMs = Math.Max(ms, maxMs);
                        foreach (string op in scheduled[ticks]) lab.Execute(op);
                        test?.Run(lab, ticks, assertions);
                        var w = lab.State;
                        if (invite && ticks % 30 == 0) foreach (var v in w.Visitors.ToArray())
                                if (v.Stats.RetryInvite == 0 && w.Founder.Near(Cell.At(v.Position))) w.Invite(w.Founder, v);
                        if (check > 0 && ticks % check == 0) w.Audit();
                        if (ticks % 30 == 0)
                        {
                            bool shortFood = w.Food < w.Residents.Count * data.FoodPerResident;
                            if (shortFood && !hungry) lab.Trace.Add(w.Elapsed, "foodShortage");
                            hungry = shortFood;
                        }
                        if (sample > 0 && ticks % sample == 0) series.Add(new
                        {
                            ticks,
                            w.Elapsed,
                            Population = w.Residents.Count,
                            w.Produced,
                            w.Food,
                            w.Eaten,
                            Satisfaction = w.Residents.Select(a => a.Stats.Comfort).DefaultIfEmpty().Average(),
                            Treasury = w.Money.Get(World.TownId).Balance,
                            Appeal = new Dictionary<string, float>(w.Appeal),
                            w.BusySeconds
                        });
                        if (until switch { "empty" => w.Residents.Count == 0, "visitor" => w.Visitors.Count > 0, "produced" => w.Produced > 0, _ => false }) { reason = "condition"; break; }
                    }
                    if (test != null && ticks < test.Duration) throw new Exception("Test stopped before final assertions");
                    lab.State.Audit(); assertions.Add("Final invariants");
                    final = Summary(lab.State);
                    if (Opt("save") is string dest) File.WriteAllText(PathFor(dest), lab.Snapshot());
                }
                catch (Exception ex)
                {
                    status = cancel ? 130 : 1; reason = cancel ? "cancelled" : "failed"; error = ex.ToString();
                    Console.Error.WriteLine($"{setup.Scenario} seed={setup.Seed} tick={ticks} test={Opt("test")} {ex.Message}\ndotnet run --project Tests -- " + string.Join(" ", (args.Contains("--headless") ? args : args.Prepend("--headless")).Select(a => "'" + a + "'")));
                    if (lab != null)
                    {
                        lab.Trace.Add(lab.State.Elapsed, "error", null, ex.Message);
                        try { File.WriteAllText(PathFor("failure.json"), lab.Snapshot()); final = Summary(lab.State); } catch (Exception failure) { Console.Error.WriteLine(failure.Message); }
                    }
                }
                watch.Stop();
                var m = lab?.State.Metrics;
                var performance = new
                {
                    Seconds = watch.Elapsed.TotalSeconds,
                    StepSeconds = sumMs / 1000,
                    TicksPerSecond = ticks / Math.Max(.000001, watch.Elapsed.TotalSeconds),
                    MeanMs = sumMs / Math.Max(1, ticks),
                    MaxMs = maxMs,
                    NavigationQueries = m?.Navigate.Calls,
                    NavigationMs = m?.Navigate.Milliseconds,
                    AssignmentMs = m?.Assign.Milliseconds,
                    PlannerMs = m?.Plan.Milliseconds,
                    GoalsMs = m?.Goals.Milliseconds
                };
                var arrivals = lab?.Trace.Counts.Where(p => p.Key.StartsWith("arrival/")).Sum(p => p.Value) ?? 0;
                var observed = data.Factions.Keys.ToDictionary(k => k, k => (lab?.Trace.Counts.GetValueOrDefault("arrival/" + k) ?? 0) / (double)Math.Max(1, arrivals));
                var report = new
                {
                    observed,
                    testDescription,
                    Schema = 1,
                    Version = typeof(Runner).Assembly.GetName().Version?.ToString(),
                    setup,
                    Arguments = args,
                    Hz = Experiment.Hz,
                    history,
                    check,
                    sample,
                    data.Rules,
                    data.Culture,
                    data.Factions,
                    ticks,
                    limit,
                    SimulatedSeconds = ticks / (double)Experiment.Hz,
                    reason,
                    initial,
                    final,
                    IdleSeconds = lab?.Trace.IdleSeconds,
                    Counts = lab?.Trace.Counts,
                    Events = lab?.Trace.Events,
                    series,
                    assertions,
                    error,
                    performance
                };
                if (!args.Contains("--no-report")) File.WriteAllText(PathFor(Opt("report") ?? "results.json"), JsonSerializer.Serialize(report, Json));
                Console.WriteLine($"{setup.Scenario} seed={setup.Seed} {reason} ticks={ticks} t={lab?.State.Elapsed:F2}s population={lab?.State.Residents.Count} produced={lab?.State.Produced} real={watch.Elapsed.TotalSeconds:F3}s {performance.TicksPerSecond:F0} ticks/s");
            }
            return status;
        }
        finally { Console.CancelKeyPress -= Stop; }
    }
}
