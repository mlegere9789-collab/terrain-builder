> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# INTEGRATION: georeferencing (agent `crs`: G-01, G-02, G-03, G-09, G-10)

Branch `crs`. Everything below is Rhino-independent, tested, and reachable from the Job / Pipeline / CLI. The orchestrator only has to expose it in the UI, the Rhino commands and the Grasshopper components.

## New public API (assembly -> type)

**Terra.Geodesy** (pure C#, data embedded in the DLL, no native library)
* `CrsRegistry.Get("EPSG:2154")` / `TryGet` / `Search(text)` / `All()`; `CrsParser.Parse(text)` accepts EPSG codes, URNs, `CRS:84`, `EPSG:2154+5720`, WKT1, WKT2, PROJ strings and names (`L93`, `CC48`, `UTM32N`, `IGN69`, `WGS84`); `CrsParser.Utm(zone, south, family)`.
* `ICrs` (`GeographicCrs`, `ProjectedCrs`, `GeocentricCrs`, `VerticalCrs`, `CompoundCrs`, `LocalCrs`); `LocalCrs.FromOrigin(name, parent, E0, N0, rotationDeg, scale, zOffset)` for site grids.
* `CrsTransformer.Create(src, dst, new TransformOptions { AuthorityAxisOrder, AllowBallpark, PreferGridShifts, HeightModel })`; `.Transform(x, y, z)`, `.TransformInPlace(double[] xyz, stride)`, `.Inverse`, `.Notes`, `.Steps`, `.AccuracyM`. Coordinates are east/lon first. Failures throw `CrsException` (message says what to do).
* `CrsFormats.ToProjString(crs)`; `Crs.IsKnown(code)`; `VerticalDatum.TryConvert/Convert` (now implemented; was a refusal stub).
* Heights: `HeightGrid` (GeoTIFF / GTX / IGN text readers, bilinear or bicubic), `HeightModels` (`Register`, `Find("EPSG:5720")` -> shipped RAF20; `EPSG:5721` -> RAC23), `ConvertedElevationSource`, `HeightHandling.Apply(HeightOptions, IElevationSource)`.
* Lookup: `LocationParser.Parse/TryParse(text)` -> `LocationFix { Lat, Lon, X, Y (Lambert-93), Format, Description, Notes, InMetropolitanFrance, ToAoi(w, h) }`; `NominatimGeocoder(IHttpGet, GeocoderOptions)` + `HttpClientGet`, `GeoPlace.ToFix()`, `GeocoderOptions.AttributionText`.

**Terra.Core** (new files only; one-line additions to `Job` in Options.cs)
* `Job.OriginChoice` (`OriginChoice?`, default null = old behaviour: SW corner rounded to 100 m unless `Job.Origin` has X/Y) and `Job.Height` (`HeightOptions`, default = IGN69 as supplied, offset 0).
* `OriginChoice { Mode (SouthWestCorner, AoiCenter, PickedPoint, Custom, Lambert93Raw), RoundTo (1,10,100,1000; 0 for centre), X, Y, Z }`, factories `SouthWest(r)`, `Center(r)`, `Picked(x,y)`, `CustomXyz(x,y,z)`, `Lambert93()`; `Build(aoi, template)` -> `OriginResult { Transform, Messages, Description }`.
* `HeightOptions { Mode (Ign69AsSupplied | EllipsoidalToIgn69 | Ign69ToEllipsoidal), Offset, Grid, Bicubic }`.
* `DatumNotes.Text(lang, context, style)`, `Paragraphs`, `Html`, `HtmlBilingual`, `Title`; `DatumContext`.
* Messages (`GeodesyMessages`): E340 invalid origin, E341 unusable CRS definition, E342 height conversion impossible, E343 position text not understood; W340 raw Lambert-93 precision, W341 origin far from area, W342 grid correction varies; I340/I341 origin/heights summary. (W305 existing is reused for distance.)

**Terra.Pipeline / Verify**
* `PipelineRunner.Run` applies `Job.OriginChoice` and `Job.Height` and fills `PipelineResult.OriginDescription`, `HeightDescription`, `Datum` (a `DatumContext`), puts the origin / height messages in `Messages` and the log. Model Z = (z + ZOffset) with `ZOffset = Origin.ZOffset + Height.Offset - OriginChoice.Z`; the grid conversion is node by node in a wrapper source so the verifier and exports compare with the converted heights exactly. Default job output is byte-identical to before.
* `ReportWriter.ToHtml(report, attribution, buildLog, title, DatumContext? datum)`: new optional last parameter; the English and French datum notes are always included (default context = standard LiDAR HD case). `ExportService` passes `res.Datum`, and writes a `georeferencing` block (horizontal/vertical system, origin, heights, z offset, grid metadata and SHA-256, notes EN/FR) in `*.provenance.json`.

## What to wire in Rhino / UI / commands / GH
1. **Wizard step Area (G-09):** a text box "Position" -> `LocationParser.TryParse`; on success `job.Aoi = fix.ToAoi(size, size)`, show `fix.Description` + `fix.Notes`; on failure show the E343 text. Optional "Search a place" button behind an explicit checkbox "Send the place name to OpenStreetMap Nominatim": `new NominatimGeocoder(new HttpClientGet(), new GeocoderOptions { OnlineLookupEnabled = checkboxValue })`, show `GeocoderOptions.AttributionText` next to the results, never call it without the click.
2. **Wizard step Origin (G-02):** radio list = the five `OriginMode`s with a rounding choice (1/10/100/1000 m); picked point = Rhino point pick converted to Lambert-93; custom X, Y, Z fields; show the `OriginResult.Messages` (W340 is the precision warning for raw Lambert-93) and store `job.OriginChoice`. Earth anchor (G-04): lat/lon of the origin = `CrsTransformer.Create("EPSG:2154","EPSG:4326").Transform(originX, originY)` (replaces calls to `Lambert93.Inverse` if you wish; both agree to 1e-6 m).
3. **Wizard step Heights (G-03):** combo of `HeightMode` + offset field, optional grid file; store `job.Height`. Show `res.HeightDescription`; messages I341/W342/E342 come through `res.Messages` / `TerraException`.
4. **Reports (G-10):** pass `res.Datum` to every `ReportWriter.ToHtml` call in `Terra.Plugin/BuildRunner.cs` and `Commands.cs` (currently the default context is used, which is right only for unconverted heights); use `DatumNotes.Text(lang, ctx, "short")` for tooltips and `DatumNotes.Text(lang)` in a help dialog (`lang` from `Loc`).
5. **Probe / paste coordinates (G-05):** `LocationParser.Parse` for "paste coordinates to jump"; `CrsTransformer` for the Lambert-93 / lat-lon read-outs; for IGN69 <-> ellipsoidal read-outs `VerticalDatum.Convert`.
6. **Grasshopper:** components can wrap `CrsTransformer` (batch `TransformInPlace`), `LocationParser`, `OriginChoice.Build`.
7. **Audit:** `A-02` still accepts only EPSG:2154 for LiDAR HD tiles (`Crs.IsKnownHorizontal`, deliberately unchanged); `Crs.IsKnown` exists if other CRS inputs are ever allowed.

## CLI (src/Terra.Cli)
`terra crs info <crs> [--proj]`, `terra crs find <words>`, `terra crs transform <from> <to> [x y [z]] [--file f|stdin] [--authority-axes] [--ballpark] [--grid-shifts] [--height-grid f] [--inverse] [--precision n]`, `terra crs batch tasks.json out.json` (used by the validators), `terra origin (--job f | --aoi xmin,ymin,xmax,ymax) --mode sw|center|picked|custom|raw [--round n] [--x --y --z] [--write]`, `terra lookup "<position text>" [--size 100] [--job f]` and `terra lookup --place "<name>" --online [--pick n] [--geocoder-url u]`, `terra height <lon> <lat> <z> [--to-ellipsoidal] [--grid f]`, `terra datumnotes [--lang en|fr] [--mode ...] [--offset m]`. A job file may carry `"OriginChoice": {"Mode": "AoiCenter", "RoundTo": 0}` and `"Height": {"Mode": "EllipsoidalToIgn69", "Offset": 0}`; `terra build` honours them.

## Data and licences
`src/Terra.Geodesy/Data/`: `epsg_registry.json.gz` (EPSG data via PROJ's proj.db, regenerate with `tools/CrsRef/gen_registry.py`), `fr_ign_RAF20.tif`, `fr_ign_RAC23.tif`, `fr_ign_gr3df97a.tif` (IGN Licence Ouverte Etalab 2.0, SHA-256 in `docs/HEIGHT_GRIDS.md`, acquisition script `tools/CrsRef/fetch_ign_grids.sh`). All are embedded resources (no deployment step; an external file in `$TERRA_GRID_DIR` or `<app>/Data` overrides a grid). `THIRD-PARTY-NOTICES.md` is updated (attribution text to show in the About box: "IGN France, conversion grids RAF20 / RAC23 / gr3df97a, Licence Ouverte Etalab 2.0; EPSG Geodetic Parameter Dataset (c) IOGP").

## Verification summary
* `tests/Terra.Tests.Unit`: `CrsEngineTests` (119+3 pyproj/PROJ fixture cases, WKT1/WKT2/PROJ-string forms, round trips of all 5 266 registered projected CRS, local systems, ballpark refusal, axis order, batch determinism), `HeightGridTests`, `LocationParserTests` (99 cases) + `GeodesyExtraTests` (30 000 generated spellings), `GeocoderTests` (fake IHttpGet and a real local HTTP server), `GeodesyFeatureTests` (origin choices, datum notes, full pipeline runs with centre/raw/custom origins, offsets, RAF20 conversion, export provenance and reports).
* Offline validators against pyproj/PROJ, reports in `docs/`: `CRS_ACCURACY.md` (5 266 CRS x 1 000 random points, both directions: worst 1.9 mm, 5 230 CRS better than 1 micrometre), `DATUM_ACCURACY.md` (189 geographic CRS, worst 0.8 micrometre). Reproduce with `tools/CrsRef/validate_crs.py`, `validate_datum.py`, `gen_fixture.py`.
* Not possible here: running inside Rhino (no Rhino); the UI wiring above is untested compile-time work for the orchestrator.

## Notes for the orchestrator
* The plan (section 3.4) quotes (1059291.9677, 6305807.2162) for 43.759875 N, 7.463186 E; PROJ and this engine give (1059291.9588, 6305807.2157). The 9 mm difference in X is in the plan's number (checked with pyproj 3.8.0 / PROJ 9.8.1 and with the independent IGN NTG 71 code in `Lambert93.cs`).
* The Paris meridian is 2 deg 20' 14.025" E (legal value, as PROJ's `+pm=paris`), not EPSG's rounded 2.5969213 grad (0.4 mm longer).
* The RAF20 grid is defined for RGF93 v2b ellipsoidal heights; RGF93 v1/v2/v2b are treated as equal (they differ by millimetres). PROJ's EPSG pipeline inserts that realisation change, hence a 7.5 mm difference to a direct grid lookup.
