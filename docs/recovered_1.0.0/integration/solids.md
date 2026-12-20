> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# Integration notes: agent `solids` (branch `solids`)

Features: L-05 L-06 L-07 L-08 L-09 L-11 L-12 L-13 S-08 S-09 F-10 Q-10. Everything is Rhino-independent and tested here (332 tests green).
The baseline build (Clean walls Off: E-1027 82,398 faces, hash 63b24e15d813d24f verified against the baseline commit) is unchanged. Update: the plan's section 7 table gives Clean walls default On, so the default is now merged (E-1027: 80,806 faces, same volume); 82,398 is Clean walls Off, set explicitly wherever it is reproduced (docs/PLAN_CONFLICTS.md C-1).

## Options (all in Job JSON; every default leaves the build unchanged)
`SolidOptions` (Terra.Core/Options.cs, two one-line changes): `CleanWalls` default is **true** (plan section 7 table; `false` = one wall quad per boundary edge = plan 5.7/9.1: 82,398 faces for E-1027; CLI `--clean-walls` / `--no-clean-walls`); new `Extras` (class `SolidExtras`, Terra.Core/SolidExtras.cs).
- `Solid.Base = Plinth|Stepped` now work. `PlinthWidth` (0 < w <= 100 m), `PlinthHeight` (thickness of the slab above the base, must stay below the lowest edge point, E780/E781).
- `Solid.Extras.LayerThickness` (default 1.0 m) and `StepMinThickness` (1.0 m): stepped base. Metres BEFORE the model scale (1.5 m = 3 mm at 1:500).
- `Solid.Extras.Keys` (`TileKeyOptions`): `Mode None|PinsAndSlots`, `CountPerEdge`, `WidthNodes`, `Depth`, `HeightFraction`. Needs `SplitCols/SplitRows > 1` and the flat base (E783).
- `Solid.Extras.Labels` (`LabelOptions`): `Enabled`, `SiteName`, `ShowScale`, `ScaleDenominator` (0 = from model scale), `ShowNorthArrow`, `ShowCoordinates`, `TextHeight`, `Engrave`, `EngraveDepth`, `LineWidthFraction`.
- `Job.Extras` (`ExtrasOptions`, Terra.Core/SolidExtras.cs): `Context` (off), `CutFill`, `Printer`, `ControlSurface`, `QuadMesh`, `Snapshot`. All off/empty by default.
Messages: `SolidMessages` (E780-E788, W780-W781, I780) in Terra.Core/SolidExtras.cs; other new codes E790 (quad), E791 (control surface), W782.

## Results: `PipelineResult.Extras` (class `ExtrasResult`, Terra.Pipeline/ExtrasPipeline.cs)
All geometry in MODEL coordinates (after origin/rotation/scale/z).
| Property | Content | Use in Rhino |
|---|---|---|
| `Labels[part]` : `LabelSet` | `Items` (kind "text"/"north-arrow", `Text`, `Polylines` of (x,y,z) in the base plane), `Lines`, `StrokeWidth`, `TextHeight`, `Block`, `Reading` (FromBelow) | create curves / text objects / engraving on a layer; polylines read correctly when the model is turned over about its E-W axis |
| `Engraved[part]` | pocket pixels, removed volume | info; geometry is already in `Parts[i].Triangles` |
| `Stacks[part]` : `StackResult` | `Layers[]` each `Index, Z0, Z1, Thickness, Area, Outlines (Outline2D: points, SignedArea, IsHole), Vertices/Triangles` (closed prism per sheet), `Documentation` | one layer per sheet; outlines as closed polylines (holes clockwise); `StackBuilder.ToSvg(layer, unitsToMm)` gives laser-cut SVG |
| `Printer[part]` : `ReadinessReport` | `Findings` (Id TOPOLOGY/VOLUME/SIZE/OVERHANG/LAYERS/THICKNESS/WALLS/GAPS, Status OK/WARN/FAIL/INFO, Title, Detail, Suggestion), `Verdict`, `SuggestedSplit`, `ToText()`, `ToHtml()` | show in the UI; `MachineProfile.Presets` lists machines, `MachineProfile.FromJson` for custom |
| `CutFill[part]`, `CutFillTotal` : `CutFillResult` | `Cut, Fill, Net, CutArea, FillArea, UncoveredArea, CutMap/FillMap` (per source cell of `Window`, row-major from NW) | colour map from the arrays (`Window` is in source node indices) |
| `Context` : list of `ContextModelPart` | closed meshes, one per building; `Label` text | separate layer "CONTEXT (not terrain)", never merged; `ContextRaw` has source-coordinate parts |
| `TerrainOnly` | `Holds`, `Products`, `ContextRequested`, `ContextInParts`, `Detail` | show in the report; always filled |
| `ControlSurfaces[part]` : `ControlSurface` | `DegreeU/V`, `KnotsU/V`, `CountU/V`, `ControlPoints[i,j,xyz]` (model coords), `MaxDeviation`, `Description` (starts "APPROXIMATING") | `NurbsSurface.Create(3, false, degU+1, degV+1, CountU, CountV)`, set control points (i along U) and knots (drop the first and last knot of each vector: RhinoCommon uses n+p-1 knots); name it APPROXIMATING |
| `Quads[part]` : `QuadMesh` | `Vertices`, `Quads` (4 per face, CCW from above) | `Mesh.Faces.AddFace(a,b,c,d)`; export format `objq` is also available in `ExportService` |
| `Snapshot` : `SnapshotResult` | `Data` (bytes), `Info` (sizes, ratio, sha256), `UserText` (dictionary `terra.snapshot.count/format/0001...`, chunks of 32,000 chars) | write every `UserText` entry as document user strings; to re-verify: `SourceSnapshot.FromUserText(dict)` then `SourceSnapshot.Decode(bytes)` -> `SnapshotSource : IElevationSource` (use it as `source` in `Verifier.Verify`, with the same AOI and `Origin`) |
| `TileKeys` | reserved (keys are in the part geometry; terrain triangles first) | none |

