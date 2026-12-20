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
* **1,057 lines**: 197 end-to-end (E2E), 852 fuzz (830 members whose result differs, 22 members that no longer exist with that signature), 8 sweep classes.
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
| `credit-not-defaulted` | 471 | the credit is no longer filled with IGN's text by default: it comes from the job or is recognised from the data (IGN tile names, provider records); with none the reports say "not recorded - add the credit...", GeoJSON/DBF/DXF/OBJ/STEP/PLY/FBX/IGES/3MF/GeoTIFF carry that text; the licence is derived from the credit (`ContractMeta.License`, `AuditSheetInfo.License` are computed, their setters are gone); `VerifyContext.Attribution`, `AuditOptions.Attribution`, `AuditReport.Attribution` are new; sizes (`Bytes`) of files that carry the credit | AnyPlace (fe1271e); fixa AUD-3 M6 (FFIXA-09); fixa AUD-1 F-09 (FFIXA-13) |
| `crs-not-defaulted` | 407 | no coordinate system is assumed: job sources, `GeoImage`, `ImageLoadOptions`, `XyzOptions`, `FootprintReader`, `AtlasRequest`, `TextureSet`, `UnderBuildingResult` default to "not recorded" (E201 asks) instead of EPSG:2154 / EPSG:5720; the datum notes, the "heights:" line and the provenance say so; GeoJSON without a system carries `crs_not_recorded`; the automatic warp target is the UTM zone of the position | AnyPlace (fe1271e); fixa AUD-1 F-09, AUD-2 M-7 (FFIXA-13); integ (CRS defaults removal) |
| `neutral-wording` | 264 | France- and IGN-specific wording generalised: AC-9 source-accuracy statement (the 50 cm / 10 cm limits and the 0.5 m grid step are quoted only for IGN credits), the sensitivity sentence, the datum notes (French text kept for IGN69 / Lambert-93 data), audit A-03 / A-16, settings tips and keywords ("Lambert" is no longer a keyword), messages E201 / E207 / E212 / E343 / E703 / E802 / E805 / W330 / W340 / W361, map labels, first-run text, examples that name no country, the scope line of `terra height` / `terra datumnotes` ("only the French height grids ship") and the tutorial text (two synthetic examples besides the villa); messages name the control ("Columns of text point files") instead of the raw setting path | AnyPlace; fixa AUD-4 F5, F11, F15 (FFIXA-12), F3 and M5 (FFIXA-11); fixb R2, R3 (FUX-17, FUX-18); fixf scope lines (QC-3); fixh N-15, N-17, N-19, N-20 |
| `audit-policy` | 42 | a CRS known to the library but not the default is INFO (I1120) instead of WARN (W380) - `PolicyMessages.W380` is gone; the expected pulse density is stated by the provider or 10 for tiles with IGN names (default 0: nothing is compared), the point-cloud audit text drops the IGN specification when none applies | AnyPlace (w380 -> I1120); AUD-1 F-09 |
| `datum-shifts` | 74 | datum shifts to WGS 84 are listed per datum and per area of use and selected like PROJ does (`GeodeticDatum.Operations`, `HasShift`), the stated accuracy is that of the operation that covers the point; WGS 84-equivalent frames transform; vertical conversions between units of one datum need no grid; the registry is regenerated from PROJ 9.8.1 (deprecated EPSG:4631 dropped, signatures gained parameters); `crs transform` prints the datum note and accuracy on stderr; operation order per CRS like PROJ, ballpark = coordinates kept with accuracy NaN for the datums without an operation, new projections (American Polyconic, Equal Earth, west-orientated Lambert conic), the registry regenerated again | AUD-1 F-01, F-02, F-03, F-12, F-13, F-17 (FGEO-01..06); fixh QC-1 N-1, N-12, N-13, N-14 and the 64 datums without an operation (`docs/QC1_FIX_H.md`); `docs/CRS_DATUMS.md` |
| `positions` | 26 | a bare pair of numbers is never read as Lambert-93, positions build the area in their own UTM zone (`LocationFix.Crs/CrsX/CrsY`), the Earth-anchor note is written from the model's own system, a lone N/S UTM letter is a hemisphere; `RGF93` names the geographic system EPSG:4171, not Lambert-93; the polar grid beyond 84 N / 80 S | fixa AUD-3 M1, AUD-4 F2, F16, AUD-1 F-08, F-11 (FFIXA-06, FFIXA-08); fixh QC-1 N-2, N-3, N-4, N-5 |
| `modules-settings` | 229 | the job, its JSON, the provenance and the options listing gain the groups of the modules added after 1.0.0 (Place, Sun, City, Figures, Materials, Env, Render, Intent), their defaults, and the SHA-256 of the job JSON that follows | modules Sun, City, Figures, Materials, Env, Render, Intent, AnyPlace |
| `modules-text` | 35 | string tables, settings catalogue, wizard model, manual chapters, release notes, panel actions, message-code tables gain the texts of those modules (EN and FR); the manual and `terra options` list them | same modules; fixb F8, F9, F10 |
| `ux-text` | 3 | plural marks settled when printed ("1 column(s)" prints "1 column"), manual counts computed from the catalogues, new "Start here" and messages chapters, `terra help` paragraph | fixb F6, F8, F9, F10, F12, F17, F18 (FUX-02..11) |
| `version-stamp` | 335 | the product version is 1.0.1: `Job.Plugin`, the job JSON and its SHA-256, the provenance, the "Plug-in" row and the "job:" line of the reports, the `Terrain Builder 1.0.1` header of OBJ / PLY / FBX, the user agent of the IGN client, `TerraApi.Version`, the manual | fixg (version in job, API, manual, user agents) |
| `localisation` | 47 | the HTML reports carry a `lang` attribute (`<html lang="en">`) | fixg (French output) |
| `geojson-rfc7946` | 8 | GeoJSON follows RFC 7946: WGS 84 longitude/latitude coordinates, the original system in `sourceCrs`, no `crs`, `attribution` or `license` member; the writers' signatures changed (`ContourExport.WriteGeoJson`, `GisExport.ToGeoJson`, `UnderBuildingStage.ToGeoJson`); the 25,356 vertices of the contour file equal PROJ's conversion of the 1.0.0 coordinates to 5e-10 degrees, heights and properties identical | fixf (QC-3) |
| `robustness` | 4 | a bare file name (no folder) and an empty path no longer throw (`Sidecar`, `DataFileFacts`); a WKT is matched by what it is, not by an identifier (`LasCrs`) | fixg (bare file names, WKT/GeoKey matching) |
| `additions` | 9 | members added by the fix rounds show in the reflection dump (`PointCloudSet.Conversions`, foot/US-foot data, `TutorialData` iterator, new projection methods in the `Projection.Create` message, `RasterOpener` overloads) | fixg (public member additions, foot CRS), fixh N-14, N-17 |

