# Stage 5.5 developer guide

Run these commands from the repository root with .NET 8. For the interactive tools set `GODOT` to the Godot 4.4.1 .NET executable as described in README.md.

```bash
dotnet build
"$GODOT" --path . -- --dev
"$GODOT" --path . -- --dev --scenario=mixed --seed=42
```

Without `--dev` the regular starting world, input and save slot are unchanged. Development mode starts paused on the scenario menu. Use the arrows, choose a seed or type `seed 42` in the console, then Start. The stress population button cycles 25, 50, 100 and 250. Reload recreates the active setup including its seed. Starting a new setup clears the session's named slots.

## Quick workflows

* **Housing experiment.** Start lab. Build → Next selects luxury. Toggle preview and click a green footprint. Red means the whole placement is rejected. Alternatively enter `template luxury 15 11`. Run `visitor Ashen`, `move v0 22 17`, then `invite v0`. Use V with the panel closed to inspect visitors before inviting. Run `demolish 19 12`, then `evaluate` and check H → Profile. Enter `reload` to reset. The lab has a small shared pantry at 0,0.
* **Recovery experiment.** Start mixed. Press F5, enter `shortage` and `advance 3 days`. Inspect the event history and settlement. Press F9. Repeat with `shortage` and `items chest:9:29 bread 12` before advancing. Capture a named branch using `capture baseline` and restore with `restore baseline`.
* **Trace a bottleneck.** Start industrial. Click a workshop tile in the developer panel, inspect input and output through Management → Work → Sites, or use Inspect → AI. Run `events decision` or `events Ada` to narrow recent evaluations. The event view retains 256 entries. Clear the filter with `events`.

| Control | Effect |
|---|---|
| F1 | Toggle panel. Close to use ordinary interaction, V, H and M. |
| Enter | Open console, type a command, press Enter to submit. Esc cancels typing. |
| Space | Pause or resume. Cancels a running advance. |
| F | Cycle 1×, 2×, 5×, 10×, 20× and maximum. Top strip shows measured speed. |
| Time | One step, hour or day. Console also supports `advance 20 ticks`, `advance 2 seconds`, `advance 4 hours`, `advance 7 days`. |
| F5 / F9 | Capture or replace the in-memory quick slot / restore and pause. |
| Map click | Select coordinates for Stock or Build, or stamp the preview. |

## Shared commands

Use `dotnet run --project Tests -- --help` for the registry. In the panel cycle command hints or type `help order`. Arguments are space-separated. Identifiers are case sensitive. Actors are `player`, `r0`, `r1`, … for residents and `v0`, … for visitors in roster order. Indices change after departure or recruitment. Faction prefixes are Free, Verdant, Iron and Ashen. Races are Human, Elf, Dwarf and Infernal.

| Syntax | Details |
|---|---|
| `visitor faction [race]`, `resident faction [race]` | Spawn a regular guest at the boundary or directly add a worker by the founder. |
| `move actor x y`, `invite v0`, `remove actor` | Teleport to an open tile, issue a normal nearby invitation or release a character's assignments. Removal uses Returns and preserves ledger balances. |
| `set actor stat value` | hunger, fatigue or comfort 0–100, strength, dexterity or endurance 1–5, or interest with an existing career such as Woodworker. Comfort changes naturally after editing. |
| `skill actor role value` | Gather, Haul, Craft, Build or Farm, 0–10. |
| `home r0 x y`, `hire r0 x y`, `goals r0` | Assign a reachable bedroom or open post, or release work and reconsider at the next decision opportunity. |
| `items target item delta`, `clear target` | Signed stack edit or empty an inventory. Targets include actor bags, personal:r0, chest:9:29, in:2:29 and out:2:29. Reservations and capacity apply. Walls, doors and floors are structure definitions; use their constituent goods instead of injecting packaged structure items. |
| `money actor delta`, `money town delta` | Adjust balance and issued supply. Unpaid commitments stay protected. |
| `place id x y [rotation]`, `demolish x y`, `complete x y` | Developer-only instant placement, recovery of materials into the player inventory, or completion of a blueprint with missing materials supplied. Rotation is in quarter-turns (0–3). Range is bypassed. Empty and unlock busy sites first. |
| `template name x y [turns] [crop]` | Upper-left origin, 0–3 clockwise quarter turns, default wheat. Example `template farm 5 5 1 greens`. |
| `order x y product target [fixed]` | Set a maintained or fixed order with automatic dependencies. |
| `supply x y`, `finish x y`, `cancel x y` | Inject missing batch inputs, perform a valid batch consuming inputs, or cancel the order and release involved tasks. Use `items out:2:29 plank 4` to inject output explicitly. |
| `rep faction value`, `evaluate` | Bounded reputation, or recalculate conditions and review residents including pending departures. |
| `arrivals on`, `arrivals off`, `next faction` | Resume or pause the natural visit rate, or choose the faction of the next natural visit without changing its timing. |
| `shortage`, `audit` | Cancel affected storage work and remove shared food, or check invariants. |
| `capture [name]`, `restore [name]`, `delete [name]`, `reload` | Manage slots or reconstruct the starting scenario. The default name is quick. |

