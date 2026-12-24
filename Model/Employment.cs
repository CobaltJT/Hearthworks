using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public record Opening(Cell Site, string Career, int Wage, int Seats, bool Meals);
public partial class Worker
{
    public int Due;
}
public partial class World
{
    public Dictionary<Cell, Opening> Openings = new();
    public bool Offer(Actor actor, Cell c, string career, int seats, int wage, bool meals)
    {
        c = AnchorAt(c);
        if (!IsControlled(actor) || !NearObject(actor, c) || Locked.Contains(c) || Residents.Any(r => r.Mind.Workplace == c && r.Due > 0) || !Shared(c) || !Stations.ContainsKey(c) ||
            !Data.Society.Careers.TryGetValue(career, out var job) || job.Site != null && job.Site != At(c) ||
            seats < 0 || wage < 0 || wage > 100) return false;
        CloseOffice(c);
        if (seats > 0) Openings[c] = new(c, career, wage, seats, meals);
        return true;
    }
    void CloseOffice(Cell site)
    {
        if (!Openings.Remove(site)) return;
        foreach (var worker in Residents.Where(r => r.Mind.Workplace == site))
        {
            worker.Mind.Workplace = null; worker.Mind.ProfessionalUntil = 0;
            worker.Mind.Note(Elapsed, "Post closed");
        }
    }

    void ReviewCareer(Worker w)
    {
        var mind = w.Mind;
        if (Elapsed < mind.ProfessionalUntil) return;
        float Fit(string name)
        {
            var job = Data.Society.Careers[name];
            var role = job.Category;
            if (w.Priority(role) == 0) return -100;
            return job.Interest + w.Stats.Skills[(int)role] * 2 + (w.Stats.Favorite == role ? 7 : 0) +
                (name == mind.Profession ? 2 : 0) + (name == w.Stats.Interest ? 3 * Data.Factions[w.Stats.Faction].Commitment : 0) + (role == Role.Farm && Fields.Count > 0 || role == Role.Build && Plans.Count > 0 ? 4 : 0);
        }
        var best = "Laborer";
        float score = -1;
        Cell? target = null;
        foreach (var (name, career) in Data.Society.Careers)
        {
            if (career.Site != null && !Stations.Keys.Take(32).Any(c => At(c) == career.Site && Access(w, c))) continue;
            if (Fit(name) > score) { score = Fit(name); best = name; }
        }
        foreach (var post in Openings.Values.Take(24))
        {
            if (post.Wage > AvailableFunds && mind.Workplace != post.Site) continue;
            if (mind.Workplace != post.Site && Residents.Count(a => a.Mind.Workplace == post.Site) >= post.Seats) continue;
            float distance = Vector2.Distance(w.Position, post.Site.Center);
            float value = Fit(post.Career) + 9 + Math.Min(post.Wage, 10) * mind.Ambition * .5f +
                (Orders.ContainsKey(post.Site) ? 5 : 0) + (mind.Workplace == post.Site ? 5 : 0) - distance * .25f;
            Log?.Add(Elapsed, "decision", w, $"Post {post.Career} {value:F1} vs {score:F1}, distance {distance:F1}");
            if (value <= score || distance > TravelLimit || Route(Cell.At(w.Position), post.Site) == null) continue;
            target = post.Site; best = post.Career; score = value;
        }
        if (mind.Profession != best || mind.Workplace != target)
            mind.Note(Elapsed, best + (target == null ? " freelance" : " hired"));
        mind.Workplace = target; mind.Profession = best;
        mind.ProfessionalUntil = Elapsed + (target == null ? Data.Society.Interval * 3 : Data.Society.CareerInterval * Data.Factions[w.Stats.Faction].Commitment);
    }

    bool Contract(Worker w, Job job) => w.Mind.Workplace is Cell site && Openings.TryGetValue(site, out var post) &&
        Data.Society.Careers[post.Career].Category == job.Role && (job.Role != Role.Craft || site == job.From);
    float ProfessionalFit(Worker w, Job job)
    {
        if (!Independent) return 0;
        var profession = Data.Society.Careers[w.Mind.Profession];
        return (Contract(w, job) ? 34 : 0) + (profession.Category == job.Role ? 6 : 0);
    }
}
