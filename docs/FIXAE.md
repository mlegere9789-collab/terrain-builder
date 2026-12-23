# Fix round AE: the Slow test category (rule S-3)

Branch `fixae`, from master a2a1544. Lane: test traits, the preflight filter, the guards of the filter, this record. **No product code was changed and no test changed what it asserts.** Nothing here ran in Rhino or on Windows: the Rhino layer is compiled only.

## What was done

| Item | What |
|---|---|
| AE-1 | `[Trait("Category", "Slow")]` on the two estimate-accuracy classes: `Terra.Tests.FixN.AcceptanceThresholdTests` (10 tests: estimate against build for faces, memory and time, cancellation latency, scaling) and `Terra.Tests.RenderTests.RenderTimingTests` (4 tests: render time estimate against the measured time). 14 tests in all. No other class was added (see the measurements: no other class takes more than 3 minutes alone). |
| AE-2 | Everyday runs filter with `--filter "Category!=Slow"`: `scripts/preflight.sh` (new in the repository; the build machine's copy has the same filter line). The release gate has no category filter. Guards in `tests/Terra.Tests.Unit/Global/SlowCategoryGuardTests.cs`: no script of the gate (`scripts/package.sh`, `scripts/package.ps1`, `scripts/test-net48.sh`, `scripts/regen_differential.sh`, `scripts/repro-check.sh`, `scripts/test-workflow.sh`, `scripts/test-signing.sh`, every file under `.github/workflows`, and, when present on the build machine, its verification scripts; `TERRA_GATE_SCRIPTS` replaces that last list) may contain `Category!=Slow`; `scripts/preflight.sh` must; at most **14** tests may carry the category (`MaxSlowTests`; raising it needs a reason in this file); the two classes must keep it. |
| AE-3 | Measured below. |
| AE-4 | `docs/ACCEPTANCE_THRESHOLDS.md` says how each run is made; the tier table is below. Rows FFIXAE-01 and FFIXAE-02. |

## AE-3: measured (net8.0 unit suite, one dotnet process at a time under the shared lock, own TMPDIR)

The 4-core virtual machine was shared with other agents' work (their dotnet runs waited for the same lock, other processes did not). Load average (1 minute, sampled every minute during each run): the filtered run started at 0.22, median 1.25, highest 6.99; the unfiltered run started at 0.04, median 1.14, highest 8.21. The two runs are therefore comparable but not identical in load.

| Run | Filter | Tests found | Passed | Failed | Skipped | Wall-clock |
|---|---|---|---|---|---|---|
| A | none (the release gate's way) | 9,688 | 9,674 | 10 | 4 | 34.3 min (2,062 s measured around the command) |
| B | `Category!=Slow` (the everyday way) | 9,674 | 9,660 | 10 | 4 | 13.4 min (806 s measured around the command) |

The difference is 14 tests (the Slow set) and **20.9 minutes** of wall-clock on this machine on this day. The ten failures are the same ten in both runs and none is in a file of this lane (nine documentation and harness checks that fail on the master this branch started from, in the lanes of other rounds: the guide-label and French-typography checks of `docs/RHINO_VERIFICATION*.md`, `docs/FIXAD.md` naming a folder of the build machine, `FIXAC_TABLE.generated.md` missing from `docs/PACKAGE_DOCS.txt`, a plain `[Fact]` in `HarnessDeterminism.cs`, the italic-label check of the verification document; the tenth was a check of this lane, fixed, see below). They were not run again on an unmodified master here, so "fail on master" rests on the fact that this lane touches none of the files involved.

The Slow set alone, from the per-test times of run A: `AcceptanceThresholdTests` 1,372 s in all (`AdaptiveEstimatesMeetTheBudgetsOfSection103` 11 m 40 s, `ExactGridEstimatesMeetTheBudgetsOfSection103` 9 m 25 s, `CalibratedTimeEstimatesHoldInAFreshProcess` 1 m 5 s, `NoStageIsWorseThanNLogNAtTheCiSizes` 30 s, the rest under 10 s each); `RenderTimingTests` about 1 s in all (so its tag saves almost nothing; it carries the tag because it is an estimate-accuracy class that runs alone and is sensitive to load, as the brief and plan S-3 ask). The slowest other tests in run A: `IgnDownloaderLimitTests.TheDiskFillingUpWhileWritingStopsTheDownloadAtTheNext64MbAndKeepsNothing` 2 m 16 s, `FixADNearestTests.TheIndexIsMadeFromTheListThatIsBundled` 1 m 55 s, `FileNamesAreMadeSafe(...hidden)` 1 m 23 s, `EveryCrsOfTheRegistryIsRecognisedFromItsOwnWkt` 1 m 19 s; no other class totals more than 3 minutes (largest: `FixSWktRoundTripTests`, 170 s for six tests), so no other class was tagged.

The earlier verification pass's unit log (a 54 min run) was written with minimal verbosity and holds no per-test times, so the choice of the classes rests on this measurement and not on that log.

## How to run each tier

| Tier | What | Command | Slow tests |
|---|---|---|---|
| T0 | compile what you touched | `dotnet build <project> -c Release --disable-build-servers` | not applicable |
| T1 | your own test classes and the guards | `scripts/preflight.sh <clone>` (the guard classes with `Category!=Slow`) and your own classes | skipped |
| T2 | the full unit suite on net8 | `dotnet test tests/Terra.Tests.Unit -c Release --no-build --filter "Category!=Slow"` (13.4 min measured above) | skipped |
| T3 | the net48 suite | `scripts/test-net48.sh` | run, no filter |
| Final gate and release | every pass of the gate, the package | `dotnet test tests/Terra.Tests.Unit -c Release` with no filter (34.3 min measured above), `scripts/test-net48.sh`, `scripts/package.sh` | run |
| Only the slow ones | the estimate accuracy | `dotnet test tests/Terra.Tests.Unit -c Release --filter "Category=Slow"` | run |

Run `dotnet build` with `--disable-build-servers` under the shared lock: a build without it leaves a compiler server that keeps the inherited lock for about ten minutes after the command has ended.

## Failing-first evidence of the guards

The count guard and the two-classes guard failed before the tags existed; the filter guards and the limit guard failed on deliberate mutations (a filter added to `scripts/test-net48.sh`, the filter removed from `scripts/preflight.sh`, the category added to a fifteenth test) and pass on the real files. The first run of the traceability gate over this lane's tests also failed (the guard's sample classes were counted as tests) and the samples were changed so that they are not.

## Limits

The estimate-accuracy tests still run in the release gate on a busy machine; this round does not make them less load-sensitive. Whether the release gate's wall-clock matches the figures above on another machine is not measured.
