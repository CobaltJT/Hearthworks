using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public class Proposal
{
    public Guid Sponsor;
    public Cell Site;
    public string Item = "", Benefit = "";
    public int Fee;
    public bool Approved;
    public Cell? Commission;
}
public partial class World
{
    public List<Proposal> Petitions = new();
    public string ProjectError = "";
    bool Vacant(Cell c) => Inside(c) && At(c) == null && !Plans.ContainsKey(c) && !Fields.ContainsKey(c) && Ground(c) != "water" && !Locked.Contains(c);
    bool Material(string id, out Cell? shop)
    {
        shop = null;
        if (Data.Items[id].BuildMaterials is { } materials)
            return materials.All(m => Stock(m.Key) >= m.Value + Plans.Values.Sum(p => p.Missing.Where(x => x.Key == m.Key).Sum(x => x.Value)));
        if (Stock(id) > Petitions.Count(p => p.Approved && p.Item == id)) return true;
        if (Orders.Values.Any(o => o.Recipe.Product == id)) return false;
        foreach (var c in Stations.Keys.Take(24))
        {
            if (!Shared(c) || Orders.ContainsKey(c) || Locked.Contains(c) || Current?.Station == c) continue;
            var recipe = Data.Recipes.FirstOrDefault(r => r.Product == id && r.Station == At(c));
            if (recipe == null || !recipe.Input.All(p => Stock(p.Key) >= p.Value)) continue;
            shop = c; return true;
        }
        return false;
    }

    void ReviewProjects(Worker w)
    {
        using var sample = Metrics.Projects.Measure();
        if (Petitions.Count >= 24 || Petitions.Any(p => p.Sponsor == w.Id)) return;
        if (w.Bed is Cell b && Rooms.FirstOrDefault(r => r.Cells.Contains(b)) is Room room &&
            !room.Contents.ContainsValue("chair") && !Petitions.Any(p => room.Cells.Contains(p.Site) && p.Item == "chair"))
        {
            foreach (var c in room.Cells.Where(c => Vacant(c) && FreeSite(c, "chair")).OrderByDescending(site => May(w, site, Permit.Modify)).Take(8))
            {
                if (!Propose(w, c, "chair", 3, "Improve bedroom comfort")) continue;
                if (May(w, c, Permit.Modify)) Approve(Petitions.Last());
                return;
            }
        }
        if (w.Mind.Workplace is Cell site && !Chests.Keys.Any(c => Shared(c) && Vector2.Distance(c.Center, site.Center) < 3) &&
            !Petitions.Any(p => p.Item == "chest" && Vector2.Distance(p.Site.Center, site.Center) < 4))
            foreach (var c in site.Neighbors().Where(Vacant))
                if (Propose(w, c, "chest", 5, "Shorter workshop deliveries")) return;
    }

    bool Propose(Worker w, Cell c, string item, int cost, string benefit)
    {
        if (cost > Policy.Budget || AvailableFunds < cost || Petitions.Any(p => p.Site == c) || !Material(item, out _) ||
            Route(Cell.At(w.Position), c) == null) return false;
        Petitions.Add(new() { Sponsor = w.Id, Site = c, Item = item, Fee = cost, Benefit = benefit });
        w.Mind.Note(Elapsed, "Requested " + item);
        return true;
    }
    public bool Commission(Cell c, string id)
    {
        if (Petitions.Count >= 24 || !CanPlan(c, id) || Petitions.Any(p => p.Site == c) || Data.Items[id].Layer == "floor") return false;
        var request = new Proposal { Site = c, Item = id, Sponsor = TownId, Fee = 4, Benefit = "Public facilities" };
        Petitions.Add(request);
        if (Approve(request)) return true;
        Petitions.Remove(request);
        return false;
    }
    public bool Reject(Proposal p)
    {
        if (p.Approved || !Petitions.Remove(p)) return false;
        var sponsor = Residents.FirstOrDefault(w => w.Id == p.Sponsor);
        if (sponsor != null) sponsor.Mind.NextProject = Elapsed + Data.Society.ProjectInterval * 3;
        return true;
    }
    public bool Approve(Proposal p, Cell? alternate = null)
    {
        var c = alternate ?? p.Site;
        ProjectError = "Site unavailable";
        if (p.Approved || !Petitions.Contains(p) || !Vacant(c) || Petitions.Any(other => other != p && other.Site == c)) return false;
        ProjectError = "Budget or funds insufficient";
        if (p.Fee > Policy.Budget || AvailableFunds < p.Fee) return false;
        ProjectError = "Supply " + p.Item + " or free a station";
        if (!Material(p.Item, out var source)) return false;
        if (source is Cell station)
        {
            var r = Data.Recipes.First(x => x.Station == At(station) && x.Product == p.Item);
            Orders[station] = new(r, 1, false);
            p.Commission = station;
        }
        p.Site = c; p.Approved = true;
        Plans.Add(c, NewPlan(p.Item));
        ProjectError = "";
        return true;
    }
    void ResolveProject(Cell c, Actor? builder)
    {
        var p = Petitions.FirstOrDefault(p => p.Site == c && p.Approved);
        if (p == null) return;
        Petitions.Remove(p);
        if (builder != null && CanPay(TownId, Identity(builder), p.Fee))
            Post(TownId, Identity(builder), p.Fee, "Building service");
        Residents.FirstOrDefault(w => w.Id == p.Sponsor)?.Mind.Note(Elapsed, (builder == null ? "Cancelled " : "Completed ") + p.Item);
    }
}