Scenario IDs are empty, lab, starter, agricultural, industrial, natural, prosperous, mixed, economic, crisis and stress. Templates include bedroom, luxury, workshop, bench, saw, mason, stove, kitchen, storage, garden, farm, inn and shop. The four station IDs create specialized rooms. The luxury room combines the existing bed with high-value furnishings. The shop includes bread and an asking price.

## Headless experiments

The Tests executable compiles the same Model sources and needs no Godot or display. Use `--key=value` and quote arguments containing spaces. Examples run independently.

```bash
dotnet run -c Release --project Tests -- --headless --scenario=lab --seed=42,231 --days=30 --sample=5400 '--cmd=template inn 19 10' '--cmd=items chest:23:12 meal 40' '--cmd=arrivals on' --out=reports/before
dotnet run -c Release --project Tests -- --headless --scenario=lab --seed=42,231 --days=30 --sample=5400 '--cmd=template inn 19 10' '--cmd=items chest:23:12 meal 40' '--cmd=arrivals on' '--cmd=rep Verdant 30' --out=reports/after
python3 Tests/compare.py reports/before/42-results.json reports/after/42-results.json

dotnet run -c Release --project Tests -- --headless --scenario=mixed --days=5 '--at=5400:shortage' --history=128 --sample=5400 --save=end.json --out=reports/mixed-test
dotnet run -c Release --project Tests -- --headless --load=reports/mixed-test/end.json --hours=6 --report=continued.json
"$GODOT" --path . -- --dev --snapshot="$PWD/reports/mixed-test/end.json"

DOTNET_TieredCompilation=0 dotnet run -c Release --project Tests -- --headless --scenario=stress --population=100 --ticks=5400 --check=300 --report=stress.json
```

