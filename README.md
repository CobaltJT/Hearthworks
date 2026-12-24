# Hearthworks

A local single-player settlement sandbox. Start empty-handed in the meadow and build a workshop staffed by settlers. The amber character is yours. Settlers wear teal.

## Run

Install the **.NET edition of Godot 4.4.1** and **.NET 8 SDK** (tested with 8.0.428). Run `dotnet build` in the project root, import `project.godot` in the .NET editor and press F5. Alternatively, set `GODOT` to the executable path and run `"$GODOT" --path .`. If NuGet is offline, register the bundled packages with `dotnet nuget add source "/path/to/GodotSharp/Tools/nupkgs" -n HearthGodot` before building.

In the prepared Linux cloud workspace, use these commands in a desktop terminal. The preinstalled system Godot lacks .NET support.

```bash
cd /workspace/Hearthworks
export DOTNET_ROOT=/workspace/sdk/dotnet HOME=/workspace/sdk/home
export PATH="$DOTNET_ROOT:$PATH"
export GODOT=/workspace/sdk/Godot_v4.4.1-stable_mono_linux_x86_64/Godot_v4.4.1-stable_mono_linux.x86_64
dotnet build
"$GODOT"
```

## Stage 5.5 · Development tools

Launch with `"$GODOT" --path . -- --dev` for scenarios, instant templates, commands and snapshots. See the [developer guide](DEVELOPMENT.md) for the headless runner, regression profiles and report comparisons.

## Stage 5 · Settlement identity

**Press V** to see visitors in purple, locate one and greet or invite them in person. Clicking a nearby guest opens their profile. There is no scripted first visitor. Without a reachable public inn, visits are very rare. An Inn is a separate enclosed room with a counter, a chair directly beside the counter, a barrel and a shared chest stocked with food. Keep the entrance open and a route to the seat from the map edge. A Dining room alone does not count. Food reserves and housing matter more than commerce, workshops, population or gardens. The visitor panel shows the estimated interval in game days, not a countdown. Guests walk through the settlement on their own and leave by the map edge. When a stocked accessible inn has a free seat, they sit at the counter, consume one food item over 15 simulation seconds and stay another 15 seconds. Guests have no jobs or general access to the town pantry. The Council recruitment switch controls invitations. Population grows only by invitation.

1. Enclose a bed with an open route through a door. Store two shared food units per person including the candidate. Start with the **Free Marches**, who have no further cultural minimum. A declined invitation shows the reason. Retry after five seconds. Decisions are deterministic for the same conditions.
2. **Verdant Covenant** guests need two different wooden furnishings, garden quality 25 and nature 25 near their bed. Try a bed and chair. Choose V → Gardens → Draw garden and click opposite corners outdoors. Include two plants and two open tiles. Add a planter, hedge or carved seat. Keep the garden reachable within six tiles of the bed. Press R to see outlines.
3. **Iron Compact** station professionals need a matching level 2 job. Enclose a woodshop with a tool rack and saw jig, then publish a Woodworker opening under H → Jobs. Leave a reachable tile and funds for the wage. Different equipment serves masonry and cooking. Other occupations can join without a workshop. V → Tools lists compatible gear and openings.
4. **Ashen Dominion** guests require a bedroom of at least nine tiles with 55 furnishing value. Try an ornate case, rug and bed. An ornate case requires a level 2 woodshop with a saw jig. A rug needs a level 1 workbench. Use V → Objects for properties and Interiors for actual totals. Each type contributes once to assessed value, comfort, decoration and specialization. Material counts and total investment include duplicates.
5. V → Factions shows the expected share of incoming guests and the separate town interval. Standing lists recruitment (+4), a departing guest greeted or rested (+1), and dissatisfied departure (−6). Values are limited to ±50. Reputation modifies selection and individual acceptance. Mandatory requirements still apply.
6. V → Residents shows current comfort, cultural fit and departure warnings. Improve conditions within 180 seconds of sustained dissatisfaction. Use H → Homes to change accommodation. A departing member releases employment and title to the town. Goods, cargo and equipment go to V → Returns for recovery. Their balance stays in the ledger. Approved projects remain public.

### Design and limits

The two rosters share Worker and Profile. Race modifies hunger, origin records background and faction supplies the current cultural profile. The catalog defines the four living races, weights, minimums, garden thresholds and timing. Environment.cs caches furnishings and station levels on structural changes. Equipment totals of 0/1/3/5 yield basic/equipped/specialized/advanced with +15% crafting speed per level. AccessMap.cs rebuilds connected areas after obstacles change. Culture.cs refreshes town metrics every five seconds and checks specific homes and jobs. Visitors.cs manages transitions, grace periods and reputation. Save format 4 reads versions 1–3 with living Human / Free Marches defaults for missing identities.

