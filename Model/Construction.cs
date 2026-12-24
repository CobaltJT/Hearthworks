using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Hearth;

public record Item(string Name, string? Layer = null, bool Walkable = false, string? Material = null, int Value = 0, int Comfort = 0, int Decor = 0, Dictionary<string, int>? Supports = null, int Nature = 0, Dictionary<string, int>? BuildMaterials = null, float BuildSeconds = .6f, int Width = 1, int Height = 1);
public record Catalog(Dictionary<string, Item> Items, Recipe[] Recipes, Dictionary<string, string[][]> Rooms, Dictionary<string, Resource> Resources, Dictionary<string, Crop> Crops, Dictionary<string, Gear> Gear, Dictionary<string, int> Quality, Rules Rules, SocietyRules Society, Dictionary<string, float> Races, Dictionary<string, Faction> Factions, CultureRules Culture, float SleepSeconds = 5, int FoodPerResident = 2)
{
    public static Catalog Load(string json) => JsonSerializer.Deserialize<Catalog>(json)!;
}

public record Recipe(Dictionary<string, int> Input, Dictionary<string, int> Output, float Seconds, string? Station = null, int Level = 0, string? Tool = null)
{
    public string Product => Output.Keys.First();
    public bool CanMake(Inventory bag) => bag.Has(Input) &&
        bag.Free + Input.Values.Sum() >= Output.Values.Sum();
}

// Check again at completion so walking away or moving materials cancels safely.
public class Craft(Recipe recipe, Cell? station, Station? buffer = null)
{
    public Cell? Station { get; } = recipe.Station == null ? null : station;
    public float Duration => recipe.Seconds;
    public float Remaining = recipe.Seconds;
    public bool Valid(World world, Actor actor) => (buffer == null ? recipe.CanMake(actor.Bag) : buffer.Input.Has(recipe.Input) && buffer.Output.Free >= recipe.Output.Values.Sum()) &&
        (recipe.Station == null || Station is Cell c && world.NearObject(actor, c) && world.At(c) == recipe.Station && world.Ready(c, recipe));

    public bool Advance(World world, Actor actor, float dt)
    {
        if (Remaining <= 0 || !Valid(world, actor)) return false;
        float tool = world.Data.Items[recipe.Product].Layer != null ? world.Bonus(actor, "building") : 0;
        Remaining -= dt * (Station is Cell site ? world.Boost(site) : 1) * (world.Speed(actor, Role.Craft) + tool);
        if (Remaining > 0) return false;
        if (world.Log != null)
        {
            foreach (var p in recipe.Input) world.Log.Add(world.Elapsed, "input", actor, p.Key, p.Value);
            foreach (var p in recipe.Output) world.Log.Add(world.Elapsed, "produced", actor, p.Key, p.Value);
        }
        world.Train(actor, Role.Craft);
        foreach (var (id, n) in recipe.Input) (buffer?.Input ?? actor.Bag).Remove(id, n);
        foreach (var (id, n) in recipe.Output) (buffer?.Output ?? actor.Bag).Add(id, n);
        return true;
    }
}