## Differences found by this review and fixed (regressions of master, not intended)

Second finding D-3 of the first pass (`terra spot --geojson` wrote `crs: EPSG:2154` for every model, identical in 1.0.0 and master) was fixed in the same way by fix F (RFC 7946) before this merge; the branch's own fix was dropped in favour of it.

| id | what | fix | test |
|---|---|---|---|
| D-1 | with no credit the accuracy contract (HTML and PDF) printed `Source credit: . .` and a PDF footer ` ()`, while the report and the exports said "not recorded" (the AnyPlace change left `ContractReportWriter` as it was) | `ContractReportWriter.CreditText/LicenceText`: same text as the report; a recorded credit prints exactly as in 1.0.0 | `CreditConsistencyTests.ContractSaysNotRecordedInHtmlAndPdfWhenNoCreditIsNamed`, `ContractKeepsTheCreditAndLicenceExactlyAsBefore` |
| D-2 | IGES wrote an empty `Source credit: ` line when no credit is recorded (an IGES card holds 72 characters, the text of the other writers would be cut) | `ExportService.IgesCreditLines`: wrapped at 72; a recorded credit as before | `IgesDescriptionKeepsARecordedCreditAndWrapsTheNotRecordedText` |

No numeric output of the terrain, surface, mosaic, IO, verify or audit pipeline changed. All 1,057 differences were read and are intended; none is disputed.

**Geodesy (the one place where numbers do change, on purpose).** The sweep on the merged tree: no CRS that converted in 1.0.0 refuses now (4,478 directions that 1.0.0 refused
convert); 10,763 of the 18,451 points are bit-identical, among them the common systems checked by id (EPSG:4326, 4258, 2154, 3857, 3035, 3067, 3006, 2180, 2193, the WGS 84 UTM zones
326xx / 327xx and the ETRS89 zones 258xx); the registry entry EPSG:4631 (K0 1949, deprecated) is gone; the other changes are the datums with a shift (NAD27, NAD83, GDA94, Amersfoort / RD, CH1903,
DHDN, S-JTSK, ...): 1,767 directions differ by less than 1e-9, 670 by 1e-9 to 1e-6, 4,409 by 1e-6 to 1e-3, 1,588 by 1e-3 to 1, 1,977 by 1 to 100 and 474 by more than 100 (angles in degrees, projected systems in their unit).
These are the per-area datum operations of F-01/F-02 and fixh N-1/N-12/N-13. Their accuracy against PROJ 9.8.1 is measured by master's own sweep, replayed on every unit-test run
(`tools/CrsRef/sweep_vs_proj.py`, `docs/QC1_FIX_H.md`): 16 of 6,585 systems differ by more than 5 cm from PROJ (270 before fixh, 1,510 before F-01), 5 by more than 5 m (all stated honestly in the
accuracy), none by more than 500 m. A one-off cross-check of this branch before the last merge gave the same picture (NAD27 155 m -> 0 mm, CH1903 1.2 m -> 1 mm, GDA94 1.7 m -> 0 mm).

## Observed, identical in 1.0.0 and master (so outside the reach of this suite), not changed

* `Terra.IO/XyzOptions.cs:21` the default `Vertical` of text grids is still `EPSG:5720` (IGN69).
* `Terra.IO/RasterOpener.cs:196` `Describe` opens with `EPSG:2154` / `EPSG:5720` (only to name the format of a file).
