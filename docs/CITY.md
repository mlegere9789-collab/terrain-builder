# The city module (M1): buildings and other structures from LiDAR

`Terra.City` is a Rhino-independent library (net7.0 and net48). The Rhino shell is `Terra.Rhino/RhinoCity.cs`, the commands are `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport`, `TerrainCityReport` (Terra.Plugin), the window is `CityDialog` (Terra.UI). Nothing in it depends on a country: a place appears only as a labelled fixture of the test matrix.

## What it does

| Step | Spec | Code |
|---|---|---|
| M1.1 building blocks from classified points | cell clustering of the building points, step-limited 4-connectivity (neighbouring roofs of different height are separate), small fragments joined to their neighbour, holes of less than 8 m2 filled, outline traced from the cell mask (outer ring and courtyard holes), simplified, straightened to the wall direction (rectangle from the points when the object is a rectangle, axis snapping otherwise), every edge moved to where the points end (99.5th percentile), small objects re-outlined from every return at the roof level | `BlockFinder`, `FootprintTracer`, `FootprintRegularizer` |
| M1.2 footprints and classes anywhere | classes of the file when informative (ground and buildings/plants/decks); ground kept and the rest sorted when only the ground is marked; complete self-classification otherwise: progressive morphological ground filter, local plane/line analysis (PCA), roof regions, linear structure groups; given outlines (cadastre, map) replace the clustering | `CityClassifier`, `CityBuilder.BlocksFromFootprints` |
| M1.3 real roofs (LoD2) | RANSAC with local sampling and a fixed seed, least-squares refinement, facets joined, level roofs made level, slopes turned square to the walls, opposite slopes made equal; form named flat, shed, gable, hip or mansard; the roof is the lowest of its planes; the planes must describe at least 72 % of the roof points or the building is a block | `RoofFitter`, `RoofMesher`, `RoofFactory` |
| M1.4 other structures | bridges (class 17, or flat elongated decks that meet the ground at their ends and stand clear of it at the sides), towers (tall slender buildings, class 15/16 groups), walls (solid, thickness measured), fences (see-through, nominal thickness), sheds (small low buildings) | `StructureFinder`, `CityBuilder.MakeObject` |
| M1.5 editable, updatable, exportable | `CityEditor` (outline, height, eave, base, roof form and slope, move, kind, lock, delete, add, reset, undo/redo); `CityBuilder.Update` (per-object fingerprint of points and settings: unchanged objects are not recomputed, edited and locked ones are kept); `CityExporter` (OBJ+MTL, glTF, GLB, IFC4, DXF, CityJSON 1.1), each file read back by an independent check before it is kept; the origin of every format is in metres plus the CRS unit, and IFC `IfcMapConversion` gives the eastings, northings and height in the ONE map unit of the CRS (`CityExportUnitsTests` reads each format back for metre, foot and US-foot CRS; audit F-10) | `CityEditor`, `CityBuilder`, `CityExporter`, `ExportChecks` |
| M1.6 any place | `CityGuard` memory model (FixedBytes, per point, per cell, per building, self-classification surcharge) calibrated on the allocations of real runs; `CityAdvisor`/`CityAdvice` (what will happen, in plain words, in both languages); `CityPreflight` (CRS units: metres, feet, US survey feet; degrees refused with a metric suggestion; no CRS is never assumed); `CityTiler` (tiles with a margin, each building kept once and whole: a tile whose data cut a building longer than the margin is rebuilt with a larger margin, up to `maxMargin`, messages W912 and W913; audit F-16) | `CityPlanning.cs` |

## Data flow

