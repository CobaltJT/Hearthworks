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
        tab = "Craft"; planRotation = 0; batches = 0; queued = null; buttons.Clear(); index = person = 0;
        facing = System.Numerics.Vector2.Zero;
    }
    const float Tile = 44;
    V Origin => new V(464, 400) - Screen(LocalActor.Position);
    static V Screen(System.Numerics.Vector2 v) => new(v.X * Tile, v.Y * Tile);
    V Pos(Cell c) => Origin + Screen(c.Center);
    V Mouse => GetLocalMousePosition();
    Cell CellAt(V point) => Cell.At(new((point.X - Origin.X) / Tile, (point.Y - Origin.Y) / Tile));
    Cell Target => CellAt(Mouse);
    int planRotation;
    public int PackCount(string id) => Bag[id];
    public string ActivePrompt() => Prompt();
    public float ActiveProgress() => WorkProgress() ?? -1f;
    public V ActivePosition() => new(LocalActor.Position.X, LocalActor.Position.Y);
    System.Numerics.Vector2 facing;
    const float PlayerWalkSpeed = 2.5f, PlayerRunSpeed = 5f;
    readonly List<(Rect2 Bounds, Action Click)> buttons = new();
    string tab = "Craft", selected = "bench", message = "";
    Cell context;
    bool debug, maintain = true;
    int amount = 20, productIndex, page;
    float notice;
    Recipe? queued;
    int batches;
    Actor LocalActor => world.Founder;
    Inventory Bag => LocalActor.Bag;
    string NameOf(string id) => world.Data.Items[id].Name;
    Cell? Nearby(Recipe recipe) => world.Objects.Where(p => p.Value == recipe.Station && world.Ready(p.Key, recipe) && world.NearSite(LocalActor, p.Key)
        && world.Access(LocalActor, p.Key) && !world.Locked.Contains(p.Key)).Select(p => (Cell?)p.Key).FirstOrDefault();

    bool automatic, paused;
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
        if (world.CraftFor(LocalActor) != null) { Say("Finish the current batch first"); return; }
        queued = r;
        batches = Controls.Held(Controls.Bulk) ? 5 : 1;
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
        var move = Controls.Move;
        var dir = new System.Numerics.Vector2(move.X, move.Y);
        if (dir.LengthSquared() > 0 && !world.Uses.ContainsKey(LocalActor))
        {
            facing = System.Numerics.Vector2.Normalize(dir);
            world.Move(LocalActor, dir * (Controls.Held(Controls.Run) ? PlayerRunSpeed : PlayerWalkSpeed) * LocalActor.MovementFactor * dt);
        }
        if (tab is "Chest" or "Orders" or "Actions" && !world.NearSite(LocalActor, context)) tab = "Craft";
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
        if (batches > 0 && queued != null && world.CraftFor(LocalActor) == null)
        {
            world.Start(LocalActor, queued, Nearby(queued));
            if (world.CraftFor(LocalActor) == null)
            {
                Say(queued.Station != null && Nearby(queued) == null ? "Check nearby station level and tools" : "Check materials and bag space");
                batches = 0;
            }
            else batches--;
        }

    }

    // Resolve keyboard interaction against the founder, never the mouse. Only
    // actionable cells compete, not every nearby wall or decorative tile.
    readonly record struct InteractionFocus(Cell Cell, Worker? Person, System.Numerics.Vector2 Point);
    InteractionFocus? KeyboardFocus()
    {
        var player = LocalActor;
        var origin = Cell.At(player.Position);
        InteractionFocus? best = null;
        float bestScore = float.PositiveInfinity;
        void Consider(Cell site, Worker? person, System.Numerics.Vector2 point)
        {
            if (person == null && !world.NearSite(player, site)) return;
            var delta = point - player.Position;
            float distance = delta.Length();
            // Bias toward the last movement direction, while still allowing
            // an object immediately alongside the founder to be selected.
            float alignment = distance > .001f ? System.Numerics.Vector2.Dot(delta / distance, facing) : 0;
            float score = distance - .8f * alignment;
            if (score < bestScore - .0001f)
            {
                best = new(site, person, point);
                bestScore = score;
            }
        }
        foreach (var actor in world.Visitors.Concat(world.Residents))
        {
            var site = actor.VisitSeat ?? Cell.At(actor.Position);
            if (player.Near(Cell.At(actor.Position)))
                Consider(site, actor, actor.VisitSeat is Cell seat ? seat.Center : actor.Position);
        }
        // The current interaction radius is 2.6 tiles; only scan its vicinity.
        for (int y = origin.Y - 3; y <= origin.Y + 3; y++)
            for (int x = origin.X - 3; x <= origin.X + 3; x++)
            {
                Cell site = new(x, y);
                if (!World.Inside(site) || !player.Near(site)) continue;
                Cell anchor = world.ResolveSite(site);
                string? id = world.At(anchor);
                if (world.PlanAt(site) != null || world.Shops.ContainsKey(anchor) || world.Unclaimed.Contains(anchor) ||
                    world.Fields.ContainsKey(anchor) || world.Natural(anchor) || world.IsStation(id) ||
                    id is "bed" or "chair" or "seat" or "door" or "chest" ||
                    (id != null && world.ExtraActions.ContainsKey(id) && world.Actions(player, anchor).Any()))
                    Consider(anchor, null, site.Center);
            }
        return best;
    }

    string InteractionHint(InteractionFocus focus)
    {
        if (focus.Person is Worker actor) return "Talk to " + actor.Stats.Name;
        var c = focus.Cell;
        if (world.Plans.TryGetValue(c, out var plan)) return "Build " + NameOf(plan.Item);
        if (world.Shops.ContainsKey(c)) return "Visit stall";
        if (world.Fields.TryGetValue(c, out var field)) return world.FarmAction(field) + " " + field.Crop;
        var id = world.At(c);
        if (world.Natural(c)) return "Gather " + id;
        if (world.IsStation(id)) return "Open " + NameOf(id!);
        if (id == "chest") return world.Unclaimed.Contains(c) ? "Claim storage" : "Open storage";
        var action = world.Actions(LocalActor, c).FirstOrDefault();
        string name = id != null && world.Data.Items.TryGetValue(id, out var item) ? item.Name : id ?? "object";
        return action != null ? action.Name + " " + name : "Interact with " + name;
    }

    // The smoke test can ask what the very same resolver would select.
    public string ActiveInteraction() => KeyboardFocus() is InteractionFocus focus ? InteractionHint(focus) : "";
    public string ActivePanel() => tab == "Manage" ? section : tab;

    void InteractPerson(Worker actor)
    {
        int guest = world.Visitors.IndexOf(actor);
        if (guest >= 0) { Manage("Visitors"); index = guest; return; }
        int resident = world.Residents.IndexOf(actor);
        if (resident >= 0) { Manage("People"); index = resident + 1; }
    }

    void Interact(Cell c, bool includePeople = true)
    {
        if (includePeople)
        {
            var guest = world.Visitors.FirstOrDefault(w => (w.VisitSeat ?? Cell.At(w.Position)) == c);
            if (guest != null) { InteractPerson(guest); return; }
            var resident = world.Residents.FirstOrDefault(w => Cell.At(w.Position) == c && LocalActor.Near(c));
            if (resident != null) { InteractPerson(resident); return; }
        }
        c = world.ResolveSite(c);
        if (!world.NearSite(LocalActor, c)) { Say("Move closer"); return; }
        if (world.Plans.TryGetValue(c, out var plan))
        {
            if (world.Uses.TryGetValue(LocalActor, out var building) && building.Site == c && building.Action.Name.StartsWith("Build ")) return;
            if (!world.StartBuild(LocalActor, c)) Say("Check materials, clearance and reservations");
            return;
        }
        if (world.Shops.ContainsKey(c)) { Manage("Market"); index = Array.IndexOf(world.Chests.Keys.ToArray(), c); return; }
        if (world.Unclaimed.Contains(c)) { world.AssignOwner(LocalActor, c, null); Say("Cache claimed for settlement"); }
        if (!world.Access(LocalActor, c)) { Say($"Private · {Controls.Hint(Controls.People)} / Works to reassign"); return; }
        if (world.Fields.ContainsKey(c)) { if (!world.Begin(LocalActor, c, world.FarmAction(world.Fields[c]))) Say("Growing, busy or missing seed"); return; }
        switch (world.At(c))
        {
            case "oak":
            case "vein":
            case "tree":
            case "rock":
            case "bush":
                if (world.Uses.TryGetValue(LocalActor, out var gathering) && gathering.Site == c && gathering.Action.Name == "Gather") break;
                if (!world.Begin(LocalActor, c, "Gather")) Say("Busy, reserved, bag full or missing tool");
                break;
            case "bed":
            case "chair":
            case "seat":
            case "door":
                var action = world.Actions(LocalActor, c).FirstOrDefault();
                if (action == null || !world.Begin(LocalActor, c, action.Name)) Say("Busy or blocked"); break;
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
            default:
                var extra = world.Actions(LocalActor, c).FirstOrDefault();
                if (extra != null) { if (!world.Begin(LocalActor, c, extra.Name)) Say("Unavailable or busy"); }
                else Say("Approach a tree, rock, chest or bench");
                break;
        }
    }

    // A mapped pointer action keeps the event's position for native mouse
    // clicks; alternate bindings can use the current cursor position.
    V PointerPosition(InputEvent e) => e is InputEventMouseButton click ? click.Position : Mouse;

    public override void _Input(InputEvent e)
    {
        if (lab != null && DevInput(e)) return;
        if (GameplayInput(e)) return;
        bool primary = Controls.Pressed(e, Controls.Primary), secondary = Controls.Pressed(e, Controls.Secondary);
        if (!primary && !secondary) return;
        V point = PointerPosition(e);
        var cell = CellAt(point);
        if (primary)
            foreach (var b in buttons)
                if (b.Bounds.HasPoint(point)) { b.Click(); return; }
        if (point.X >= 928) return;
        if (secondary && tab == "Build")
        {
            if (!(world.PlanAt(cell) != null ? world.Unplan(LocalActor, world.PlanAnchorAt(cell)) : world.Remove(LocalActor, world.AnchorAt(cell)))) Say("Move closer, empty chest or wait for worker");
            return;
        }
        if (!primary) return;
        if (tab == "Manage" && section == "Projects" && choosingSite) { commission = cell; choosingSite = false; Locate(cell); return; }
        if (tab == "Manage" && section is "Land" or "Gardens" && paint != "") { Paint(cell); return; }
        if (tab != "Build") Interact(cell);
        else if (!world.Plan(LocalActor, cell, selected, planRotation)) Say("Choose an unoccupied build site");
    }

    bool GameplayInput(InputEvent e)
    {
        if (Controls.Pressed(e, Controls.Visitors)) { world.EvaluateTown(); Manage("Visitors"); }
        else if (Controls.Pressed(e, Controls.Society)) Manage("Goals");
        else if (Controls.Pressed(e, Controls.People)) Manage("People");
        else if (Controls.Pressed(e, Controls.Land)) Manage("Land");
        else if (Controls.Pressed(e, Controls.World)) Manage("World");
        else if (Controls.Pressed(e, Controls.Inspect))
        {
            if (world.NearSite(LocalActor, Target) && (world.At(Target) != null || world.Fields.ContainsKey(Target) || world.PlanAt(Target) != null))
            { context = world.ResolveSite(Target); tab = "Actions"; actionPage = 0; }
            else Say("Point at a nearby object");
        }
        else if (Controls.Pressed(e, Controls.Save)) SaveGame(false);
        else if (Controls.Pressed(e, Controls.Load)) SaveGame(true);
        else if (Controls.Pressed(e, Controls.Pause)) paused = !paused;
        else if (Controls.Pressed(e, Controls.Speed)) speed = speed == 1 ? 4 : 1;
        else if (Controls.Pressed(e, Controls.Plan)) tab = "Build";
        else if (Controls.Pressed(e, Controls.Cancel))
        {
            pin = corner = null; follow = null; paint = "";
            world.Cancel(LocalActor); batches = 0; tab = "Craft";
        }
        else if (Controls.Pressed(e, Controls.Craft)) tab = "Craft";
        else if (Controls.Pressed(e, Controls.Town)) tab = "Town";
        else if (Controls.Pressed(e, Controls.Rooms)) debug = !debug;
        else if (Controls.Pressed(e, Controls.Rotate)) { if (tab == "Build") RotatePlan(); }
        else if (Controls.Pressed(e, Controls.Interact))
        {
            if (KeyboardFocus() is InteractionFocus focus)
            {
                if (focus.Person is Worker actor) InteractPerson(actor);
                else Interact(focus.Cell, includePeople: false);
            }
            else Say("Move closer to something you can interact with");
        }
        else if (Controls.Pressed(e, Controls.MarkHarvest))
        {
            if (LocalActor.Near(Target) && world.Natural(Target))
            {
                if (!world.Gathering.Add(Target)) world.Gathering.Remove(Target);
            }
            else Say("Point at a nearby tree or rock");
        }
        else return false;
        return true;
    }

    void RotatePlan()
    {
        var size = world.FootprintSize(selected, 0);
        if (size.X != size.Y) planRotation = (planRotation + 1) % 4;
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
