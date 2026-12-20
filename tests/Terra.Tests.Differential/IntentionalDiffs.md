# Intentional differences of master against the 1.0.0 binaries

The differential suite (`Terra.Tests.Differential`) runs the ORIGINAL 1.0.0 assemblies (`recovered_binaries_1.0.0`) and the rebuilt tree side by side:

* **`E2E`** - 25 end-to-end CLI scenarios; every output file is compared byte for byte after normalising dates, timings, PDF stream lengths, the machine line
  (`<OS> / <arch> / .NET x / n logical processors`), the runtime version and the absolute paths of the clone and of the temporary folder.
* **`DiffFuzz`** - a reflection-driven fuzz of every method family of the nine library assemblies (same generated arguments on both sides, bit-exact comparison of
  results, out/ref arguments, instance state and exception type + message). Two members are skipped because they are not results: `Par.ParallelRuns`
  (a process-wide counter) and `ContourBuilder.Chaikin` (2^iterations points: whether it finishes depends on the machine).
* **`GeodesySweep`** - every coordinate system of the 1.0.0 registry (6,454), three points inside its area of use (the centre and two interior points; areas that cross
  the antimeridian are unwrapped): WGS 84 -> CRS and CRS -> WGS 84 on both sides, results bit-identical or classified (the fuzz sees a handful of values only, never the registry).

* **Pure recovery tag `recovered-1.0.0`** (commit 5b373f2): the suite runs in **strict** mode (`TERRA_STRICT=1`, or no allow-list file): zero tolerated differences, GREEN.
* **master**: the modules added after 1.0.0 and the fix rounds change outputs on purpose. `IntentionalDiffs.txt` lists every such difference, one line each:
  `kind|scope|item|fingerprint|category`. A difference is tolerated only if kind, scope, item and fingerprint all match, so any new or changed difference fails.
  The fingerprint is the SHA-256 (first 16 hex digits) of the normalised ORIGINAL and NEW content of the item (E2E: the file, the console text, the job JSON), of the token-level
  symmetric difference of the two result dumps (fuzz: state common to both sides cancels out), or of the sorted list of "CRS point direction" entries of a class
  of differences (sweep). Nothing in a fingerprint depends on the machine, the clone path, the process, the time or the run.
* **1,015 lines**: 192 end-to-end (E2E), 815 fuzz (802 members whose result differs, 13 members that no longer exist with that signature), 8 sweep classes.
* A line whose category is missing or `unclassified` is NOT accepted. The category is decided by reading the difference (below), not by a keyword guess.

## Regenerate after an intended change

```
TERRA_DIFF_DUMP=/tmp/dump TERRA_WRITE_ALLOWLIST=1 dotnet test tests/Terra.Tests.Differential       # appends the unlisted differences as 'unclassified', dumps each one in full
# READ the dump (orig / new file of every new difference) and decide; then record the decision:
python3 tests/Terra.Tests.Differential/tools/classify_diffs.py /tmp/dump tests/Terra.Tests.Differential/IntentionalDiffs.txt
```

`classify_diffs.py` holds the rules written after reading the differences of the round below. It stops (exit 1) on a difference that no rule explains, and the job-dump rules also
check that such a difference only ADDS fields (new modules) and removes the old country defaults (EPSG:2154, EPSG:5720, the IGN credit, 10 pulses/m2). Never regenerate to silence an
unexplained difference: a number that changed is a regression until proven otherwise (strict areas: Terra.Surface, Terra.Mosaic, the IO writers, Terra.Verify, Terra.Audit).

## What is NOT different

The documented E-1027 results are in the output of BOTH sides, identical: 82,398 faces, Euler characteristic 2 (`closed=True manifold=True euler=2`), volume 199,151.53 m3
(`199151.53137083226`), geometry hash `c6866ad2d47d5b55` (ExactGrid, clean walls off); 80,806 faces / `3a28da455502a211` (default); adaptive `994b0c7e...` / `337dfb71...`.
The E2E scenarios assert the face counts and hashes by string on both sides; the volume and the Euler number sit in the reports and provenance files that are allow-listed BY FINGERPRINT,
so a change of either fails the suite. Further:

* `Terra.Mosaic`: no difference at all (728 fuzz calls).
* The OBJ, STL, STEP, IGES, PLY, FBX, DXF, 3MF, GeoJSON, GeoTIFF and DBF writers differ from 1.0.0 ONLY in the credit text they carry: vertices, faces and every number are the same bytes
  (the GeoTIFF pixel strip and the 3MF model are identical once the credit is replaced; the DBF only has a wider SOURCE column).