Guests have independent walking itineraries and may eat at an inn. They normally depart at the map edge; a timeout handles trapped visitors. There is no off-map simulation. Shared bedrooms use the same furnishing score for every bed. Garden quality uses a rectangle and overlapping designations use the best score. Returns is a pooled recovery inventory. The statistical fixtures in Tests/IdentityChecks.cs use controlled layouts and professional interests. See BENCHMARK.md for sampling and performance measurements.

## Stage 4 · Autonomous society

Press **H** for Society. **M** returns to the settlement pages. You can also switch between them with the top button. Walk to a workplace, trading counter or conversation partner to act. Use the arrows in a page to select an entry.

### First paid workshop

1. Follow First settlement below until there is a resident, a shared workbench and an accessible chest containing wood. Stand by the bench and open H → Jobs. Select Carpenter, set seats and pay, then publish. At the bench configure a production order for planks. Existing priorities still apply. Make sure someone can haul.
2. Check Goals for the selected occupation, scores, commitment, current step and last failure. History keeps the last 12 activity entries. The town pays per completed matching task. Craft jobs must use the contracted station. Other posts cover the selected work category across the settlement. Multiple employees take turns using one station. Pay is reserved when a funded task starts, released on interruption and posted only on completion. Unfunded work can still run as ordinary settlement work.
3. Place another shared chest, deposit a hammer and some bread, then convert it under H → Market. Set an ask for each item and confirm prices. A bid is how much the town offers to buy. Zero disables that side. The current prices appear on Buy and Sell. Use either button at the counter or click a nearby stall to open the market. Closing a stall returns its inventory to shared stock. Do not convert the only chest supplying production.
4. A paid carpenter can visit the counter to buy and equip the hammer. Residents prefer free accessible meals. Disable free food in Council to test purchasing with a funded population. Meal benefits at workplaces still apply. Severe hunger opens emergency public food at 95, subject to the existing Goods restrictions and per-item minimums. Keep essential supplies in shared storage. Stock for sale cannot be taken by normal hauling or consumption.
5. Under Social, talk or give an item at close range. Successful meetings update both parties. Repeated interactions have a four-second cooldown. Personal effects stay with the owner when a job ends. Household members can use each other's private chests. Accounts remain individual.
6. Under Homes, join another household, pin an occupant to a vacant bed or allow independent moves. A bed establishes occupancy. The town retains title unless a separate property assignment exists. Under Rights, grant additional use, modification or transfer rights. For a bed, grants apply to currently empty bedroom tiles. Choose M → Works for founder administration of chest and workstation ownership.
7. For a bedroom with space, keep a chair or its direct ingredients in storage. Under Projects, review a resident's request. Granting modification rights on a suitable bedroom tile permits automatic furnishing. A worker can also propose a chest near a remote workplace. Review, decline or relocate these requests. Select a part with B, open H → Projects, mark an empty tile and commission construction to fund a public project. Costs are building fees paid to the builder. Materials are separate. An idle shared station can receive a one-batch order if direct inputs are stocked. Existing orders are never replaced. Delivery and construction use the normal work queues.

### Policies, accounts and persistence

- **Managed** keeps explicit work and needs, suspending independent decisions. **Mixed** defaults to a stronger work preference. **Autonomous** gives personal opportunities more weight. Changing mode leaves approved blueprints and ordinary production intact. Council also controls recruitment, public meals, emergency stock, default wage, proposals, project funding cap and leisure access.
- The Society block in catalog.json defines careers, timing and initial grants. The town starts with 500 integer crowns, the founder with 80, residents with zero. These grants are the only issuance, including on migration. There is no retirement or debt. Accounts lets the player donate five crowns to the treasury or give them to a nearby resident. Stalls, wages and building commissions share the treasury. Journal retains 100 recent entries while account totals persist. Missed offers count unsuccessful evaluations rather than unique customers.
- Goals are reconsidered at idle boundaries roughly every four game seconds. Personal commitments last six seconds and paid careers normally last at least 90. Urgent needs preempt jobs. Search is local and bounded, including up to 12 stalls, 20 posted goods per stall, 24 openings and a rotating window of eight social candidates. Failed visits release their counter and back off. A resident may miss offers outside these limits.
- Housing and employment preferences influence choices without overriding disabled work categories. Proposals are limited to one outstanding request per resident and 24 overall. Automatic initiatives currently cover bedroom chairs and workplace storage. Staffing, opening and restocking town stalls and larger building plans remain player decisions. No continuous free-form planning or private business simulation is included.
- Save version 3 persists personal effects, commitments, careers, households, rights, accounts, prices, relationships, proposals and Council policy. In-flight routes and reservations are reconstructed from durable state. Unfinished actions do not earn pay. Version 1 and 2 saves receive the default economy and character settings on migration. Save again to write version 6.

