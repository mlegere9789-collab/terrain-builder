> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION - branch `dataops`

Features: S-10, S-11, V-03, V-04, V-05, V-06, T-02, T-03, T-05, B-04, B-05, B-06, B-08, B-09, B-10, I-12, N-04.
Everything is Rhino-independent, wired into `Job` / `PipelineRunner` / `ExportService` / the `terra` CLI, and tested (see the end). A default job builds exactly as before (the 249 baseline tests pass unchanged).

## 1. Job file additions (all default OFF / conservative)

One new property on `Job`: `public DataOpsOptions DataOps` (class in `src/Terra.Core/DataOpsOptions.cs`). One new property on `StyleOptions`: `Masks` (`MaskStyleOptions`). `NodataPolicy` got four values.

| JSON path | Meaning (default) |
|---|---|
| `Surface.Nodata` | `Void` (default), `Constant`, `Interpolate` (the old layer-wise average, kept), **`Tin`, `Idw`, `MinCurvature`, `OtherSource`** (V-03, V-04) |
| `Surface.MaxFillDistance` | m from valid data; a hole whose deepest node is farther stays entirely void (50) |
| `DataOps.Fill.IdwPower/IdwNeighbours` | 2 / 8 |
| `DataOps.Fill.MinCurvatureTolerance/MaxIterations/DirectMemoryMB` | 1e-8 / 20000 / 700 (exact banded Cholesky when it fits, cascadic CG otherwise) |
| `DataOps.Fill.OtherSourcePath/Sha256/OtherSourceMaxGap` | V-04: coarser raster (GeoTIFF or Esri ASCII), bilinear; hash stored on first run and checked afterwards (E103) |
| `DataOps.Smoothing.Method/Strength/Iterations` | `Off`/`Gaussian` (sigma, nodes)/`Median` (radius)/`Laplacian` (lambda, iterations). Legacy `Surface.Smoothing > 0` means Gaussian sigma. |
| `DataOps.SeaLevel.Detect/Flatten/ThresholdM/MinAreaM2` | off/off/0.05/2500 (V-06). `Flatten` implies detection. `Style.Masks.ColorWater` also triggers detection. |
| `DataOps.Mesh.RemoveDegenerate/UnifyNormals/WeldExact/DegenerateArea` | all off (S-11) |
| `DataOps.Resample.Policy/TargetStep` | `Block` (default) / `Nearest` / `Bilinear` / `Bicubic`; target = finest step (T-02) |
| `OverlapRule` (existing string) | now also `NewestEdition`, `HighestDensity` (plus First/Last/Average/Ask) (T-03) |
| `DataOps.Seams.PerSeam` | `{"tileA|tileB": "rule"}` per seam, key order irrelevant (T-03) |
| `DataOps.Seams.BlendWidth` | 0 = off; 1..N nodes feathered blend across tile seams (T-05) |
| `DataOps.BufferMeters` | 0..500, derived products (colours, contours, smoothing margin) computed on AOI+buffer, trimmed (B-05) |
| `DataOps.AoiFrom` | `WholeMosaic`, `Tiles[]`, or `FilePath/FileCrs/FileFeature` (shapefile / GeoJSON): used when `Job.Aoi` is null; the resolved AOI is written back to `Job.Aoi` (B-04, B-08) |
| `DataOps.Areas[]` | `AreaSpec {Name, Aoi, Surface (SurfaceOverride: Mode/MaxError/Diagonal/FaceBudget/Nodata), SolidEnabled}` (B-06) |
| `DataOps.SavedAois[]` | named AOIs (B-10) |
| `DataOps.PartName` | base name of parts ("Terrain"); the multi-area runner sets it per area |
| `DataOps.MemoryBudgetMB` | B-04 guard rail memory budget (0 = 8192) |
| `Style.Masks.ColorFilled/FilledColor/ColorWater/WaterColor/WaterMaterial/FilledMaterial/FilledLayer/WaterLayer` | V-05 / C-10: filled colour override ON (`#E000E0`), water override OFF (`#3B7FC4`); material and layer *names* for the Rhino shell |

