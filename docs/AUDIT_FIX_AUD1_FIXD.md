# Audit AUD-1 fix round, part "fixd": findings F-01 to F-07, F-10, F-12 to F-17

Branch `fixd` (from master dc22388); main commit 850455a (all fixes), followed by a16829e (options unchanged, UTM and ballpark corrections), 5f268d3 (differential allow-list) and 52bd7da (second held-out round); the branch head is the report commit. Findings F-08, F-09 and F-11 belong to the `fixa` branch. Every finding below is FIXED; none is disputed. "Before" is the master tree run by the same program (`git worktree` at dc22388), "after" the fixed tree. The regression tests are in `tests/Terra.Tests.Unit` (names in `docs/traceability_expansion.json`, rows FGEO-01..06, FM1-43..44, FM4-17..24).

| Id | Status | Regression tests | Before (master) | After |
|---|---|---|---|---|
| F-01 datum shift of the wrong area, false accuracy | FIXED | `DatumAreaOfUseTests.*` (2 541 PROJ points, 34 scenarios) | `EPSG:28417` at 99 E 70 N: 213.6 m off PROJ, "accuracy 2 m" | 0.0 m off, accuracy 3 m of the operation that covers the point |
| F-02 WGS 84-equivalent frames throw | FIXED | `Wgs84EquivalentFrames_*`, `Cgcs2000_*`, `ModelCrs_CanGeolocateEveryCrsThatHasAShift`, `Geolocation_WorksForAChineseNationalGrid_*` | `EPSG:4548`, `6817`, `10287` and `ModelCrs.ToLonLat` throw "No datum shift to WGS 84 is known" | transform, accuracy 2 m stated; 5 027 of 5 266 projected CRS have a shift (618 had none, 239 remain: only grid or no operation in PROJ, ballpark on request) |
| F-03 vertical units of one datum, France-only message | FIXED | `GeodesyFixTests.SameVerticalDatum_*`, `MissingHeightModel_*`, `VerticalCrs_CarryTheirDatum_*` | `EPSG:6339+5703` to `6339+6360` throws "place fr_ign_RAF20.tif ... docs/HEIGHT_GRIDS.md" (file did not exist) | 100 m = 328.0833 ftUS, no grid; message names the height system; `docs/HEIGHT_GRIDS.md` exists and lists the grid of every vertical CRS (178 pairs) |
| F-04 minus sign dropped | FIXED | `IntentFixRoundTests.A_minus_sign_*`, `The_audit_phrases_*`, `The_signed_quantity_*` | `rotate it -30 degrees` is `angle=+30`; `set her age to -3` is `age=3`, `add -3 men` 3 men, all confident | `angle=-30`; the others ask a question with the positive reading offered |
| F-05 right = left | FIXED | `Right_is_clockwise_*`, `Left_or_right_tied_to_a_camera_*` | `to the right` is `angle=+30` | `angle=-30` (clockwise seen from above, documented in `docs/INTENT.md`); camera-relative or sign + word asks |
| F-06 `moitié moins grand` doubles | FIXED | `Moitie_moins_halves` | `height.scale=2` | `0.5` (`moitié plus` is 1.5) |
| F-07 `1m80` | FIXED | `Metres_and_centimetres_*` | `ajoute un homme de 1m80` is a 1-month-old; `il mesure 1m75` nothing | `height=1.8`, `height=1.75` |
| F-10 IFC height in metres next to feet | FIXED | `CityExportUnitsTests.*` (5 exporters x 4 unit cases) | `IFCMAPCONVERSION(...,3109901.9167,10069861.75,40.,1.,0.,3.280833)` for a model 40 m high | `...,131.233333,...` (map unit); OBJ, glTF, DXF, CityJSON were already consistent and are now tested |
| F-12 convergence at the antimeridian | FIXED | `GridConvergence_*` (14 PROJ values) | `EPSG:32660` at lon 179.9999999: -89.999965 | 2.741062 (PROJ 2.741052) |
| F-13 UTM northings and `37S` | FIXED | `GeodesyFixTests.Utm*`, `ImpossibleNorthings_*`, `AmbiguousLoneS_*`, `Mgrs_*` | `37S 257000 9858000` read as band S: lat 87.49; `37N 257000 9858000` accepted | southern hemisphere (-1.2838, 36.8162) with a note; the impossible one is refused; `37S 500000 4000000` asks |
| F-14 `one hundred and twenty`, `half a dozen` | FIXED | `A_spelled_number_with_and_*`, `Half_a_dozen_*`, `And_between_two_requests_still_splits` | two crowds (100 and 20); `half a dozen` = 12 | one crowd of 120 / 321 / 21; 6 |
| F-15 sunrise, 24:00, ranges | FIXED | `At_sunrise_*`, `The_time_of_sunset_*`, `Twenty_four_hundred_*`, `A_range_is_read_as_its_middle_*` | `at sunrise` dropped (no time); `24:00` = 00:00 of the same day; `20-30` = 20 | `time=08:13` (Bern, 21 Dec) with the assumption shown; 00:00 of the next day; 25 with the assumption, `2-3` asks |
| F-16 tiles cut large buildings | FIXED | `CityTilingLargeBuildingTests.*` | a 260 m hall tiled with a 30 m margin becomes 3 pieces (3 254, 7 229, 3 255 m2) | one object of 9 404 m2, same as the whole build; margin raised automatically (parameters `margin` and `maxMargin` of `CityTiler.Build`), W912/W913 |
| F-17 generator scripts missing | FIXED | `DatumAreaOfUseTests.ReferenceFile_IsLabelledAsGeneratedFromProj` | `tools/CrsRef/gen_registry.py`, `validate_datum.py` not in the repository | both committed, plus `gen_height_grids.py`; the registry is reproducible byte for byte for a PROJ version |

