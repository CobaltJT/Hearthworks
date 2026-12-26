extends SceneTree
var game
func _initialize():
    game = load("res://Main.tscn").instantiate()
    root.add_child(game)
    run.call_deferred()

func key(code, value = 0):
    var event = InputEventKey.new()
    event.keycode = code
    event.unicode = value
    event.pressed = true
    root.push_input(event, true)

func command(text):
    key(KEY_ENTER)
    for i in text.length():
        key(KEY_NONE, text.unicode_at(i))
    key(KEY_ENTER)

func advance(ticks, expected):
    command("advance %d ticks" % ticks)
    for i in range(500):
        if game.LabStatus() == expected:
            return true
        await process_frame
    return false

func run():
    await process_frame
    await process_frame
    command("place chair 22 18")
    command("resident Free")
    command("set r0 sociability 1")
    command("set r0 ambition 3")
    command("set r0 endurance 1")
    if not await advance(1800, "lab:1800:0:1") or game.LabRoutine(0) != "Relaxing":
        return fail("scheduled rest at midday")
    key(KEY_F1)
    key(KEY_H)
    await process_frame
    await process_frame
    if game.ActivePanel() != "Profile" or game.ActiveRoster() != "Residents":
        return fail("routine visible in resident profile")
    if not await advance(660, "lab:2460:0:1") or game.LabLastBreak(0) != 0:
        return fail("break completes through normal simulation")
    print("PASS resident midday rest and resident profile through Godot")
    quit()

func fail(reason):
    push_error(reason + ": " + game.LabStatus() + " " + game.LabRoutine(0))
    quit(1)
