> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION.md - branch `tin`

Features: S-02, S-03, S-04, S-05 + B-07, S-13, F-04, Z-01, Z-02, Z-03, Z-06, A-17.
Everything below is Rhino-independent and already wired through `Job` -> `PipelineRunner.Run` -> `ExportService` -> `terra` CLI.
The orchestrator only has to expose these settings and results in the Rhino/UI/Commands/GH layers.

## 1. New job settings (JSON-serialisable, all in `Terra.Core`)

Two new properties on `Job` (Options.cs, one line each):

```csharp
public TinJobOptions Tin { get; set; }      // S-03 S-04 S-05 S-13 B-07
public LimitsOptions Limits { get; set; }   // Z-01 Z-02 Z-06
```

### `Job.Tin` (`TinJobOptions`, new file Terra.Core/TinOptions.cs)
| member | default | meaning |
|---|---|---|
| `ErrorMode` | `Absolute` | `Absolute` = `Job.Surface.MaxError`; `PercentOfRelief`; `TargetFaces` |
| `PercentOfRelief` | 0.5 | e = value % of (max - min height of the AOI window) |
| `TargetFaces` | 100000 | solve e so that the top surface has this many faces |
| `TargetFaceTolerance` | 0.02 | accepted relative deviation when zones are present (without zones the target is met to within 1 face) |
| `Zones` | empty | `List<DetailZone>` (B-07 / S-05) |
| `BreakLines` | empty | `List<BreakLine>` (S-04) |
| `Lod` | disabled | `LodOptions` (S-13) |

`Job.Surface.Mode` must be `AdaptiveTin` for any of these to act (the CLI switches it on automatically). Percentage / face target / zones / break lines / LOD all
require a rectangular AOI (the existing adaptive restriction, message E170).

* `DetailZone` (Terra.Core/Detail.cs): `Name`, `Shape` (`AoiShape.Rectangle|Polygon|Circle`), `XMin..YMax`, `PolygonXY`, `CenterX/CenterY/Radius`, `MaxError`; factories `Rect`, `Polygon`, `Circle`. Coordinates in the source CRS (Lambert-93), like `Aoi`.
  Rule (documented in code, shared by builder and verifier through `ToleranceMap`): a node's limit is the smallest e of the closed zones containing it; a node ON a zone edge, or in no zone, also takes the base e (stricter wins at edges).
* `BreakLine`: `Name`, `XY` (x0,y0,x1,y1,... source CRS), `Closed`. Convert Rhino curves (polyline approximation) to this in the plug-in layer; `Terra.IO.BreakLineIO.Read(path)` reads GeoJSON / WKT / CSV.
  Semantics (stated in the build log and the verification note): the line is snapped to the node lattice (position within half a node step); every TIN vertex on it is a source node with its exact height (AC-1). Segments that cross another break line between nodes are left out and reported (W320).
* `LodOptions`: `Enabled`, `Levels` (`LodLevel{Name, MaxError | ErrorFactor | TargetFaces}`). Defaults Coarse = 25 x e, Medium = 5 x e, Fine = 1 x e (e = `Surface.MaxError`, so 0.50 / 0.10 / 0.02 m).

### `Job.Limits` (`LimitsOptions`)
| member | default | meaning |
|---|---|---|
| `MaxDegreeOfParallelism` | 0 | 0 = all cores, 1 = sequential. Result is byte-identical for every value |
| `MemoryBudgetMB` | 0 | 0 = 70 % of the memory the process may use. Checked from the estimate before the build (E185 BLOCK, W321 near) and during the build every 20 ms (E184) |
| `TimeBudgetSeconds` | 0 | 0 = none. Exceeded during the build -> E183; a longer estimate -> W322 |
| `AdaptEOnFaceBudget` | false | adaptive build over `Surface.FaceBudget`: false = E140, true = raise e until it fits (W323) |
| `Chunk` | `Off` | `ChunkOptions{Mode Off/Auto/Fixed, BlockNodes=1025}`; `Auto` chunks when one monolithic build would need > 40 % of the memory budget |

## 2. Results (Terra.Pipeline)

* `ModelPart.EffectiveError` (the e that applies: requested, resolved from % of relief, or achieved for a face target), `ModelPart.Lod` (level name or null).
  **Use `EffectiveError` instead of `Job.Surface.MaxError` for layer names, user text and reports** (Pipeline.cs and Export.cs already do).
