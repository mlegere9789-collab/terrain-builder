# M2 Sun and shadow (Terra.Sun): design, verification, limits

## What is built

| Part | File(s) |
|---|---|
| NREL SPA solar position, Delta T, sunrise/sunset/twilight/noon by exact root finding, polar day/night | `Spa.cs`, `SpaTables.cs` (generated), `DeltaT.cs`, `SunEvents.cs` |
| IANA time zones from a bundled database (TZif + POSIX rule), local-time gaps and overlaps, nearest-zone choice | `TzifReader.cs`, `PosixRule.cs`, `ZoneInfo.cs`, `TimeZoneDb.cs`, `Terra.Sun.tzdata.bin` |
| Seasons for either hemisphere, solstices, equinoxes, zenith passages | `Seasons.cs` |
| North angle from the Earth anchor, or model rotation + grid convergence of the CRS | `SunFrame.cs`, `SunSite.cs` |
| Shadow casting: BVH ray tracing, ground shadow maps with outlines, face shading, horizon profile | `Bvh.cs`, `ShadowScene.cs`, `ShadowMap.cs`, `MarchingSquares.cs`, `HorizonProfile.cs`, `SunColors.cs` (FaceShading) |
| Facade/roof sun hours over days and periods, planner that bounds the work | `SunStudy.cs`, `SunPlanner.cs` |
| Sun path diagram (data, SVG, 3D/flat lines) | `SunPath.cs`, `SunPathSvg.cs`, `SunResultGeometry.cs` |
| Natural-light render series "Picture n of m" (plan, colour, exposure, manifests, contact sheet) | `LightSeries.cs`, `LightModel.cs` |
| Settings (`Sun.*`, 30 entries EN/FR), messages 1100-1109, strings | `Terra.Core/SunOptions.cs`, `SunMessages.cs`, `Terra.SettingsCatalog.json`, `Terra.Strings.Strings.*.json` |
| Dialog flow without UI code | `SunWizardModel.cs` |
| Rhino shell (compile-only) | `Terra.Rhino/Terra.RhinoSun/*`, `Terra.UI/SunDialog.cs`, `Terra.Plugin/Sun*.cs` |

Commands: `TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`.

## Where the module reads things from

| Need | Order of trust |
|---|---|
| Place (latitude, longitude, height) | `Sun.PlaceMode = Manual` settings; else the Rhino Earth anchor point of the file; else the position of a Terrain Builder model (document text `Terra.SourceCrs` + `Terra.Transform`, converted with Terra.Geodesy); else error E1104. No country or place is ever assumed. |
| Time zone | `Sun.TimeZone`; else the document text `Terra.Sun.TimeZone`; else the document text `Terra.Site.TimeZone` (the site-data module writes an IANA id there); else the nearest representative place of the bundled database (warning W1100 when it is not certain); else the whole-hour zone of the longitude (W1101). |
| North | `Sun.NorthMode = Manual` angle; else the Earth anchor's model-north vector; else model rotation + grid convergence of a Terrain Builder model; else +Y with warning W1106. The angle is counter-clockwise from +Y to true north; Rhino's own sun gets `90 + angle`. |
| Settings | the plug-in defaults (`TerrainSet Sun.X=...`, the dialog, the settings panel). Place, zone, north and dates are project specific and are not part of presets. |

## How it is verified

* **SPA against pvlib.** `tools/sun/gen_pvlib_fixtures.py` runs pvlib 0.16.2's independent Python/NumPy implementation of the same algorithm on 474 places and instants (poles, antimeridian, the years 500 to 5000, elevations 0 to 8000 m, pressures 0 to 1100 hPa, Delta T 0 to 100 s, refraction 0 to 0.6 deg). `SpaTests.MatchesPvlibToOneHundredMillionthOfADegree` requires azimuth, elevation, zenith and equation of time within 1e-8 degree. The NREL report's own worked example (2003-10-17 12:30:30 at 39.742476 N, -105.1786 E: azimuth 194.34024, zenith 50.11162) is also tested.
* **Delta T** against 447 values of pvlib's polynomial (`DeltaTMatchesPvlibPolynomials`).
* **Sunrise, sunset, noon.** Every event is a root of the SPA elevation: the tests evaluate the SPA at the returned instant and require the threshold to 1e-6 degree; they agree with pvlib's closed-form sunrise algorithm to within the 150 s that algorithm is accurate to (104 cases at 13 places). Polar day and night, grazing midnight sun, and the single sunrise and sunset per year at the poles are tested.
* **Seasons** against the published equinox and solstice instants of 2024 and 2025 (within 2 minutes).
* **Time zones.** `tools/sun/gen_tz_fixtures.py` writes 10 764 offsets (every one of the 597 bundled zones at 12 instants from 1900 to 2100 plus 90 zones at 40 random instants from 1900 to 2106) and 960 local-to-UTC conversions computed by Python's `zoneinfo` from the same tz release; every value must agree (offset, daylight flag, abbreviation; gaps and overlaps).
* **Geometry.** The BVH is compared with brute-force ray tests on 3000 random rays; shadow lengths are compared with height / tan(elevation); outline areas with shadowed area; a ring-shaped building leaves a clockwise hole.
* **Sun hours** are compared with closed forms (east and west walls on the equator at the equinox get 6 h each; roofs get the whole day; south and north facades in both hemispheres) and are independent of the thread count.
* **Strings.** Every message code, every literal key in the Sun sources, every enum value and every settings entry exists in English and French; placeholders are preserved.

