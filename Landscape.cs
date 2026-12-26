using Godot;
using Hearth;
using System.Linq;
using V = Godot.Vector2;

public partial class Main
{
    float? WorkProgress()
    {
        if (world.Uses.TryGetValue(LocalActor, out var use) && use.Action.Duration > 0)
            return Mathf.Clamp(1 - use.Left / use.Action.Duration, 0, 1);
        if (world.CraftFor(LocalActor) is { Duration: > 0 } craft)
            return Mathf.Clamp(1 - craft.Remaining / craft.Duration, 0, 1);
        return null;
    }
    void WorkRing(V p, float progress)
    {
        DrawCircle(p, 22, Ink("152625"), false, 6, true);
        DrawCircle(p, 22, Ink("e5d7b16e"), false, 2, true);
        if (progress > 0)
            DrawArc(p, 22, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * progress, 48, Ink("ffda66"), 4, true);
    }
    Cell? RestSite(Actor actor) =>
        actor is Worker w ? w.VisitSeat ?? w.LeisureSeat ??
            (world.Uses.TryGetValue(w, out var use) && use.Action.Name is "Sleep" or "Sit" ? use.Site : (Cell?)null) : null;
    V ActorScreen(Actor actor) =>
        RestSite(actor) is Cell seat ? Pos(seat) + new V(0, 3) : Origin + Screen(actor.Position);
    Rect2 FootprintBounds(Cell anchor, Cell size) =>
        new(Pos(anchor) - new V(Tile / 2, Tile / 2), new V(Tile * size.X, Tile * size.Y));
    Rect2 ActionBounds(Cell site)
    {
        if (world.PlanAt(site) != null)
            return FootprintBounds(world.PlanAnchorAt(site), world.PlanSize(site));
        return FootprintBounds(world.AnchorAt(site), world.ObjectSize(site));
    }
    void PlanOrientation(Rect2 bounds, string id, Cell size, int rotation, string color)
    {
        if (size.X * size.Y <= 1) return;
        // A short line on the head/front edge distinguishes 180° rotations.
        var normal = new V(0, id == "bed" ? -1 : 1).Rotated(rotation * Mathf.Pi / 2);
        var half = bounds.Size / 2;
        var edge = bounds.GetCenter() + normal * (Mathf.Abs(normal.X) * half.X + Mathf.Abs(normal.Y) * half.Y - 5);
        var cross = normal.Orthogonal() * 13;
        DrawLine(edge - cross, edge + cross, Ink(color), 3, true);
    }
    void Landscape()
    {
        Box(0, 0, 928, 800, "314e46");
        var gardenTiles = artPreview ? world.Gardens.SelectMany(g => g.Tiles()).ToHashSet() : null;
        // The larger map need not redraw thousands of off-screen ground tiles.
        Cell firstVisible = CellAt(new V(-44, -44)), lastVisible = CellAt(new V(972, 844));
        for (int y = System.Math.Max(0, firstVisible.Y); y <= System.Math.Min(World.Height - 1, lastVisible.Y); y++)
            for (int x = System.Math.Max(0, firstVisible.X); x <= System.Math.Min(World.Width - 1, lastVisible.X); x++)
            {
                Cell c = new(x, y);
                V p = Pos(c);
                if (p.X < -24 || p.Y < -24 || p.X > 954 || p.Y > 825) continue;
                int seed = (x * 71 + y * 137 + x * y * 3) % 37;
                if (artPreview && !world.Fields.ContainsKey(c))
                {
                    PreviewGround(c, p, gardenTiles!.Contains(c));
                    if (tab == "Build")
                    {
                        var bounds = new Rect2(p - new V(Tile / 2, Tile / 2), new(Tile, Tile));
                        DrawRect(bounds, Ink(world.Open(c) ? "26382c33" : "6d3e2d88"), false, 1);
                    }
                    continue;
                }
                Box(p.X - 22, p.Y - 22, 45, 45, world.Ground(c) switch { "water" => "498999", "soil" => "af8859", "rocky" => "9d9f89", "forest" => "659359", _ => seed % 3 == 0 ? "87ae70" : "8bb174" });
                if (world.Ground(c) == "water") { Box(p.X - 10, p.Y + seed % 9, 19, 2, "89bfbd"); continue; }
                if (world.Fields.TryGetValue(c, out var plot))
                {
                    Box(p.X - 21, p.Y - 21, 42, 42, plot.Prepared ? "765134" : "98683d");
                    int size = world.Stage(plot);
                    for (int k = -1; k <= 1; k++)
                    {
                        Box(p.X - 18, p.Y + k * 12, 36, 3, "553a26");
                        if (size > 0) for (int j = -1; j <= 1; j++) DrawCircle(p + new V(j * 11, k * 12), size + 1, Ink(size == world.Data.Crops[plot.Crop].Stages ? "ffc558" : "9ccf65"));
                    }
                    continue;
                }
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
            Cell size = world.ObjectSize(cell);
            if (p.X < -40 - Tile * (size.X - 1) || p.X > 968 || p.Y < -40 - Tile * (size.Y - 1) || p.Y > 850) continue;
            void Rect(int x, int y, int w, int h, string col) => Box(p.X + x, p.Y + y, w, h, col);
            void Dot(int x, int y, int r, string col) => DrawCircle(p + new V(x, y), r, Ink(col));
            if (size.X * size.Y > 1 && (id == "bed" || id == "bench"))
            {
                DrawSizedFurniture(p, id, size, world.ObjectRotation(cell));
                if (world.Orders.ContainsKey(cell)) Dot(16, -17, 5, "ffcf62");
                continue;
            }
            if (artPreview && PreviewObject(p, id, cell))
            {
                if (world.Gathering.Contains(cell) || world.Orders.ContainsKey(cell)) Dot(16, -17, 5, "ffcf62");
                continue;
            }
            Rect(-17, 11, 36, 9, "2e453c50");
            switch (id)
            {
                case "bush": Dot(0, 0, 16, "356243"); Dot(-6, -3, 4, "ef5961"); Dot(6, 4, 4, "dd3542"); break;
                case "lamp": Rect(-3, -8, 6, 24, "57432a"); Dot(0, -8, 13, "f4bb55"); Dot(0, -8, 7, "fff8c0"); break;
                case "cabinet": Rect(-18, -19, 36, 38, "663e2a"); Rect(-15, -16, 30, 30, "ad7749"); Rect(-1, -16, 2, 30, "693e25"); break;
                case "oak": Dot(0, -8, 26, "194735"); goto case "tree";
                case "vein": Dot(0, 0, 21, "eeb754"); goto case "rock";
                case "tree":
                    Rect(-5, -6, 10, 24, "644734");
                    Dot(0, -7, 22, "295849"); Dot(-10, -11, 14, "357454");
                    Dot(9, -12, 13, "418559"); Dot(-2, -24, 14, "549657");
                    Dot(-6, -29, 7, "70ac59"); break;
                case "rock":
                    Dot(1, 3, 16, "505e61"); Dot(-4, -2, 13, "87938e");
                    Dot(8, 5, 9, "707e81"); Rect(-10, -10, 10, 4, "bec5b0"); break;
                case "brick":
                    Rect(-22, -21, 44, 43, "455557");
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) Rect(-21 + j * 22, -20 + i * 14, 20, 12, i == 0 ? "b6bca9" : "808c87");
                    break;
                case "hedge": case "planter": Rect(-13, 2, 26, 15, "b27650"); Dot(-7, -8, 12, "62893b"); Dot(6, -6, 12, "96bf58"); Dot(4, -11, 4, "fff5aa"); break;
                case "rug": Rect(-20, -19, 40, 38, "994968"); Rect(-16, -15, 32, 30, "cb9268"); break;
                case "ornate": Rect(-18, -16, 36, 32, "9a5134"); Rect(-18, -6, 36, 5, "ffd15f"); Dot(0, 0, 5, "ffdb72"); break;
                case "rack": case "jig": case "kit": case "wheel": Rect(-18, -16, 36, 32, "45565b"); TextAt(p.X - 15, p.Y + 4, world.At(cell)!, 11, Gold); break;
                case "seat":
                case "chair":
                    Rect(-12, -16, 24, 32, "644734"); Rect(-10, -5, 20, 18, "d09258"); break;
                case "counter":
                    Rect(-21, -12, 42, 30, "543d31"); Rect(-20, -17, 40, 25, "bd8a55");
                    Rect(-20, 6, 40, 4, "e0b27a"); Rect(-14, 11, 6, 4, "a87245"); Rect(8, 11, 6, 4, "a87245");
                    break;
                case "barrel":
                    Rect(-15, -12, 30, 29, "8c5c37"); Dot(0, -11, 15, "633d2c"); Dot(0, -11, 11, "bc8a55");
                    Rect(-15, 0, 30, 4, "596266"); Rect(-15, 11, 30, 4, "596266"); break;
                case "table":
                    Rect(-19, -11, 38, 30, "593e32"); Rect(-20, -16, 40, 28, "b77d47"); Dot(6, -6, 6, "f2dba9"); break;
                case "stove":
                    Rect(-17, -18, 34, 36, "4e5153"); Dot(0, -6, 12, "8e9486"); Dot(0, -6, 8, "c8823c");
                    Rect(-9, 8, 18, 6, "f09743"); break;
                case "mason":
                    Rect(-20, -16, 40, 34, "545457"); Rect(-16, -13, 31, 20, "a6aea5"); Rect(-8, -9, 6, 22, "795342"); Rect(-14, -10, 20, 8, "425155"); break;
                case "saw":
                    Rect(-20, -16, 40, 34, "664432"); Rect(-20, -15, 40, 24, "c69155"); Dot(0, -4, 12, "ded8bb"); Dot(0, -4, 5, "667277"); break;
                case "wall":
                    Rect(-22, -20, 44, 42, "643f32"); Rect(-21, -21, 42, 30, "9b6343");
                    Rect(-20, -20, 40, 9, "dfab6c"); Rect(-18, 10, 6, 10, "815038"); break;
                case "door":
                    Rect(-22, -19, 44, 38, "b88657"); Rect(-22, -22, 7, 44, "663f2c");
                    Rect(15, -22, 7, 44, "663f2c"); Rect(-15, 11, 30, 4, "f5ce83"); if (world.Closed.Contains(cell)) Rect(-15, -18, 30, 36, "554034"); break;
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
        foreach (var (site, plan) in world.Plans)
        {
            var size = world.PlanSize(site);
            var bounds = FootprintBounds(site, size).Grow(-1);
            DrawRect(bounds, Ink("19436d99"));
            DrawRect(bounds, Ink(plan.Ready ? "ffe698" : "96e6ff"), false, 2);
            PlanOrientation(bounds, plan.Item, size, plan.Rotation, plan.Ready ? "ffe698" : "96e6ff");
            var p = bounds.GetCenter();
            TextAt(p.X - 16, p.Y + 4, NameOf(plan.Item)[..3], 13);
        }
        if (debug)
        {
            foreach (var c in world.Locked) DrawCircle(Pos(c) + new V(-14, -14), 5, Ink("ec7657"));
            foreach (var a in world.Residents)
            {
                var p = Origin + Screen(a.Position);
                Cell? goal = a.Leisure?.Target ?? a.Personal ?? (a.Step == Step.Idle ? null : a.Step == Step.Deliver ? a.Store : a.Target);
                if (goal is Cell g) DrawLine(p, Pos(g), Ink("ffdfa6"), 2);
                TextAt(p.X - 18, p.Y - 27, world.Uses.TryGetValue(a, out var use) ? use.Action.Name : a.PlanText, 13, "122c32");
            }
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
        if (artPreview)
        {
            foreach (var person in world.Residents.Select(a => (Actor: (Actor)a, Role: 0))
                .Concat(world.Visitors.Select(a => (Actor: (Actor)a, Role: 1)))
                .Append((Actor: LocalActor, Role: 2)).OrderBy(x => ActorScreen(x.Actor).Y))
                PreviewPerson(ActorScreen(person.Actor), person.Actor, person.Role);
        }
        else
        {
            foreach (var a in world.Residents) Person(ActorScreen(a), "63d6cc");
            foreach (var guest in world.Visitors) { var spot = ActorScreen(guest); Person(spot, "cf92ee"); TextAt(spot.X - 12, spot.Y - 26, "Visitor", 14, "ffffff"); }
            Person(new(464, 400), "ffb649");
        }
        if (world.Hour < 6 || world.Hour > 19) Box(0, 0, 928, 800, "13214955");
        foreach (var a in world.Residents)
        {
            string? label = world.Uses.TryGetValue(a, out var action) && action.Action.Name == "Sleep" ? "Zzz" :
                a.Leisure is Leisure leisure ? leisure.Kind switch { LeisureKind.Conversation => "Talk", LeisureKind.Sit => "Rest", _ => "Walk" } : null;
            if (label == null) continue;
            var at = ActorScreen(a) + new V(0, -36);
            if (at.X < 20 || at.X > 905 || at.Y < 15 || at.Y > 770) continue;
            Box(at.X - 19, at.Y - 12, 38, 17, "263c39e8");
            TextAt(at.X - 14, at.Y + 1, label, 13, "e0ebc8");
        }
        if (WorkProgress() is float progress) WorkRing(Origin + Screen(LocalActor.Position), progress);
        if (debug || tab == "Manage" && section is "Land" or "Groves" or "Gardens")
        {
            void Outline(Cell a, Cell b, string color)
            {
                V top = Pos(new Cell(System.Math.Min(a.X, b.X), System.Math.Min(a.Y, b.Y))) - new V(22, 22);
                DrawRect(new(top, new V((System.Math.Abs(a.X - b.X) + 1) * Tile, (System.Math.Abs(a.Y - b.Y) + 1) * Tile)), Ink(color), false, 2);
            }
            foreach (var garden in world.Gardens) Outline(garden.A, garden.B, "b7e873");
            foreach (var g in world.Groves) Outline(g.A, g.B, g.Enabled ? "e3f0aa" : "9b8176");
            if (corner is Cell first && tab == "Manage" && section is "Land" or "Gardens") Outline(first, Target, "ffffff");
        }
        if (pin is Cell waypoint)
        {
            var dest = follow == null ? Pos(waypoint) : ActorScreen(follow);
            var mark = dest.Clamp(new V(24, 118), new V(900, 708));
            DrawCircle(mark, 20, Ink("fff0a7"), false, 3);
            DrawLine(mark, mark + (dest - mark).Normalized() * 24, Ink("fff0a7"), 4);
        }
        if (!artCapturing && !panel && WorkProgress() == null && KeyboardFocus() is InteractionFocus focus)
        {
            V target = focus.Person is Worker actor ? ActorScreen(actor) : Pos(focus.Cell);
            var extent = focus.Person == null ? 21 : 18;
            var marker = focus.Person == null ? ActionBounds(focus.Cell).Grow(-1) :
                new Rect2(target - new V(extent, extent), new V(extent * 2, extent * 2));
            if (focus.Person != null)
            {
                DrawCircle(target, extent, Ink("182729"), false, 5, true);
                DrawCircle(target, extent, Ink("ffda66"), false, 3, true);
            }
            else
            {
                DrawRect(marker, Ink("182729"), false, 5);
                DrawRect(marker, Ink("ffda66"), false, 3);
            }
            // A separate key badge distinguishes the active E target from the
            // mouse's white selection / blue building cursor.
            V badge = new(marker.End.X - 1, marker.Position.Y + 1);
            string label = Controls.Hint(Controls.Interact);
            float width = Mathf.Max(20, ThemeDB.FallbackFont.GetStringSize(label, HorizontalAlignment.Left, -1, 14).X + 10);
            var button = new Rect2(badge - new V(width / 2, 10), new V(width, 20));
            DrawRect(button, Ink("182729"));
            DrawRect(button, Ink("ffda66"), false, 1);
            TextAt(button.Position.X + 5, badge.Y + 5, label, 14, "ffda66");
        }
        if (!artCapturing && Mouse.X < 928)
        {
            bool planning = tab == "Build";
            var size = world.FootprintSize(selected, planRotation);
            var bounds = planning ? FootprintBounds(Target, size) : ActionBounds(Target);
            var col = !planning ? "fff3cd" : (world.CanPlan(LocalActor, Target, selected, planRotation) ? "96e6ff" : "ff6c5e");
            DrawRect(bounds, Ink(col + "44"));
            DrawRect(bounds, Ink(col), false, 3);
            if (planning)
            {
                for (int x = 1; x < size.X; x++) DrawLine(bounds.Position + new V(x * Tile, 0), bounds.Position + new V(x * Tile, bounds.Size.Y), Ink(col), 1);
                for (int y = 1; y < size.Y; y++) DrawLine(bounds.Position + new V(0, y * Tile), bounds.Position + new V(bounds.Size.X, y * Tile), Ink(col), 1);
                PlanOrientation(bounds, selected, size, planRotation, col);
                var p = bounds.GetCenter();
                TextAt(p.X - 17, p.Y + 5, NameOf(selected)[..3], 14, "182729");
            }
        }
    }
}
