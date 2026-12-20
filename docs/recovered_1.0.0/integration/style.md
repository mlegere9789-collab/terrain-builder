> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION: branch `style` (what the orchestrator wires into Rhino, UI, commands, Grasshopper)

All headless parts are implemented and tested; nothing in Terra.Rhino / Terra.UI / Terra.Plugin / Terra.Gh was edited.
Every new Job option is reachable by name (`--set Group.Setting=value`, `JobOptions.TrySet`, the wizard "All settings" tab) and has an English + French label.
New message codes (English + French in Strings.*.json): I570, I571, W316, W710, E192, E705, E706, E707, plus variants E190#2, E190#3.

Merge note: `Strings.en.json` / `Strings.fr.json` get appended keys at the end (and E190 variants): expect a trivial add/add conflict with other branches; resolve by keeping both sides.
Shared files touched surgically: Options.cs (one-liners), DataOpsOptions.cs (1), DerivedOptions.cs (1), Pipeline.cs (a few lines: see below), DerivedStage.cs (1 property), Verifier.cs (VerifyContext.ExpectedTopArea), Audit.cs (A-08/A-11/A-14 blocks, TileStats/AuditReport trailing members), Program.cs, DataOpsCommands.cs, DerivedCommands.cs.

## DG-07 Terrain under building
- Options: `Derived.UnderBuilding.Enabled` (false), `.CellSize` (0 = node step), `.MinArea` (16 m2), `.BuildingClass` (6), `.MinBuildingFraction` (0.25), `.OnlyBuildings`, `.IncludeNodata` (true).
- Result: `PipelineResult.Derived.UnderBuilding` (`UnderBuildingResult`, Terra.Surface) with `Regions` (`UnderBuildingRegion`: Id, Kind `UnderBuilding|NoGroundPoints|NoData`, Cells, Area, Perimeter, bbox, centroid, BuildingFraction, ZMin/ZMax/ZMean of the model, `Rings` = closed rings x,y,x,y.. in Lambert-93, CCW = outer boundary, CW = hole).
- Rhino shell: for every region create closed polylines (one per ring; holes are the CW rings) on layer `LayerTree.PathOf(LayerRole.NoSupport)` ("Terrain::No ground points"), user text = `region.ToText()`; Kind decides the colour (UnderBuilding red, NoGroundPoints orange, NoData blue as in `UnderBuildingStage.ToDrawing`). Report lines are already in `res.Log` ("underbuilding: ...") and message I570 is in `res.Messages`.
- Exports: `UnderBuildingStage.ToGeoJson/WriteGeoJson/ToCsv/ToDrawing(...).WriteDxf/WriteSvg`.
- CLI: `terra underbuilding <job> [--cell m] [--min-area m2] [--min-building f] [--building-class n] [--only-buildings] [--no-nodata] [--geojson|--csv|--dxf|--svg [path]] [--out dir]`; `terra build ... --under-building [--cell ..]`.
- Command to add: `TerrainUnderBuilding` (set the option, run, create the objects above).

## C-05 hillshade / C-03 slope / C-13 colour vision
- `Style.HillshadeMulti` (bool): four suns 225/270/315/360 degrees, weights .2/.3/.3/.2 (wizard checkbox next to sun azimuth).
- `Style.BakeTexture` (bool): the colouring is baked to a planar PNG atlas + UV (`ModelPart.Atlas`, `ModelPart.Uv`; the existing photo export path writes the PNG, OBJ/MTL, PLY and the Rhino texture). In Rhino use `part.Atlas.Encode()` like for photos. Wizard: "Bake colours into a texture" checkbox. Build log line "texture: colouring (...) baked into ...".
- `Style.SlopeUnit` {Degrees, Percent}, `Style.SlopeThresholdsPercent` (18,36,58,100), `Style.SlopeRampJson` (RampDefinition JSON, positions in the slope unit; Relative = 0..90 deg / 0..100 %). Ramp editor for slopes: start from `SlopeStyling.ClassRamp(thresholds, unit)` (editable `RampDefinition` with hard steps that reproduces the classes exactly), open the existing `RampEditorDialog`, store `def.ToJson()` in `Style.SlopeRampJson`. Legend labels: `SlopeStyling.ClassLabels`.
- `Style.ColorVision` is now a PREVIEW (plan: "Preview only"): the model keeps its true colours; `ModelPart.PreviewColors` (ARGB per vertex, null when off) is the simulated set: show it in a display conduit / viewport toggle ("Colour-vision preview"), never write it into the mesh. `Style.ColorVisionApplyToModel` (default false) bakes it into the model on request (checkbox "Apply to model").