## Data

| Data | Source | Licence | Where |
|---|---|---|---|
| NREL SPA periodic terms (L, B, R, nutation) | Reda and Andreas, NREL/TP-560-34302 (2003), Solar Energy 76 (2004) 577-589; numbers read from pvlib/spa.py (BSD-3) | public (NREL), BSD-3 for pvlib | `SpaTables.cs`, `tools/sun/gen_spa_tables.py` |
| Zone boundary polygons (legal time zones of the Earth), timezone-boundary-builder 2026f | https://github.com/evansiroky/timezone-boundary-builder through PyPI `timezonefinder` 9.2.0 and `timezonefinder-data` 4.2026.6 | **ODbL 1.0** (OpenStreetMap contributors); the packed grid is a derived database | `src/Terra.Sun/Terra.Sun/Terra.Sun.tzgrid.bin` (337687 bytes, SHA-256 926d0fc2cafe2467a17cc3423ad48ba1bcf42551c9101222b98caf65d6a4fd58), `tools/sun/gen_tzgrid.py` |
| IANA time zone database 2026f (compiled TZif files, zone.tab, iso3166.tab) | https://www.iana.org/time-zones through PyPI `tzdata` 2026.6 | public domain (tz database), Apache-2.0 (packaging) | `src/Terra.Sun/Terra.Sun/Terra.Sun.tzdata.bin` (69 076 bytes, SHA-256 2cf1b0a519da76826c119a6d5b1b1f73c62cf8351f70e1d890bf3dd15d9cb58e), `tools/sun/gen_tzbundle.py` |
| Delta T polynomials | Espenak and Meeus, NASA "Polynomial Expressions for Delta T" | public | `DeltaT.cs` |
| Planckian locus approximation | Kim et al., 2002 (as published) | public formula | `LightModel.cs` |
| Fixtures (test only) | pvlib 0.16.2, Python zoneinfo | BSD-3, PSF | `tests/Terra.Tests.Unit/Sun/Data` |

## Honest limits

* The time zone chosen automatically is the zone whose legal boundary contains the place (fix round R, QC-8 M2). The boundaries are rasterised to 0.00977 degrees (about 1.1 km): a place within about a kilometre of a border can get the neighbour's zone. When a land zone with another clock (another UTC offset on 15 January, 15 April, 15 July or 15 October 2026) lies within 20 km the choice is "not certain" and W1220 says how near the border is; the dialog and the settings take a zone name. The first version of this module chose the zone of the nearest listed place, which was wrong for 73 of 400 cities (Beijing, Delhi, Mumbai, Shiraz). Measured against timezonefinder 9.2 (the same boundary release) in `FixRTimeZoneTests`: of 1,983 cities of 300,000 people or more, **0 have a wrong clock** (1 has another zone id with the same clock: a district of Shenzhen next to Hong Kong; 22 are flagged "not certain"); of 600 random land points, **2 have a wrong clock and both are flagged** (30 points are flagged in all), none is wrong without a warning. Open sea (no land zone) still uses the nearest listed place or the longitude (W1101). At the geographic poles no legal zone exists: the south pole uses New Zealand time (the station does), the north pole UTC, both with a warning.
* The boundary data is under the ODbL (OpenStreetMap contributors): the credit is in `docs/THIRD-PARTY-NOTICES.md` and the About box.
* Delta T beyond 2025 is a prediction; the effect on the sun position is below 0.001 degree for centuries.
* Shadows are geometric (point sun, no penumbra, no atmosphere, no clouds). The horizon is flat unless the surroundings are modelled. Sunrise and sunset use the conventional centre-of-disc elevation of -0.8333 degree; refraction uses the standard atmosphere scaled to the site height.
* The colour temperature, intensity and exposure suggested for series pictures are engineering approximations (table interpolation, Kasten-Young air mass, Meinel clear-sky model), bounded and monotonic, but not measurements.
* The Rhino-facing code (reading the Earth anchor, moving the Rhino sun, adding curves and meshes, rendering and saving pictures, the Eto dialog) compiles against RhinoCommon 8.0.23304.9001 but has not run; `docs/RHINO_VERIFICATION.md` lists what to check.