## Stage 3 quick start

The default game starts on seed 231. Use N to adjust the seed and confirm a replacement world, or launch with `"$GODOT" -- --seed=92`. Pass `-- --fixture` for the original testing meadow. Starting a new world discards unsaved play. F5 writes one slot and F9 restores it, including after a restart.

- **M** opens settlement management. Choose a section, use the arrows to browse, and click a location to pin it. Follow the gold marker with WASD. Visit a nearby station or chest to edit its settings. Esc clears the marker. T retains the compact overview and R toggles diagnostics.
- **L** opens Land. Select the draw tool, then click two opposite corners on the map. A single tile uses two clicks on the same spot. Groves can filter by resource, pause harvesting and preserve a number of standing sites. Individual G marks take precedence. R shows boundaries. A distance budget under World limits the approximate length of new work trips.
- **Time** advances through simulation ticks. One day lasts 300 game seconds (five minutes at 1×). Space pauses the clock and F accelerates it. Water blocks travel and construction. Forests concentrate wood, grey ground contains stone and brown soil supports agriculture. Trees and bushes regrow at their original sites after a delay when clear. Rocks are finite.
- **Explore** east of camp for a cache. Click it nearby to claim its contents for shared use. Craft an axe for large oaks or a pick for rich deposits using ordinary wood and stone. Choose M → Gear to equip from your pack or take an item back. To outfit a resident, approach while they are idle. Hammers speed construction and crafting building parts, shirts improve work and packs add 60 units of capacity.

### Renewable supplies

1. Collect berries north of spawn. Use the later crafting pages to turn berries into grain, pip or flax seed. Keep some berries for recruitment.
2. On Land choose wheat, greens or fiber. Set automatic planting, harvesting and repetition before drawing a rectangle on fertile soil northwest of spawn. Each suitable tile becomes an independent plot. Change settings per plot under Fields.
3. For manual cultivation, disable automation and click a nearby field to till, then click to sow from the pack. Harvest at stage four. For automatic operation store seeds in a shared chest and enable Farm and Haul for residents under People. A hauler must deliver a seed before sowing. Leave space for both crops and seeds.
4. Greens are edible directly and return one seed each harvest. Wheat and fiber return two seeds. At the default target, workers leave mature crops in place when at least 20 units are already shared. The Fields panel can change this threshold. Zero disables the threshold.
5. On a stove, request bread and enable Dependencies. The same stove can turn wheat into flour first. A woodshop turns fiber into thread, cloth and shirts. Soap uses berries and wood chips from the woodshop. Mark raw resources separately. Only the primary recipe output generates upstream orders.

### People and property

- Under People, compare attributes, experience, comfort and score. Strength affects hauling and gathering speed, dexterity improves skilled work and endurance reduces fatigue. Training gradually improves speed. Personal likes add a small score bonus. The player's 0–3 priorities weigh more. Zero disables that job except recovery of goods already carried.
- Under Rooms, compare space, flooring, furniture and crowding. A lamp and chair create a common room. Idle residents visit common or dining rooms for rest. Housing, good meals, recreation and household supplies improve comfort. Its effect on speed is bounded to ±10 percentage points.
- Under Works, locate containers and stations. Stand nearby to cycle shared, founder and individual assignments. Private chests are excluded from shared stock and logistics. Owners can consume their private supplies. Station assignment controls the operator. Haulers still service buffers. Beds follow housing assignments.
- Under Goods, toggle personal use or set a 0–20 minimum shared stock for each good. This floor applies to resident consumption. The founder and production recipes can still withdraw shared stock. Residents occasionally consume a shirt or soap for personal needs. Equipped shirts remain in their gear slot.
- **Per capita** on a station turns the existing order into a population-sensitive stock target. It adds two units per resident for food or one for other products, plus the protected reserve, to the selected base quantity. Apply the order. The planner accounts for output already in transit.
- Alerts group repeated shortages and blocked jobs. Timing reports cumulative simulation measurements. See [BENCHMARK.md](BENCHMARK.md) for reproduction and results.

