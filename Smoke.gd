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
    if game.PackCount("wood") != 0:
        return fail("Harvest yielded immediately")
    await create_timer(0.35).timeout
    if game.PackCount("wood") != 0:
        return fail("Harvest finished early")
    var progress = game.ActiveProgress()
    if progress <= 0 or progress >= 1:
        return fail("Harvest ring progress")
    click(376, 400)
    if game.ActiveProgress() < progress or not game.ActivePrompt().begins_with("Gather"):
        return fail("Duplicate harvest reset or hid progress")
    key(KEY_ESCAPE)
    if game.ActiveProgress() >= 0:
        return fail("Cancelled ring still visible")
    await create_timer(1.6).timeout
    if game.PackCount("wood") != 0:
        return fail("Cancelled harvest yielded")
    click(376, 400)
    for frame in range(360):
        if game.PackCount("wood") != 0:
            break
        await create_timer(0.02).timeout
    if game.PackCount("wood") != 8:
        return fail("Timed harvest did not finish")
    click(1000, 310)
    await create_timer(0.25).timeout
    if game.ActiveProgress() <= 0 or game.ActiveProgress() >= 1:
        return fail("Craft ring progress")
    await create_timer(1.3).timeout
    if game.PackCount("bench") != 1:
        return fail("Craft menu")
    click(1100, 220)
    await process_frame
    await process_frame
    key(KEY_Q)
    click(420, 356)
    if game.PackCount("bench") != 1 or game.ActiveProgress() >= 0:
        return fail("Planning consumed a part or started work")
    # Rotated workbench covers the second tile directly below its anchor.
    click(420, 400)
    if not game.ActivePrompt().contains("unoccupied"):
        return fail("Rotated footprint must reserve both planning tiles")
    key(KEY_ESCAPE)
    click(420, 400)
    if game.PackCount("bench") != 1 or game.ActiveProgress() < 0:
        return fail("Clicking secondary blueprint tile did not begin timed construction")
    await create_timer(0.15).timeout
    if game.PackCount("bench") != 1 or game.ActiveProgress() <= 0 or game.ActiveProgress() >= 1:
        return fail("Build ring progress")
    key(KEY_ESCAPE)
    await create_timer(0.8).timeout
    if game.PackCount("bench") != 1 or game.ActiveProgress() >= 0:
        return fail("Cancelled construction consumed part")
    click(420, 400)
    if not await wait_for_bench(0):
        return fail("Construction did not finish")
    click(420, 400)
    if game.ActivePanel() != "Orders":
        return fail("Secondary built tile should open the same bench")
    key(KEY_B)
    click(420, 400, MOUSE_BUTTON_RIGHT)
    if game.PackCount("bench") != 1:
        return fail("Demolition via secondary tile")
    click(420, 356, MOUSE_BUTTON_RIGHT)
    if game.PackCount("bench") != 1:
        return fail("Demolition must recover the multi-cell object exactly once")
    print("PASS timed and cancelled harvest, craft menu, rotated two-cell plan, timed/cancelled construction and secondary-tile demolition")
    if "--check-save" in OS.get_cmdline_user_args():
        if FileAccess.file_exists("user://settlement.json"):
            return fail("Use a fresh test data directory")
        key(KEY_F5)
        click(420, 356)
        key(KEY_ESCAPE)
        click(420, 356)
        if not await wait_for_bench(0):
            return fail("Post-save construction")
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
        key(KEY_F5)
        key(KEY_F9)
        key(KEY_ESCAPE)
        click(420, 356)
        if not await wait_for_bench(0):
            return fail("Build saved blueprint in one action")
        click(420, 356)
        await process_frame
        await process_frame
        print("PASS save, load, town, blueprint and station menus")
        key(KEY_L)
        await process_frame
        await process_frame
        click(1020, 525)
        click(420, 312)
        click(420, 312)
        await process_frame
        await process_frame
        key(KEY_ESCAPE)
        click(420, 312)
        key(KEY_L)
        await process_frame
        await process_frame
        click(1000, 685)
        click(244, 268)
        click(244, 444)
        key(KEY_F5)
        var snapshot = JSON.parse_string(FileAccess.get_file_as_string("user://settlement.json"))
        if snapshot.Region.Fields.size() != 1 or not snapshot.Region.Fields[0].Plot.Prepared:
            return fail("Designate and till field")
        if snapshot.Region.Groves.size() != 1:
            return fail("Mark grove")
        key(KEY_F9)
        key(KEY_M)
        if game.ActiveManagementGroup() != "Settlement":
            return fail("M opens settlement overview")
        await process_frame
        await process_frame
        click(1190, 68) # Work
        await process_frame
        await process_frame
        if game.ActivePanel() != "Works":
            return fail("Work sites navigation")
        click(1170, 378) # Job posts
        await process_frame
        await process_frame
        click(990, 520) # Publish
        key(KEY_M)
        await process_frame
        await process_frame
        click(980, 194) # Settlement rules
        await process_frame
        await process_frame
        click(995, 285) # Mixed -> Autonomous
        key(KEY_F5)
        snapshot = JSON.parse_string(FileAccess.get_file_as_string("user://settlement.json"))
        if snapshot.Version != 6 or snapshot.Society.Posts.size() != 1 or snapshot.Society.Policy.Mode != 2 or snapshot.Society.Posts[0].Wage != 0:
            return fail("Job offer and council mode")
        key(KEY_F9)
        print("PASS work sites, employment offer and settlement rules")
        key(KEY_V)
        if game.ActiveRoster() != "Visitors" or game.ActiveManagementGroup() != "People":
            return fail("Visitors in People")
        key(KEY_L)
        await process_frame
        await process_frame
        click(980, 194) # Gardens under Land
        await process_frame
        await process_frame
        click(990,370)
        click(320,445)
        click(460,530)
        key(KEY_F5)
        snapshot = JSON.parse_string(FileAccess.get_file_as_string("user://settlement.json"))
        if snapshot.Culture.Gardens.size() != 1:
            return fail("Garden drawing")
        key(KEY_F9)
        print("PASS unified visitor roster and garden persistence")
    quit()

func wait_for_bench(count):
    for i in range(150):
        if game.PackCount("bench") == count:
            return true
        await create_timer(0.02).timeout
    return false

func fail(reason):
    push_error(reason)
    quit(1)