`ICityPointProvider` (files, memory, or the place module) -> `CityPreflight.ToCloud` (units to metres, CRS recorded, local origin) -> `CityClassifier` -> `GroundModel` -> `BlockFinder` -> `RoofFitter` (parallel, deterministic) -> `StructureFinder` -> `CityModel` -> meshes (`RoofMesher`, closed manifold solids) -> Rhino objects / export files. Everything in model coordinates is in metres relative to an origin stored in the model; `CityPlacement` decides how that becomes document coordinates (on the terrain's model transform when the document names the same CRS, from the document, or local).

## Interface to the place module (AnyPlace)

The city module needs only these two interfaces, defined in `src/Terra.City/Terra.City/CityProviders.cs`:

```csharp
public interface ICityPointProvider {
  string Id { get; } string Name { get; } bool NeedsNetwork { get; }
  bool Covers(CityArea area);                       // cheap, no download
  CityPointBatch Fetch(CityArea area, CityFetchOptions options, CancellationToken ct);
}
public interface ICityFootprintProvider { string Id { get; } IList<Polygon> Fetch(CityArea area, CityFetchOptions options, CancellationToken ct); }
```

`CityPointBatch` carries the `PointSet` (source units), the CRS and vertical CRS of the points (required: no default country), the credit and licence line, the source files and whether the provider says the points are classified. The place module implements `ICityPointProvider` for each national portal (tile selection, CRS resolution, throttling, SHA-256, cache, `OnlineConsent`) and registers it in the city dialog (`CityDialogModel.Providers`); `CityRunner.Run(provider, area, options, footprints, template, ct)` then does fetch, preflight and build in one call. Registration: `CityProviderRegistry.Register(provider)` at the place module's start-up makes the provider appear as a source in the dialog (`CityDialogModel.LoadProviders`). A provider with `NeedsNetwork` never runs unless `City.OnlineConsent` is on. `FilePointProvider` (LAS, LAZ, COPC) and `MemoryPointProvider` are the two built-in ones.

## Verification done here

- About 660 unit tests (theory cases counted) (`tests/Terra.Tests.Unit/City`), traceability rows `FM1-xx` in `docs/traceability_expansion.json`.
- A matrix of 21 labelled places in 13 countries (metres, feet, US survey feet; classified and unclassified; eight scene styles): every object found with its kind, outline overlap at least 0.9 (0.8 unclassified), heights within 0.4 m, roof forms exact, every solid closed.
- Real LiDAR: a 110,000-point trim of the Autzen survey (Oregon, feet, WKT without an EPSG code, ground-only classes), tests/data/PROVENANCE.md.
- The exporters were also opened with independent programs once (`scripts/validate_city_exports.py`): ezdxf (DXF audit: 0 errors), trimesh (OBJ, glTF, GLB), IfcOpenShell (IFC4 schema and geometry of every product), cjio (CityJSON 1.1). cjio's `validate` needs the compiled `cjvalpy`, which is not installable here; the structural validation of CityJSON is the in-repo check.

## Limits imposed by data or by the method (honest list)

- A roof needs about 4 points per square metre; below that buildings are blocks (and the advisor says so). Overhanging eaves are not modelled.
- **Round buildings (QC-8 M8):** a plan whose convex hull fills at most 90 % of its smallest bounding rectangle and whose cells fill the hull (a disc, an ellipse, a hexagon; not an L, a T or a U) keeps a round outline of 16 to 48 corners. Its area is that of the hull of the roof points corrected for the share a hull of that many scattered points misses (about 3.35 / n^(2/3); measured by simulation, 100 to 12,000 points), so a 4 m radius silo is within 5 % of its true area where the older 4-corner box was 13 % to 24 % too large. The correction assumes the points are scattered evenly over the roof; a roof with few returns near its edge comes out a little small.
- **A typed coordinate system wins (QC-8 M9):** `terra city FILE --crs EPSG:n` is used for every file even when a file names its own; the result says so (W1221) with both codes. An unknown code is refused as unknown (E1222), whether or not the file has a system.
- Cross roofs, domes and curved roofs, and buildings with several levels of flat roof, are blocks. A roof that the planes describe at less than 72 % is a block, whatever its true form.
- Terraced houses with no gap and the same roof height are one building.
- Without classes, a terrain step above 5 m next to a plateau narrower than about 150 m can be taken for a building; outlines of small objects from unclassified points are good to about one point spacing.
- Fences and thin walls come only from class 64 or from long thin groups of points; a fence's thickness is nominal.
- The ground under a building is interpolated from its surroundings (nothing is measured there).
- The Rhino layer (dialog, commands, placement on the terrain) compiled but was never run: `docs/RHINO_VERIFICATION.md`, section "The city".