## Also found and fixed

* **Coordinates lost their sign in the language layer**: `go to -33.0472, -71.6127` asked "Where to?" and `zoom to -1.2864, 36.8172` planned the point +1.2864 (another hemisphere, confident). They are read with their signs now, also with the French decimal comma and `;`.
* **`PlaceParser` UTM** also had no hemisphere/northing check (`UTM 37N 257000 9858000` gave latitude 89); it now uses the same rules as `LocationParser`.
* **Ballpark**: a point that no known operation covers is moved by PROJ's "ballpark geographic offset" (coordinates unchanged) and its accuracy is `NaN`, instead of a geocentric zero shift of up to several hundred metres. (Second audit, QC-1: this was true only for datums that have operations in other areas; the 64 datums with no operation at all still got the zero geocentric shift. They keep the coordinates now too, see `docs/QC1_FIX_H.md`.) A datum with a different ellipsoid but a zero shift (GSK-2011) is no longer treated as "the same" as WGS 84.
* `HeightGrid`/CLI: `--height-grid-crs` registers a grid for a height system other than IGN69.

## Limits (honest)

* The registry has no grid-based operation (NADCON, NTv2, OSTN15 ...): 62 datums (233 projected CRS, 64 geographic CRS) have none and still need `AllowBallpark` for data conversions; geolocation accepts the ballpark and says so; a ballpark keeps the latitude and longitude. The operations that PROJ finds only as a concatenation through ETRS89 (PD/83, RD/83, ...) were missing from the first version of this fix and are in the registry since QC-1 N-1.
* 179 of the 1 010 operations are 7-parameter fits of concatenated operations (largest residual 0.62 m, stated in the name and added to the accuracy).
* PROJ restricts and sorts the operations of a *projected* CRS by that CRS's own area of use; Terra selects by the point. For a point near the edge of a projected CRS the two can choose different, equally valid operations (one of the 34 scenarios, 3 m). The reference file therefore goes through the geographic CRS of the datum.
* `ModelCrs.OutsideAreaOfUse` exists but only the wizard (finding F-08, `fixa`) calls it.
* The exporters checked for metre/foot consistency are those of the city module (OBJ, glTF, DXF, IFC, CityJSON), the only ones that carry a map unit; the terrain and render writers hold model metres.