## Controls

These are the default bindings. They are defined centrally in Godot's **Project Settings → Input Map** (the `[input]` section of `project.godot`). The game uses named actions rather than physical key checks, and reads the active bindings for the on-screen hints. Movement uses physical WASD positions; shortcuts are logical keys. B and P are aliases for one planning action. Running and bulk transfer/crafting are independent actions that both default to Shift. Runtime remapping is supported by Godot's InputMap API; the in-game settings screen and persistence of user bindings are not implemented yet.

| Input | Effect |
| --- | --- |
| WASD / Shift+WASD | Walk / run |
| E / Click | Interact with the highlighted nearby target / use the clicked target. Works for resources, furniture, stations, people and construction plans |
| I | List object actions, durations and availability. Gold buttons indicate available actions |
| Eat / food stack | Use the Eat button by the nutrition meter, click food in your pack or click a food entry in a nearby chest to eat |
| C / Esc | Open crafting / cancel the current player action and exit placement |
| Click recipe | Make one batch. Hold Shift to queue five. Stay near the required station |
| B / P | Open construction planning. Choose a part and click the map to place a free blueprint |
| Q | Rotate the selected rectangular building plan 90° in planning mode |
| Right click while planning | Cancel a blueprint or recover a completed structure (within reach) |
| G | Mark or unmark a nearby harvest target for workers |
| T | Inspect settlement statistics, residents, jobs, orders, stock, rooms and locks |
| R | Toggle room tint, IDs, activity labels, destination lines and orange reservation markers |
| Space / F | Pause or resume / toggle 1× and 4× simulation speed |
| F5 / F9 | Save / load the single local slot in user://settlement.json |

Use **More**, **Recipes**, **More parts** and **More items** to cycle through pages. Player reach is 2.6 tiles from a target tile. Beds occupy 1×2 tiles and workbenches 2×1 by default; rotate them with Q. Either tile can be used to interact with the same object. Doors are initially open and always enclose rooms. Press E while highlighted or click to toggle passage. Keep the doorway clear.

## First settlement

1. Harvest five trees and a berry bush. Face a nearby resource and press E (or click it), then wait for the gather timer; Esc cancels without collecting it. Trees and deposits take longer than berries. There is a tree two tiles west of spawn and a bush four tiles north. Craft a workbench, press B, click a tile to plan it, approach the plan and press E to install it.
2. Stand beside the workbench. Press C and craft 19 batches of planks. Save planks for thirteen walls and one door, and craft a bed and a chest. Walls, doors and floors no longer require a separate crafting step.
3. Plan a 5×4 ring with a door centered on a long side and a 1×2 bed along one interior side, then approach and build each plan with E. Construction takes time; the ring shows progress. Keep a free adjacent tile along the bed and a clear route to the door. Floors are optional. Check the bedroom with R.
4. Plan and install the chest outside near the bench. Press Esc and interact with the chest. Store berries and at least 12 wood. Shift moves up to ten units. Keep some food in your pack and eat when nutrition is low. To attract visitors sooner, build a separate inn with a counter, an adjacent chair, a barrel and a shared food chest. Keep the door open and verify that V reports Inns 1. Keep food in stock and continue gathering while you wait; when a Free Marches visitor arrives, use V to locate them and invite them nearby. Each new resident needs a free bed and two food units per prospective resident including existing residents. Keep an accessible adjacent tile beside each bed.
5. Click the bench. Select Planks, Maintain stock and 20, then Apply order. Watch deliveries under T. At 20 stored planks, take four and watch production resume. G can mark more trees and bushes in advance.
6. Build a woodshop (four wood and one stone), then request two beds at the bench with Make once and Auto dependencies enabled. The bench or woodshop can supply missing planks. The woodshop also makes chips. Keep space for all outputs.
7. Press P, select a bed and click inside another room. Workers haul the finished bed from storage and install it. To build manually, approach a plan and press E (or click it outside planning mode). Materials are used only when construction finishes. Esc cancels the current work. A pale blue plan turns gold when NPCs have delivered all its materials. Until completion it leaves navigation and room boundaries unchanged.
8. Add a stove and maintain meals from berries and wood. A stone shop makes blocks from stone; use those blocks directly when constructing stone walls.

## Managing work

