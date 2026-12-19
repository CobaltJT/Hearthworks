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

func click(x, y):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x, y)
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    root.push_input(event, true)
    await process_frame
    await process_frame

func run():
    await process_frame
    await process_frame
    await click(1180, 36)
    await click(1200, 175)
    await click(1080, 240)
    await click(158, 180)
    if game.LabStatus() != "lab:0:1:0":
        return fail("template preview and placement")
    key(KEY_F5)
    command("visitor Ashen")
    command("move v0 22 17")
    command("invite v0")
    command("advance 60 ticks")
    for i in range(10):
        await process_frame
    if game.LabStatus() != "lab:60:1:1":
        return fail("invitation and step")
    key(KEY_F9)
    await process_frame
    if game.LabStatus() != "lab:0:1:0":
        return fail("paused restore")
    command("reload")
    if game.LabStatus() != "lab:0:0:0":
        return fail("reload")
    print("PASS developer template, commands, advancement, restore and reload")
    quit()

func fail(reason):
    push_error(reason + " " + game.LabStatus())
    quit(1)
