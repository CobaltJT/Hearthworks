using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public enum Control { Managed, Mixed, Autonomous }
public class Government
{
    public Control Mode = Control.Mixed;
    public bool Recruit = true, PublicFood = true, Facilities = true, Proposals = true;
    public int Emergency, Wage = 2, Budget = 12;
}
public class Mind
{
    public Guid Family;
    public int Sociability, Ambition;
    public string Goal = "Find work", Why = "Available", LastFailure = "", Profession = "Laborer";
    public float Next, Committed, ProfessionalUntil, NextSocial, NextProject, NextMove, FailedUntil;
    public bool Stay;
    public int LastNight = int.MinValue, LastBreak = -1;
    public Cell? Workplace, BlockedSite, AssignedBedroom;
    public float SkipUntil;
    public Dictionary<string, float> Scores = new();
    public List<string> History = new();
    public void Note(float time, string message)
    {
        if (History.Count >= 12) History.RemoveAt(0);
        History.Add($"{(int)time}s  {message}");
    }
}
public record Option(string Outcome, float Score, string Reason, Cell? Site = null, string Item = "", Guid? Partner = null);
public class Intent(Option choice, float until)
{
    public Option Choice = choice;
    public float Deadline = until;
    public string Phase = "Travel";
}
public partial class Worker
{
    public Intent? Intent;
    public Mind Mind => Stats.Mind;
    public Inventory Effects = new(12);
    public string PlanText => Leisure != null ? Leisure.Label : Personal != null ? Activity : Intent is Intent plan ? plan.Phase + " " + plan.Choice.Item :
        Job is Job job ? Step + " " + job.Item : Step.ToString();
}
public partial class World
{
    public Government Policy = new();
    public bool Independent => Policy.Mode != Control.Managed;
    void Choose(Worker w, string goal, string why)
    {
        var mind = w.Mind;
        if (mind.Goal != goal) { mind.Note(Elapsed, goal); Log?.Add(Elapsed, "decision", w, $"{goal}: {why}"); }
        mind.Goal = goal; mind.Why = why;
    }
    void Initialize(Worker w, int index)
    {
        var m = w.Mind;
        if (m.Sociability != 0) return;
        if (m.Family == Guid.Empty) m.Family = w.Id;
        var rng = new Random(unchecked((Seed ?? 11) + index * 233));
        m.Ambition = rng.Next(1, 6); m.Sociability = rng.Next(1, 6);
        m.Next = Elapsed + index % 12 * .17f;
        m.NextSocial = Elapsed + Data.Society.SocialInterval;
        m.NextProject = Elapsed + Data.Society.ProjectInterval;
        m.NextMove = Elapsed + 30;
    }


    bool Decide(Worker w)
    {
        var m = w.Mind;
        if (!Independent || w.Bag.Items.Count > 0 || Elapsed < m.Next || Elapsed < m.Committed) return false;
        using var sample = Metrics.Goals.Measure();
        m.Next = Elapsed + Data.Society.Interval;
        ReviewCareer(w);
        ReviewHousing(w);
        if (Policy.Proposals && Elapsed >= m.NextProject)
        {
            m.NextProject = Elapsed + Data.Society.ProjectInterval;
            ReviewProjects(w);
        }
        m.Scores.Clear();
        var work = m.Workplace != null ? "Work at post" : "Practice " + (w.Stats.Favorite ?? Data.Society.Careers[m.Profession].Category);
        float baseline = Policy.Mode == Control.Mixed ? 30 : 16;
        var options = new List<Option> { new(work, baseline + m.Ambition + (m.Workplace != null ? 8 : 0), "Work commitment") };
        if (Elapsed >= m.FailedUntil) Opportunities(w, options);
        foreach (var option in options)
            if (!m.Scores.TryGetValue(option.Outcome, out var current) || current < option.Score)
                m.Scores[option.Outcome] = option.Score;
        var top = options.MaxBy(o => o.Score)!;
        if (top.Site == null)
        {
            // If there is no feasible productive task, try the next goal.
            Assign(w);
            if (w.Job != null) return true;
            top = options.Where(o => o.Site != null).MaxBy(o => o.Score);
            if (top == null)
            {
                Choose(w, "Available", w.Failure != "" ? w.Failure : "No feasible work");
                if (!Seek(w, false)) w.Retry = .45f;
                return true;
            }
        }
        using var planning = Metrics.Plans.Measure();
        StartIntent(w, top);
        if (w.Intent == null) return false;
        Choose(w, top.Outcome, top.Reason);
        m.Committed = Elapsed + Data.Society.Commitment;
        return true;
    }

    void EndIntent(Worker w, string? failure = null)
    {
        if (w.Intent == null) return;
        if (w.Intent.Choice.Partner == null && w.Intent.Choice.Site is Cell c) ReleaseSite(c);
        w.Mind.LastFailure = failure ?? "";
        if (failure != null) w.Mind.FailedUntil = Elapsed + Data.Society.Retry;
        w.Mind.Note(Elapsed, failure ?? "Completed " + w.Mind.Goal);
        w.Intent = null; w.Waypoint = null; w.Retry = 0;
    }
}
public record SocietyRules(float Interval, float Commitment, float Retry, float SocialInterval, float ProjectInterval,
    float CareerInterval, int Treasury, int Founder, Dictionary<string, Occupation> Careers);
public record Occupation(string Role, string? Site, string? Tool, int Interest)
{
    public Role Category => Enum.Parse<Role>(Role);
}
