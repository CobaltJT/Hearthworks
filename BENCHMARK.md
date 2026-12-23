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

## Stage 4 comparison

Use the same console command as above. The runner now exercises an unreported eight-worker case before each workload, then uses the original 30-tick warmup and 300-tick measurement window. The second workload converts one of the shared chests into a treasury-backed bread stall, opens three paid jobs, transfers two crowns each to the first 40 residents and makes funded workers hungry. It advances social and project review deadlines into the measured interval. The intention is to measure the cost of checking opportunities, including failed checks. These workers have no bedrooms, so the project timer does not measure a large building campaign.

| Residents | Before Stage 4 mean ms | Mixed, original mean ms | Original p95 ms | Society mean ms | Society p95 ms | Society allocation MiB |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10 | 0.013 | 0.014 | 0.039 | 0.010 | 0.033 | 2.3 |
| 25 | 0.019 | 0.025 | 0.104 | 0.018 | 0.070 | 4.0 |
| 50 | 0.023 | 0.027 | 0.196 | 0.027 | 0.152 | 6.7 |
| 100 | 0.050 | 0.048 | 0.491 | 0.053 | 0.352 | 11.5 |

The first column of timings was rerun on commit 485e00a before development. These are individual runs. The largest observed mean regression on the original workload was 0.006 ms at 25 residents. The 100-worker original case rose from 10.3 to 10.5 MiB allocated. Small apparent speedups are within likely timing noise. The market scenario also reduces shared delivery opportunities, so it cannot isolate the cost of autonomy.

Cumulative elapsed milliseconds during the society workload follow. Goal evaluation includes nested assignment, social scoring, project checks and plan generation. The economy includes both offer queries and trades. Permission timing measures calls to May. These are overlapping counters.

| Residents | Goals | Plan generation | Economy | Social choice | Project checks | Permissions |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10 | 0.228 | 0.011 | 0.103 | 0.002 | 0.002 | 0.006 |
| 25 | 0.489 | 0.008 | 0.200 | 0.005 | 0.003 | 0.021 |
| 50 | 1.004 | 0.028 | 0.359 | 0.009 | 0.003 | 0.022 |
| 100 | 1.769 | 0.023 | 0.413 | 0.019 | 0.010 | 0.040 |

At 100 residents the existing job search still dominated at 12.05 ms total, including 8.17 ms of production planning. The measurements do not justify replacing the scheduler. The console tests separately run seven 1,200-second scenarios with a midpoint reload, tracking money, stock, reservations, bounded logs, occupation changes and recovery from shortages.

## Stage 5 · Settlement identity

The Release benchmark command above now also runs 1,000 calls after 30 warmup calls per operation in scenario F. Mean microseconds per call were 97.31 for town attractiveness, 4.36 for one environment query, 17.56 for a furniture summary, 1.55 for station specialization, 102.63 for an invitation evaluation across available homes and 19.71 for a resident review. The invitation benchmark includes vacancy, profession, reachability, food and furnishing checks. These figures use warm connectivity and room caches.

Mean update milliseconds on this cloud instance, same command before and after the changes.

| NPCs | Original Stage 4 | Original Stage 5 | Society Stage 4 | Society Stage 5 |
|---:|---:|---:|---:|---:|
|10|0.036|0.018|0.040|0.015|
|25|0.045|0.025|0.086|0.026|
|50|0.071|0.048|0.114|0.041|
|100|0.173|0.075|0.362|0.087|

Single-run wall times vary considerably with host load. Avoid inferring a general speedup. At 100 residents the society workload allocated 11.4 MiB versus 11.5 previously over 300 ticks. An earlier Stage 5 run with repeated route searches used 12.5 MiB. Visitors now retain their remaining route until blocked or redirected. The short workload contains no residences. The mixed-layout measurements above cover home assessment separately.

### Balance

Run `dotnet run --project Tests`. Seed 171 drives 50,000 samples per fixed town through the same weighted selector as live visits. Each pair is predicted / observed percent conditional on arrival. The interval column is the base spacing before jitter and clamping. The test allows one percentage point absolute error and requires all four groups to appear.

| Town | Seconds | Marches | Covenant | Compact | Dominion |
|---|---:|---:|---:|---:|---:|
| A basic |24.1|64.4 / 64.2|12.3 / 12.6|8.5 / 8.3|14.8 / 15.0|
| B garden |24.1|37.9 / 37.8|48.4 / 48.5|5.0 / 5.0|8.7 / 8.7|
| C industry |20.2|25.2 / 25.4|6.9 / 6.8|37.5 / 37.4|30.4 / 30.5|
| D prosperity |18.8|28.6 / 28.5|6.5 / 6.5|14.7 / 14.7|50.2 / 50.4|
| E decline |38.0|56.7 / 56.7|13.8 / 13.7|9.1 / 9.2|20.5 / 20.4|
| F mixed |18.8|17.1 / 16.7|23.2 / 23.2|27.1 / 27.3|32.6 / 32.8|

Legacy fixed-population endurance and isolated farming workloads use extended grace periods because they omit housing. Scenario E exercises departure with the production default. Existing recruitment fixtures now invite guests explicitly.

## Stage 5.5 · Headless development workloads

Use the [developer guide](DEVELOPMENT.md) to reproduce the extended profile. The 300-update legacy benchmark ran in Release with DOTNET_TieredCompilation=0 before changes and again at the end of the extended suite. On this shared cloud machine, the 100-worker original workload averaged 0.130 ms before and 0.151 ms after. The society variant averaged 0.137 ms before and 0.114 ms after. Simulated-thread allocation for society fell from 11.4 to 10.7 MiB. Short wall-time samples are noisy.

The new stress scenario uses dense housing, agriculture, multiple production orders and transport. For these historical measurements, one day meant 5,400 updates (the current five-minute day has 9,000). With invariants every 300 ticks, daily sampling and history off, seeds 42 and 231 took 8.62 and 7.18 seconds respectively for 100 residents. They produced 66 and 57 units. In an earlier run that recomputed the shared dormitory rating for each resident on every step, those runs took 36.33 and 29.39 seconds. The score is now cached per detected room and rebuilt on structural changes. Host contention and setup costs are included. A separate 250-worker ten-tick initialization check passed. It is not a full-day throughput test.

Both seeds completed seven mixed days, thirty natural days and ninety starter days. The mixed configuration retained four residents. The two longer fixtures exhausted finite supplies and eventually lost their populations. Their final empty periods make them unsuitable as sustained population benchmarks. No invariant failed.