## 2. APIs for the Rhino shell / commands / GH

### Build and results
- `PipelineRunner.Run(job, progress, ao, prevHash)` unchanged signature. New on `PipelineResult`: `DataOps` (`DataOpsState`: smoothing/fill/water reports, `Stamps`, `MaxChangeFromSource`), `OriginalSource` (the unmodified mosaic). **`PipelineResult.Source` is now the source the model is verified against** (the smoothed/flattened data when those are on). `ExportService` already uses it.
- `ModelPart.DataOps` (`PartDataOps`): **masks for the separate layer and colour** - `FilledVertex`, `FilledFace`, `WaterVertex`, `WaterFace` (`bool[]` over the model's vertices / triangles; walls and base are false), `FilledNode`/`WaterNode` (over `Surface.Window`), `Stamps` (`SMOOTHED`, `FLATTENED`, `SEAMBLEND`), `MeshQuality` report, `FilledLayer`/`WaterLayer` names. Put faces with `FilledFace[i]` on layer `Style.Masks.FilledLayer` (and material `FilledMaterial`), water faces on `WaterLayer` with `WaterMaterial`. Vertex colours (`ModelPart.Colors`) already carry the override.
- `ModelPart.LayerName` carries `::SMOOTHED` / `::FLATTENED` / `::SEAMBLEND` before the status. Smoothed models: `Verification` has AC-1 with status `INFO` and text "BROKEN BY DESIGN - this model is SMOOTHED ..." plus notes with the maximum change; `Verified` stays true only if the model equals the *smoothed* source. Show `part.DataOps.Stamps` in the UI and add `W308` (already in `PipelineResult.Messages`).
- `PipelineResult.Messages` now also carries mosaic messages (`W120` overlap rule applied, `W320` tile RESAMPLED, `W321` seam blend ON), `W340` flatten, `W350` smoothing, `W351` holes left void, `W341/W309/E140` guard rails, `I560` area seams.
- Multi-area: `MultiArea.Run(job, progress, ao)` -> `MultiAreaResult { Areas (Name, Spec, Result), Seams (AreaSeamReport), Messages, Verified, Hash }`. Policy: **independent solids**, one shared origin, per-area surface options; the coarse context is not cut under the inner site; the report states the measured height difference along the inner boundary. `MultiArea.Specs(job)` lists the areas (the job's own `Aoi` is the first). Dispose the result.
- Headless/hosts: `JobRunner.Audit(job)`, `JobRunner.Build(job, name, outDir, exports, expectedHash)` -> `JobRunSummary` (exit code 0 verified / 2 BLOCK / 3 not implemented / 4 not verified or hash mismatch / 1 unexpected). `BatchRunner.Run(inputs, BatchOptions)`.

### AOI helpers (B-04, B-08, B-09, B-10)
- `AoiTools.WholeMosaic(GridInfo)`, `AoiTools.FromTiles(source, names)` (tile file name, or IGN km key `1059_6306`; rectangle when the union is a rectangle, otherwise the outline polygon of the union), `AoiTools.Resolve(job, source, msgs)`.
- `AoiGuard.Evaluate(gridInfo, aoi, surfaceOptions, IBudget, buffer)` -> messages (`E140` BLOCK for an exact grid over the face budget, `W309`, `W341` memory, `W342` time). `Terra.Pipeline.Guards.IBudget { MaxFaces; MaxMemoryBytes; MaxSeconds }` + `SimpleBudget` - **minimal on purpose; Z-02 can implement the interface or replace `SimpleBudget.FromJob`**. The pipeline calls it before building.
- `AoiStatistics.Compute(source, aoi, surfaceOptions)` -> `AoiStats` (min, max, mean, area, node count, valid/nodata, exact faces, estimated faces with basis; adaptive estimate is measured on 3 sample blocks). Windowed, 256 rows at a time, cancellable. `AoiStatistics.Area(aoi)`.
- `AoiImport.Load(path, assumeCrs?)` -> `AoiImportResult { Aois, Messages, Crs, Format }` (shapefile Polygon/PolyLine/Point/MultiPoint incl. Z/M variants, parts and holes, .prj aware; GeoJSON Polygon/MultiPolygon/Feature(Collection)/GeometryCollection/LineString/Points). CRS goes through `IAoiCrs` / `AoiCrsResolver` (Lambert-93 and WGS84/RGF93/ETRS89 geographic today); **the `crs` agent can plug a general CRS library in by returning its own `IAoiCrs` from `AoiCrsResolver.FromEpsg/FromPrj/FromName`**. A polygon with holes is one `Aoi.Polygon` with zero-width bridges (even-odd rule excludes the holes).
- `AoiLibrary.Add/Remove/List/Find/Recall/SaveCurrent(job, ...)` (B-10), stored in `Job.DataOps.SavedAois`.
- `RecentStore(path?, clock?, maxRecent)` (I-12): `Touch/Pin/SetPinned/Remove/Clear/List`; default file `%APPDATA%/TerrainBuilder/recent.json` (`RecentStore.DefaultPath`); pinned entries first, never trimmed.

### Masks and exports (V-05)
- `ExportService.Export(res, part, path, "mask")` / `"watermask"`: float32 GeoTIFF on the part's node grid (1 flagged, 0 not), re-read and compared. `"obj"` automatically writes face groups `g terrain` / `g filled` / `g water` when masks exist (geometry identical to plain OBJ; re-import unchanged).
- `MaskExport.WriteMaskGeoTiff`, `WriteObjWithGroups`, `ReadObjGroups`; `MaskColors.Apply(colors, filledVertex, waterVertex, MaskStyleOptions)` (Terra.Style).

### Lower-level (usable from GH components)
`Smoothing.Apply/Margin/Compare`, `GapFill.Fill(...)`, `LatticeDelaunay`, `SeaLevel.Detect/Flatten`, `MeshQuality.Run/Weld/RemoveDegenerate/UnifyNormals`, `ResampledSource`, `MosaicSource(tiles, rule, MosaicOptions)` (`Resampled`, `BlendStats`, `MaxBlendChange`, `Messages`), `Buffering.Grow/Clip/BufferedColors`.

## 3. CLI (all in `src/Terra.Cli`)
- `terra build job [--smooth gaussian:1.5|median:2|laplacian:0.5x3] [--fill void|constant|interpolate|tin|idw|mincurv|other] [--fill-source f] [--max-gap m] [--fill-constant v] [--water detect|flatten] [--mesh weld,degenerate,normals|all] [--resample block|nearest|bilinear|bicubic] [--overlap rule] [--seam "a|b=rule"] [--seam-blend N] [--buffer m] [--whole-mosaic] [--tiles a,b] [--aoi-file f [--aoi-crs EPSG:4326]] [--rect x0,y0,x1,y1] [--aoi name] [--ack-all] [--export obj,stl,ply,dxf,geotiff,geojson,mask,watermask]` (jobs with `DataOps.Areas` build all areas).
- `terra batch <folder|list.txt|job...> [--out dir] [--export fmts] [--summary file] [--recursive] [--stop-on-error] [--jobs N]` - per job `NNN_name/job.log`, `result.json`, reports/exports; `batch-summary.json`; exit 0 all verified, 6 some failed, 7 nothing to run.
- `terra serve [--port 8787] [--host 127.0.0.1] [--token T] [--allow-remote] [--root dir] [--work dir]` - `GET /health`, `POST /audit|/build|/verify` with `{"job":{...}}` or `{"jobPath":"..."}` (+ `exports`, `outDir`, `expectedHash`); JSON `JobRunSummary`; 422 BLOCK (a job with a setting outside its plan range is refused with E192 before anything runs), 400/404/401/403/413/415/421 structured errors. Every request needs the `X-Terra-Token` header: the `--token` given, or a random token generated and printed at start-up (`TerraServer.Token`); a POST must be sent as `Content-Type: application/json`; the Host header must name the server exactly (`localhost.evil.example` is refused). Loopback only unless `--allow-remote` (then a token is mandatory). One build at a time. For Rhino.Compute-style hosts call `TerraServer` in-process or run the exe.
- `terra aoi list|add|remove|use|stats <job> ...`, `terra aoi import <shp|geojson> [--crs C] [--job job --name N]`.
- `terra recent list|add|pin|unpin|remove|clear [path] [--kind folder|job] [--store file]`.

## 4. What the orchestrator must still wire (Rhino/UI/GH only)
1. Layers/materials for filled and water faces from `ModelPart.DataOps` (names in `Style.Masks`), vertex colours are done. Show the `Stamps` and the AC-1 INFO text; offer "Rebuild without smoothing".
2. Wizard pages/command options for the new `Job` fields (names above); N-01 option names can reuse the CLI option names.
3. B-03/B-07 (Rhino curve, detail zones) are not in this branch. `Aoi.Contains(x, y)` is now public.
4. Recent list in the start page: `new RecentStore()`; call `Touch` when a job or folder is opened.
5. Replace `SimpleBudget` with the Z-02 budgets when merged (same `IBudget` shape: faces, memory bytes, seconds).

## 5. Decisions worth knowing
- **Smoothing order**: seam blend (mosaic) -> sea-level flatten -> smoothing -> fill. Fills are computed on the smoothed field so valid nodes are identical in the build and verify sources. Kernels are renormalised over valid neighbours; the AOI window is read with a margin (kernel radius + buffer) so the result at a node never depends on where the AOI is cut. Nodata is never smoothed.
- **Fill gap size** = deepest chessboard distance of an 8-connected hole from valid data; deeper holes stay entirely void (all or nothing). `Interpolate` (legacy) still fills a rim up to the limit. TIN nodes outside the triangulation (a hole touching the window edge) are finished by inverse distance and counted in the report. Minimum curvature minimises squared Laplacians (natural boundary at the window edge; exact for cubics); pure thin-plate extrapolates linearly into holes bounded on one side, which can swing a few metres over 50 m - use TIN/IDW for coastal holes or check the mask.
- **Overlap**: ties for newest/densest keep the earlier tile by name; missing edition/point count for a requested rule is a BLOCK (`E121`), never a guess. Average with blend width > 0 uses feathered weights.
- **Seam blend** only touches abutting tiles: half of the residual jump (jump minus mean of the two edge slopes) is removed with a linear taper over the width; labelled `SEAMBLEND` (and W308).
- **Resampling**: target lattice = anchor of the finest tile; nodata in a stencil stays nodata; bicubic (Keys a = -0.5) falls back to bilinear in the outermost cell ring; verification compares with the resampled values and the report says so. Pillow's `resize` and numpy cross-check the kernels.
- **Multiple areas**: independent solids (documented in the seam report and `I560`).
- Real-data tests read `<work-folder>/realdata` and silently pass when it is absent.

## 6. Tests added (all green; the only failure in a loaded full run is the pre-existing wall-clock test `ContourCostFollowsCrossingsNotLevelsTimesTriangles`, which passes alone)
`DataOpsSurfaceTests` (smoothing vs scipy normalised convolution / median / Laplacian reference; margin independence; TIN/IDW/min-curvature on planes, cubic and scipy sparse solve of the same energy; max-gap; masks; other-source; Delaunay empty-circle property; sea level), `MeshQualityTests` (fault injection: degenerate, flipped, cracked meshes), `MosaicDataOpsTests` (resampling vs numpy and Pillow; overlap rules; per-seam; exact feathered blend), `AoiImportTests` (pyshp/shapely/pyproj fixtures), `PipelineDataOpsTests*` (end to end: SMOOTHED/FLATTENED/SEAMBLEND stamps, AC-1 INFO, masks, buffer, mesh tools, AOI from tiles/file, guard rails, statistics, multi-area, determinism across thread counts), `BatchServeCliTests` (batch, CLI, real HTTP client against `TerraServer`), `RealDataDataOpsTests` (E-1027 smoothing vs scipy, real seam blend vs numpy, coastal water vs scipy.label, the 136,525-node hole through all fills). Fixtures: `tests/Terra.Tests.Unit/fixtures/dataops` regenerated by `tools/RefPy/dataops_fixtures.py`.
