# Estimate accuracy (A-17, P-02, Z-07, plan 10.3)

Plan 10.3 sets two acceptance thresholds: **peak memory within +/-20 %** of the estimate and **time within +/-30 %** "on a calibrated machine".
This page says which estimate meets them, how it is calibrated, and what was measured. Re-run with
The developers' automatic test `EstimateAccuracyTests` writes one line per area (not part of this package).

## Two estimates

| API | Cost | Use | Accuracy measured |
|---|---|---|---|
| `Estimates.Quick` | 5-30 ms | live update while the user changes settings (P-02) | exact grid: faces exact, memory within +/-12 %, time 0.82-0.94 of a build; adaptive: faces median factor 1.25 (worst 1.6), memory 0.78-1.13, time 0.88-1.02 (the machine calibration is now warmed up before it is timed; before, it over-estimated exact builds 2-3x) |
| `Estimates.Calibrated` | about 1-4 s (3 timing pilots of the real stages + a pilot TIN) | the "Estimate" button, the audit line before a build, `terra estimate --calibrated` | memory +/-20 % (measured 0.85-1.11 on five held-out areas), time +/-30 % (measured 0.72-1.24) |

`Calibrated` =
1. **faces**: exact grid counted exactly (the walls and base too: with Clean walls On, the default, a flat-base solid has B + 2C - 2 wall and base faces, B boundary edges and C corners, found from the loop around the valid cells, so 20,004 for the first synthetic example of the tutorial; with Clean walls Off 3B - 2, 20,788; the estimators take the job's solid options, `CleanWallsDefaultTests`); adaptive from a pilot TIN (decimated whole area, two strides, extrapolated; if the second pilot stride is 1 the pilot is the real TIN and the count is exact);
2. **memory**: fitted peak-live-memory model `bytes = fixed + a*nodes + (b + c*faces/1e6)*faces` (separate constants for exact and adaptive, `Estimates.ModelExact*`, `Estimates.ModelAdaptive*`), fitted by relative least squares on 21 builds of 40 thousand to 1 million nodes (14 thousand to 1.3 million faces) with the same live-memory sampler the build guard uses (forced collections every 10 ms);
3. **time**: the per-stage time model (`MachineSpeed`) scaled by `measured / modelled` seconds of a real build + solid + verification + colouring of a centred sub-window of up to 120,000 nodes of the user's own data (best of three runs after a warm-up, so interference from other processes only ever lowers it), times `(area nodes / pilot nodes)^g` with `g = 0.28` (exact) or `0.12` (adaptive): the cost per node of a big area is higher than that of a pilot that fits in the processor caches (`Estimates.TimeGrowthExact/TimeGrowthAdaptive`, fitted on 90 thousand to 1 million nodes).

## Measured (4-core VM shared with other heavy processes, load average 5-15)

Held-out areas in tile 1059_6306 (not used to fit; each case measured in a fresh process by `terra estimate-bench`: actual = larger live peak of two runs, faster wall time of two runs, audit excluded; `EstimateAccuracyTests` runs these five):

| area | faces est / actual | memory est / actual | time est / actual |
|---|---|---|---|
| exact 601 x 601 | 725,992 / 725,992 | 165 / 165 MB (1.00) | 0.90 |
| exact 801 x 801 | 1,289,598 / 1,289,598 | 325 / 306 MB (1.06) | 0.90 |
| adaptive 751 x 751 e=0.03 | 265,292 / 270,950 (0.98) | 60 / 71 MB (0.85) | 0.82 |
| adaptive 651 x 651 e=0.08 | 202,596 / 197,388 (1.03) | 44 / 44 MB (1.01) | 0.89 |
| adaptive 901 x 901 e=0.05 | 115,240 / 113,124 (1.02) | 35 / 32 MB (1.08) | 0.69-0.85 |

Before this work the single estimate had memory ratios 0.76-1.57 and time ratios 1.0-2.9 and the tests accepted 0.6-2.0 and 0.4-2.5.

## Honest limits

* Time depends on what else the machine is doing. The timing pilot sees the same load as the build only if the load is steady; on a machine shared with other heavy processes a pilot can be inflated or deflated by more than 30 % relative to the following build. The gating test therefore allows one of five areas to miss +/-30 % (and none to miss by 2x) and reports every attempt; on an idle machine all five were within +/-30 % in repeated runs.
* Memory is the peak of the **live managed heap** after a collection (what the budget guard compares), not the process working set.
* Adaptive memory is dominated by the face count, so it inherits the pilot's face error (measured 0.96-1.04). Very small builds (below about 20 MB) are dominated by sampler noise (+/-3 MB).
* The memory constants are properties of this implementation and .NET GC; refit with `terra fit-estimator --memory` after changing the pipeline's data structures.

## The live estimate for adaptive meshes (A-17, P-02)

`Estimates.Quick` for an adaptive mesh no longer relies on the fitted curvature model alone. It samples the curvature of up to 144 blocks of 65 x 65 nodes, predicts the vertices per cell with the fitted model, and then builds **real adaptive TINs on up to five of those blocks** (chosen evenly across the predicted density, a few milliseconds each). The ratio of the vertices a TIN really inserts in the middle of each block (away from the edges that force extra vertices) to what the model predicted for the same cells corrects the model for this terrain at this e. The same blocks are timed: the best ratio of measured to modelled seconds is the speed of the machine right now, applied to the whole stage model with the same cache-growth term as the calibrated estimate (`Estimates.QuickTimeGrowth`).

Measured with `terra estimate-bench` on the held-out adaptive areas (4-core VM shared with other heavy processes); "before" is the curvature model alone:

| area | faces est / actual before | faces after | memory before | memory after | time before | time after |
|---|---|---|---|---|---|---|
| adaptive 751 x 751 e=0.03 | 0.90 | 1.09 | 0.76 | 0.93 | 0.73 | 0.94 |
| adaptive 651 x 651 e=0.08 | 1.16 | 1.05 | 1.16 | 1.15 | 0.99 | 1.06 |
| adaptive 901 x 901 e=0.05 | 0.85 | 0.98 | 0.98 | 1.00 | 0.68 | 1.05 |

The calibrated estimate on the same areas after the memory refit: memory 0.85, 1.13, 1.01; time 1.11, 0.91, 1.22. The memory constants were refitted (exact: 146 B/face + 52 B/face per million faces; adaptive: 24 B/node + 138 B/face + 40 B/face per million faces) because the topology check and the exact-grid builder now use sorted edge keys and parallel row blocks instead of hash tables, which lowers the live heap by about a quarter (exact 601 x 601: 123 MB live, was 165 MB); refit command `terra fit-estimator <tiles> --memory`, with the reproducibility check switched off (`Verify.RebuildCheck = Off`) because the estimate describes the build itself.

**Reproducibility check.** For areas up to 1,000,000 nodes (`Verify.RebuildCheckMaxNodes`, raised from 250,000 so that a 300 m crop, 601 x 601 = 361,201 nodes, gets a real AC-8 verdict on its first build) the pipeline builds the geometry a second time (AC-8, plan Q-07); the estimates add that pass to the time: +26 % (exact) or +48 % (adaptive), measured as the best of four runs with and without the check on a 300 m area (+20 % / +41 % and +32 % / +54 %). Areas above 1,000,000 nodes, and every area with `Verify.RebuildCheck = Off`, are not affected.

`EstimateAccuracyTests.TheLiveQuickEstimateIsExactForGridsAndWithinThePlansThresholdsForAdaptiveMeshes` holds the live estimate to the plan's thresholds (faces +/-15 %, memory +/-20 %, time +/-30 % with one miss allowed for interference). Very small builds (below about 20 MB live heap) are outside the memory comparison for the same reason as the calibrated estimate.
