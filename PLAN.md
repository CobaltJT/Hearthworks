# Hearthworks implementation plan

The checkout has no prior files or conventions. Build a single local scene in Godot 4.4.1 .NET, with a plain .NET 8 simulation exercised by a console test project. Use C# for the small drawing and input layer too, to keep typed access to model data.

1. Establish a runnable meadow, continuous movement, collisions, gathering and counted stacks.
2. Load JSON definitions, add timed crafting and modular placement with refunds.
3. Recompute rooms by flood fill on edits, visualize them and populate beds.
4. Route workers on the live grid and reserve jobs including storage space.
5. Connect production orders, settlement controls and tests for the full loop.

Use unit capacity and one stack per item type. Recompute paths between steps on this small map. Run the same inventory and recipe operations for both actors. Validate with dotnet build, simulation tests and a headless scene launch.

## Stage 2

6. Share timed, cancellable interactions and locks between input and simulation.
7. Select food and rest around work, preserving interrupted cargo.
8. Derive bounded upstream batches from station recipes and current shortages.
9. Replace coupled chest-to-bench trips with independently scored physical deliveries, buffered production and collection. Reuse grid paths and counted inventories.
10. Derive room roles from rules, require provisions and support material-backed plans.
11. Snapshot logical state with stable coordinates and actor IDs. Rebuild routes and claims. Exercise interrupted jobs and resumed chains in the console suite.

## Stage 3

Baseline 24030e6 passed 15 simulation groups and both headless input checks. Current constraints include fixed map contents, hard-coded harvest types, four-slot priority arrays, unlimited shared access, per-worker route searches and a v1 snapshot without terrain.

12. Keep the fixture map. Add deterministic terrain patches, water collision, renewable sites and rectangular harvesting rules.
13. Use the existing clock, physical inventories, locks and worker routing for farm plots, seed transport and crop processing.
14. Share capability and practice data across actors. Score work separately from configured priorities.
15. Evaluate detected rooms from catalog weights and use the results for comfort and facility visits.
16. Gate shared logistics and personal consumption by ownership and reserves. Scale existing orders by population.
17. Equip actual items, gate special deposits and add exploration rewards.
18. Add linked management pages, diagnostics and measured simulation workloads before optimizing. Save v2 adds optional records, migrates v1 as a fixed map and reconstructs derived state.

## Stage 4 — autonomous society

The baseline passed 22 simulation groups and three scene checks. The matching 100-resident benchmark averaged 0.050 ms per tick. The existing worker bag is entirely treated as recoverable cargo. Access and ownership are conflated, all jobs carry the same implicit obligations and transient routes are dropped on load.

19. Keep the existing task executor and urgent need checks. Rank feasible outcomes at intervals and decompose the selected outcome into a short, cancellable plan. No general search framework.
20. Match bounded workplace offers to skill, interests, pay and reachable sites. Keep explicit priorities authoritative.
21. Separate personal effects from cargo. Use stable IDs for households and explicit rights, and keep occupancy independent.
22. Use integer accounts and a bounded journal. Transfer physical goods at an existing counter only after checking both sides.
23. Record social outcomes at actual meetings. Bound history and partner search.
24. Use normal orders and blueprints for reviewed projects and bound generation per person.
25. Put policy switches on the same scheduling path. Mixed is the default.
26. Persist durable commitments in version 3 and release transient claims. Exercise long-running failure and recovery cases, add instrumentation and compare the same benchmark.

## Stage 5 implementation plan
27–28. Keep Worker identity and Profile across a separate visitor roster and explicit invitation. Replace bed-triggered spawning. Only residents enter the existing job planner.
29–31. Extend catalog items and recipes. Derive room summaries on structural changes, bound garden queries, validate equipment at planning and execution.
32–34. Sample periodic town metrics separately from weighted faction choice. Check concrete vacancies and posts on invitation. Track reputation events and sustained dissatisfaction, settle property on departure.
35. Extend management and map inspection, migrate snapshots, adapt automatic recruitment fixtures to invitations, verify seeded distributions, conservation, and benchmark against Stage 4.

## Stage 5.5
36–38. Build deterministic scenario layouts using relative template operations and preflight footprints. Use the existing fixed 44×34 grid, with configurable active bounds. Share commands between a development-only Godot menu and the .NET test host.
39. Use fixed 30 Hz development steps, real gameplay Tick, bounded UI time slices and version 4 saves for paused restoration. Keep transient execution reset semantics.
40–42. Add a CLI entry point to Tests, scheduled assertions, invariant checks, structured reports, bounded event tracing and comparisons. Keep collection opt-in. Baseline Release society 100 averaged 0.137 ms/update on this worker.
