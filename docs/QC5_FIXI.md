# QC-5 findings M1, m1, m2, m3, m4, m5, m6, m8, m9 (fix agent I)

Branch `fixi`, from master 7d7bc9f. Every finding has a regression test that failed before the fix (run on the unfixed code, see the log in the report) and passes now. The tests are in `tests/Terra.Tests.Unit/FixI`.

| Finding | Status | Fix | Tests |
|---|---|---|---|
| M1 foot CRS | FIXED | `JobUnits.ToMetres` converts the sections, the user's spot points, the TIN's zones, break lines and re-detail regions, the image bounds, the cut/fill plane (level, gradients, place: the old code multiplied the gradient `C` by the vertical factor and left the level `A` alone) and the elevation settings; `[JobCoordinate]` on every such number; the guard walks the type graph on every path | `JobCoordinateTests` |
| m1 anonymous WKT | FIXED | when nothing tells the candidates apart: one datum, or the definition names a datum all of them name (successive realisations): the lowest code; an anonymous datum on the WGS 84 ellipsoid is named as the UTM zone (or other system) on WGS 84, EPSG:326xx/327xx, and the audit says so ("by its projection, parameters and the WGS 84 ellipsoid (the definition names no datum, so the generic WGS 84 system is used)"); otherwise the definition is kept as a custom system | `CrsAnonymousWktTests` |
| m2 Greek datums | FIXED | the generator keeps the best 7-parameter fit (residual 9.0 m) of PROJ's "Greek to WGS 84 (1)" when no operation of a datum fits within 1 m (bound 15 m), with the accuracy inflated by the residual (10.8 m); counts in `CRS_DATUMS.md` and `QC1_FIX_H.md` corrected (60 datums, 62 geographic CRS, 233 projected CRS without an operation) | `GreekDatumTests` |
| m3 CRS above 5 cm | FIXED / documented | the sweep (3 random points and the 4 corners of the area of every CRS, seed 4242, 46 095 points, 6 585 CRS): 20 CRS differ from PROJ by more than 5 cm (the older documents said 16 for a sweep of 2 random points); the list is pinned with the reason of each in `CrsAboveFiveCentimetresTests`; ONGD14 (7372 to 7376) stated 0.1 m against 1.1 to 1.4 m: the generator now raises the stated accuracy of a datum with one operation to the difference PROJ shows in the opposite direction (1.36 m); nothing else changed in the registry | `CrsAboveFiveCentimetresTests` |
| m4 terra serve | FIXED | with `--root` the server's own work folder is `<root>/.terra-serve` (a `--work` folder is the operator's own) and only an `outDir` the caller gave is checked; `/verify` never needs one; the flag is `--root` in code, help and documents (the comment and the traceability row said `--allowed-root`) | `ServerRootTests` |
| m5 antimeridian | FIXED | `GeoJsonSpace.LineGeometry` (LineString, or MultiLineString cut at 180 with the crossing latitude and height interpolated) for the contour writer, `GeoJsonSpace.PolygonParts` (one polygon on each side, holes assigned, a ring round a pole kept) for the terrain-under-buildings writer | `GeoJsonAntimeridianTests` |
| m6 TerrainFootprint | FIXED | `FootprintGeoJson.Build` (Terra.IO, Rhino-independent): longitude and latitude, `sourceCrs`, no `crs` member, MultiPolygon when cut; the command calls it; `FootprintReader` reads it back to the model's coordinates; Rhino step CO-60 | `GeoJsonAntimeridianTests.TheFootprint*`, `AFootprintAcross*` |
| m8 SeasonLook | FIXED | `SeasonLook.Greenness` uses `Seasons.TropicalWeight` (the trees' function), `Seasons.EffectiveDay` and `Seasons.LatitudeShift`; the second jump (0.5 to 0 at 25 degrees) is smoothed between 20 and 30 degrees; the southern calendar uses half of the date's own year (366 days: 183), in `Seasons.EffectiveDay` as well | `SeasonGreennessTests` |
| m9 RenderMemory | FIXED | `RenderMemory.Available` = total the process may use less what is in use (GC memory info after a light collection; `GlobalMemoryStatusEx` on .NET Framework), at least 256 MB, at most 16 GB; the comment says that the estimate is the picture alone and that is why a picture may use 60 % | `RenderMemoryFreeTests` |

## Which coordinates the job converts (M1)

Converted (horizontal factor h, vertical factor v): `Aoi` (`XMin`, `YMin`, `XMax`, `YMax`, `CenterX`, `CenterY`, `Radius`, `PolygonXY`) in `Job.Aoi`, `DataOps.Areas[].Aoi`, `DataOps.SavedAois[].Aoi`, `Tin.Redetails[].Region`; `Origin.OriginX/Y`; `OriginChoice.X/Y/Z`; `Extras.CutFill.A` (v), `B`, `C` (v / h), `X0`, `Y0`; `Derived.Sections[].PointsXY`; `Derived.Spot.UserPointsXY`; `Tin.Zones[]` (shape numbers; the error bound `MaxError` is a length of the model), `Tin.BreakLines[].XY`; `Images[].Bounds` when the image names no system of its own (an image with its own `Crs` states them in that one), `Images[].Gcps[]`, `Images[].Camera.Position`, `.Gcps[]`; `Style.Water.Level`, `Derived.Contours.Start`, `Solid.BaseElevation`, `Surface.FillConstant` (elevations: v).

Not converted, by reason (all listed in `JobCoordinateTests.NotACoordinate`): lengths of the model in metres (buffers, error bounds, intervals, thicknesses, thresholds, Z offset, side of a place's square), pixel positions, angles, fractions, strengths, geographic degrees and hours, a site's elevation named in metres (`EnvOptions.ElevationM`, `SunOptions.ElevationM`), the measures of figures.

Limit: a cut/fill design that is a file (`DesignFile`) is a file, not a number of the job; the control points (`Gcps`) keep the old rule (the numbers are those of the job's system, converted with the rest).

## The CRS more than 5 cm from PROJ (m3)

Method: `python3 tools/CrsRef/sweep_vs_proj.py run <work> --seed 4242 --random 3 --corners --list --emit tests/Terra.Tests.Unit/Geodesy/Data/crs_sweep_corners_reference.json.gz`. The 16 of `QC1_FIX_H.md` were counted on a sweep of two random points per CRS (13 316 points); with the corners of the areas (where an operation ends) 20 CRS differ:

| CRS | Worst difference | Stated accuracy | Why |
|---|---|---|---|
| 4120, 4815 Greek, Greek (Athens) | 9.2 m | 10.8 m | PROJ's operation is a geographic offset plus a translation, no 7-parameter shift reproduces it better than 9 m (fit, accuracy inflated by the residual) |
| 2000, 4600 Anguilla 1957 | 0.66 m | 10 m | two valid operations; EPSG states 10 m |
| 2065, 4818, 5221 S-JTSK (Ferro) | 170.7 m | 169 m | prime-meridian variant: PROJ's WGS 84 to Ferro list holds another operation; stated at the difference (N-13) |
| 4805 MGI (Ferro) | 137.9 m | 1.5 m in Austria, not stated elsewhere | PROJ has a 6 m operation of its own for the Ferro datum in the Balkans that the registry, which takes the operations of the Greenwich datum, does not have: the answer there is a flagged ballpark (`AllowBallpark`, accuracy not stated) |
| 4806 Monte Mario (Rome), 4820 Segara (Jakarta), 5329 | 5.7 to 80 m | 4.7 to 82 m | prime-meridian variants (N-13) |
| 7372 to 7376 ONGD14 | 1.36 m | 1.36 m (was 0.1 m) | two valid EPSG operations 1.3 m apart; the stated accuracy is now the difference |
| 31253, 31283, 31289, 31290 MGI (Ferro) / Austria zones | 0.75 m | 0.877 m | the Ferro variant of MGI to WGS 84 (8) |

Round trip open by more than 5 cm: 6 CRS (3058, 3303, 4660, 4688, 6204, 9945), at most 0.22 m, all inside a quarter of their stated accuracy or the documented set.
