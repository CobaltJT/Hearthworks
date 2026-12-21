using System;
using System.Collections.Generic;
using System.Linq;
namespace Hearth;

public record CultureRules(int MinInterval, int MaxInterval, int Visit, int Grace, float Floor, int Limit, int Radius, int[] Levels, float Review, int GardenArea, int GardenOpen, int GardenPlants, int Cooldown, float NoInnMultiplier = 12, float InnStopChance = .45f);
public record Faction(string Race, string Values, float Base, Dictionary<string, float> Weights, Dictionary<string, int> Minimum, float Commitment);
public record Standing(string Faction, int Amount, string Reason, string Name, float Time);
public record Prospect(Cell? Home, Cell? Post, float Score, string Reason)
{
    public bool Accept => Reason == "Welcome";
}
public partial class World
{
    public Dictionary<string, int> Reputation = new();
    public List<Standing> Events = new();
    public Dictionary<string, float> Probability = new(), Appeal = new(), MetricsTown = new();
    public float Interval;
    public void Adjust(string faction, int amount, string reason, Worker w)
    {
        int old = Reputation.GetValueOrDefault(faction), limit = Data.Culture.Limit;
        int next = Math.Clamp(old + amount, -limit, limit);
        if (next == old) return;
        Reputation[faction] = next;
        Log?.Add(Elapsed, "standing", w, reason, next - old);
        Events.Add(new(faction, next - old, reason, w.Stats.Name, Elapsed));
        if (Events.Count > 80) Events.RemoveAt(0);
        Reweight();
    }
    public float Modifier(string key) => 1 + .6f * Reputation.GetValueOrDefault(key) / Data.Culture.Limit;
    void Reweight()
    {
        foreach (var (key, f) in Data.Factions)
        {
            Appeal[key] = Math.Max(0, f.Base + f.Weights.Sum(p => p.Value * MetricsTown.GetValueOrDefault(p.Key)));
            Probability[key] = Math.Max(Data.Culture.Floor, Appeal[key] * Modifier(key));
        }
        float sum = Probability.Values.Sum();
        foreach (var key in Data.Factions.Keys) Probability[key] /= sum;
    }
    public string Sample(double roll)
    {
        foreach (var (key, chance) in Probability) if ((roll -= chance) < 0) return key;
        return Probability.Keys.Last();
    }
    public int Slots(Cell c) => Openings.TryGetValue(c, out var p) ? Math.Max(0, p.Seats - Residents.Count(w => w.Mind.Workplace == c)) : 0;
    static float Unit(float x) => Math.Clamp(x, 0, 1);
    public void EvaluateTown()
    {
        LandscapeReview();
        int n = Residents.Count, food = Food;
        float hardship = (food < (n + 1) * Data.FoodPerResident ? .5f : 0) +
            Residents.Count(w => w.Bed == null) * .3f / Math.Max(n, 1) + Residents.Count(w => w.Mind.Workplace == null) * .2f / Math.Max(n, 1);
        var homes = Rooms.Where(r => r.Bedroom).ToArray();
        float Best(Func<Room, float> value) => homes.Select(value).DefaultIfEmpty().Max();
        MetricsTown = new()
        {
            ["hardship"] = hardship,
            ["comfort"] = Best(r => Evaluate(r).Value) / 100,
            ["nature"] = Beds.Select(c => Surroundings(c).Nature).DefaultIfEmpty().Max() / 100f,
            ["garden"] = Green.Values.DefaultIfEmpty().Max() / 100f,
            ["wood"] = Unit(Best(r => Wood(r)) / 5),
            ["size"] = Unit((Best(r => r.Size) - 5) / 12),
            ["value"] = Unit((Best(r => Furniture[r].Value) - 15) / 65),
            ["level"] = levels.Values.DefaultIfEmpty().Max() / 3f,
            ["capacity"] = Unit(Openings.Keys.Sum(Slots) / 3f),
            ["variety"] = Unit(levels.Where(p => p.Value >= 2).Select(p => At(p.Key)).Distinct().Count() / 3f),
            ["wage"] = Unit(Openings.Values.Select(p => p.Wage).DefaultIfEmpty().Max() / 8f),
            ["prosperity"] = Unit(Furniture.Values.Sum(f => f.Value) / 400f + Stations.Count * .06f + Math.Min(.2f, AvailableFunds / 1000f) + Shops.Count * .1f)
        };
        ReviewInns();
        var cfg = Data.Culture;
        var foodSecurity = Unit(food / (3f * (n + 1) * Data.FoodPerResident));
        var housing = Unit((float)Beds.Count / Math.Max(4, n + 1));
        var commerce = Unit(Shops.Count / 2f);
        var opportunities = Unit(Stations.Count / 5f + Openings.Keys.Sum(Slots) / 8f);
        var status = Unit(.30f * foodSecurity + .22f * housing + .18f * commerce +
                          .15f * opportunities + .10f * Unit(n / 8f) + .05f * Unit(MetricsTown["garden"]) -
                          .18f * hardship);
        MetricsTown["visitorStatus"] = status;
        Interval = (cfg.MaxInterval - (cfg.MaxInterval - cfg.MinInterval) * status) *
                   (PublicInns == 0 ? cfg.NoInnMultiplier : 1);
        Reweight();
    }
    int Wood(Room room) => room.Contents.Values.Distinct().Count(id => Data.Items.GetValueOrDefault(id)?.Material == "wood");
    public Prospect Assess(Worker w, bool resident = false, bool explain = false)
    {
        var s = w.Stats;
        var f = Data.Factions[s.Faction];
        var career = Data.Society.Careers[s.Interest];
        var from = Cell.At(w.Position);
        Cell? post = resident ? w.Mind.Workplace : null;
        if (!resident) post = Openings.Values.Where(p => p.Career == s.Interest && Slots(p.Site) > 0 && p.Wage <= AvailableFunds && Access(w, p.Site))
            .OrderByDescending(p => Level(p.Site) * 10 + p.Wage).Where(p => Accessible(from, p.Site)).Select(p => (Cell?)p.Site).FirstOrDefault();
        var job = post is Cell site ? Openings.GetValueOrDefault(site) : null;
        int level = job != null && job.Career == s.Interest && Accessible(from, job.Site) ? Level(job.Site) : 0;
        var best = new Prospect(null, post, 0, "Need reachable vacant bed");
        IEnumerable<Cell> beds = resident ? w.Bed is Cell b ? new[] { b } : Array.Empty<Cell>() : Beds.Where(c => !Residents.Any(a => a.Bed == c) && !Locked.Contains(c));
        foreach (var bed in beds)
        {
            if (!interiors.TryGetValue(bed, out var room) || !Access(w, bed) || !Accessible(from, bed)) continue;
            var env = Surroundings(bed);
            var factors = new Dictionary<string, int>
            {
                ["wood"] = Wood(room),
                ["nature"] = env.Nature,
                ["garden"] = env.Garden,
                ["size"] = room.Size,
                ["value"] = Furniture[room].Value,
                ["level"] = level,
                ["comfort"] = Evaluate(room).Value,
                ["wage"] = job?.Wage ?? 0
            };
            string reason = "Welcome";
            foreach (var (metric, min) in f.Minimum)
            {
                if (metric == "level" && career.Site == null) continue;
                if (explain && Log?.Detailed == true) Log.Add(Elapsed, "decision", w, $"Bed {bed.X},{bed.Y} {metric} {factors[metric]} needs {min}");
                if (factors[metric] >= min) continue;
                reason = metric == "level" ? $"Need {s.Interest} post L{min}" : $"Need {metric} {factors[metric]}/{min}";
                break;
            }
            float scaled(string key) => key switch
            {
                "wood" => Unit(factors[key] / 4f),
                "size" => Unit(room.Size / 15f),
                "value" => Unit(factors[key] / 80f),
                "level" => level / 3f,
                "wage" => Unit(factors[key] / 8f),
                _ => factors.TryGetValue(key, out int v) ? v / 100f : MetricsTown.GetValueOrDefault(key)
            };
            float score = 42 + f.Weights.Sum(p => scaled(p.Key) * p.Value) * .6f + factors["comfort"] * .12f +
                (career.Category == s.Favorite ? 3 : 0) + (job == null ? 0 : Math.Min(8, job.Wage) * w.Mind.Ambition * .25f);
            if (!resident)
            {
                score += Reputation.GetValueOrDefault(s.Faction) * .4f;
                if (!Policy.Recruit) reason = "Invitations disabled";
                else if (Food < (Residents.Count + 1) * Data.FoodPerResident) reason = "Stock shared food";
                else if (reason == "Welcome" && score < 35) reason = "Low trust or living standards";
            }
            else if (w.Hunger >= 90 || score < 28) reason = w.Hunger >= 90 ? "Hungry - restore food" : "Poor living conditions";
            if (explain && Log?.Detailed == true) Log.Add(Elapsed, "decision", w, $"Fit {score:F1} bed {bed.X},{bed.Y} {reason}");
            if (reason != "Welcome") score = Math.Min(20, score);
            if (best.Home == null || score > best.Score) best = new(bed, post, Math.Clamp(score, 0, 100), reason);
        }
        return best;
    }
}
