> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION (agent `pipe`, branch `pipe`)

What the orchestrator must wire into Terra.Rhino / Terra.UI / Terra.Plugin / Terra.Gh. Everything below exists and is tested headless in Terra.Core, Terra.Geodesy, Terra.IO, Terra.Audit, Terra.Surface, Terra.Verify, Terra.Pipeline and Terra.Cli. No Rhino project was edited.

## 1. New Job options (all reachable by name through `JobOptions` / `terra --set Path=value`; English and French labels `opt.<Path>` are in the string tables)

| Path | Type / default | Range or choices (plan section 7) | UI |
|---|---|---|---|
| `Audit.AcceptedProducts` | list, `MNT` | MNT, MNS, MNH | Audit page: product types |
| `Audit.WarnPolicy` | `Acknowledge` / `Block` / `Ignore` | Treat WARN as | Audit page combo; with `Acknowledge` keep the per-WARN tick boxes (they fill `Job.Acknowledged` with the item ids `A-13`, ...); with `Ignore` hide them and show a "not recommended" note; with `Block` WARN rows are shown as BLOCK |
| `Audit.PlacementTolerance` | 0.001 m | 0.0001 to 0.1 | Settings |
| `Audit.SpikeThreshold` | 2.0 m | 0.1 to 50 | Settings |
| `Audit.WaterFlatArea` | 2500 m2 | 1,000 to 1,000,000 | Settings |
| `SnapToNodes` | true | On / Off | AOI page (Off: edge interpolated, layer gets `EDGE-INTERP`) |
| `Surface.MeshPrecision` | `Double` | Double / Single | Surface page. Rhino shell: build `Mesh` with double precision vertices (`Mesh.Vertices.UseDoublePrecisionVertices = true`) for Double; `ModelPart.Vertices` already hold binary32-rounded values for Single |
| `Solid.BaseDepth` | null (auto) | 0.001 to 100000 m below the lowest point | Solid page: "absolute elevation" **or** "depth below lowest"; `BaseElevation` wins when both are set. `SolidOptions.ResolveBase(lowest)` is the one rule |
| `Solid.SplitSize` | 0 (off) | model units; replaces `SplitCols x SplitRows` when > 0 | Solid page "Split tiles: grid N x M or size in model units" |
| `PrintScale` | 1 | **denominator** 1 to 100000 (500 = 1:500) | see section 3 |
| `Verify.LogLevel` | `Information` | Error, Warning, Information, Debug | Settings |
| `Verify.ReverifyAllBuiltIn` | true | also read back every other built-in export format | Settings; `Verify.ReverifyExports` (default dxf,step,3dm) is honoured, see section 4 |

Every numeric/choice setting of plan section 7 with a Range column is enforced in `JobOptions.TrySet` (`Terra.Core/OptionRanges.cs`, table `OptionRanges.Numeric`); the UI can read the limits from there (`OptionRanges.For(path).Min/Max/Describe()`) instead of hard-coding them. Out-of-range values are refused with "X is outside the allowed range a to b m." and the job is unchanged. `Style.ContourInterval = 0` and `Style.BandInterval = 0` and `Solid.SplitSize = 0` mean "off".

## 2. Earth anchor, CRS library (G-01, G-04)

* `Terra.Geodesy.ModelCrs` is the single place for the source CRS: `Classify(id)` (Missing / Unknown / Lambert93 / KnownOther / NotMetric), `ToLonLat(crs, x, y)`, `FromLonLat(crs, lon, lat)`, `Convert(from, to, x, y)`, `GridConvergenceDeg(crs, x, y)`, and `EarthAnchor(crs, originX, originY, elevation)` returning `EarthAnchorData(LatitudeDeg, LongitudeDeg, ElevationM, GridConvergenceDeg, DatumNote)`.
* **Replace** `Lambert93.Inverse(...)` in `Terra.Rhino/RhinoBuilders.cs:~216` (Earth anchor) and `Terra.Plugin/Commands.cs:~334` (TerrainProbe) by `ModelCrs.ToLonLat(res.Source.Info.Horizontal, x, y)` (the pipeline result and every `IElevationSource.Info.Horizontal` carry the source CRS). Set the anchor's model north from `EarthAnchorData.GridConvergenceDeg` (+ the job's rotation). Paste-coordinates in the probe: `ModelCrs.FromLonLat(...)`.
* `PipelineResult.OriginDistanceKm` and the messages `W305` / `W306` are produced by the pipeline; call `Messages.W306()` text in the Earth-anchor step only if you set the anchor yourself and `res.Messages` lacks it.
* A-02 now: BLOCK only for missing/unknown/non-metric CRS (`E201`, `E207`); `W380` WARN for a known projected CRS other than EPSG:2154. The wizard's Audit page therefore needs the WARN row for A-02 to be acknowledgeable like any other WARN.
* Boundary import: `AoiImport.Load(path, assumeCrs, modelCrs)`, `FootprintReader.Read(path, modelCrs)`, `ImageLoadOptions.ModelCrs` (the pipeline passes `res.Source.Info.Horizontal`). Rhino-side callers that convert curve points to Lambert-93 must pass the source CRS of the loaded data instead of assuming EPSG:2154. `PhotoCrs.External` now defaults to a CRS-library converter.