public partial class World
{
    public Catalog Data { get; }
    public HashSet<Cell> Floors = new();
    public Dictionary<Cell, Inventory> Chests = new();
    readonly Dictionary<Actor, Craft> crafts = new();
    public Craft? CraftFor(Actor actor) => crafts.GetValueOrDefault(actor);
    public bool Start(Actor actor, Recipe r, Cell? station)
    {
        var job = new Craft(r, station is Cell siteAnchor ? AnchorAt(siteAnchor) : null);
        if (!IsControlled(actor) || !Data.Recipes.Contains(r) || Uses.ContainsKey(actor) || crafts.ContainsKey(actor) ||
            (job.Station is Cell c && (SiteLocked(c) || !Access(actor, c))) || !job.Valid(this, actor)) return false;
        crafts.Add(actor, job);
        if (job.Station is Cell site) ReserveSite(site);
        return true;
    }
    public void CancelCraft(Actor actor)
    {
        if (crafts.Remove(actor, out var job) && job.Station is Cell site) ReleaseSite(site);
    }
    public void Tick(float dt)
    {
        using var sample = Metrics.Tick.Measure();
        foreach (var actor in controlledActors) AdvanceHunger(actor, dt);
        foreach (var (actor, job) in crafts.ToArray())
            if ((job.Station is Cell site && !Access(actor, site)) || !job.Valid(this, actor) ||
                job.Advance(this, actor, dt * actor.WorkFactor)) CancelCraft(actor);
        foreach (var a in Uses.Keys.ToArray()) AdvanceUse(a, dt);
        Work(dt);
        Regenerate();
    }
    partial void Work(float dt);
    partial void Changed();
    public List<Worker> Residents = new();
    public HashSet<Cell> Locked = new();
    // Immediate placement is reserved for simulation fixtures; gameplay uses Plan/StartBuild.
    internal bool CanPlace(Actor actor, Cell c, string id, int rotation = 0, bool legacy = false)
    {
        if (!IsControlled(actor) || !Data.Items.TryGetValue(id, out var item) || item.Layer == null ||
            !BuildCost(id).All(p => actor.Bag[p.Key] >= p.Value)) return false;
        var size = legacy ? new Cell(1, 1) : FootprintSize(id, rotation);
        var tiles = FootprintTiles(c, size).ToArray();
        return tiles.Any(actor.Near) && tiles.All(tile => May(actor, tile, Permit.Modify) && !Locked.Contains(tile) && PlanAt(tile) == null) &&
            FreeSite(c, id, size);
    }
    bool FreeSite(Cell c, string id, Cell size)
    {
        var item = Data.Items[id];
        return FootprintTiles(c, size).All(tile =>
            Inside(tile) && Ground(tile) != "water" && !Fields.ContainsKey(tile) &&
            (item.Layer == "floor" ? !Floors.Contains(tile) && !Natural(tile) :
            item.Layer != null && At(tile) == null && (item.Walkable || !Occupied(tile))));
    }
    internal bool Place(Actor actor, Cell c, string id, int rotation = 0, bool legacy = false)
    {
        if (!CanPlace(actor, c, id, rotation, legacy)) return false;
        foreach (var (material, count) in BuildCost(id)) actor.Bag.Remove(material, count);
        Train(actor, Role.Build); Install(c, id, legacy ? new Cell(1, 1) : FootprintSize(id, rotation), rotation); return true;
    }
    void Install(Cell c, string id, Cell size, int rotation = 0)
    {
        // A floor laid underneath an existing object does not change its title or grants.
        if (At(c) == null)
            Grants.RemoveAll(g => FootprintTiles(c, size).Contains(g.Site));
        if (Data.Items[id].Layer == "floor") Floors.Add(c);
        else
        {
            Objects.Add(c, id);
            RememberFootprint(c, id, size, rotation);
        }
        if (id == "chest") { Chests.Add(c, new(100)); Policies[c] = new(); }
        if (IsStation(id)) Stations[c] = new();
        Changed();
    }
    public bool Remove(Actor actor, Cell c)
    {
        c = AnchorAt(c);
        if (!IsControlled(actor) || Shops.ContainsKey(c) || !May(actor, c, Permit.Modify)) return false;
        if (Stations.TryGetValue(c, out var station) && !station.Empty) return false;
        if (!NearObject(actor, c) || SiteLocked(c) || Natural(c) ||
            (Chests.TryGetValue(c, out var chest) && chest.Items.Count > 0)) return false;
        var id = At(c) ?? (Floors.Contains(c) ? "floor" : null);
        if (id == null) return false;
        var recovered = BuildCost(id);
        if (recovered.Values.Sum() > actor.Bag.Free) return false;
        foreach (var (material, count) in recovered) actor.Bag.Add(material, count);
        if (!Objects.Remove(c)) Floors.Remove(c);
        objectFootprints.Remove(c);
        CloseOffice(c); Grants.RemoveAll(g => g.Site == c);
        Owners.Remove(c); Unclaimed.Remove(c);
        Chests.Remove(c);
        Policies.Remove(c); Stations.Remove(c);
        Closed.Remove(c);
        Changed();
        return true;
    }
}
