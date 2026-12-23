using Godot;
using Hearth;
using System;
using System.Collections.Generic;
using System.Linq;
using V = Godot.Vector2;

public partial class Main : Node2D
{
    World world = new(Catalog.Load(FileAccess.GetFileAsString("res://catalog.json")));
    int benchmarkFrames = -1;
    ulong started;
    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        artPreview = !args.Contains("--classic-art");
        var capture = args.FirstOrDefault(a => a.StartsWith("--art-capture="));
        if (capture != null) { PrepareArtCapture(capture[14..]); return; }
        foreach (var arg in args)
        {
            if (arg.StartsWith("--seed=")) int.TryParse(arg[7..], out seed);
            if (arg.StartsWith("--frames-test="))
            {
                world = World.Workload(world.Data, int.Parse(arg.Split('=')[1]));
                benchmarkFrames = 0; return;
            }
        }
        if (args.Contains("--dev")) { OpenLab(args); return; }
        if (!args.Contains("--fixture")) world = World.Generate(world.Data, seed);
    }
    void ResetView()
    {
        pin = corner = null; follow = null; paint = ""; confirmNew = false; paused = false;
        tab = "Craft"; batches = 0; queued = null; buttons.Clear(); index = person = 0;
    }
    const float Tile = 44;
    V Origin => new V(464, 400) - Screen(world.Player.Position);
    static V Screen(System.Numerics.Vector2 v) => new(v.X * Tile, v.Y * Tile);
    V Pos(Cell c) => Origin + Screen(c.Center);
    V Mouse => GetLocalMousePosition();
    Cell CellAt(V point) => Cell.At(new((point.X - Origin.X) / Tile, (point.Y - Origin.Y) / Tile));
    Cell Target => CellAt(Mouse);
    public int PackCount(string id) => Bag[id];
    public string ActivePrompt() => Prompt();
    public float ActiveProgress() => WorkProgress() ?? -1f;
    const float PlayerWalkSpeed = 2.5f, PlayerRunSpeed = 5f;
    static int KeyDown(Key k) => Input.IsPhysicalKeyPressed(k) ? 1 : 0;
    readonly List<(Rect2 Bounds, Action Click)> buttons = new();
    string tab = "Craft", selected = "bench", message = "";
    Cell context;
    bool debug, maintain = true;
    int amount = 20, productIndex, page;
    float notice;
    Recipe? queued;
    int batches;
    Inventory Bag => world.Player.Bag;
    string NameOf(string id) => world.Data.Items[id].Name;
    Cell? Nearby(Recipe recipe) => world.Objects.Where(p => p.Value == recipe.Station && world.Ready(p.Key, recipe) && world.Player.Near(p.Key)
        && world.Access(world.Player, p.Key) && !world.Locked.Contains(p.Key)).Select(p => (Cell?)p.Key).FirstOrDefault();

    bool automatic, planning, paused;
    int speed = 1, craftPage, buildPage, packPage, storePage, person;
    void SaveGame(bool load)
    {
        try
        {
            var path = ProjectSettings.GlobalizePath("user://settlement.json");
            if (load)
            {
                world = World.Load(world.Data, System.IO.File.ReadAllText(path));
                ResetView(); Say("Settlement loaded");
            }
            else
            {
                System.IO.File.WriteAllText(path + ".tmp", world.Save());
                System.IO.File.Move(path + ".tmp", path, true); Say("Settlement saved");
            }
        }
        catch (Exception ex) { Say("Save or load failed"); GD.PushWarning(ex.Message); }
    }
    void Say(string s) { message = s; notice = 2; }
    void QueueCraft(Recipe r)
    {
        if (world.Current != null) { Say("Finish the current batch first"); return; }
        queued = r;
        batches = KeyDown(Key.Shift) > 0 ? 5 : 1;
    }

    public override void _Process(double delta)
    {
        var dt = (float)Math.Min(delta, .1);
        if (benchmarkFrames >= 0)
        {
            if (benchmarkFrames == 30) started = Time.GetTicksUsec();
            if (benchmarkFrames++ == 330)
            {
                GD.Print($"NPCs {world.Residents.Count} mean frame {(Time.GetTicksUsec() - started) / 300000d:0.000} ms");
                GetTree().Quit();
            }
            dt = 1f / 30;
        }
        notice -= dt;
        if (paused || typing) { QueueRedraw(); return; }
        var dir = new System.Numerics.Vector2(KeyDown(Key.D) - KeyDown(Key.A), KeyDown(Key.S) - KeyDown(Key.W));
        if (dir.LengthSquared() > 0 && !world.Uses.ContainsKey(world.Player)) world.Move(world.Player, System.Numerics.Vector2.Normalize(dir) * (KeyDown(Key.Shift) > 0 ? PlayerRunSpeed : PlayerWalkSpeed) * world.Player.MovementFactor * dt);
        if (tab is "Chest" or "Orders" or "Actions" && !world.Player.Near(context)) tab = "Craft";
        if (lab != null) RunLab(delta);
        else { ProcessBatch(); for (int i = 0; i < speed; i++) world.Tick(dt); }
        ClearMissingFollow();
        QueueRedraw();
    }
    void ClearMissingFollow()
    {
        if (follow != null && !world.Visitors.Contains(follow) && !world.Residents.Contains(follow)) { follow = null; pin = null; }
    }
    void ProcessBatch()
    {
        if (batches > 0 && queued != null && world.Current == null)
        {
            world.Start(queued, Nearby(queued));
            if (world.Current == null)
            {
                Say(queued.Station != null && Nearby(queued) == null ? "Check nearby station level and tools" : "Check materials and bag space");
                batches = 0;
            }
            else batches--;
        }

    }

    void Interact(Cell c)
    {
        int guest = world.Visitors.FindIndex(w => (w.VisitSeat ?? Cell.At(w.Position)) == c);
        if (guest >= 0) { Manage("Visitors"); index = guest; return; }
        if (!world.Player.Near(c)) { Say("Move closer"); return; }
        if (world.Plans.TryGetValue(c, out var plan))
        {
            if (!(plan.Ready ? world.Complete(world.Player, c) : world.Supply(c))) Say("Check materials, worker and clearance");
            return;
        }
        if (world.Shops.ContainsKey(c)) { Manage("Market"); index = Array.IndexOf(world.Chests.Keys.ToArray(), c); return; }
        if (world.Unclaimed.Contains(c)) { world.AssignOwner(c, null); Say("Cache claimed for settlement"); }
        if (!world.Access(world.Player, c)) { Say("Private · M / Works to reassign"); return; }
        if (world.Fields.ContainsKey(c)) { if (!world.Begin(world.Player, c, world.FarmAction(world.Fields[c]))) Say("Growing, busy or missing seed"); return; }
        switch (world.At(c))
        {
            case "oak":
            case "vein":
            case "tree":
            case "rock":
            case "bush":
                if (world.Uses.TryGetValue(world.Player, out var gathering) && gathering.Site == c && gathering.Action.Name == "Gather") break;
                if (!world.Begin(world.Player, c, "Gather")) Say("Busy, reserved, bag full or missing tool");
                break;
            case "bed":
            case "chair":
            case "seat":
            case "door":
                var action = world.Actions(world.Player, c).First();
                if (!world.Begin(world.Player, c, action.Name)) Say("Busy or blocked"); break;
            case string id when world.IsStation(id):
                productIndex = 0; automatic = demand = false;
                context = c; tab = "Orders";
                if (world.Orders.TryGetValue(c, out var order))
                {
                    productIndex = Array.IndexOf(Products, order.Recipe);
                    demand = order.ByDemand; automatic = order.Auto; amount = order.Target; maintain = order.Maintain;
                }
                break;
            case "chest": context = c; tab = "Chest"; break;
            default: Say("Click a tree, rock, chest or bench"); break;
        }
    }

    public override void _Input(InputEvent e)
    {
        if (lab != null && DevInput(e)) return;
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            switch (k.Keycode)
            {
                case Key.V: world.EvaluateTown(); Manage("Visitors"); break;
                case Key.H: Manage("Goals"); break;
                case Key.M: Manage("People"); break;
                case Key.L: Manage("Land"); break;
                case Key.N: Manage("World"); break;
                case Key.I:
                    if (world.Player.Near(Target) && (world.At(Target) != null || world.Fields.ContainsKey(Target))) { context = Target; tab = "Actions"; actionPage = 0; }
                    else Say("Point at a nearby object");
                    break;
                case Key.F5: SaveGame(false); break;
                case Key.F9: SaveGame(true); break;
                case Key.Space: paused = !paused; break;
                case Key.F: speed = speed == 1 ? 4 : 1; break;
                case Key.P: planning = tab != "Build" || !planning; tab = "Build"; break;
                case Key.Escape: pin = corner = null; follow = null; paint = ""; world.Cancel(world.Player); batches = 0; world.Current = null; tab = "Craft"; break;
                case Key.C: tab = "Craft"; break;
                case Key.B: planning = false; tab = "Build"; break;
                case Key.T: tab = "Town"; break;
                case Key.R: debug = !debug; break;
                case Key.E: Interact(Target); break;
                case Key.G:
                    if (world.Player.Near(Target) && world.Natural(Target))
                    {
                        if (!world.Gathering.Add(Target)) world.Gathering.Remove(Target);
                    }
                    else Say("Point at a nearby tree or rock");
                    break;
            }
        }
        if (e is not InputEventMouseButton { Pressed: true } click) return;
        var cell = CellAt(click.Position);
        if (click.ButtonIndex == MouseButton.Left)
            foreach (var b in buttons)
                if (b.Bounds.HasPoint(click.Position)) { b.Click(); return; }
        if (click.Position.X >= 928) return;
        if (click.ButtonIndex == MouseButton.Right && tab == "Build")
        {
            if (!(world.Plans.ContainsKey(cell) ? world.Unplan(cell) : world.Remove(cell))) Say("Move closer, empty chest or wait for worker");
        }
        if (click.ButtonIndex != MouseButton.Left) return;
        if (tab == "Manage" && section == "Projects" && choosingSite) { commission = cell; choosingSite = false; Locate(cell); return; }
        if (tab == "Manage" && section is "Land" or "Gardens" && paint != "") { Paint(cell); return; }
        if (tab != "Build") Interact(cell);
        else if (!(planning ? world.Plan(cell, selected) : world.Place(cell, selected))) Say("Check distance, stock and free space");
    }

    static Color Ink(string hex) => new(hex);
    void Box(float x, float y, float width, float height, string color) =>
        DrawRect(new(x, y, width, height), Ink(color));
    void TextAt(float x, float y, string text, int size = 16, string color = "fff3d3") =>
        DrawString(ThemeDB.FallbackFont, new(x, y), text, HorizontalAlignment.Left, -1, size, Ink(color));
    void Button(float x, float y, float width, string label, Action action, bool active = false, int height = 37)
    {
        var rect = new Rect2(x, y, width, height);
        buttons.Add((rect, action));
        DrawRect(rect, Ink(active ? "e9b564" : rect.HasPoint(Mouse) ? "436262" : "293f43"));
        TextAt(x + 10, y + height / 2 + 6, label, 15, active ? "182729" : "fff3d3");
    }

    public override void _Draw()
    {
        Landscape();
        if (!panel) Hud();
        if (lab != null) DrawLab();
    }
}