## 3. Print scale (PrintScale is now a denominator)

`Job.PrintScale` changed meaning: **1:n, the value is n** (default 1, range 1..100000). Headless: the pipeline applies `Origin.Scale = 1 / PrintScale` when `Origin.Scale` is still 1 (otherwise keeps the explicit model scale and raises `W384`). In the Rhino shell `BuildRunner.TransformFor` (BuildRunner.cs:20-25) must use `scale = documentUnitScale / PrintScale` (instead of multiplying by `PrintScale`) and must not overwrite a non-default `Origin.Scale`; stamp the scale on layer/user text if desired (not done headless to avoid colliding with the print-scale work of the Rhino agent).

## 4. Pipeline results the UI should show

* `PipelineResult.OriginDistanceKm`, `PipelineResult.BaseSuggestion` (L-03 text: chosen base, nearest round elevations and depths; also a `solid:` line in the build log), `PipelineResult.Capture` (`CaptureCensus`: AcquisitionFrom/To, Missions, Editions, Sensors, Points, Tiles; null without sidecar dates), `AuditReport.Census`.
* `ModelPart.ObjectName` (AC-7): `Name` plus ` EXAG n` when the exaggeration is not 1 (`ObjectNames.For(name, exag)`). **Name the Rhino object with `ObjectName`** (and the derived objects: contours, labels, spot heights, grid, footprints, using `ObjectNames.For(derivedName, exag)`); `ModelPart.Name` stays the part name for files, job hashes and `ExpectedHashes`. Exports (STEP product name, FBX/IGES names) and the provenance JSON (`object_name`) already use it. The AC-7 guarantee now requires the object name as well as the layer name to carry the stamp.
* `ModelPart.EdgeInterpolation` (snap off), `ModelPart.PrecisionTolerance` / `PrecisionSlack` (single precision; the Rhino re-verification of the document geometry must add `PrecisionTolerance` to its tolerance).
* Messages: `PipelineResult.Messages` now carries `W305`/`W306`/`W307`/`W380`/`W381`/`W383`/`W384`; verification failures use `E402`, `E302` (AC-10, "not ground only"), `E301` (the rest). The build log honours `Verify.LogLevel`; warnings/errors are logged at `Warning`/`Error` level.
* Reports: `ReportWriter.ToHtml(..., CaptureCensus? capture)` (pass `res.Capture` from the Rhino BuildRunner when it calls it), `ContractReports.Meta` fills `ContractMeta.Capture`, `OriginDistanceKm` and the acknowledgement record (`ContractReports.AcknowledgedList`: ticked ids plus warnings passed by "acknowledge all" or ignored by policy). The contract report (HTML/JSON/PDF) has a "Data capture" section with W307.
* Export: `ExportService.ShouldReverify(job.Verify, format)` is public. For DWG/3DM (written by Rhino) re-import and measure **only if it returns true**; when false write the file and show "not re-verified" (`ExportResult.Reverified == false`, `RoundTrip.Note` starts with `NOT RE-VERIFIED`). CLI: `terra export|build ... --reverify dxf,step` (sets the list and `ReverifyAllBuiltIn=false`).
* A-20 in Rhino: `BuildRunner.AuditOptionsFor` can keep `OriginDistanceKm = 0`; `PipelineRunner.Prepare` fills the real distance from the job's origin (`PipelinePolicy.OriginDistanceKm(job)` is public if the wizard wants it live, e.g. after the user changes the origin or the AOI).
* A-08: items for missing tiles now say how much of the chosen area is lost; `AuditOptions.AoiBox` is filled by `Prepare` from `job.Aoi`. A new INFO item "Tile map (north up, # present, . missing)" has a one-line map in `Evidence` (rows separated by ` | `) for the tile-map hatching.
* New audit item `T-04` (mixed product types, BLOCK, `E206`).
* Z-05: write the `.terrajob` **before** calling `PipelineRunner.Run` in the wizard and in `TerrainBuild` (the pipeline itself never saves the job).

