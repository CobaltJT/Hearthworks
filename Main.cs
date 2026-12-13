using Godot;
using Hearth;
using System;
using System.Collections.Generic;
using System.Linq;
using V = Godot.Vector2;

public partial class Main : Node2D
{
    readonly World world = new(Catalog.Load(FileAccess.GetFileAsString("res://catalog.json")));
    const float Tile = 44;
    V Origin => new V(464, 400) - Screen(world.Player.Position);
    static V Screen(System.Numerics.Vector2 v) => new(v.X * Tile, v.Y * Tile);
    V Pos(Cell c) => Origin + Screen(c.Center);
    V Mouse => GetLocalMousePosition();
    Cell CellAt(V point) => Cell.At(new((point.X - Origin.X) / Tile, (point.Y - Origin.Y) / Tile));
    Cell Target => CellAt(Mouse);
    public int PackCount(string id) => Bag[id];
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
    Cell? Bench => world.Objects.Where(p => p.Value == "bench" && world.Player.Near(p.Key)
        && !world.Locked.Contains(p.Key)).Select(p => (Cell?)p.Key).FirstOrDefault();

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
        var dir = new System.Numerics.Vector2(KeyDown(Key.D) - KeyDown(Key.A), KeyDown(Key.S) - KeyDown(Key.W));
        if (dir.LengthSquared() > 0) world.Move(world.Player, System.Numerics.Vector2.Normalize(dir) * 5 * dt);
        if (tab is "Chest" or "Orders" && !world.Player.Near(context)) tab = "Craft";
        if (batches > 0 && queued != null && world.Current == null)
        {
            world.Start(queued, queued.Station == null ? null : Bench);
            if (world.Current == null)
            {
                Say(queued.Station != null && Bench == null ? "Stand near a free workbench" : "Check materials and bag space");
                batches = 0;
            }
            else batches--;
        }
        world.Tick(dt);
        notice -= dt;
        QueueRedraw();
    }

    void Interact(Cell c)
    {
        if (!world.Player.Near(c)) { Say("Move closer"); return; }
        switch (world.At(c))
        {
            case "tree":
            case "rock":
                if (!world.Gather(world.Player, c)) Say("Reserved or bag full");
                break;
            case "bench":
                context = c; tab = "Orders";
                if (world.Orders.TryGetValue(c, out var order))
                {
                    productIndex = Array.IndexOf(Products, order.Recipe);
                    amount = order.Target; maintain = order.Maintain;
                }
                break;
            case "chest": context = c; tab = "Chest"; break;
            default: Say("Click a tree, rock, chest or bench"); break;
        }
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            switch (k.Keycode)
            {
                case Key.Escape: case Key.C: tab = "Craft"; break;
                case Key.B: tab = "Build"; break;
                case Key.T: tab = "Town"; break;
                case Key.R: debug = !debug; break;
                case Key.E: Interact(Target); break;
                case Key.G:
                    if (world.Player.Near(Target) && world.At(Target) is "tree" or "rock")
                    {
                        if (!world.Gathering.Add(Target)) world.Gathering.Remove(Target);
                    }
                    else Say("Point at a nearby tree or rock");
                    break;
            }
        }
        if (e is not InputEventMouseButton { Pressed: true } click) return;
        var cell = CellAt(click.Position);
        if (click.Position.X >= 928)
        {
            if (click.ButtonIndex == MouseButton.Left)
                foreach (var b in buttons)
                    if (b.Bounds.HasPoint(click.Position)) { b.Click(); break; }
            return;
        }
        if (click.ButtonIndex == MouseButton.Right && tab == "Build")
        {
            if (!world.Remove(cell)) Say("Move closer, empty chest or wait for worker");
        }
        if (click.ButtonIndex != MouseButton.Left) return;
        if (tab != "Build") Interact(cell);
        else if (!world.Place(cell, selected)) Say("Check distance, stock and free space");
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
        Hud();
    }
}
