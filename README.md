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
| WASD | Walk continuously with the camera following |
| Click or E | Interact with a nearby tree, rock, chest or bench under the pointer |
| C or Esc | Return to crafting and exit placement or storage |
| Click a recipe | Craft one batch. Hold Shift to queue five. Stay near the bench for station recipes |
| B | Select a building part, then click a green tile to place it. Right click to recover the top item |
| R | Toggle room tint, ID, classification and size |
| G | Toggle a nearby harvest assignment under the pointer. A gold dot marks the job |
| T | View residents, housing, stored items, jobs and orders |
| Store / Take | Transfer one unit. Shift transfers up to ten |

## First automated workshop

1. Gather five trees for 40 wood. The first is two tiles west of spawn. Look farther west for more. Craft a bench, press B and place it nearby.
2. Press C beside the bench. Craft 14 batches of planks for 28 planks. Make seven walls, one door, a bed and a chest. This uses 26 planks.
3. Build a 3×3 ring with the door in the middle of one side. Leave that doorway accessible and put the bed in the center. Stand in the doorway to reach the rear corners. Floors are optional. Press R to see the bedroom. A settler arrives after five seconds.
4. Place the chest outside near the bench. Leave a walkable path between the door, chest and bench. Exit build mode. Click the chest and Shift-click Store beside wood. Store another two wood for the restock test.
5. Click the bench, select Planks, Maintain stock and 20, then Apply order. Watch the settler and press T to check the stock. Once 20 are stored, take four planks. The settler should make two more batches. Use G on trees to replenish wood.
6. For a finite order, select Make once and set the number of output units. An in-progress trip must finish before changing the order.

## Design

- `Model/` is plain C# using System.Numerics. The World partial files share a small grid and coordinate the systems. Movement checks the same blocking tiles used by navigation. Floors occupy a separate layer.
- `catalog.json` defines item IDs, layers, walkability, recipes, durations and arrival delay. Inventory counts one stack per ID and limits total units. Craft checks materials, capacity and station at completion for both players and workers.
- RoomDetector flood-fills four-connected cells. Walls and doors stop the fill. Areas reaching the map edge are outside. Room IDs derive from the first interior tile and can change after remodeling. Beds and benches determine roles independently.
- Workers reserve a work site and a chest per trip. Collection protects input quantities and delivery reserves free space. Workers follow breadth-first paths one tile at a time, carrying inventory continuously. Interrupted jobs release locks and prioritize returning cargo. Stock orders account for products in transit.
- `Main.cs`, `Hud.cs` and `Landscape.cs` handle input, camera offset and drawing in a single Godot scene. The simulation requires no Godot nodes. GDScript drives the scene smoke test.

## Verification

Run from the root with GODOT set as above. The console suite needs only the .NET SDK.

```bash
dotnet run --project Tests
dotnet build
"$GODOT" --headless --script res://Smoke.gd
```

The seven simulation checks cover stacks and transfers, timing, construction, room roles, housing, production stop/restart, contention, full storage and rerouting. The scene test sends mouse events to harvest, craft, place and recover a bench.

## Prototype limits

- No persistence. Resources are finite. The map and character graphics are simple placeholders.
- Player reach is 2.6 tiles and ignores line of sight. Characters can share space. Workers need a reachable adjacent tile. Settlers appear inside the bedroom or beside the bed, stay after losing housing and accept replacement beds.
- One order per bench. Each batch uses a single chest for both input and output and needs free space for the entire output before pickup. Keep stock targets within storage capacity. Whole batches can exceed odd targets by one plank.
- Workers prioritize production over marked resources. Orders use settlement-wide totals, including isolated chests. A blocked worker with cargo waits for accessible storage. No advanced scheduling or automatic harvesting based on demand.
