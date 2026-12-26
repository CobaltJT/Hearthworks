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

func mouse(x, y):
    var event = InputEventMouseMotion.new()
    event.position = Vector2(x, y)
    root.push_input(event, true)

func click(x, y):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x, y)
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    root.push_input(event, true)

func command(text):
    key(KEY_ENTER)
    for i in text.length():
        key(KEY_NONE, text.unicode_at(i))
    key(KEY_ENTER)

func run():
    await process_frame
    await process_frame
    if "--dev" in OS.get_cmdline_user_args():
        return await npc_test()
    # Deterministic --fixture world: founder at 22,17, tree at 20,17.
    mouse(1230, 100)
    if not game.ActiveInteraction().begins_with("Gather"):
        return fail("No keyboard resource focus")
    key(KEY_E)
    if not game.ActivePrompt().begins_with("Gather") or game.ActiveProgress() < 0:
        return fail("E should gather independently of mouse")
    await create_timer(0.35).timeout
    if game.PackCount("wood") != 0:
        return fail("Gather finished too soon")
    key(KEY_ESCAPE)
    if game.ActiveProgress() >= 0:
        return fail("Esc should cancel keyboard work")
    key(KEY_E)
    for frame in range(360):
        if game.PackCount("wood") != 0:
            break
        await create_timer(0.02).timeout
    if game.PackCount("wood") != 8:
        return fail("Keyboard gather did not finish")
    click(1000, 310)
    await create_timer(1.6).timeout
    if game.PackCount("bench") != 1:
        return fail("Craft bench for plan")
    key(KEY_P)
    await process_frame
    click(420, 356)
    mouse(1230, 100)
    if game.ActiveInteraction() != "Build Workbench":
        return fail("Plan focus should precede farther resource: " + game.ActiveInteraction())
    key(KEY_E)
    if game.PackCount("bench") != 1 or game.ActiveProgress() < 0:
        return fail("E should begin timed construction without using mouse")
    for frame in range(150):
        if game.PackCount("bench") == 0:
            break
        await create_timer(0.02).timeout
    if game.PackCount("bench") != 0 or game.ActiveInteraction() != "Open Workbench":
        return fail("One E press should complete focused construction")
    key(KEY_E)
    await process_frame
    if game.ActivePanel() != "Orders":
        return fail("Completed bench should open orders via E")
    print("PASS E keyboard gather, interruption, plan and bench")
    quit()

func npc_test():
    # The lab is paused, allowing deterministic NPC targeting.
    command("visitor Free")
    command("move v0 22 17")
    key(KEY_F1)
    mouse(1230, 100)
    if not game.ActiveInteraction().begins_with("Talk to "):
        return fail("Nearby visitor focus")
    key(KEY_E)
    await process_frame
    if game.ActivePanel() != "Profile" or game.ActiveRoster() != "Visitors":
        return fail("Nearby visitor interaction did not open roster")
    print("PASS E keyboard visitor interaction")
    quit()

func fail(reason):
    push_error(reason)
    quit(1)
