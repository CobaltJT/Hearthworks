extends SceneTree

var game
func _initialize():
    game = load("res://Main.tscn").instantiate()
    root.add_child(game)
    run.call_deferred()

func bind_key(action, code, physical = false):
    InputMap.action_erase_events(action)
    var event = InputEventKey.new()
    if physical:
        event.physical_keycode = code
    else:
        event.keycode = code
    InputMap.action_add_event(action, event)

func bind_button(action, button):
    InputMap.action_erase_events(action)
    var event = InputEventMouseButton.new()
    event.button_index = button
    InputMap.action_add_event(action, event)

func key(code, value = 0, echo = false):
    var event = InputEventKey.new()
    event.keycode = code
    event.unicode = value
    event.pressed = true
    event.echo = echo
    root.push_input(event, true)

func hold(code, down, physical = false):
    var event = InputEventKey.new()
    event.keycode = code
    if physical:
        event.physical_keycode = code
    event.pressed = down
    Input.parse_input_event(event)
    Input.flush_buffered_events()

func click(x, y, button = MOUSE_BUTTON_LEFT):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x, y)
    event.button_index = button
    event.pressed = true
    root.push_input(event, true)

func run():
    await process_frame
    await process_frame
    for action in ["move_up", "move_left", "move_down", "move_right", "run", "bulk_modifier",
        "interact", "inspect_actions", "mark_harvest", "open_craft", "open_plan", "rotate_plan",
        "open_town", "toggle_rooms", "open_people", "open_society", "open_land", "cycle_management", "open_world", "open_visitors",
        "cancel", "toggle_pause", "cycle_speed", "save_game", "load_game", "pointer_primary", "pointer_secondary",
        "dev_panel", "dev_console", "dev_backspace"]:
        if not InputMap.has_action(action) or InputMap.action_get_events(action).is_empty():
            return fail("Missing project binding: " + action)
    if "--dev" in OS.get_cmdline_user_args():
        return await dev_test()

    bind_key("interact", KEY_J)
    bind_key("cancel", KEY_K)
    if not game.ActivePrompt().begins_with("J  Gather"):
        return fail("HUD must show live remapped interaction: " + game.ActivePrompt())
    key(KEY_E)
    if game.ActiveProgress() >= 0:
        return fail("Old interaction key remained active")
    key(KEY_J, 0, true)
    if game.ActiveProgress() >= 0:
        return fail("Echo should not trigger action")
    key(KEY_J)
    if game.ActiveProgress() < 0 or not game.ActivePrompt().contains("K cancel"):
        return fail("Remapped interaction or cancel hint")
    key(KEY_ESCAPE)
    if game.ActiveProgress() < 0:
        return fail("Old cancel key remained active")
    key(KEY_K)
    if game.ActiveProgress() >= 0:
        return fail("Remapped cancellation did not stop work")
    key(KEY_J)
    for frame in range(360):
        if game.PackCount("wood") != 0:
            break
        await create_timer(0.02).timeout
    if game.PackCount("wood") != 8:
        return fail("Remapped interaction did not gather")

    # Movement polls the remapped Input Map action, not physical WASD.
    bind_key("move_right", KEY_RIGHT)
    var first = game.ActivePosition()
    hold(KEY_D, true, true)
    await create_timer(0.3).timeout
    hold(KEY_D, false, true)
    if game.ActivePosition().distance_to(first) > 0.02:
        return fail("Original physical movement key still active")
    hold(KEY_RIGHT, true)
    await create_timer(0.35).timeout
    hold(KEY_RIGHT, false)
    var walked = game.ActivePosition().x - first.x
    if walked < 0.25:
        return fail("Remapped movement did not move actor")
    bind_key("run", KEY_X)
    var before_run = game.ActivePosition()
    hold(KEY_X, true)
    hold(KEY_RIGHT, true)
    await create_timer(0.35).timeout
    hold(KEY_RIGHT, false)
    hold(KEY_X, false)
    if game.ActivePosition().x - before_run.x < walked * 1.4:
        return fail("Remapped run modifier did not increase movement speed")

    # Change pointer and batch bindings without touching the application code.
    bind_button("pointer_primary", MOUSE_BUTTON_MIDDLE)
    bind_key("bulk_modifier", KEY_U)
    click(1000, 310)
    await process_frame
    if game.ActiveProgress() >= 0:
        return fail("Old pointer binding remained active")
    hold(KEY_U, true)
    click(1000, 310, MOUSE_BUTTON_MIDDLE)
    hold(KEY_U, false)
    for i in range(12):
        if game.ActiveProgress() >= 0:
            break
        await process_frame
    if not game.ActivePrompt().contains("4 queued"):
        return fail("Remapped pointer/bulk action did not queue five crafts: " + game.ActivePrompt())
    key(KEY_K)

    bind_key("open_plan", KEY_Z)
    key(KEY_B)
    key(KEY_P)
    if game.ActivePanel() != "Craft":
        return fail("Old planning bindings remained active")
    key(KEY_Z)
    if game.ActivePanel() != "Build":
        return fail("Remapped plan action did not open planning")
    bind_key("cycle_management", KEY_U)
    key(KEY_U)
    if game.ActiveManagementGroup() != "Settlement":
        return fail("Remapped management shortcut did not open settlement")
    key(KEY_TAB)
    if game.ActiveManagementGroup() != "Settlement":
        return fail("Old Tab binding remained active")
    key(KEY_U)
    if game.ActiveManagementGroup() != "People":
        return fail("Remapped management cycle did not switch section")
    print("PASS runtime InputMap remapping, live HUD, echo, cancel, movement/run, pointer, bulk modifier and plan")
    quit()

func dev_test():
    bind_key("dev_panel", KEY_F2)
    bind_key("dev_console", KEY_F3)
    bind_key("open_plan", KEY_Z)
    var before = game.PackCount("wood")
    key(KEY_F3)
    var command = "items player wood 2"
    for i in command.length():
        key(KEY_NONE, command.unicode_at(i))
    key(KEY_F3)
    if game.PackCount("wood") != before + 2:
        return fail("Remapped developer console did not type/submit")
    key(KEY_F1)
    key(KEY_Z)
    if game.ActivePanel() != "Craft":
        return fail("Old dev toggle still active or panel leaked gameplay")
    key(KEY_F2)
    key(KEY_Z)
    if game.ActivePanel() != "Build":
        return fail("Remapped dev toggle did not return to gameplay")
    print("PASS runtime remapping of developer panel and console")
    quit()

func fail(reason):
    push_error(reason)
    quit(1)