* No E2E scenario loses a file; every 16-digit geometry hash printed by either side is the same; the OBJ/STL/PLY/STEP differences are the credit comment line.
* Source diff of the libraries against the pure tag: `Terra.Surface` 34 changed lines, `Terra.Mosaic` 2, `Terra.Style` 18: culture-invariant formatting of messages and logs
  (`FormattableString.Invariant`), the default of `Crs` properties, one sentence (`SensitivityReport.Statement`) and the version stamps; no algorithm. `Terra.Verify` changes only
  culture-invariant formatting and the credit/accuracy wording; `Terra.Audit` adds the credit and the pulse-density rule; `Terra.IO` changes the CRS defaults, regex culture,
  the downloader limits and `LasCrs` (a unit's AUTHORITY is no longer read as the system's code).

## Categories (every line of `IntentionalDiffs.txt` carries one, or several joined with `+`)

| category | lines | what differs | round and finding |
|---|---|---|---|
| `credit-not-defaulted` | 472 | the credit is no longer filled with IGN's text by default: it comes from the job or is recognised from the data (IGN tile names, provider records); with none the reports say "not recorded - add the credit...", GeoJSON/DBF/DXF/OBJ/STEP/PLY/FBX/IGES/3MF/GeoTIFF carry that text; the licence is derived from the credit (`ContractMeta.License`, `AuditSheetInfo.License` are computed, their setters are gone); `VerifyContext.Attribution`, `AuditOptions.Attribution`, `AuditReport.Attribution` are new; sizes (`Bytes`) of files that carry the credit | AnyPlace (fe1271e); fixa AUD-3 M6 (FFIXA-09); fixa AUD-1 F-09 (FFIXA-13) |
| `crs-not-defaulted` | 409 | no coordinate system is assumed: job sources, `GeoImage`, `ImageLoadOptions`, `XyzOptions`, `FootprintReader`, `AtlasRequest`, `TextureSet`, `UnderBuildingResult` default to "not recorded" (E201 asks) instead of EPSG:2154 / EPSG:5720; the datum notes, the "heights:" line and the provenance say so; GeoJSON without a system carries `crs_not_recorded`; the automatic warp target is the UTM zone of the position | AnyPlace (fe1271e); fixa AUD-1 F-09, AUD-2 M-7 (FFIXA-13); integ (CRS defaults removal) |
| `neutral-wording` | 262 | France- and IGN-specific wording generalised: AC-9 source-accuracy statement (the 50 cm / 10 cm limits and the 0.5 m grid step are quoted only for IGN credits), the sensitivity sentence, the datum notes (French text kept for IGN69 / Lambert-93 data), audit A-03 / A-16, settings tips and keywords ("Lambert" is no longer a keyword), messages E201 / E207 / E212 / E343 / E703 / E802 / E805 / W330 / W340 / W361, map labels, first-run text, examples that name no country; messages name the control ("Columns of text point files") instead of the raw setting path | AnyPlace; fixa AUD-4 F5, F11, F15 (FFIXA-12), F3 and M5 (FFIXA-11); fixb R2, R3 (FUX-17, FUX-18) |
| `audit-policy` | 42 | a CRS known to the library but not the default is INFO (I1120) instead of WARN (W380) - `PolicyMessages.W380` is gone; the expected pulse density is stated by the provider or 10 for tiles with IGN names (default 0: nothing is compared), the point-cloud audit text drops the IGN specification when none applies | AnyPlace (w380 -> I1120); AUD-1 F-09 |
| `datum-shifts` | 74 | datum shifts to WGS 84 are listed per datum and per area of use and selected like PROJ does (`GeodeticDatum.Operations`, `HasShift`), the stated accuracy is that of the operation that covers the point; WGS 84-equivalent frames transform; vertical conversions between units of one datum need no grid; the registry is regenerated from PROJ 9.8.1 (deprecated EPSG:4631 dropped, signatures gained parameters); `crs transform` prints the datum note and accuracy on stderr | AUD-1 F-01, F-02, F-03, F-12, F-13, F-17 (FGEO-01..06); `docs/CRS_DATUMS.md` |
| `positions` | 26 | a bare pair of numbers is never read as Lambert-93, positions build the area in their own UTM zone (`LocationFix.Crs/CrsX/CrsY`), the Earth-anchor note is written from the model's own system, a lone N/S UTM letter is a hemisphere | fixa AUD-3 M1, AUD-4 F2, F16, AUD-1 F-08, F-11 (FFIXA-06, FFIXA-08) |
| `modules-settings` | 229 | the job, its JSON, the provenance and the options listing gain the groups of the modules added after 1.0.0 (Place, Sun, City, Figures, Materials, Env, Render, Intent), their defaults, and the SHA-256 of the job JSON that follows | modules Sun, City, Figures, Materials, Env, Render, Intent, AnyPlace |
| `modules-text` | 35 | string tables, settings catalogue, wizard model, manual chapters, release notes, panel actions, message-code tables gain the texts of those modules (EN and FR); the manual and `terra options` list them | same modules; fixb F8, F9, F10 |
| `ux-text` | 5 | plural marks settled when printed ("1 column(s)" prints "1 column"), manual counts computed from the catalogues, new "Start here" and messages chapters, `terra help` paragraph | fixb F6, F8, F9, F10, F12, F17, F18 (FUX-02..11) |

