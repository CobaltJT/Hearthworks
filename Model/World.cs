using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Hearth;

public readonly record struct Cell(int X, int Y)
{
    public Vector2 Center => new(X + .5f, Y + .5f);
    public static Cell At(Vector2 v) => new((int)MathF.Floor(v.X), (int)MathF.Floor(v.Y));
    public IEnumerable<Cell> Neighbors()
    {
        yield return new(X + 1, Y);
        yield return new(X - 1, Y);
        yield return new(X, Y + 1);
        yield return new(X, Y - 1);
    }
}

public class Actor(Vector2 position)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Vector2 Position = position;
    public Profile Stats = new();
    public float Hunger, Fatigue;
    public float Nutrition => Math.Clamp(100 - Hunger, 0, 100);
    public float WorkFactor => Nutrition <= 0 ? .4f : Nutrition < 10 ? .7f : 1;
    public float MovementFactor => Nutrition <= 0 ? .5f : 1;
    public Inventory Bag = new(160);
    public bool Near(Cell c) => Vector2.Distance(Position, c.Center) <= 2.6f;
}

public partial class World
{
    public const int Width = 88, Height = 68;
    internal const int LegacyWidth = 44, LegacyHeight = 34;
    internal static readonly Cell Starter = new(22, 17);
    readonly List<Actor> controlledActors = new() { new(new(22.5f, 17.5f)) { Id = Guid.Empty } };
    public Actor Founder => controlledActors[0];
    public IReadOnlyList<Actor> ControlledActors => controlledActors.AsReadOnly();
    public IEnumerable<Actor> Actors => controlledActors.Concat<Actor>(Residents).Concat(Visitors);
    public bool IsControlled(Actor actor) => controlledActors.Contains(actor);
    bool IsPresent(Actor actor) => IsControlled(actor) || actor is Worker worker && (Residents.Contains(worker) || Visitors.Contains(worker));
    bool Occupied(Cell c) => Actors.Any(actor => Touches(actor.Position, c));

    // Register a distinct manual actor in the model; no networking or controller binding here.
    public Actor AddControlledActor(Guid id, Vector2 position, string name)
    {
        if (id == Guid.Empty || id == TownId || Actors.Any(a => a.Id == id) || Money.Accounts.ContainsKey(id) || !Fits(position))
            throw new ArgumentException("Invalid actor identity or position");
        var actor = new Actor(position) { Id = id, Stats = new() { Name = name } };
        controlledActors.Add(actor);
        Money.Get(id);
        return actor;
    }
    public Dictionary<Cell, string> Objects = new();
    public string? At(Cell c) => Objects.GetValueOrDefault(AnchorAt(c));
    public static bool Inside(Cell c) => c.X >= 0 && c.Y >= 0 && c.X < Width && c.Y < Height;
    public bool Open(Cell c) => Inside(c) && Ground(c) != "water" && !Closed.Contains(c) && (At(c) is not string id || Data.Items.GetValueOrDefault(id)?.Walkable == true);
    public World(Catalog data)
    {
        Data = data;
        Issue(TownId, data.Society.Treasury); Issue(Guid.Empty, data.Society.Founder);
        // Keep the small, deterministic constructor fixture; actual terrain is generated separately.
        for (int x = 2; x < LegacyWidth - 1; x += 3)
            for (int y = 2; y < LegacyHeight - 1; y += 3)
                if (Math.Abs(x - 22) >= 5 || Math.Abs(y - 17) > 4)
                    Objects[new(x, y)] = (x + y) % 5 == 0 ? "rock" : "tree";
        Objects[new(20, 17)] = "tree";
        Objects[new(24, 18)] = "rock";
        for (int x = 4; x < LegacyWidth; x += 6) Objects[new(x, 13)] = "bush";
    }

    public static bool Touches(Vector2 v, Cell c) =>
        Math.Abs(v.X - c.Center.X) < .76f && Math.Abs(v.Y - c.Center.Y) < .76f;

    bool Fits(Vector2 v)
    {
        foreach (float dx in new[] { -.26f, .26f })
            foreach (float dy in new[] { -.26f, .26f })
                if (!Open(Cell.At(v + new Vector2(dx, dy)))) return false;
        return true;
    }

    public void Move(Actor actor, Vector2 delta)
    {
        int n = (int)(delta.Length() / .2f) + 1;
        for (int i = 0; i < n; i++)
        {
            var v = actor.Position;
            v.X += delta.X / n;
            if (Fits(v)) actor.Position = v;
            v = actor.Position;
            v.Y += delta.Y / n;
            if (Fits(v)) actor.Position = v;
        }
    }

    public bool Gather(Actor actor, Cell c)
    {
        if (!IsPresent(actor) || (IsControlled(actor) && Locked.Contains(c)) || !actor.Near(c) || !Natural(c)) return false;
        var id = At(c)!;
        var resource = Data.Resources[id];
        if (resource.Tool != null && !actor.Stats.Equipped.ContainsValue(resource.Tool)) return false;
        if (!actor.Bag.Add(resource.Item, resource.Count)) return false;
        if (resource.Regrow > 0) Depleted[c] = new(id, Elapsed + resource.Regrow);
        Log?.Add(Elapsed, "gathered", actor, resource.Item, resource.Count);
        Train(actor, Role.Gather);
        Objects.Remove(c);
        dirtyPaths = true;
        Gathering.Remove(c);
        foreach (var room in Rooms) room.Contents.Remove(c);
        return true;
    }
}