* Defaults are starter, seed 231 and 300 ticks. Set one of `--seconds`, `--hours`, `--days`, and optionally cap with `--ticks`. Durations round to the nearest 30 Hz step, minimum one. One default day is 300 game seconds (9,000 ticks). `--until=empty`, `visitor` or `produced` stops early after a tick. Ctrl+C requests cancellation.
* `--start=3600` sets initial elapsed seconds. `--width` and `--height` restrict playable bounds with water within the fixed 88×68 grid. Use 8 or larger for lab. Populated layouts need room for their footprints. Stress supports 0–250 residents. Regular housing layouts support up to 23. `--population` replaces the scenario default.
* Repeat `--cmd=...` at initialization. Repeat `--at=TICK:COMMAND` for operations after a positive run-relative tick. `--invite` tries once per uninvited visitor when near the founder, checked each simulated second. The default never invites. Edit catalog.json and rebuild for different balance values.
* `--check=300` checks inventory, entity, accommodation, workplace, station, cargo, reservation and monetary consistency every 300 steps. Zero retains initialization and final checks. `--history=0` disables detailed history by default. `--sample=0` disables periodic samples. Set positive tick intervals for samples. Event filtering by category, character, faction and time is available through Diagnostics.Filter and the JSON Events records.
* Reports default to reports/results.json. Use `--out` for the directory, `--report` and `--save` for filenames, or `--no-report`. Batches prefix filenames with the seed. Compare like durations, populations, hardware and tracing options. The report includes observed visitor fractions, point-in-time probabilities, cumulative event counts, initial/final summaries, samples, step and wall times. Forced guests also count as arrivals. Counters cover the whole experiment including operations before restoration. World metrics reset on restore. Idle time measures eligible jobless decision time. Inventory totals cover loose stacks including cargo and Returns. Placed objects and worn gear are separate. Transfer and recipe conservation are also exercised by targeted tests.
* Successful execution exits 0, simulation or assertion failure 1, invalid invocation 2, cancellation 130. Failure reports include the exception and CLI context. The runner tries to write failure.json when a world exists. Reproduce with the printed command or load a structurally valid checkpoint with `--dev --snapshot=/absolute/path/failure.json`. Extinction from starvation can be a valid outcome.

## Validation and extension

```bash
dotnet run -c Release --project Tests -- --profile=fast
dotnet run -c Release --project Tests -- --profile=standard
DOTNET_TieredCompilation=0 dotnet run -c Release --project Tests -- --profile=extended
dotnet run -c Release --project Tests -- --headless --test=stock --seed=231 --history=128
"$GODOT" --headless --script res://DevSmoke.gd -- --dev
"$GODOT" --headless --script res://ManagementSmoke.gd -- --dev
```

Fast runs the earlier core checks and short cases, standard adds statistical checks and longer cases. Extended adds seeds 42 and 231, seven days mixed, thirty natural, ninety starter, a day with 100 workers and benchmarks. Legacy checks keep their original fixtures. Test IDs in Tests/Cases.cs select their own starting scenario. Standalone `--test` uses the full duration unless overridden. Stopping too early fails the case.

* Add a Scenario descriptor and compose Place calls in Model/Scenarios.cs. Configure inventories, jobs and policies there. Call RebuildRooms before assigning beds and Audit before returning control. Use World.Generate for seeded terrain. No serialized starting files are required.
* Extend Layout.Names and Layout.Create in Model/Templates.cs. Add relative parts before the common boundary and rotation pass. The entire rectangle must be free. Stamp registers buffers and containers, then rebuilds derived state once. Add a command to World.Help and World.Command for a new operation.
* Add a ScenarioCase in Tests/Cases.cs with an ID, scenario, tick count, description and callback. Tick zero is setup. Use lab.Execute for scheduled changes, Expect for expected and actual values, and inspect live state to trigger on conditions. See interrupt for a reservation example. Use the stock and farming cases for quantitative conservation.

## Input bindings

Default gameplay, mouse and developer actions live in Godot's Project Settings → Input Map. `Controls.cs` contains action identifiers, the continuous movement vector, and live binding labels. Main's action dispatch uses `InputEvent.IsActionPressed` (non-repeating), while movement and modifiers use Input action state. Developer console text is handled as text, not gameplay commands.

For a future keybinding UI, replace events via `InputMap.ActionEraseEvents(action)` followed by `InputMap.ActionAddEvent(action, event)`; save and restore those user overrides separately from the world snapshot. `InputMapSmoke.gd` remaps interaction, cancellation, movement, pointer, modifier, planning and management cycling at runtime, verifies old bindings stop working and that the prompt updates, then checks the developer console in a separate run:

```bash
"$GODOT" --headless --path . --script InputMapSmoke.gd -- --fixture
"$GODOT" --headless --path . --script InputMapSmoke.gd -- --dev
```

## Timing and limitations

Both developer paths call World.Tick at 30 Hz. The interactive loop spends about 12 ms per frame on steps before yielding. Slow hosts can fall behind. Ordinary player movement remains real-time input. Repeat automated experiments with identical catalog, build, seed, tick count and commands. GUIDs, wall timings, iteration ties and platform floating point may differ.

