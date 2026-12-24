using System.Collections.Generic;
namespace Hearth;

public partial class World
{
    // Match Route's adjacent interaction rule. Rebuild once after walkability changes.
    readonly int[,] components = new int[Width, Height];
    bool dirtyPaths = true;
    int Component(Cell c)
    {
        if (!Inside(c)) return 0;
        if (!dirtyPaths) return components[c.X, c.Y];
        System.Array.Clear(components);
        int group = 0;
        var queue = new Queue<Cell>();
        for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++)
            {
                if (components[x, y] != 0 || !Open(new(x, y))) continue;
                components[x, y] = ++group;
                queue.Enqueue(new(x, y));
                while (queue.TryDequeue(out var here))
                    foreach (var n in here.Neighbors())
                    {
                        if (!Inside(n) || components[n.X, n.Y] != 0 || !Open(n)) continue;
                        components[n.X, n.Y] = group;
                        queue.Enqueue(n);
                    }
            }
        dirtyPaths = false;
        return components[c.X, c.Y];
    }
    bool Accessible(Cell from, Cell target)
    {
        int area = Component(from);
        if (area == 0) return false;
        foreach (var n in ApproachTiles(target)) if (Component(n) == area) return true;
        return false;
    }
    bool DoorState(Cell c, bool close)
    {
        dirtyPaths = true;
        return close ? Closed.Add(c) : Closed.Remove(c);
    }
}