## B-01 snap to nodes, B-02 regular polygon, B-04, B-06
- `DataOps.SnapToNodes` (default true). Off: exact-grid mode + rectangular area only; the surface is cut along the area edges (`EdgeClip`), edge vertices lie ON the surface, every node inside keeps its exact height, layer/name get the stamp `SNAPOFF`, message I571; other modes/shapes get W316. Wizard Area page: drop-down "Snap to nodes: On / Off (edges interpolated, labelled)".
- `AoiFactory.Regular(cx, cy, r, n, rotationDeg = 0, name)`: circumradius r, n = 3..1000, CCW, first vertex `rotationDeg` clockwise from north. Wizard polygon tool: centre + radius drag + sides spinner; `terra aoi add <job> <name> --regular cx,cy,r,n[,rot]`.
- B-04 multi-tile selection: `AoiTools.FromTiles(source, names)` already exists; the map view only needs to collect the clicked tile keys. `AuditReport.MissingTiles` (`MissingTileInfo`: Key, bbox, AoiOverlapM2, AoiOverlapFraction) gives the missing-tile rectangles for the hatching (T-08) and what each means for the area.
- B-06 user path (Core API `AreaTools`): `AreaTools.Add(job, name, aoi, maxError?, mode?, diagonal?, faceBudget?, nodata?, solid?, replace)`, `AddSaved`, `Remove`, `List` (first entry = the job's own area, `IsMain`). CLI: `terra aoi area list|add|remove <job> ...` (`--rect`, `--circle`, `--regular`, `--saved`, `--file`, `--e`, `--mode`, `--no-solid`, `--replace`). Wizard: an "Areas" list under the Area page (add current/saved area with its own e; remove). `terra build` already builds a job with `DataOps.Areas` through `MultiArea`.

## C-09 materials / C-12 layer tree (data for the Rhino shell)
- `Style.Materials` ("Standard" | "Print" | "Presentation"), `Style.MaterialsJson` (custom, overrides), `Style.LayersJson` (custom tree).
- `MaterialScheme.For(job.Style)` -> `Materials` (`MaterialSpec`: Name, Color, Transparency, Shine, Reflectivity, UseVertexColors) and `For(LayerRole)`: the material per layer role. Create every material of `Materials` once (names: "Terrain matte", "Terrain base satin", "Terrain printed", "Water (glass-like)", "Filled data", "No ground points") and assign it BY LAYER (`Layer.RenderMaterialIndex`), not per object; remove the per-object `MaterialFromObject` code.
- `LayerTree.For(job.Style)` -> `Layers` (`LayerSpec`: Role, Path, Color, PlotWidth in mm). Create layers from it with `Layer.PlotWeight = PlotWidth` and `Color`; contours index 0.35 / regular 0.10 come from the tree (replace the per-object PlotWeight in RhinoBuilders). The terrain layer's own name still comes from `LayerScheme.Name(...)` as a child of `Terrain`. A test checks that every `"Terrain::..."` literal in Terra.Rhino/Terra.Plugin is a path of the tree.

## A-08 / A-11 / A-14 audit data for the viewers
- `AuditReport.MissingTiles`, `AuditReport.Seams` (`SeamStat` list), `AuditReport.FlatAreas` (`FlatArea`: nodes, area, bbox, tiles), `TileInfo.Stats.NodataBits` (1 bit/node, row-major, row 0 north) and `NodataMaskImage` (`Render(tile, factor)`, `ToPng(tile, factor)`, `IsNodata`, `WorldFile`, `Write(report, dir, allTiles, factor)`): nodata = white, data = black, opaque PNG from our writer + .pgw + .json. Mask viewer: show `ToPng(tile, factor)` for the chosen tile; seam viewer: draw `Seams` rows.
- `AuditOptions.AoiArea` is filled by `PipelineRunner.Prepare` from `job.Aoi` (A-08 effect on the area). A-14 now joins flat areas across tile seams and compares each connected area with `AuditOptions.WaterFlatArea` (the `pipe` branch makes that threshold a Job setting).
- CLI: `terra audit <files> --masks <dir>`.
- Stale texts fixed: A-24 ("PDF is not implemented"), A-03 ("conversion ... not implemented"), Verifier header comment.

## F-07 / Y-01 / T-05 / V-06
- `Document.OnlyWhenVerified` (default true) + `DocumentPolicy.Decide(job.Document, res.Verified)` -> `DocumentActions(Group, Lock, Reason)`: the shell groups/locks exactly when `Group`/`Lock` is true and writes `Reason` to the history/report otherwise (lock implies group).
- Y-01: style presets already import/export as files (`StylePreset`); NEW `SettingsPreset` (all user settings as `.terrapreset`: `FromJob`, `Save`, `Load`/`Import`, `ApplyTo`): "Export preset..." / "Import preset..." buttons in TerrainSettings beside Save/Load, and use `SettingsPreset.FromJob(job, "defaults")` as the format of the per-user defaults too. CLI: `terra preset export|import|show`.
- T-05 / V-06 ranges enforced when a job runs (`DataOpsRanges.Check`, message E192): `DataOps.Seams.BlendWidth` 0..50, `DataOps.SeaLevel.MinAreaM2` 1,000..1,000,000 (only while detection/flattening is on), `SeaLevel.ThresholdM` 0..100. UI spinners should use the same bounds.

## CLI summary (new)
`terra underbuilding`, `terra build --under-building --snap off --hillshade-multi --slope-unit percent --slope-thresholds a,b --slope-ramp f.json --bake-texture --colorvision-apply`, `terra aoi area ...`, `terra aoi add --regular`, `terra audit --masks dir`, `terra preset ...`.
