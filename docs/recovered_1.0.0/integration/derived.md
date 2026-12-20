> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION: derived geometry and style (branch `derived`)

Features: C-01, C-06, C-10, C-13, C-14, DG-01 to DG-06, X-06. Everything below is Rhino-independent and tested; the orchestrator only has to create Rhino objects, UI and commands from these data structures. All coordinates in the results are source coordinates (Lambert-93 metres); map them with `PipelineResult.Transform.Apply(x, y, z)` (and add `Transform.RotationDeg` to text angles) before creating Rhino objects.

## Job / options (all new members default to "off"/unchanged behaviour)

| Where | Member | Default |
|---|---|---|
| `Job.Derived` (`Terra.Core/DerivedOptions.cs`) | `DerivedOptions` with `Contours`, `Labels`, `Spot`, `Grid`, `Curvature`, `Footprints` (list of file paths) | all disabled |
| `StyleOptions.Water` | `WaterStyleOptions` (`Source` Off/Mask/NearLevel, `Color` "#4F86B5", `MaterialName`, `Transparency`, `Shine`, `Opacity`, `ShadeStrength`, `Level`, `Tolerance`, `MinArea`, runtime `Mask`) | `Off` |
| `StyleOptions.CustomRampJson` | `RampDefinition` JSON; overrides `Ramp` when set | null |
| `Job.ColorMode` | new values `ProfileCurvature`, `PlanCurvature`, `MeanCurvature`, `TotalCurvature`; `Curvature` now uses `Job.Derived.Curvature.Kind` | unchanged |
| `StyleOptions.ContourInterval` / `IndexInterval` | unchanged (1 m / 5); `Job.Derived.Contours.Start`, `.Smoothing` (Off/Light/Medium), `.SmoothingMethod` (Chaikin/CatmullRom) | Start null, Off |

## What the pipeline now returns (`PipelineResult.Derived`, type `DerivedProducts`)