* `ModelPart.Surface.Tin` (`TinBuildInfo`): mode, requested value, `EffectiveE`, `Relief`, `TargetFaces`, `AchievedFaces`, `SolveRuns`, `Tolerance` (per-node `ToleranceMap`), `Zones` (`ZoneResult` list), `BreakLines`, `Messages`, `Paths` (snapped break lines).
* `ModelPart.Verification.Nodes.Zones` (`ZoneStat[]`: name, limit, nodes, max |dz|, max excess) - per-zone result to show in the report. New guarantees appear in `Verification.Guarantees` only when the feature is used: `B-07` (zones) and `S-04` (break lines); both can FAIL the verification.
* `PipelineResult.Lods` : `List<LodResult>(Name, LayerName, Part, EffectiveError, Faces, Verified)`; the level parts are also in `PipelineResult.Parts` (layer name contains `_LOD_<Name>`). With LOD enabled the run builds only the levels.
* `PipelineResult.Estimate` (`BuildEstimate`, A-17) and `PipelineResult.Sensitivity` (`SensitivityReport`, S-02). The sensitivity text is also in the verification notes (it states that no diagonal rule can recover IGN's surface).
* New messages (catalogue style, `TinMessages` in Terra.Core/TinOptions.cs): E180 zone, E181 break line, E182 face target too small, E183 time budget, E184 memory budget (during), E185 memory budget (estimate), E186 re-detail region, E187 LOD set, E188 chunk, W320, W321, W322, W323, W324, W325, I520. E140/W309 are used as before.

## 3. APIs for the UI / commands

```csharp
// Live estimate for the wizard (A-17). Quick = cheap (a few ms for a typical AOI, < 50 ms measured up to a 1 km tile); Pilot = closer, a pilot TIN (seconds for big areas).
BuildEstimate e = Estimates.Quick(source, aoi, job.Surface, job.Tin, solid: job.Solid.Enabled);   // nodes, vertices, faces, MemoryMB, Seconds, Exact, basis text
BuildEstimate p = Estimates.Pilot(source, aoi, job.Surface, job.Tin);
List<Msg> warn   = Budgets.Check(e, job.Surface, job.Limits, adaptive: true);                     // E185/E140 BLOCK, W321/W309/W322/W325 WARN
MachineSpeed.Calibrate();                                                                         // ~0.2 s, once per session; MachineSpeed.Current caches it

// Diagonal sensitivity (S-02) for any AOI, exact quantiles, streamed
SensitivityReport s = SensitivityMath.Compute(source, aoi);   // Cells, Median, P99, Max, FractionOver1cm, FractionOver10cm; SensitivityReport.Statement

// F-04 local re-detail of a finished part (core: LocalRedetail.Apply on a SurfaceResult)
ModelPart np = PipelineRunner.RedetailPart(result, part, regionAoi, fineE, replace: true);   // solid, colours and verification are recomputed; region = Aoi rect/polygon/circle snapped to whole triangles
// F-04 as a job field (the supported way, reproduced by every build): job.Tin.Redetails.Add(RedetailRegion.Rect("house", xmin, ymin, xmax, ymax, 0.01));  // or .Circle / .Polygon / RedetailRegion.From(aoi, name, e)
// PipelineRunner.Run applies the regions after the base TIN of each part (RedetailStage -> LocalRedetail.Apply), coarsest e first, so where regions overlap the finer e wins and the list order does not matter.
// Validation: JobValidator (E192, path Tin.Redetails[i].FineError / .Name / .Region); a region that touches no triangle of any part: E186; a region that is not finer than e or an exact-grid model: left as is, I520 message.
// The Rhino command TerrainRedetail records the region in the job and calls BuildRunner.Run(..., keepUnchangedParts: true): objects of parts whose geometry hash and stamps are unchanged stay in the document.

// Break-line files
List<BreakLine> lines = BreakLineIO.Read(path);   // .geojson/.json, .wkt, .csv

// Chunked build as a stream (bounded memory), e.g. for a streaming exporter
ChunkedBuild.Stream(source, aoi, job.Surface, job.Tin, job.Limits.Chunk, (planItem, blockSurface) => { ... });
SurfaceResult whole = ChunkedBuild.Build(source, aoi, job.Surface, job.Tin, job.Limits.Chunk);    // canonical triangle order; CanonicalMesh.Hash(...) compares with a monolithic mesh

// Cancellation / parallelism / guard for code that calls stages directly (the pipeline does this itself):
using var par = Par.Scope(maxDegree); using var c = Cancel.Scope(token, new BuildGuard{ MaxManagedBytes=..., MaxSeconds=... });
PipelineRunner.Prepare(job, ao, token);   // the audit/mosaic stage now takes a token too
```

Cancel latency (measured by `CancellationTests`, real data, per stage): all stages stop within about 0.05 s; the limit is 1 s. Heavy loops call `Cancel.Poll()`, which uses an ambient token (set by `PipelineRunner.Run` from `Progress.Token`), so no signatures changed.
Pass the UI's `CancellationToken` as `new Progress{ Token = ... }` to `PipelineRunner.Run`; an `OperationCanceledException` leaves nothing half-built (the run is all-or-nothing before the Rhino document is touched).

## 4. CLI (`terra`, Terra.Cli/TinCommands.cs + 3 lines in Program.cs)

```
terra build job [--e m | --e-percent p | --faces n] [--face-tol f]
                [--zone name:xmin,ymin,xmax,ymax:e]... [--zone-poly name:x,y,x,y,...:e]... [--zones zones.json]
                [--breakline name:x,y,x,y,...]... [--breaklines file.geojson|.wkt|.csv]
                [--lod [Name=e,Name=fFACES,...]] [--threads n] [--memory-mb n] [--time-s s] [--face-budget n] [--adapt-e] [--chunk off|auto|blockNodes]
terra estimate job [--pilot]            # + the same flags
terra sensitivity job
terra build job ... [--redetail name:xmin,ymin,xmax,ymax:e]... [--redetail-circle name:cx,cy,r:e]... [--redetail-poly name:x,y,...:e]... [--redetails regions.json] [--clear-redetails]
terra redetail job (--region xmin,ymin,xmax,ymax | --circle cx,cy,r | --polygon x,y,...) --e m [--name n] [--save-job file] [--out dir] [--export obj,ply,dxf]   # adds the region to the job, builds before/after
terra fit-estimator tilesDir [--memory] # calibration tool used to fit the estimator constants (Estimates.ModelA/ModelP, memory coefficients)
```
Ctrl-C during `terra build` cancels within a second.

## 5. Behaviour notes the UI should surface

* S-03 face target: without zones the greedy order does not depend on e, so the target is met to within one face and "achieved e" is the true largest node error (rounded up by 1e-9 relative). Ties can make a plain-e rebuild stop slightly earlier; that is reported, not an error.
* B-07: the Zones list in the report is per zone; the same rule is used when exporting (re-import check uses the zone bounds).
* F-04: the patch boundary is made of existing edges, nodes ON the seam keep the previous bound (shown as zone "base" in the report; the new zone is called "redetail", or "redetail:<name>" for a region of the job).
* Z-06: chunk seams are identical (shared edge nodes are vertices on both sides). Exact grid: equal to the monolithic mesh after canonical ordering. Adaptive: a different (but valid, verified) mesh, slightly more faces because every block edge is kept. Chunking is refused with E188 when a nodata fill policy is set (the fill is not local); `Auto` silently stays monolithic in that case.
* Z-01: results do not depend on the thread count; the verification report numbers (RMS, mean) are bit-identical too.
* The audit's A-17 line (Terra.Audit) still uses the old placeholder `Estimator.For`; the pipeline's own estimate is `PipelineResult.Estimate` (use that in the wizard).

## 6. Tests added (tests/Terra.Tests.Unit)
`TinEngineTests`, `TinPipelineTests`, `RedetailTests`, `ParallelTests`, `ChunkTests`, `LodAndBudgetTests`, `CancellationTests`, `SensitivityTests` (numpy oracle), `EstimateTests`, `CliTinTests`, helpers `TinTestKit` (independent brute-force mesh validators) and `RealData`.
`RealData` uses the 14 real tiles at `$TERRA_REALDATA` (default <work-folder>/realdata) and falls back to the synthetic GD1 tiles when they are absent.

## 7. Measured figures (this machine: 4 cores; real IGN tiles; see the `EstimateTests`, `CancellationTests`, `ChunkTests` output)

* Cancel latency (token cancelled mid-stage, time until the stage has stopped): audit 1-3 ms, mosaic read 37-63 ms, seam statistics < 10 ms, exact grid 10 ms, TIN 1-8 ms, chunked build 1 ms, re-detail 19 ms, solid 18 ms, topology 190 ms (worst), verification 0-1 ms, colours 1 ms, contours 1-7 ms, OBJ/PLY/DXF export about 1 ms, photo bake 0-4 ms, whole pipeline 0-5 ms. Requirement: at most 1 s.
* Estimates (A-17), 6 held-out 401 x 401 areas of different tiles x e = 0.02, 0.1, 0.3 m: `Quick` median error factor 1.12 (range 0.77x..1.28x of the real face count), `Pilot` median 1.04 (range 0.92x..1.11x); exact grid: faces and vertices exact (also with nodata and polygon areas). Quick costs 7 ms (E-1027), 28 ms (300 m), 21 ms (1 km tile). Memory (live managed bytes) 0.7x..1.15x and time 0.6x..0.8x of a measured 701 x 701 build (the audit of the tile files is not part of the time estimate). The constants (`Estimates.ModelA/ModelP/ModelS/ModelPilotBias`, the bytes-per-node/face values) were fitted with `terra fit-estimator <work-folder>/realdata [--memory] [--pilot]` on 70 cases from the 14 real tiles; rerun it on another machine/dataset to refit.
* S-02: on all 14 tiles (55.8 million cells) the report gives the numbers printed in the plan (checked by `SensitivityTests.WholeDatasetReproducesTheNumbersPrintedInThePlan`).
* Full suite: 310 tests (249 original + 61 new), all green; the new tests run serially (`AssemblyInfo.cs` disables parallel test classes because they measure time and memory).

## 8. Rows of docs/FEATURE_STATUS.md and PLAN_REQUIREMENTS_MATRIX.md that change (not edited here to avoid merge conflicts)
A-17 P->T, B-07 N->T, S-02 P->T, S-03 P->T, S-04 N->T, S-05 N->T, S-13 N->T, F-04 P->T (core; the Rhino command still has to call `RedetailPart`), Z-01 P->T, Z-02 P->T, Z-03 P->T (single native Rhino calls remain uncancellable), Z-06 P->T (core; pipeline wiring via `Job.Limits.Chunk`).
