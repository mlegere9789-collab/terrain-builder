# Fix round Z: the data list, files that are not data, and the coordinate-system chooser

Status: built on master `1a216f7`, branch `fixz`. Rhino was never run: the Rhino layer (the wizard, the new list control and the chooser window) is compile-only; everything it decides is in headless code with tests.

## What the owner saw

In the wizard, page *Quick start*, the owner pressed *Add folder...* and chose a folder, then *Add files...* and chose LiDAR data. Nothing seemed to happen: the data list said "No data yet", a line said "11 files cannot be used; what to do is written ...", *Details of the check* was empty, and below it said "Your area: add your data first".

## What the files were (found with the owner's upload)

The folder held **11 DXF files that are map layers** downloaded from MassGIS (flood hazard, parcels, the LiDAR tile index current and legacy, USGS quads, census blocks, block groups and tracts, towns, soil areas, USGS grid): one or a few closed polylines each, in Massachusetts State Plane metres. No elevation data and no point cloud. So "cannot be used" was true; the defect was the experience: nothing listed, no reason, a blank check, and no way forward. Two of them are committed as fixtures (`tests/data/lidar_delivery/massgis`).

## Findings and what changed

| Id | Finding | Where (before) | What changed | Tests |
|---|---|---|---|---|
| Z-01 | Files that are not data (outline maps in DXF, shapefile, GeoJSON, KML; the parts of a shapefile; README, metadata, reports, tables) were counted as "cannot be used" | `Ingest.Classify` ended in `InputKind.Other, "not recognised"`; `TerrainWizard.ApplyIngest` kept only these in `_unusable` | `FileSniff` classifies them by content (new kinds `TileIndex`, `Document`); a map layer reads *Skipped: a map layer of polygon outlines (layer, N shapes), not elevation data*, the LiDAR index also says where to get the LiDAR | FFIXZ-01, FFIXZ-02 |
| Z-02 | The data list showed only the usable files, and the Quick start page had no list at all | `_files` (Data page only) | `DataListView` on both pages, one line per file for every kind (usable, needs a coordinate system, cannot be read, skipped, photo, companion file); what to do for each file that cannot be used sits under the list | FFIXZ-01, FFIXZ-14 |
| Z-03 | *Details of the check* empty whenever the audit had not run (always the case when no file is usable data) | `ScheduleAudit` needs `_files` not empty | `DataLines.CheckLines` fills the list (A-00, A-01, A-02) until the audit replaces it; a click explains a line | FFIXZ-01, FFIXZ-14 |
| Z-04 | Status counts not tied to the list | `DataSummary.Build` and `_quickSummary` counted different things | `DataLines.Summarise` counts the lines; "No elevation or LiDAR data in these N files. They are map layers." and the Find data button when nothing is data | FFIXZ-01, FFIXZ-02 |
| Z-05 | A point cloud or raster with no coordinate system was a dead end (A-02 BLOCK, "type it in Place.Crs"); the height system named for a file was silently dropped (`PointCloudSet.Open`, `text2 = ""`); a GeoTIFF without a system ignored the named one | `PointCloudSet.cs`, `PipelineRunner.cs` | *Set the coordinate system...* chooser (search by name, code, country, state, zone, unit stated; *Suggest from the data*; heights unit, default = the horizontal one, stated), *Use the same for all files*; stored in `JobSource.Crs/Vertical/VerticalUnit`; used by point clouds and GeoTIFF rasters; rows A-02 "CRS assumed" and A-03 "Height unit named by you"; command line `--crs`, `--vertical`, `--vertical-unit` on `audit` and `build`, `terra crs suggest` | FFIXZ-05, 06, 09, 10, 11, 13, 15 |
| Z-06 | A header with empty or wrong bounds made the file look empty for the area (the list showed extent 0,0 to 0,0 and the area query skipped the file) | `PointCloudFile.Bounds`, `PointCloudSet.Read` | `PointCloudFile.MeasureBoundsIfSuspect` reads the first points, and the whole file once when they do not agree with the header | FFIXZ-07 |
| Z-07 | One bad file made the whole folder fail with one message, or ended the checking batch on its worker | `Ingest.ScanFolder` (`EnumerateFiles`, `Classify`), `PointCloudSet.Open` catching only two exception types, `CheckStatuses` catching four | `Ingest.ClassifySafe`, `EnumerateFilesSafe`, a catch-all for non-cancel exceptions in `PointCloudSet.Open`, `FileCheck.Run` (never throws) | FFIXZ-04 |
| Z-08 | A busy flag that is never reset: when showing a result threw (anything but a `TerraException`), the next input never started and every later *Add* only said "N more input(s) waiting" | `StartNextIngest` set `_ingestBusy` and reset it only on the happy path | `IntakeQueue.Complete` always lets go of the flag; the wizard uses it | FFIXZ-12, FFIXZ-14 |
| Z-09 | Point-cloud files in different coordinate systems in one folder were merged without a word | `PointCloudAudit.Items` had no check (rasters had "Same CRS on every tile") | Row A-02 "Same CRS on every point-cloud file" names the files of each system; the list says so and offers *Keep only the files of this system* | FFIXZ-09, FFIXZ-05 |
| Z-10 | Points that were never classified: a BLOCK (A-22) with no action | `PointCloudAudit.Census` | The line says it plainly; `AuditFixes` A-22 = `Points.Classes=0,2,66,9`; the line becomes usable and says every point is used as ground | FFIXZ-08 |
| Z-11 | No immediate feedback; no Esc | `AddFilesDialog`, `AddFolderDialog`, `OnKey` | *Reading N files...* at once, "found" progress for a folder; Esc cancels the reading and checking (`CancelBackground`) | FFIXZ-14 |
| Z-12 | A DXF, shapefile or GeoJSON that holds heights was "not recognised" | `Ingest.Classify` | Named specifically: contours and 3D lines (usable only as break lines, never as terrain: the product has no DXF reader and builds terrain from rasters and point clouds), 3D surfaces and points (export as GeoTIFF, LAS, LAZ), points shapefiles, with what to do | FFIXZ-03 |