- In a chest, cycle the numeric limit through Off, 10, 30 and 100. Off prevents new deposits. Limits never discard existing stock. Each chest holds 100 units total. Higher storage priority attracts deliveries.
- In T, select a resident and cycle each work preference from 0 (disabled) through 3 (highest). Keep at least one hauler and one operator available. Workers can have multiple roles. Gatherers deliver their own harvest. Haulers supply blueprints and stations and retrieve output. Builders finish supplied plans.
- Hunger rises for the founder as well as residents. A baseline human goes from full to empty nutrition in one game day; a full meal or bread restores the whole bar, while raw berries and greens are less filling. Food takes 15 simulation seconds to eat; below 10% nutrition the founder works slower, and at zero movement and work are further reduced. The work indicator beside the character shows timed activity progress. Resident fatigue also rises with time. Urgent needs preempt jobs. Residents eat from accessible chests and sleep in assigned beds. Without supplies or access, urgent workers travel and craft at 45% speed. The town panel reports lifetime consumption and production per simulated minute and time spent working.
- Room rules in catalog.json combine required groups, each listing alternatives. Bedrooms supply beds. Enclosed workshops and kitchens accelerate their respective stations by 25%. A chest in a dining room improves berry meals. Storage rooms get a delivery preference. A room can serve several roles.
- If an order stalls, read its status, inspect worker priorities, paths and locks, check the station input and output and verify chest limits. Cancel a superseded order and use **Recover one station stack** to reclaim staged goods. Occupied stations become editable between jobs.

## Architecture and tradeoffs

New settlements occupy an 88×68 map; terrain and natural resources form irregular groves and rocky formations with broad open areas between them. The 44-pixel building tile scale is unchanged.

The Godot scene handles input, drawing and file access. Model/ is engine-independent C#. The World partial files coordinate the live grid, shared actor actions and timestep. RoomDetector flood-fills four-connected cells. Route finds cardinal paths to adjacent interaction tiles. Actors can overlap and player reach ignores line of sight.

The model registers manually controlled actors separately from AI residents and guests. Every actor has its own persistent ID, inventory, profile and needs. Player-originated model actions take the actual actor as an argument; manual crafting and interactions are per actor and use the same site reservations as AI jobs. The founder remains the first controlled actor for single-player startup, the developer console and legacy saves. The Godot frontend still controls only that actor. This is a local simulation refactor, not a network protocol, a multiplayer UI or a multiplayer permission model.

Interaction definitions combine availability, range, time, optional tools, costs, yields and completion effects. ExtraActions accepts additional factories by object ID. Craft handles both actor inventories and station buffers. Each station has separate 64-unit input and output inventories. A job exclusively locks its endpoints, and each transfer moves actual stacks. Interrupted workers return cargo to suitable storage before new work.

The planner derives one batch at a time from the first output of each recipe. It tracks active and in-transit products and detects cyclic dependencies. Each station accepts one explicit order. Temporary upstream batches are recalculated. Whole batches can overshoot a target. Stocks include isolated chests. A blocked layout or full storage can require player intervention. Mining is finite. Harvest areas and farms require player designation. A full chest or an overly restrictive filter can strand cargo.

The version 2 migration reads version 1 as a fixed meadow, supplies default character profiles and adds farming priority to old four-role arrays. New saves include terrain, regeneration deadlines, plot supplies, profiles, equipment, ownership and consumption rules. Version 2 identifies structures by tile, workers by GUID and recipes by station type and primary output. Version 5 persists additional controlled actors and keeps the original founder identity for earlier saves. Version 6 stores map bounds, object and blueprint footprints, and rotation. Existing 1×1 beds and benches from versions 1–5 remain as they were until rebuilt, to avoid overlapping walls or other structures. Older maps expand without replacing the existing settlement. Keep those IDs unique. Loading rebuilds rooms and resets incomplete actions, paths and reservations. Unfinished crafts have not consumed inputs. Carried goods and buffered materials persist. Saving replaces the previous slot.

## Verification

Run from the root with GODOT set as above. The console suite needs only the .NET SDK.

```bash
dotnet run --project Tests
dotnet build
"$GODOT" --headless --script res://Smoke.gd
# Extended Linux UI check with an isolated save directory
XDG_DATA_HOME=$(mktemp -d) "$GODOT" --headless --script res://Smoke.gd -- --check-save
```

The simulation tests exercise inventory conservation, crafting, rooms, housing, interrupted routes, specialist work, dependency cycles, storage filters, construction, meals, rest, saves during transport and production, seeded generation, renewable farms, equipment, property and migration. The scene tests dispatch mouse and keyboard events to the game.
