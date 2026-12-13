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

## Controls

| Input | Effect |
| --- | --- |
| WASD | Walk continuously |
| Click or E | Use the nearby object under the cursor. Click a tree, rock or berry bush to harvest eight units |
| I | List object actions, durations and availability. Gold buttons indicate available actions |
| C / Esc | Open crafting / cancel the current player action and exit placement |
| Click recipe | Make one batch. Hold Shift to queue five. Stay near the required station |
| B / P | Enter instant build / toggle blueprint placement. Choose a part and click the map |
| Right click while building | Recover a placed part or cancel a plan and reclaim its material |
| G | Mark or unmark a nearby harvest target for workers |
| T | Inspect settlement statistics, residents, jobs, orders, stock, rooms and locks |
| R | Toggle room tint, IDs, activity labels, destination lines and orange reservation markers |
| Space / F | Pause or resume / toggle 1× and 4× simulation speed |
| F5 / F9 | Save / load the single local slot in user://settlement.json |

Use **More**, **Recipes**, **More parts** and **More items** to cycle through pages. Player reach is 2.6 tiles. Doors are initially open and always enclose rooms. Click to toggle passage. Keep the doorway clear.

## First settlement

1. Harvest five trees and a berry bush. There is a tree two tiles west of spawn and a bush four tiles north. Craft a workbench, press B and place it.
2. Stand beside the workbench. Press C and craft 14 batches of planks. Turn 26 planks into seven walls, one door, a bed and a chest. The chest is on the second recipe page.
3. Build a 3×3 ring with a door centered on one side and a bed in the middle. Stand in the doorway to reach the rear corners. Floors are optional. Check the bedroom with R.
4. Place the chest outside near the bench. Press Esc and click the chest. Store berries and at least 12 wood. Shift moves up to ten units. The first resident arrives after five seconds with at least two food items in settlement storage. Each new arrival needs a free bed and two food units per prospective resident including existing residents. Keep an accessible adjacent tile beside each bed.
5. Click the bench. Select Planks, Maintain stock and 20, then Apply order. Watch deliveries under T. At 20 stored planks, take four and watch production resume. G can mark more trees and bushes in advance.
6. Build a woodshop (four wood and one stone), then request two beds at the bench with Make once and Auto dependencies enabled. The bench or woodshop can supply missing planks. The woodshop also makes chips. Keep space for all outputs.
7. Press P, select a bed and click inside another room. Workers haul the finished bed from storage and install it. To contribute manually, leave build mode and click the plan once to supply the part and again to finish. A pale blue plan turns gold when supplied. Until completion it leaves navigation and room boundaries unchanged.
8. Add a stove and maintain meals from berries and wood. A stone shop makes blocks from stone and walls from blocks. Enable automatic dependencies on the stone wall order to process raw stone on the same station.

## Managing work

- In a chest, cycle the numeric limit through Off, 10, 30 and 100. Off prevents new deposits. Limits never discard existing stock. Each chest holds 100 units total. Higher storage priority attracts deliveries.
- In T, select a resident and cycle each work preference from 0 (disabled) through 3 (highest). Keep at least one hauler and one operator available. Workers can have multiple roles. Gatherers deliver their own harvest. Haulers supply blueprints and stations and retrieve output. Builders finish supplied plans.
- Hunger and fatigue rise with time. Urgent needs preempt jobs. Residents eat from accessible chests and sleep in assigned beds. Without supplies or access, urgent workers travel and craft at 45% speed. The town panel reports lifetime consumption and production per simulated minute and time spent working.
- Room rules in catalog.json combine required groups, each listing alternatives. Bedrooms supply beds. Enclosed workshops and kitchens accelerate their respective stations by 25%. A chest in a dining room improves berry meals. Storage rooms get a delivery preference. A room can serve several roles.
- If an order stalls, read its status, inspect worker priorities, paths and locks, check the station input and output and verify chest limits. Cancel a superseded order and use **Recover one station stack** to reclaim staged goods. Occupied stations become editable between jobs.

## Architecture and tradeoffs

The Godot scene handles input, drawing and file access. Model/ is engine-independent C#. The World partial files coordinate the live grid, shared actor actions and timestep. RoomDetector flood-fills four-connected cells. Route finds cardinal paths to adjacent interaction tiles. Actors can overlap and player reach ignores line of sight.

Interaction definitions combine availability, range, time, optional tools, costs, yields and completion effects. ExtraActions accepts additional factories by object ID. Craft handles both actor inventories and station buffers. Each station has separate 64-unit input and output inventories. A job exclusively locks its endpoints, and each transfer moves actual stacks. Interrupted workers return cargo to suitable storage before new work.

The planner derives one batch at a time from the first output of each recipe. It tracks active and in-transit products and detects cyclic dependencies. Each station accepts one explicit order. Temporary upstream batches are recalculated. Whole batches can overshoot a target. Stocks include isolated chests. A blocked layout or full storage can require player intervention. Raw resources are finite and harvest assignments are manual.

Save format 1 identifies structures by tile, workers by GUID and recipes by station type and primary output. Keep those IDs unique. Loading rebuilds rooms and resets incomplete actions, paths and reservations. Unfinished crafts have not consumed inputs. Carried goods and buffered materials persist. Saving replaces the previous slot.

## Verification

Run from the root with GODOT set as above. The console suite needs only the .NET SDK.

```bash
dotnet run --project Tests
dotnet build
"$GODOT" --headless --script res://Smoke.gd
# Extended Linux UI check with an isolated save directory
XDG_DATA_HOME=$(mktemp -d) "$GODOT" --headless --script res://Smoke.gd -- --check-save
```

The simulation tests exercise inventory conservation, crafting, rooms, housing, interrupted routes, specialist work, dependency cycles, storage filters, construction, meals, rest, and saves during transport and production. The scene tests dispatch mouse and keyboard events to the game.
