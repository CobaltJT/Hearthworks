using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Crop(string Seed, string Terrain, float Seconds, int Stages, Dictionary<string, int> Harvest);
public class Plot
{
    public string Crop = "";
    public int StockTarget = 20;
    public bool Prepared, PlantedBefore, AutoPlant = true, AutoHarvest = true, Repeat = true;
    public float? Sown;
    [System.Text.Json.Serialization.JsonIgnore]
    public Inventory Supply = new(1);
}
public partial class World
{
    public Dictionary<Cell, Plot> Fields = new();
    public bool Designate(Cell c, string crop)
    {
        if (!Inside(c) || At(c) != null || Floors.Contains(c) || Plans.ContainsKey(c) || !Data.Crops.TryGetValue(crop, out var spec)
            || Ground(c) != spec.Terrain) return false;
        return Fields.TryAdd(c, new() { Crop = crop });
    }
    public int Stage(Plot p)
    {
        var crop = Data.Crops[p.Crop];
        return p.Sown is float start ? Math.Min(crop.Stages, 1 + (int)((Elapsed - start) / crop.Seconds * (crop.Stages - 1))) : 0;
    }
    public string FarmAction(Plot p) => !p.Prepared ? "Till" : p.Sown == null ? "Sow" :
        Stage(p) == Data.Crops[p.Crop].Stages ? "Reap" : "Growing";
    public bool Tend(Actor a, Cell c)
    {
        if (!Fields.TryGetValue(c, out var p) || !a.Near(c) || Locked.Contains(c) && !(a is Worker w && w.Job?.From == c)) return false;
        var crop = Data.Crops[p.Crop];
        switch (FarmAction(p))
        {
            case "Till": p.Prepared = true; break;
            case "Sow":
                if (!p.Supply.Remove(crop.Seed, 1) && !a.Bag.Remove(crop.Seed, 1)) return false;
                p.Sown = Elapsed; p.PlantedBefore = true; break;
            case "Reap":
                if (a.Bag.Free < crop.Harvest.Values.Sum()) return false;
                foreach (var (id, n) in crop.Harvest) { a.Bag.Add(id, n); Log?.Add(Elapsed, "harvest", a as Worker, id, n); }
                p.Sown = null; break;
            default: return false;
        }
        Train(a, Role.Farm);
        return true;
    }
    IEnumerable<Job> FarmJobs()
    {
        foreach (var (c, p) in Fields)
        {
            if (Locked.Contains(c)) continue;
            string action = FarmAction(p), seed = Data.Crops[p.Crop].Seed;
            if (action == "Growing" || (action == "Reap" ? !p.AutoHarvest : !p.AutoPlant || p.PlantedBefore && !p.Repeat)) continue;
            // Leave mature crops in the field while the store has enough.
            if (action == "Reap" && p.StockTarget > 0 && Stock(p.Crop) >= p.StockTarget) continue;
            if (action == "Sow" && p.Supply[seed] == 0)
            {
                foreach (var (site, bag) in Chests)
                    if (bag[seed] > 0) yield return new(Step.Collect, Role.Haul, site, c, seed, 1);
            }
            else yield return new(Step.Farm, Role.Farm, c, c, action, 1);
        }
    }
}