## Facts about the product that decide the rest

- The product reads elevation from GeoTIFF/BigTIFF and the other rasters, and from LAS, LAZ, COPC, PLY, PCD, E57 and text point files. Vector files are never terrain. Lines with heights (shapefile, GeoJSON, WKT, CSV) can only be *break lines* beside real elevation data.
- A coordinate system is never assumed. The only sources are the file, the person (this round's chooser, `--crs`, `Place.Crs`) and the registry search/suggestion the person confirms.
- Heights are converted only by the unit of a vertical coordinate system the file states or by the unit the person names; the audit says which (A-02 "Length unit converted", A-03 "Height unit named by you").

## Intended differences against 1.0.0

`terra ingest` names a DXF, shapefile, GeoJSON or KML outline map, a README, an XML or a PDF with the new kinds `TileIndex` and `Document` instead of `Other` / `Sidecar` (a GeoJSON used to print "JSON sidecar"). Point-cloud files of several coordinate systems now give a BLOCK row (they were merged). A height system named for a file that states none is now used (it was dropped). The recovered 1.0.0 differential suite does not exercise these inputs.

## Limits

- A suggestion is a list of systems in which the numbers land inside their area of use and within 100 km of the place. Several datums of one projection land within a kilometre of each other: they are shown as one answer with the others listed beside it; the person picks. Without a place many systems fit and the list says so. The place comes from the *Where?* box (coordinates); a place typed as a name needs it resolved first.
- Search by country uses the outlines of `CountryLocator` (1:50m, about 1 km): a system is "of a country" when most of its area of use is inside it; with other words beside the country, any system that covers a point of the country.
- Per-line actions are a button for the selected line (and a double click), not a button inside every row, because the Eto list box has no per-row controls.
- The Rhino layer was not run: `DataListView`, `CrsChooserDialog` and the wiring in `TerrainWizard` compile and are scanned by tests; steps CO-98 to CO-100 are for the owner.

## What was run and what was not

Run on this machine (four cores, shared with other agents, so slow and twice hit by kernel out-of-memory kills):

- The full unit suite, once at the end of the round: **8,860 tests, 8,857 passed, 3 skipped (as on master), 0 failed** (about 46 minutes). The first full run of the round had 16 failures, all in guards that read the round's own files (the labels quoted in the guides, a place name in a comment, the French typography of the new guide steps, a missing French audit-name prefix, the new dialog not in the layout guard, the job text property list, two traceability rows, the English-literal sweep, the "plug-in" word in French); each was fixed and the failing guards re-run green (271 and 447 tests).
- The round's own tests: **114 tests** (`Terra.Tests.FixZ`, 16 traceability rows FFIXZ-01 to FFIXZ-16), of which one failed first for the reason it tests (a header with a zero scale was accepted as an empty-looking file) and the suggestion tests failed first until equivalent datums were grouped. They also pass on the **net48 builds** of the libraries (`scripts/test-net48.sh --filter FixZ`: 114 of 114; one of them calls the command-line program's own function only in the net8 run).
- `tests/Terra.Tests.Rhino` (structure of the Rhino layer): 11 passed.
- The whole solution (every library for net7.0 and net48, Terra.Plugin, Terra.Rhino, Terra.UI, Terra.Gh, the command-line tool): builds.
- The differential suite against the recovered 1.0.0 binaries: the round added members (DataFileInfo, IngestItem, PointCloudFile, AuditFixes, PointCloudSet, JobSource) and new text, so the allow-list was re-recorded with `scripts/regen_differential.sh` (rules with guards added in `tools/classify_diffs.py` for the new members; the job file of a job that names no height unit is byte for byte the 1.0.0 job, which is why `JobSource.VerticalUnit` is written only when set). Two lines the script could not explain were timing flakes of the fuzzer (an elapsed-time field, a hang test) and were not recorded. The confirmation run had three failures (`crs-find`, `crs-transform-utm`, `build-solid-default`) in which one of the two compared programs printed nothing because the kernel killed it for lack of memory; the three pass when run alone (3 of 3), and all other tests of that run passed.
- `terra audit` and `terra crs suggest` on the synthetic files, before and after: before, `terra ingest` called the DXF, shapefile parts and README "Other / not recognised" and a header without bounds printed "extent 0,0 to 0,0".

Not run, and why:

- **Rhino.** Nothing of the wizard window, the list control, the chooser window or the file dialogs ran. They compile (net7.0 and net48) and their wiring is scanned by tests; steps CO-98, CO-99 and CO-100 are for the owner.
- The 3DEP-style name and real-world delivery cases are synthetic files written with laspy (`tests/data/lidar_delivery/tools`); no real survey data other than the two MassGIS map layers the owner supplied.
- Huge folders (hundreds of tiles) were not timed; the reading is on a worker with a cancellation check per file.
