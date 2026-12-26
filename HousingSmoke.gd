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
    command("template bedroom 11 10")
    command("template bedroom 17 10")
    command("resident Free")
    key(KEY_F1)
    key(KEY_H)
    await process_frame
    await process_frame
    await click(1080, 194)
    if game.ActivePanel() != "Homes":
        return fail("Homes screen")
    await click(1010, 670)
    if game.ManualBedroomCount() != 1:
        return fail("Assign bedroom button")
    await click(1020, 730)
    if game.ManualBedroomCount() != 0:
        return fail("Unassign button")
    print("PASS bedroom assignment and unassignment through People / Home UI")
    quit()

func fail(reason):
    push_error(reason)
    quit(1)
