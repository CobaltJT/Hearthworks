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
    command("template inn 19 10")
    command("arrivals on")
    command("advance 240 ticks")
    for i in range(90):
        if game.LabStatus() == "lab:240:1:0":
            break
        await process_frame
    if game.LabStatus() != "lab:240:1:0" or game.LabGuestCount() != 0:
        return fail("public inn template and no scripted first visitor")
    command("visitor Free")
    if game.LabGuestCount() != 1:
        return fail("explicit visitor for a reproducible playtest")
    command("advance 4200 ticks")
    for i in range(480):
        if game.LabStatus() == "lab:4440:1:0":
            break
        await process_frame
    if game.LabStatus() != "lab:4440:1:0" or game.LabGuestCount() != 0 or game.LabMealsEaten() != 1 or game.LabTreasury() != 5:
        return fail("visitor leaves after its trip")
    print("PASS inn template, no opening countdown, meal payment and departure")
    command("items player bread 1")
    command("set player hunger 100")
    key(KEY_F1)
    await process_frame
    await process_frame
    await click(220, 108)
    if not game.ActivePrompt().begins_with("Eat") or game.PackCount("bread") != 1:
        return fail("Player Eat button begins timed meal")
    command("advance 420 ticks")
    for i in range(120):
        if game.LabStatus() == "lab:4860:1:0":
            break
        await process_frame
    if game.LabStatus() != "lab:4860:1:0" or game.PackCount("bread") != 1 or game.ActiveProgress() < 0:
        return fail("Player meal still in progress at 14 seconds")
    command("advance 60 ticks")
    for i in range(120):
        if game.LabStatus() == "lab:4920:1:0":
            break
        await process_frame
    if game.LabStatus() != "lab:4920:1:0" or game.PackCount("bread") != 0 or game.ActiveProgress() >= 0 or game.LabTreasury() != 5:
        return fail("Player meal completes and progress disappears")
    print("PASS player Eat button, timed meal, progress ring and hunger recovery")
    quit()

func fail(reason):
    push_error(reason + " " + game.LabStatus())
    quit(1)