## 5. New message codes (English + French in the string tables)

`E206` mixed products (T-04), `E207` CRS not metric, `E208` snap-off needs valid data at the edge, `E051` WARN policy Block, `E302` AC-10 failure, `W380` known non-2154 CRS, `W381` missing tile touches the area, `W383` snap off for a non-rectangular area, `W384` print scale and model scale both set. Codes are unique across the code base at the time of writing; the orchestrator should re-grep after merging the other branches.

## 6. Files

Core: `JobExtraOptions.cs`, `OptionRanges.cs`, `PolicyMessages.cs`, `CaptureCensus.cs`, `Options.cs` (one-line properties, `BuildLog` levels, `SolidOptions.ResolveBase`), `JobOptions.cs` (range check). Geodesy: `ModelCrs.cs`. Surface: `BaseSuggestion.cs`, `EdgeInterpolation.cs`. Pipeline: `PipelinePolicy.cs`, `ObjectNames.cs`, edits in `Pipeline.cs`, `ExportFormats.cs`, `Export.cs`, `ContractReports.cs`, `TilePipeline.cs`. Tests: `PipelineGapTests.cs` (traits `Req`).

## 7. Review fixes (independent review of the headless core): what the Rhino, UI and Grasshopper layers must do

* **Ranges are enforced on every job** (`JobValidator.Check`, E192): `Job.FromJson`, `PipelineRunner.Run`/`RunPrepared`/`Prepare`, `JobRunner.Build` and `terra serve` refuse a setting outside its plan range before anything runs, whoever set it. A layer that edits a `Job` in code must stay inside `OptionRanges` (for example `Surface.FaceBudget` 10,000 to 50,000,000, `Verify.Tolerance` 0 to 1e-6 m, `Origin.Scale` 1e-9 to 1e9). The internal level jobs of a LOD set are not re-validated.
* **`VerifyContext.Tolerance` above 1e-6 m is a FAIL** of AC-1, AC-5 and B-07 unless the caller states the single-precision rounding it added in `VerifyContext.PrecisionTolerance`. Places that build their own context must pass it: `Terra.Plugin/Commands.cs` (re-verify of a Single-precision object uses `Math.Max(tol, 1e-3)` and no slack: call `PipelineRunner.SinglePrecisionBounds(vertices, triangles, topTriangleCount, transform)` and pass its `Tolerance` as `Tolerance = job.Verify.Tolerance + Tolerance` and `PrecisionTolerance`, and its `Slack` as `Slack`) and `Terra.Gh/Components.cs` (`Math.Max(job.Verify.Tolerance, 1e-6)` is accepted, but should simply be `job.Verify.Tolerance`).
* **`SolidSpec.BaseFeatures`**: AC-6 fails for a FLAT, SHELL, PLINTH or STEPPED base that does not match its description, unless keys or engraved labels are on. `PipelineRunner.SolidSpecFor(job, part)` sets it; a layer that builds its own `SolidSpec` for a solid with keys or an engraved label must pass `BaseFeatures: true`. A context without `Base` is not checked this way.
* **`PipelineResult.DocumentActions`** is `DocumentPolicy.Decide(Job.Document, Verified)`: `Terra.Plugin/BuildRunner.cs` should group and lock from it instead of its own rule (that rule ignores `Document.OnlyWhenVerified` and groups an unverified result when `Verify.AfterBuild` is off).
* **Brep acceptance** (`Terra.Rhino/RhinoBuilders.cs`, `Terra.Plugin/SelfTest.cs`, `Terra.Cli/Program.cs`) still calls `Verifier.IndependentVolume`, which returns "not applicable" for shell, plinth-with-features and stepped bases; use `part.Verification.IndependentMeasures` (volume, area, centroid).
* **`terra serve`**: every request needs `X-Terra-Token` (`TerraServer.Token`, random when `--token` is not given, printed by `terra serve`), a POST must be `application/json`, the Host header is compared exactly. Tests and hosts that talk to the service must send the token.
* **AC-1 can be `NA`** (no vertex lies on a source node); the report and the "Verification passed for all ten guarantees" message count it as not applicable. Single-precision models are matched by the binary32 position of each node, so they normally report PASS.
* **W305** is raised once per build, with `Messages.FarFromOriginKm` (5 km) as the one threshold of the audit, the origin choice and the pipeline.
* New messages: `E440` (NURBS export covers only part of the area). Removed settings: `Texture.EmbedInModel` (nothing read it; old job files that carry it still load).
