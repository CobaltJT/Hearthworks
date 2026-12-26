using Godot;
using System.Collections.Generic;
using System.Linq;

// The action names are the contract with project.godot's Input Map.
// Neither the simulation nor input dispatch relies on a particular key.
internal static class Controls
{
    internal static readonly StringName MoveUp = new("move_up"), MoveLeft = new("move_left"),
        MoveDown = new("move_down"), MoveRight = new("move_right"), Run = new("run"), Bulk = new("bulk_modifier");
    internal static readonly StringName Interact = new("interact"), Inspect = new("inspect_actions"),
        MarkHarvest = new("mark_harvest"), Craft = new("open_craft"), Plan = new("open_plan"), Rotate = new("rotate_plan"),
        Town = new("open_town"), Rooms = new("toggle_rooms"), People = new("open_people"), Society = new("open_society"),
        ManagementNext = new("cycle_management"), Land = new("open_land"), World = new("open_world"), Visitors = new("open_visitors"), Cancel = new("cancel"),
        Pause = new("toggle_pause"), Speed = new("cycle_speed"), Save = new("save_game"), Load = new("load_game"),
        DevPanel = new("dev_panel"), DevConsole = new("dev_console"), DevBackspace = new("dev_backspace"),
        Primary = new("pointer_primary"), Secondary = new("pointer_secondary");

    internal static bool Pressed(InputEvent e, StringName action, bool allowEcho = false) => e.IsActionPressed(action, allowEcho);
    internal static bool Held(StringName action) => Input.IsActionPressed(action);
    internal static Vector2 Move => Input.GetVector(MoveLeft, MoveRight, MoveUp, MoveDown);

    // Query the live map, not the original project defaults. A later settings
    // menu can change InputMap events and the HUD will reflect that immediately.
    internal static string Hint(StringName action)
    {
        var binding = InputMap.ActionGetEvents(action).FirstOrDefault();
        return binding switch
        {
            InputEventKey key => KeyHint(key),
            InputEventMouseButton mouse => WithModifiers(mouse, mouse.ButtonIndex switch
            {
                MouseButton.Left => "LMB",
                MouseButton.Right => "RMB",
                MouseButton.Middle => "MMB",
                _ => mouse.AsText()
            }),
            null => "Unbound",
            _ => binding.AsText()
        };
    }

    static string KeyHint(InputEventKey key)
    {
        Key code = key.Keycode;
        if (code == Key.None && key.PhysicalKeycode != Key.None)
        {
            code = key.PhysicalKeycode;
            // Keyboard layout translation is unavailable in headless tests,
            // and is only implemented on graphical desktop platforms.
            if (DisplayServer.GetName() != "headless" && OS.GetName() is "Linux" or "Windows" or "macOS")
            {
                Key mapped = DisplayServer.KeyboardGetKeycodeFromPhysical(code);
                if (mapped != Key.None) code = mapped;
            }
        }
        if (code == Key.None) code = key.KeyLabel;
        string label = OS.GetKeycodeString(code);
        if (code == Key.Escape) label = "Esc";
        if (string.IsNullOrEmpty(label)) label = key.AsText();
        return WithModifiers(key, label, code);
    }

    static string WithModifiers(InputEventWithModifiers binding, string label, Key code = Key.None)
    {
        var parts = new List<string>();
        if (binding.CtrlPressed && code != Key.Ctrl) parts.Add("Ctrl");
        if (binding.AltPressed && code != Key.Alt) parts.Add("Alt");
        if (binding.ShiftPressed && code != Key.Shift) parts.Add("Shift");
        if (binding.MetaPressed && code != Key.Meta) parts.Add("Meta");
        parts.Add(label);
        return string.Join("+", parts);
    }

    internal static string MovementHint
    {
        get
        {
            string[] keys = { Hint(MoveUp), Hint(MoveLeft), Hint(MoveDown), Hint(MoveRight) };
            return keys.All(k => k.Length == 1) ? string.Concat(keys) : string.Join("/", keys);
        }
    }
}
