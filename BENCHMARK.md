# Stage 3 benchmark

## Reproduction

Run in the project root with .NET 8 and GODOT pointing to Godot 4.4.1 .NET. The console workload uses Release. Godot loads the normal Debug game assembly. Tiered compilation is off to reduce changes across the four runs.

```bash
dotnet build
DOTNET_TieredCompilation=0 dotnet run -c Release --project Tests -- --benchmark
for n in 10 25 50 100; do
  DOTNET_TieredCompilation=0 "$GODOT" --headless --disable-vsync -- --frames-test=$n
done
```

Measured on the Linux x86-64 cloud worker reporting AMD EPYC 9V74, .NET SDK 8.0.428. Each population starts on seed 231 with three shared chests containing ten wood each, one workbench maintaining 50 planks and a map-wide harvest area. The exploration cache stays unclaimed. Workers begin in the clearing. Each run warms up for 30 ticks then measures 300 updates of 1/30 game second. The separate Godot run measures wall time between process callbacks across 300 headless frames after warmup. This includes engine pacing and excludes GPU rendering. It does not predict desktop FPS.

## Results

All times in ms. Assignment includes job generation, sorting and any nested planning or navigation. Navigation includes both assignment checks and walking. Planner, assignment and navigation are totals over the window and overlap. Room detection is a mean over ten extra full rebuilds. Memory is allocation on the simulation thread over 300 ticks, excluding those rebuilds, in MiB. It is not retained heap size.

| NPCs | Mean update | p95 update | Godot frame | Assignment | Navigation | Room | Planner | Allocated |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10 | 0.012 | 0.031 | 6.892 | 2.05 | 1.09 | 0.465 | 0.54 | 2.4 |
| 25 | 0.035 | 0.150 | 6.895 | 6.28 | 1.89 | 0.389 | 2.83 | 3.7 |
| 50 | 0.026 | 0.190 | 6.895 | 6.00 | 1.02 | 0.408 | 3.69 | 5.9 |
| 100 | 0.053 | 0.481 | 6.895 | 13.26 | 1.18 | 0.295 | 8.52 | 10.3 |

Before filtering unavailable endpoints, the same console workload produced the following results.

| NPCs | Mean update | p95 update | Assignment | Allocated |
| ---: | ---: | ---: | ---: | ---: |
| 10 | 0.215 | 0.992 | 62.15 | 24.4 |
| 25 | 0.419 | 3.339 | 122.71 | 71.4 |
| 50 | 0.731 | 7.933 | 216.37 | 149.7 |
| 100 | 1.303 | 17.237 | 387.41 | 306.3 |

At 100 workers, assignment took 387 ms while navigation took about 1.6 ms. Idle residents repeatedly generated and ranked harvest trips to locked or full chests. The fix skips the scan when no shared, unlocked chest can receive a harvest and excludes locked candidates before sorting. The stock planner now accounts for a large fraction of the smaller assignment cost.

This is a contention benchmark. Only a few workers can own endpoints simultaneously. The short window does not exercise a whole day, dense housing, sustained long routes or 100 simultaneous productive jobs. Relative timings are also sensitive to cloud scheduling. Use the long-running functional tests to check agriculture and household behavior.
