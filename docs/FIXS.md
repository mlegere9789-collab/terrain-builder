# Fix round S: the independent any-place matrix (QC-11)

Source: `/home/user/audits/QC-11.md` (an independent reviewer ran 64 synthetic sites on every continent through the built `terra`). Every finding below ends FIXED with a test that failed before the change and passes after it, or DISPUTED with evidence. The Rhino layer is compile-only here: the steps CO-90 to CO-92 of `docs/RHINO_VERIFICATION.md` are the owner's.

| Finding | Result | What was wrong | Test (all in `tests/Terra.Tests.Unit/FixS`) |
|---|---|---|---|
| B-1 | FIXED | A projected + vertical target on a legacy datum (Amersfoort/NAP, OSGB36/ODN, CH1903+/LHN95) took the geoid off twice; a 2D end moved `z`. The vertical step now happens in the WGS 84 frame, `z` passes unchanged through a 2D end, as PROJ does. | `FixSVerticalPipelineTests` (428 rows written by PROJ 9.8.1: 30 horizontal systems x EGM96 x 2D / 3D / compound, six kinds of pair) |
| B-2 | FIXED | The IFC wrote the US survey foot as 0.304801 m (1.2 m east and 3.9 m north in Texas Central). Every writer and every place that names or converts a foot is audited. | `FixSUnitFilesTests` |
| M-1 | FIXED | A building's roof depended on where it stood (a 0.1 m shift flipped Gable / Complex). The roof is fitted in a frame anchored on its footprint, in coordinate order; a facet of under 4 % of the roof points is dropped. | `FixSRoofInvarianceTests` (50 random placements of a gable at 25 degrees, 50 of a flat roof, 20 each for 0 and 45 degrees, 20 flat at 0) |
| M-2 | FIXED | The STL read-back of a surface with walls failed by 0.00008 m on an exact mesh. The node tolerance carries the slope. | `FixSExportTests.StlOfASteepSurface...` |
| M-3 | FIXED | `export --format geotiff` read the area in metres, every other command in the unit of the CRS. | `FixSExportTests.TheAreaOfAFootJobIsReadInFeet...` (eight commands) |
| M-4, m-4 | FIXED | A WKT that names an implemented CRS, ESRI `Albers`, and the ESRI dialect of 1,159 registry systems were "no coordinate system" or kept as a raw line. | `FixSWktRoundTripTests` (all 6,198 projected and geographic systems of the registry, five WKT dialects) |
| m-1 | FIXED | `terra ingest` of point clouds exited 2. | `FixSMinorTests.IngestOfAFolderOfPointClouds...` |
| m-2 | FIXED (same cause as M-3) | obj,stl,geotiff on a point-cloud job wrote nothing. | `FixSExportTests.GeoTiffWithObjAndStlOnAPointCloudJob...` |
| m-3 | FIXED | The height system was dropped from the GeoTIFF, CityJSON and IFC. | `FixSMinorTests.AGeoTiffExport...`, `FixSUnitFilesTests.TheHeightSystemIsStated...` |
| m-5 | NOT THIS ROUND | The time zone by nearest place belongs to fix agent R. | - |
| m-6 | FIXED | `--height-grid-crs EPSG:5703` was refused for a ftUS target. | `FixSVerticalPipelineTests.AGridRegisteredForOneUnit...` |
| m-7 | FIXED | `Height.Mode` was named after one country's system. | `FixSMinorTests.HeightModeNamesAreNeutral...` |
| m-8 | FIXED | A COPC with zero header bounds said "0 m2" and E130. | `FixSMinorTests.ACopcWhoseHeaderBoundsAreZero...` |

The any-place guarantee is kept tested by `FixSAnyPlaceMatrixTests`: 43 sites (30 countries and territories; Antarctica, both poles, both sides of the antimeridian, the Dead Sea, Quito; metre, US survey foot and international foot; compound systems; ESRI WKT without identifiers; two user-defined systems without an EPSG code) in LAS 1.2 with GeoKeys, LAS 1.4 with WKT1, WKT2 and ESRI WKT, LAZ, COPC, GeoTIFF and a LAS that states nothing. The centre of each site in its system, the EGM96 separation and the WKT are PROJ's numbers (`tools/CrsRef/gen_fixs_matrix.py`); the ground is an analytic surface.

## Limits that remain, honestly

* The vertical datum to vertical datum conversion goes through the ellipsoid and needs a grid for each datum; only the world geoid EGM96 comes with the program, so the sweep of B-1 uses EGM96 as the height system (the national grids were checked by the reviewer against PROJ with grids that are not shipped).
* A projection written in a form the registry does not compare (for instance the Swiss oblique Mercator written as a Hotine one) is recognised by its exact name (EPSG name or ESRI alias), the same unit and the same ellipsoid, and, where the method is the same, the same parameters: a system that carries the name of a registry system and differs in everything else is kept as written.
* The COPC octree cube is an upper bound of the extent; the points themselves are measured when the census runs.
* Rhino itself was not run: CO-90 to CO-92.
