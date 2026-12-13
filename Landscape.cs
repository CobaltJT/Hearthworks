using Godot;
using Hearth;
using System.Linq;
using V = Godot.Vector2;

public partial class Main
{
    void Landscape()
    {
        Box(0, 0, 928, 800, "314e46");
        for (int y = 0; y < World.Height; y++)
            for (int x = 0; x < World.Width; x++)
            {
                Cell c = new(x, y);
                V p = Pos(c);
                if (p.X < -24 || p.Y < -24 || p.X > 954 || p.Y > 825) continue;
                int seed = (x * 71 + y * 137 + x * y * 3) % 37;
                Box(p.X - 22, p.Y - 22, 45, 45, seed % 3 == 0 ? "87ae70" : "8bb174");
                if (seed % 3 != 0)
                {
                    V q = p + new V(seed % 23 - 11, seed % 17 - 8);
                    DrawLine(q, q + new V(-3, -5), Ink("729c60"), 2);
                    DrawLine(q, q + new V(3, -4), Ink("729c60"), 2);
                    if (seed % 7 == 0) DrawCircle(q + new V(3, -5), 2, Ink("ffe4a0"));
                }
                if (world.Floors.Contains(c))
                    for (int i = 0; i < 4; i++) Box(p.X - 22, p.Y - 22 + i * 11, 43, 10, i % 2 == 0 ? "cf9865" : "e0ae78");
                if (tab == "Build") DrawRect(new(p - new V(22, 22), new(44, 44)), Ink("26382c33"), false, 1);
            }
        foreach (var (cell, id) in world.Objects.OrderBy(o => o.Key.Y))
        {
            V p = Pos(cell);
            if (p.X < -40 || p.X > 968 || p.Y < -40 || p.Y > 850) continue;
            void Rect(int x, int y, int w, int h, string col) => Box(p.X + x, p.Y + y, w, h, col);
            void Dot(int x, int y, int r, string col) => DrawCircle(p + new V(x, y), r, Ink(col));
            Rect(-17, 11, 36, 9, "2e453c50");
            switch (id)
            {
                case "tree":
                    Rect(-5, -6, 10, 24, "644734");
                    Dot(0, -7, 22, "295849"); Dot(-10, -11, 14, "357454");
                    Dot(9, -12, 13, "418559"); Dot(-2, -24, 14, "549657");
                    Dot(-6, -29, 7, "70ac59"); break;
                case "rock":
                    Dot(1, 3, 16, "505e61"); Dot(-4, -2, 13, "87938e");
                    Dot(8, 5, 9, "707e81"); Rect(-10, -10, 10, 4, "bec5b0"); break;
                case "wall":
                    Rect(-22, -20, 44, 42, "643f32"); Rect(-21, -21, 42, 30, "9b6343");
                    Rect(-20, -20, 40, 9, "dfab6c"); Rect(-18, 10, 6, 10, "815038"); break;
                case "door":
                    Rect(-22, -19, 44, 38, "b88657"); Rect(-22, -22, 7, 44, "663f2c");
                    Rect(15, -22, 7, 44, "663f2c"); Rect(-15, 11, 30, 4, "f5ce83"); break;
                case "bed":
                    Rect(-16, -21, 32, 42, "6b4834"); Rect(-13, -18, 26, 12, "fff1cc");
                    Rect(-13, -5, 26, 21, "ac4a3c"); Rect(-13, -5, 26, 4, "ee9570"); break;
                case "bench":
                    Rect(-19, -8, 7, 27, "523929"); Rect(12, -8, 7, 27, "523929");
                    Rect(-21, -16, 42, 26, "714831"); Rect(-20, -16, 40, 20, "d89a55");
                    Rect(-9, -12, 4, 14, "775033"); Rect(-14, -13, 15, 6, "49595a");
                    Rect(3, -10, 12, 8, "f9d99b"); break;
                case "chest":
                    Rect(-18, -14, 36, 30, "633d2c"); Rect(-16, -12, 32, 13, "c78545");
                    Rect(-16, 4, 32, 10, "99603b"); Rect(-4, -1, 8, 8, "ffcf62"); break;
            }
            if (world.Gathering.Contains(cell) || world.Orders.ContainsKey(cell)) Dot(16, -17, 5, "ffcf62");
        }
        if (debug)
            foreach (var r in world.Rooms)
            {
                foreach (var c in r.Cells) DrawRect(new(Pos(c) - new V(22, 22), new(44, 44)), Ink("5cfff54b"));
                var p = Pos(r.Cells.First());
                TextAt(p.X - 16, p.Y, "#" + r.Id + " " + r.Label + " · " + r.Size, 14, "142628");
            }
        void Person(V p, string coat)
        {
            DrawCircle(p + new V(2, 7), 14, Ink("243c3955"));
            DrawCircle(p, 14, Ink("253939")); DrawCircle(p, 12, Ink(coat));
            DrawCircle(p + new V(0, -7), 9, Ink("ffcf98"));
            DrawCircle(p + new V(0, -12), 9, Ink("5e3a32"));
            DrawCircle(p + new V(-4, -5), 1.6f, Ink("362a25")); DrawCircle(p + new V(4, -5), 1.6f, Ink("362a25"));
        }
        foreach (var a in world.Residents) Person(Origin + Screen(a.Position), "63d6cc");
        Person(new(464, 400), "ffb649");
        if (Mouse.X < 928)
        {
            var p = Pos(Target);
            var col = tab != "Build" ? "fff3cd" : world.CanPlace(Target, selected) ? "83ffab" : "ff6c5e";
            DrawRect(new(p - new V(22, 22), new(44, 44)), Ink(col + "44"));
            DrawRect(new(p - new V(22, 22), new(44, 44)), Ink(col), false, 3);
            if (tab == "Build") TextAt(p.X - 17, p.Y + 5, NameOf(selected)[..3], 14, "182729");
        }
    }
}