* `ContourSets` (one `ContourSet` per part: `Lines`, `Interval`, `Start`, `Smoothed`, `Hash()`); `PipelineResult.Contours` still holds the same lines. Lines run with the higher ground on their left; a closed line repeats its first point. When `Smoothed` is true use `LayerScheme.Name(..., smoothed: true)` for the contour layer; the pipeline already adds message W308.
* `Labels`: `ContourLabel(X, Y, Z, AngleDeg, Text, Level, LineIndex, TextHeight, Width, Box[4])`. Create a Rhino text with the string at (X,Y,Z), rotated `AngleDeg` about its middle (centre-aligned), height `TextHeight`. Default orientation: top of the digits points uphill (`LabelOrientation.TopUphill`). `Box` can be used to trim the contour behind the text.
* `Spots`: `SpotHeight(X, Y, Z, Kind Peak/Pit/User, Prominence, Text)`.
* `Grid`: `GridOverlayResult` (`Lines`, `Ticks` with label/position/rotation, `Intersections`, `TickLength`, `TextHeight`); `GridOverlay.ToDrawing(grid, map, rotationDeg)` gives a `Drawing2D` with layers GRID_LINES/GRID_TICKS/GRID_TEXT.
* `Footprints`: `FootprintResult(File, Part, FootprintReport)`; report has `Corners` (ground z at each corner), `MinZ/MaxZ/MeanZ`, `MeanSlopeDeg` (least-squares plane), `Plane.AspectDeg`, `MeanSurfaceSlopeDeg`, `AreaM2`, `ToText()`.
* `WaterVertices`: vertices recoloured per part (the part's vertex colours already contain the water colour).

## APIs for UI / commands

* Ramp editor model (C-01): `Terra.Style.RampDefinition` (immutable; `WithStop`, `WithHardStep`, `WithSampledStop`, `MoveStop`, `SetColor`, `RemoveStop`, `Reverse`, `Rescale`, `ToRelative`, `Resolve`, `WithInterpolation`, `Validate()` returns `Errors/Warnings`, `ToJson()/FromJson()` (E701 on bad input), `ToRamp(zmin, zmax)` returns a `PerceptualRamp : ColorRamp`). `RampLibrary.Get/All/Names` for the presets, `RampTools.Legend(ramp, n)`, `RampTools.Sample`, `RampTools.InverseLookup(ramp, colour)` (legend/pixel to elevation). Store the JSON in `Job.Style.CustomRampJson`. `DerivedStage.RampFor(style, zmin, zmax)` returns the ramp the pipeline uses; Rhino code that builds legends/materials from `ColorRamp.Preset(...)` (RhinoBuilders.cs line ~189) should call it instead.
* Colour-vision (C-13): `ColorVisionSim.Simulate(rgb, Deficiency, severity, CvdModel)`; `RampAccessibility.Check(ramp, classes)` returns `RampAccessibilityReport` (`Score`, `Passed`, per-condition rows, `ToText()/ToJson()/ToSvg()` strip preview). `StyleOptions.ColorVision` accepts off, protanopia, deuteranopia, tritanopia, achromatopsia, grayscale.
* Style presets (C-14): `StylePreset.FromJob(job, name)`, `.ToJson()`, `StylePreset.Import(json)` (safe: E702 with every problem listed; unknown members dropped and reported as W701), `.ApplyTo(job)`, `.Save(path)/Load(path)`, extension `.terrastyle`; bundled `StylePresetLibrary.Bundled`, user folder `StylePresetLibrary.LoadFolder(dir, problems)`.
* Water (C-10): implement `IWaterMask` (`bool IsWater(col,row)` on source-grid node indices) or use `GridWaterMask(window, bool[])`; set `Style.Water.Source = WaterSource.Mask` and `Style.Water.Mask = mask` before `PipelineRunner.Run` (the V-06 detector's output plugs in here). `WaterSource.NearLevel` is a built-in detector. Create the Rhino material from `MaterialName`, `Color`, `Transparency`, `Shine` and assign it to a water layer; the vertex colours are already applied.
* Curvature (C-06): `GridCurvature.Compute / ComputeWindow / WriteGeoTiff`, `CurvatureColors.ForSurface`. Convention: positive = convex, units 1/m. Kinds: Profile, Plan, Tangential, Mean, Gaussian, Total (Laplacian), MaxPrincipal, MinPrincipal.
* Sections (DG-03): `SectionBuilder.Cut(v, t, path)` / `CutPlane`, `SectionResult` (`Runs` of `ProfilePoint(Distance, Z, X, Y)`, `Lines` 3D polylines on the surface, `Gaps`, `TotalAscent/Descent`, `Length3D`, `ZAt(d)`); `SectionExport.ToCsv`, `.ToDrawing(section, verticalExaggeration, title)` then `Drawing2D.WriteDxf(path, DxfVersion.R12|R2000)` / `WriteSvg(path)`. To cut by a Rhino curve, sample it to XY points (a polyline) and pass them as `path`.
* Footprints (DG-06): `FootprintReader.Read(path)` (GeoJSON or .shp), `FootprintAnalyzer.Analyze(polygon, vertices, triangles)` or with ground points; for a Rhino curve build a `FootprintPolygon { Outer = ... }` yourself.
* Spot heights / labels / grid can also be called directly: `SpotHeightFinder.Find`, `ContourLabeler.Place`, `GridOverlay.Build`.
* GIS (X-06): `GisExport.WriteShapefile(path, lines)` (.shp/.shx/.dbf/.prj/.cpg, PolylineZ, attributes ID, ELEV, INDEX), `GisExport.WriteGeoJson`; `ContourExport.WriteDxf/ToDrawing` for CAD. `ExportService.Export(res, part, path, "shp" | "geojson" | "contour-dxf")` re-imports and checks each.

## CLI (`terra`, handlers in `Terra.Pipeline/DerivedCommands.cs`)

`terra contours <job> [--interval m] [--index n] [--start z] [--smooth light|medium] [--smooth-method chaikin|catmull] [--labels] [--shp [path]] [--geojson [path]] [--dxf [path]] [--dxf-version r12|r2000] [--svg [path]] [--out dir]`
`terra profile <job> (--from x,y --to x,y | --path "x,y;x,y;...") [--vexag n] [--csv] [--svg] [--dxf] [--out dir]`
`terra spot <job> [--prominence m] [--pit-prominence m] [--separation m] [--max n] [--user "x,y;..."] [--csv] [--geojson] [--dxf]`
`terra curvature <job> [--kind profile|plan|tangential|mean|gaussian|total|max|min] [--method zt|evans] [--tif path]`
`terra grid <job> [--grid-interval m] [--crosses] [--km] [--svg] [--dxf]`, `terra footprint <job> --file f.geojson|f.shp [--csv]`, `terra rampcheck [--ramp name|--ramp-json file] [--classes n] [--svg p] [--json p]`, `terra style list|export <name> <file>|validate <file>|apply <file> <job>`.
All job-based commands accept `--aoi xmin,ymin,xmax,ymax` and `--ack-all`; they build the surface only (no solid, no verification). `terra build --export` also accepts `shp` and `contour-dxf`.

## Notes and decisions

* `DerivedGeometry.Contours` now delegates to `ContourBuilder.Extract` (same signature). The new engine uses one canonical crossing per mesh edge, chains by edge id (no coordinate rounding), treats a node exactly at a level as above it, and orients lines (high ground left). Points lie on the triangle edges: deviation from the surface is below 1e-9 m in the tests (gate G5a: 1e-6 m).
* Contours are taken from the part's top surface as built (exact grid, or the adaptive/point-cloud TIN when those modes are chosen); the plan's "from the exact-grid surface" is therefore met in exact mode and the TIN's own surface otherwise.
* Chaikin "Light" re-uses points on the old segments (still on the surface but the corner is cut); "Medium" leaves the surface. Both are stamped by `ContourSet.Smoothed`.
* `ColorVision.Apply` now uses the Machado 2009 matrices in linear RGB (the old matrices were applied to gamma-encoded values and were wrong). Achromatopsia and grayscale are the same luminance-only mapping by design.
* Independent validators (pip: numpy, matplotlib, pyshp, pyproj, geopandas, fiona, ezdxf, daltonlens, scikit-image) live in `tools/DerivedPy/` and are called by the tests through `tests/Terra.Tests.Unit/PyTools.cs`; a test returns early when python or a module is missing.
