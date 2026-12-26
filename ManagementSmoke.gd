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

func frames():
    await process_frame
    await process_frame

func click(x, y):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x, y)
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    root.push_input(event, true)
    await frames()

func run():
    await frames()
    command("template bedroom 11 10")
    command("template bedroom 17 10")
    command("template inn 19 20")
    command("resident Free")
    command("resident Free")
    command("visitor Free")
    command("place bench 22 18")
    key(KEY_F1)
    key(KEY_M)
    await frames()
    if game.ActiveManagementGroup() != "Settlement" or game.ActivePanel() != "Overview":
        return fail("M settlement")
    await click(1080, 156)
    if game.ActivePanel() != "Rooms":
        return fail("Rooms")
    await click(1190, 156)
    if game.ActivePanel() != "Goods":
        return fail("Goods")
    await click(1170, 280)
    await click(990, 280)
    await click(980, 194)
    if game.ActivePanel() != "Council":
        return fail("Rules")
    key(KEY_H)
    await frames()
    if game.ActivePanel() != "Profile" or game.ActiveRoster() != "Residents":
        return fail("H residents")
    var first = game.ActiveCharacter()
    await click(1230, 283)
    var second = game.ActiveCharacter()
    if first == "" or second == "" or first == second:
        return fail("Choose second resident")
    for pos in [Vector2(1080, 155), Vector2(1190, 155), Vector2(980, 194), Vector2(1080, 194), Vector2(980, 155)]:
        await click(pos.x, pos.y)
        if game.ActiveCharacter() != second:
            return fail("Resident selection lost between detail pages: " + game.ActivePanel())
    key(KEY_V)
    await frames()
    if game.ActiveRoster() != "Visitors" or game.ActivePanel() != "Profile" or game.ActiveCharacter() == "":
        return fail("V visitor profile")
    await click(980, 226)
    if game.ActiveRoster() != "Player" or game.ActiveCharacter() == "":
        return fail("Player profile")
    key(KEY_H)
    if game.ActiveCharacter() != second:
        return fail("Restore second resident after selecting visitor/player")
    key(KEY_TAB)
    await frames()
    if game.ActiveManagementGroup() != "Work":
        return fail("Tab cycles to Work")
    await click(1080, 156)
    if game.ActivePanel() != "Plans":
        return fail("Plans")
    await click(1170, 228)
    key(KEY_TAB)
    await frames()
    if game.ActiveManagementGroup() != "Land":
        return fail("Tab Land")
    for pos in [Vector2(1080, 156), Vector2(1190, 156), Vector2(980, 194)]:
        await click(pos.x, pos.y)
    if game.ActivePanel() != "Gardens":
        return fail("Land garden subpage")
    key(KEY_TAB)
    await frames()
    if game.ActiveManagementGroup() != "Factions":
        return fail("Tab Factions")
    await click(1170, 194)
    await click(1230, 283)
    key(KEY_TAB)
    if game.ActiveManagementGroup() != "Settlement":
        return fail("Tab wrap")
    key(KEY_T)
    if game.ActiveManagementGroup() != "Settlement" or game.ActivePanel() != "Overview":
        return fail("T alias")
    key(KEY_N)
    if game.ActivePanel() != "World":
        return fail("Game menu")
    key(KEY_C)
    if game.ActivePanel() != "Craft":
        return fail("Craft unchanged")
    key(KEY_B)
    if game.ActivePanel() != "Build":
        return fail("Plan unchanged")
    print("PASS unified navigation, all groups, persistent person selection, roster switches and unchanged Craft/Plan")
    quit()

func fail(reason):
    push_error(reason)
    quit(1)