Checkpoints wrap the version 6 save, tick index, setup, visitor enablement and forced next faction. Seed and visitor serial reproduce subsequent random draws where supported. Restore replaces the world between ticks, resets presentation and pauses the UI. Active paths, tasks, reservations, interactions and per-actor manual crafts reset. Physical cargo, buffers, standing orders and durable commitments survive. Carried goods follow normal recovery. Derived state is rebuilt and evaluation timers may fire earlier. External schedules, trace history and catalog data are outside the checkpoint. This is a safe restart point with no bitwise replay guarantee.

The console alias `player` still targets the local founding actor. The engine-independent model also exposes `ControlledActors` and `AddControlledActor(id, position, name)` for headless tests; call actor-specific actions directly (for example `world.Start(actor, recipe, site)`, `world.StartBuild(actor, site)`, `world.Cancel(actor)`). Crafting at a station uses a shared reservation, so two controlled actors or an NPC cannot work at the same station concurrently. `Tests/ActorChecks.cs` covers independent actor state, contention and migration; there is no network transport or multiplayer frontend.

## 2D presentation and walkability

The default presentation draws each wooden or stone wall as a solid block
covering the complete blocked tile, without a separate foundation layer.
Open doors show only two jambs, leaving the ground visible through the opening.
Closed doors show a solid leaf across the tile. These are rendering changes only; movement,
rooms, saved worlds, and grid dimensions use the existing model.

For a reproducible visual check, run this with graphical Godot 4.4.1 .NET:

```bash
"$GODOT" --path . -- --art-capture=/absolute/path/to/frames
```

The capture uses a paused lab, checks actual movement before and after the
ordinary door interactions in both orientations with wood and stone walls.
It saves `before.png`, `open.png`, `closed.png`, `stone-open.png` and `stone-closed.png`.
To play with the previous graphics, start with
`-- --classic-art`.


## Visitor flow

Natural arrival progress accumulates at one divided by the current estimated interval.
Each seed draws a separate threshold between 0.8 and 1.2 for each attempt, including the first.
Status weights are food reserves 30%, housing 22%, commerce 18%, workshops and jobs 15%,
population 10%, and gardens 5%, reduced by up to 18 percentage points for hardship.
With a public inn, the base interval is 1–3 game days; without one it is twelve times
longer. The randomized actual interval varies around that estimate. These are starting
balance values, not targets verified by extended playtesting.

In the lab try `template inn 19 10`, then `visitor Free`. The template includes food.
The regular recruitment and faction rules remain separate from arrival frequency.
An Inn is distinct from a Dining room: it needs a counter, an adjacent chair,
a barrel, and a shared chest containing at least one food item. Public facilities
must be enabled and the seat reachable from the edge. Guests walk, eat for 15
simulation seconds, then wait another 15 seconds before leaving. Barrels are
furniture only for now; no liquid inventory or lodging economy is implemented.

For a reproducible first-arrival comparison, run the lab with arrivals enabled
and stop at the first natural visit:

```bash
dotnet run -c Release --project Tests -- --headless --scenario=lab --seed=42,231 --days=45 --until=visitor '--cmd=items chest:0:0 meal 12' '--cmd=arrivals on' --out=reports/no-inn
dotnet run -c Release --project Tests -- --headless --scenario=lab --seed=42,231 --days=45 --until=visitor '--cmd=template inn 19 10' '--cmd=arrivals on' --out=reports/inn
```

The no-inn run receives the same extra food in the lab pantry to isolate the inn effect. Compare simulated seconds to the first arrival. If the run finishes by duration
instead of the visit condition, no visit was seen. For faction share experiments,
use identical inn layouts and keep food stocked; a short run with no arrivals is
not an observed distribution. The report's expected probabilities still reflect
the current reputation and conditions.
Save format 4 remains compatible: new saves remember visit progress and itineraries,
and existing saves drop the old fixed timer and send any in-flight guests toward an exit.