Part geometry notes: `ModelPart.TopTriangleCount` triangles are the terrain and come FIRST in `Triangles` for every base type (plinth top, key tops, engraving ceilings are later). `VerifyContext.TerrainTriangleCount` (new, set by the pipeline) makes the verifier measure nodes/areas on those only. Any code re-importing a mesh for verification should slice `Triangles[..3*TopTriangleCount]` (done in `ExportService`). With Brep conversion, expect Plinth/Stepped/keyed blocks to have planar faces only (no change in the Brep path).

## Public APIs (for commands and the Grasshopper wrapper)
- Terra.Surface: `SolidBuilder.Build(top, SolidOptions)` (Flat/Shell/Plinth/Stepped, CleanWalls), `StackBuilder.Build(top, opt, baseZ)`, `TileSplit.Partition / PlanKeys / BuildTileSolid`, `ExactVolume.Of(v,t)` (exact rational volume), `StrokeFont`, `BaseLabels.Build(...)`, `LabelEngraver.Engrave(solid, labels, depth)`, `ControlSurface.Fit(src, aoi, tol)`, `QuadMesh.FromExactGrid / WriteObj / ReadObj / Check`, `CutFill.Compute(verts, tris, DesignSurface.Plane|Tilted|Mesh|Grid)`, `ContextLayer.Build(mns, mnt, aoi, opts)`.
- Terra.Core: `SourceSnapshot.Encode/Decode/Describe/ToUserText/FromUserText`.
- Terra.Verify: `MachineProfile`, `PrinterReadiness.Check(verts, tris, profile, unitsToMm)`, `KnownAnswers.Create/Check/RunAll`.
- Commands to add in Rhino: TerrainPrinterCheck (profile picker + report), TerrainCutFill (plane / tilted / pick design surface), TerrainStack (sheet outlines), TerrainKnownAnswer (call `KnownAnswers.RunAll`, show table; self-test can include it), TerrainContext (separate layer). UI: Solid page: base type (Flat/Shell/Plinth/Stepped), plinth width/height, sheet thickness, Clean walls (default Off, tooltip "merges coplanar wall faces; changes the face count, not the shape"), Split tiles with Keys; Labels group; Machine profile drop-down.

## CLI (Terra.Cli)
`terra build job --base plinth|stepped|shell|flat --plinth W,H --sheet T,MIN --clean-walls --split CxR --keys N --label NAME --engrave --printer NAME --snapshot --quad --control TOL --cutfill-plane Z --context FILE[,FILE] --export obj,...,objq`, `terra known-answer [--nodes N --step S]`, `terra printer --list | job --profile NAME`, `terra cutfill job (--plane Z | --tilt A,B,C,X0,Y0 | --design FILE) [--map csv]`, `terra snapshot job --out f | --check f`, `terra stack job --out dir`.

## Behaviour to know
- Stepped base: the underside follows the terrain in steps of the sheet thickness, at least `StepMinThickness` below the lowest terrain point of each cell; `SolidResult.BaseElevation` is the reference for sheet 0 (the lowest floor can be above it). Needs boundary edges of one cell (exact grid, or adaptive TIN, whose boundary nodes are all kept).
- Tiles: with the exact grid the whole surface is built once and cut into blocks (union = unsplit surface exactly); adaptive TIN keeps the previous per-block build.
- Engraving: flat base, rectangular terrain footprint (circle/polygon areas get E784); works with clean walls and keyed blocks; the text window must fit inside the base (text height is reduced automatically to 90% width / 60% depth).
- Clean walls: flat base and plinth (plinth only when the area is a rectangle). Shell and stepped keep every wall quad (nothing is coplanar to merge); the build log says so.
- Existing limitation seen on the way (not changed): binary STL re-import tolerance in `ExportService` is computed from coordinate magnitude, so a model at scale 0.002 fails the STL check by 8e-8 m on the baseline as well.
