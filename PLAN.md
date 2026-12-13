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
