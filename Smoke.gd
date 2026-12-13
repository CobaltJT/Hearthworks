extends SceneTree

var game

func click(x, y, button = MOUSE_BUTTON_LEFT):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x, y)
    event.button_index = button
    event.pressed = true
    root.push_input(event, true)

func key(code):
    var event = InputEventKey.new()
    event.keycode = code
    event.pressed = true
    root.push_input(event, true)

func _initialize():
    game = load("res://Main.tscn").instantiate()
    root.add_child(game)
    run.call_deferred()

func run():
    await process_frame
    await process_frame
    click(376, 400)
    if game.PackCount("wood") != 8:
        return fail("Harvest")
    click(1000, 310)
    await create_timer(1.3).timeout
    if game.PackCount("bench") != 1:
        return fail("Craft menu")
    click(1100, 220)
    await process_frame
    await process_frame
    click(420, 356)
    if game.PackCount("bench") != 0:
        return fail("Build menu")
    click(420, 356, MOUSE_BUTTON_RIGHT)
    if game.PackCount("bench") != 1:
        return fail("Demolition")
    print("PASS scene input, craft menu, placement and demolition")
    if "--check-save" in OS.get_cmdline_user_args():
        if FileAccess.file_exists("user://settlement.json"):
            return fail("Use a fresh test data directory")
        key(KEY_F5)
        click(420, 356)
        if game.PackCount("bench") != 0:
            return fail("Post-save change")
        key(KEY_F9)
        if game.PackCount("bench") != 1:
            return fail("Reload")
        key(KEY_T)
        await process_frame
        await process_frame
        key(KEY_P)
        await process_frame
        await process_frame
        click(420, 356)
        if game.PackCount("bench") != 1:
            return fail("Blueprint charged early")
        key(KEY_ESCAPE)
        click(420, 356)
        if game.PackCount("bench") != 0:
            return fail("Supply blueprint")
        click(420, 356)
        click(420, 356)
        await process_frame
        await process_frame
        print("PASS save, load, town, blueprint and station menus")
    quit()

func fail(reason):
    push_error(reason)
    quit(1)