## Differences found by this review and fixed (regressions of master, not intended)

| id | what | fix | test |
|---|---|---|---|
| D-1 | with no credit the accuracy contract (HTML and PDF) printed `Source credit: . .` and a PDF footer ` ()`, while the report and the exports said "not recorded" (the AnyPlace change left `ContractReportWriter` as it was) | `ContractReportWriter.CreditText/LicenceText`: same text as the report; a recorded credit prints exactly as in 1.0.0 | `CreditConsistencyTests.ContractSaysNotRecordedInHtmlAndPdfWhenNoCreditIsNamed`, `ContractKeepsTheCreditAndLicenceExactlyAsBefore` |
| D-2 | IGES wrote an empty `Source credit: ` line when no credit is recorded (an IGES card holds 72 characters, the text of the other writers would be cut) | `ExportService.IgesCreditLines`: wrapped at 72; a recorded credit as before | `IgesDescriptionKeepsARecordedCreditAndWrapsTheNotRecordedText` |
| D-3 | (identical in 1.0.0 and master, so no difference: found while reading) `terra spot --geojson` wrote `crs: EPSG:2154` for EVERY model | the crs member names the model's coordinate system (`crs_not_recorded` when none); Lambert-93 models produce the same bytes as before | `SpotHeightGeoJsonNamesTheCoordinateSystemOfTheModelNotLambert93` |

No numeric output of the terrain, surface, mosaic, IO, verify or audit pipeline changed. All 1,015 differences were read and are intended; none is disputed.

**Geodesy (the one place where numbers do change, on purpose).** The sweep: no CRS that converted in 1.0.0 refuses now (4,478 directions that 1.0.0 refused convert); 10,730 of the
18,451 points are bit-identical, among them the common systems checked by id (EPSG:4326, 4258, 2154, 3857, 3035, 3067, 3006, 2180, 2193, the WGS 84 UTM zones 326xx / 327xx and the ETRS89 zones 258xx); 2,788 of the 6,454 systems change
(datums with a shift: NAD27, NAD83, GDA94, Amersfoort / RD, CH1903, DHDN, S-JTSK, ...). A one-off cross-check against PROJ 9.8.1 (pyproj, `Transformer` between the CRS and WGS 84; not part of the
suite) of the 7,722 differing points: the rebuilt result is closer to PROJ in 3,564 forward and 3,564 inverse conversions (NAD27 at 155 m -> 0 mm, CH1903 1.2 m -> 1 mm, GDA94 1.7 m -> 0 mm),
equal within 1 mm in 1,783 / 1,761, and FARTHER in 123 forward / 156 inverse values over 104 systems (90 of them at the stand-in point (10, 45) used for systems that have no area of use in
the registry: a shift is by design not applied outside its area; the others inside the area of use, where PROJ's choice for the projected CRS and the choice by the point differ, e.g. the German
RD/83 Gauss-Kruger zones whose best operation is a grid that is not shipped). The latter group is listed here for the geodesy owner to judge; `docs/CRS_DATUMS.md` "Limits" names the cause.

## Observed, identical in 1.0.0 and master (so outside the reach of this suite), not changed

* `Terra.IO/XyzOptions.cs:21` the default `Vertical` of text grids is still `EPSG:5720` (IGN69).
* `Terra.Audit/PointCloudAudit.cs:67` the point-cloud A-03 text still says "IGN69 (EPSG:5720) is assumed for mainland LiDAR HD".
* `Terra.Cli/PointsCli.cs:273` `terra points` assumes `EPSG:2154` / `EPSG:5720` for a cloud that states no system (the pipeline refuses with E201).
* `Terra.IO/RasterOpener.cs:188` `Describe` opens with `EPSG:2154` / `EPSG:5720`.
* `docs/RHINO_VERIFICATION.md` step CO-xx still says that `TerrainReport` opens the verification report; `docs/ENV.md` says it is the site report (the old behaviour is its `BuildReport` action).

