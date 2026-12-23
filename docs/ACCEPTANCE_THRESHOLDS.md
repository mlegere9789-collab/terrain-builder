# Acceptance thresholds of plan 10.3: how they are held, what was measured

The plan's section 10.3 sets performance thresholds. They are numbers in one file, `tests/Terra.Bench/AcceptanceBudgets.cs`, used twice: by the benchmark program (`dotnet run --project tests/Terra.Bench -c Release -- --ci | --standard | --full`, exit code 3 when a budget is breached) and, linked into the unit-test project, by the tests of `tests/Terra.Tests.Unit/FixN/AcceptanceThresholdTests.cs`, which keep the CI-size cases at about three minutes in all and run alone (they compare times, so they may not share the processor with other test classes).

| Plan 10.3 row | Budget | Test / benchmark |
|---|---|---|
| Peak memory vs estimate | within +/-20 % (live heap; not judged below 20 MB, where the sampler's noise of +/-3 MB is larger than the bound) | `ExactGridEstimatesMeetTheBudgetsOfSection103`, `AdaptiveEstimatesMeetTheBudgetsOfSection103` |
| Time vs estimate | within +/-30 % on a calibrated machine (one miss per mode tolerated on a machine shared with other work; the benchmark prints it) | same |
| Face count vs estimate | exact for a grid; within +/-15 % for an adaptive mesh (`docs/recovered_1.0.0/ESTIMATE_ACCURACY.md`) | same |
| Cancellation latency | at most 1 s | `CancellationStopsABuildWithinOneSecond` (median of four cancel moments within 1 s, the slowest within 3 s as an interference allowance; the benchmark is strict), `ACancelRequestedBeforeTheBuildStopsItAtTheFirstCheckpoint` |
| Scalability | no stage worse than n log n (fitted exponent at most **1.25** - the plan's figure, judged by the quiet run of `tests/Terra.Bench`, which fails with exit code 3 above it) at ten times the largest expected input (55.9 million nodes, so 559 million) | CI size: `NoStageIsWorseThanNLogNAtTheCiSizes` (62,500 to 1,000,000 nodes), which **fails a stage only above 1.5** (1.25 plus 0.25 for the noise of a machine that also runs other work: a fitted exponent moved by about 0.1 to 0.15 there; a quadratic stage is far above 1.5) and, when the machine is not quiet, prints that scaling was not judged; the plan's 1.25 itself is judged only by the benchmark program; and `AStreamedMosaicOfThirtySixMillionNodesIsCountedExactly`; large sizes: the benchmark with `--full` (streamed 5 x 5 = 100 million and 12 x 12 = 576 million node mosaics, stages up to 4 million nodes) |

The other rows of 10.3 (node height difference, placement, seams, topology, volume, reproducibility, export round trip) are the guarantees AC-1 to AC-10 of every verified build and are protected by the build tests, the differential suite and the independent numpy reference (`tests/Terra.RefPy`).

## What was measured (4-core virtual machine shared with other work, run `--ci`)

Real terrain is the 300 m tutorial tile of the repository; synthetic terrain is seven octaves of rolling hills (`AcceptanceBudgets.Terrain`). Ratios are estimate / actual.

| Case | Faces actual | Live faces ratio | Calibrated faces ratio | Memory ratio (calibrated) | Time ratio (calibrated) |
|---|---|---|---|---|---|
| tutorial, exact 601 x 601 | 722,406 | 1.00 | 1.00 | 1.05 | 0.83 |
| tutorial, exact 451 x 451 | 406,806 | 1.00 | 1.00 | 1.05 | 0.91 |
| tutorial, adaptive 601 x 601, e = 0.03 | 326,586 | 1.04 | 1.00 | 0.96 | 1.01 |
| tutorial, adaptive 501 x 501, e = 0.05 | 159,026 | 1.08 | 1.06 | 1.00 | 0.87 |
| tutorial, adaptive 551 x 551, e = 0.10 | 102,022 | 1.06 | 1.05 | **0.76** | 0.86 |
| synthetic, exact 401 x 401 | 321,606 | 1.00 | 1.00 | 0.89 | 0.78 |
| synthetic, exact 601 x 601 | 722,406 | 1.00 | 1.00 | 1.05 | 0.97 |
| synthetic, adaptive 501 x 501, e = 0.05 | 75,322 | 1.00 | **1.33** | 1.34 (actual 14.7 MB, not judged) | 0.97 |
| synthetic, adaptive 601 x 601, e = 0.10 | 51,472 | 1.04 | 1.14 | 1.12 (actual 14.9 MB, not judged) | 0.77 |

**Two estimates are outside the plan's bound, and they are not fixed.** (1) The memory estimate of the adaptive mesh of the tutorial tile at e = 0.10 is 24 % below the live heap that the build used (0.76 against a bound of 0.80). (2) The calibrated face estimate of the synthetic adaptive mesh at e = 0.05 is 33 % above the real count (the live estimate of the same case is exact to 0.1 %). Both are in the adaptive estimators, which are calibrated from a pilot and from constants fitted on 21 builds; a refit on more real tiles is the remedy, and it needs the owner's tiles (the fit set of 1.0.0 was the 14 IGN tiles, which are not in this repository). Until then the tests list the two cases by name (`RecordedMisses`), assert that they do not get worse (a factor of two on the faces and on the memory); when a refit brings one inside the bound its entry is removed. The benchmark program reports them as breaches (exit code 3). The exact-grid estimates, the live (quick) estimate of the face count, and the cancellation latency (at most 0.2 s here) meet the plan.

Time ratios depend on what else the machine is doing, and the calibrated time estimate also depends on the process that makes it (it scales a stage model by a pilot timed in that process: in a test host that has run thousands of tests it came out 1.6 to 5 times too high for the same cases that gave 0.75 to 1.2 in a fresh process). So:

1. **the times are judged in a fresh process**, as the 1.0.0 measurements were: the test `CalibratedTimeEstimatesHoldInAFreshProcess` runs the benchmark program (`--ci --only estimate`, five cases) as a child process and reads its JSON; one miss in five is tolerated;
2. the benchmark times a fixed single-threaded computation before, between and after the cases (`LoadProbe`); when the slowest sample is more than 1.4 times the fastest, or the 1-minute load average is above 1.5 per logical processor (read from `/proc/loadavg`; there is no such check on other systems), the ratios are printed but **not judged** (`TIME NOT JUDGED: other work disturbed the measurement (...)`), and the cancel and scaling tests do the same (cancel allowance 3 s median and 10 s slowest instead of 1 s and 3 s; exponents printed);
3. face counts are judged in every case, in the test process. Memory is judged at +/-30 % in the long test process (the live-heap sampler reads lower after thousands of earlier tests: the tutorial 601 x 601 grid read 104.9 MB late in the net48 suite, ratio 1.21, against 120.9 MB and ratio 1.05 in a fresh process) and at the plan's +/-20 % in a fresh process (`CalibratedTimeEstimatesHoldInAFreshProcess` reads the benchmark program's breaches).

The benchmark program prints a note when the machine is busy and still enforces everything: run it on a quiet machine for the figures that count. A run of `--ci` on the build machine at a load average of about 2 gave, for the five estimate cases, calibrated time ratios of 1.26, 0.88, 0.74, 0.77 and 0.74 (all inside +/-30 %), cancellation within 0.1 s at four moments, and every scalability exponent at most 1.13; its two breaches were the two recorded misses (calibrated memory 0.79, calibrated faces 1.34). Time estimates are therefore **checked by the tests only when the machine lets them be**; whether they hold on the owner's computer is shown by the benchmark program there.


## How these tests are run: the Slow category (rule S-3)

The two estimate-accuracy classes, `AcceptanceThresholdTests` (the table above) and `RenderTimingTests` (estimated render time against measured time), carry `[Trait("Category", "Slow")]`. They compare estimates with measured times and memory, so they run alone (`TimingCollection`) and are the longest and most load-sensitive tests of the suite.

| Run | Command | Slow tests |
|---|---|---|
| Everyday (agents, T1 and the preflight, T2 of a working session) | `dotnet test tests/Terra.Tests.Unit -c Release --filter "Category!=Slow"` | skipped |
| Release gate (the verification passes, the net48 run, the package and release scripts) | the same command and `scripts/test-net48.sh` with **no** category filter | run |
| Only the slow ones | `dotnet test tests/Terra.Tests.Unit -c Release --filter "Category=Slow"` | run |

Nothing is removed from the release gate: it runs every test. Two guards in `tests/Terra.Tests.Unit/Global/SlowCategoryGuardTests.cs` keep it that way: no script of the gate (`scripts/package.sh`, `scripts/package.ps1`, `scripts/test-net48.sh`, `scripts/regen_differential.sh`, the workflows under `.github/workflows`, and on the build machine the verification scripts) may contain `Category!=Slow`, and the number of tests carrying the category cannot grow past a stated limit, nor can the two classes lose it. The measured effect on the length of a unit run is in `docs/FIXAE.md`.
