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
* **1,065 lines at the time of that regeneration (1,121 after fix round N merged master, see below)**: 197 end-to-end (E2E), 860 fuzz (834 members whose result differs, 26 members that no longer exist with that signature), 8 sweep classes.
  Regenerated on master 545c4cd (fixes I, J and K merged); the previous list was written on c1c364e (fixes F, G, H). 918 lines of the previous list are unchanged, 139 changed content (new fingerprint, same member or file) and 8 are new members; no line was removed without a successor.
* A line whose category is missing or `unclassified` is NOT accepted. The category is decided by reading the difference (below), not by a keyword guess.

## Regenerate after an intended change

```
TERRA_DIFF_DUMP=/tmp/dump TERRA_WRITE_ALLOWLIST=1 dotnet test tests/Terra.Tests.Differential       # appends the unlisted differences as 'unclassified', dumps each one in full
# READ the dump (orig / new file of every new difference) and decide; then record the decision:
python3 tests/Terra.Tests.Differential/tools/classify_diffs.py /tmp/dump tests/Terra.Tests.Differential/IntentionalDiffs.txt --prune
```
`--prune` (only with the dump of a FULL run) drops the lines whose difference no longer exists with that content: a difference whose content changed has a new fingerprint, so its old line is stale and its new line is appended as `unclassified`.
## Running it (it is part of `Terrain.sln`)

`dotnet test Terrain.sln` builds and runs this suite with the others. What a normal developer needs to know:

* **It writes nothing into the repository.** Work folders, the per-scenario result texts, the fuzz and sweep summaries go to a temporary folder `terra-differential-<process id>` and are deleted when the run ends
  (a failed scenario keeps its work folder as evidence; folders older than a day are removed at the next run). `TERRA_DIFF_OUT=<folder>` keeps everything in a folder of your choice.
  The only file of the suite that is ever written inside the repository is `IntentionalDiffs.txt`, and only when you ask with `TERRA_WRITE_ALLOWLIST=1`.
* **It skips, with a plain message, when it cannot run**: the original binaries (`recovered_binaries_1.0.0/cli/terra.dll`, or the folder named by `TERRA_ORIG_DIR`) are missing, the rebuilt command-line tool is not built,
  or `TERRA_SKIP_DIFFERENTIAL=1` is set. The skip reason is printed in the test output (`Differential suite skipped: ...`); nothing fails.
* **The configuration follows the build**: `dotnet test Terrain.sln` (Debug) compares the Debug libraries, `-c Release` the Release ones.
* **Time**: about 7 minutes on a 4-core machine (the 25 end-to-end scenarios dominate; the fuzz takes about 3 minutes, the sweep a few seconds).
* **Nothing in a fingerprint depends on the machine, the clone, the day or the run.** Besides the timings, the machine line and the paths, the normaliser replaces the calendar date a report prints (`2026-12-21` in a PDF footer)
  and the SHA-256 of the job file (`"JobSha256"` of the `.terrahash.json` files, `Job SHA-256` of the contract page and of the contract PDF): the job file holds the absolute path of its source, so its hash is a property of the folder the suite ran in, not of the code.
  The PDF reader of the normaliser (`Cli.InflatePdf`) now inflates **every** stream of a PDF: it used to inflate the first one only (it searched on from the keyword `endstream`, which contains `stream`), so a time stamp on the second or a later page was compared as compressed bytes and the fingerprint of three golden-set scenarios changed from run to run.
  The list was regenerated with this normaliser (fix round N): of the 1,065 lines of master, 90 changed fingerprint and nothing else (55 JSON and HTML files, whose date or job hash was clone- or day-dependent, and 35 PDF reports, whose first page carries the job hash and whose later pages the old reader had never opened). After master (fix rounds L, M, O and the geoid work) was merged into the branch the suite finds **1,121 differences** and every one is listed and classified: the 56 new ones are the golden-set scenarios, because `terra golden` now writes its 14 invented tiles in the neutral EPSG:32631 instead of EPSG:2154 (the tiles differ from 1.0.0 in exactly two bytes, the ProjectedCSTypeGeoKey value; the audit says so in one INFO line per tile; category `crs-not-defaulted`), and the files and reports built from them. Each was classified by `classify_diffs.py` and its content rules (two rules were added for exactly this, with their guards), none is left `unclassified`, and a second, unmodified run of the whole suite passes against the list. The category table below counts the 1,065 lines of master; the new lines add to `crs-not-defaulted`, `credit-not-defaulted` and `version-stamp`.

Strict mode (the recovered tag, nothing allowed) and regeneration are unchanged: `TERRA_STRICT=1 dotnet test tests/Terra.Tests.Differential` and the commands above.

`classify_diffs.py` holds the rules written after reading the differences of the round below. It stops (exit 1) on a difference that no rule explains, and the job-dump rules also
check that such a difference only ADDS fields (new modules) and removes the old country defaults (EPSG:2154, EPSG:5720, the IGN credit, 10 pulses/m2). The E2E rules check the CONTENT too
(since the regeneration on 545c4cd): in a provenance file, `.terrahash.json`, contract HTML, report/contract PDF (the text strings shown by the page operators) and the `golden-audit` console text, no number may
disappear or change except the product version, EPSG:2154 / 5720 / IGN69, the Etalab licence number, the IGN accuracy limits of the AC-9 statement and the byte size of a file that carries the credit text (at most 400 bytes);
no geometry hash, face count, volume or Euler number may be on a removed line; in the audit text only the layout and IGN-origin lines may change. A guard that fails leaves the line `unclassified`. Never regenerate to silence an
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
| `crs-not-defaulted` | 409 | no coordinate system is assumed: job sources, `GeoImage`, `ImageLoadOptions`, `XyzOptions`, `FootprintReader`, `AtlasRequest`, `TextureSet`, `UnderBuildingResult` default to "not recorded" (E201 asks) instead of EPSG:2154 / EPSG:5720; the datum notes, the "heights:" line and the provenance say so; GeoJSON without a system carries `crs_not_recorded`; the automatic warp target is the UTM zone of the position; `XyzOptions.Vertical` no longer defaults to EPSG:5720 (the job and provenance record an empty vertical system, so the contract says "heights used as supplied (vertical reference not stated)"); importing an area from GeoJSON without a model coordinate system answers with the E201 hint (name an EPSG code) | AnyPlace (fe1271e); fixa AUD-1 F-09, AUD-2 M-7 (FFIXA-13); integ (CRS defaults removal); neutrality fix 7d7bc9f; fixk (aoi import without a model system) |
| `neutral-wording` | 265 | France- and IGN-specific wording generalised: AC-9 source-accuracy statement (the 50 cm / 10 cm limits and the 0.5 m grid step are quoted only for IGN credits), the sensitivity sentence, the datum notes (French text kept for IGN69 / Lambert-93 data), audit A-03 / A-16, settings tips and keywords ("Lambert" is no longer a keyword), messages E201 / E207 / E212 / E343 / E703 / E802 / E805 / W330 / W340 / W361, map labels, first-run text, examples that name no country, the scope line of `terra height` / `terra datumnotes` ("only the French height grids ship") and the tutorial text (two synthetic examples besides the villa); messages name the control ("Columns of text point files") instead of the raw setting path; W330 ("expected for these data" instead of "that IGN specifies"), the audit layout line ("hold exactly one data file and one JSON sidecar", the IGN layout is no longer the yardstick), the datum notes of a conversion with a grid the person gave (nothing French is claimed for it), the IGN accuracy rows of the contract only for IGN credits | AnyPlace; fixa AUD-4 F5, F11, F15 (FFIXA-12), F3 and M5 (FFIXA-11); fixb R2, R3 (FUX-17, FUX-18); fixf scope lines (QC-3); fixh N-15, N-17, N-19, N-20; fixk m-3 (neutral wording), M-2 (own-grid height descriptions), QC-6 neutrality review |
| `audit-policy` | 42 | a CRS known to the library but not the default is INFO (I1120) instead of WARN (W380) - `PolicyMessages.W380` is gone; the expected pulse density is stated by the provider or 10 for tiles with IGN names (default 0: nothing is compared), the point-cloud audit text drops the IGN specification when none applies | AnyPlace (w380 -> I1120); AUD-1 F-09 |
| `datum-shifts` | 74 | datum shifts to WGS 84 are listed per datum and per area of use and selected like PROJ does (`GeodeticDatum.Operations`, `HasShift`), the stated accuracy is that of the operation that covers the point; WGS 84-equivalent frames transform; vertical conversions between units of one datum need no grid; the registry is regenerated from PROJ 9.8.1 (deprecated EPSG:4631 dropped, signatures gained parameters); `crs transform` prints the datum note and accuracy on stderr; operation order per CRS like PROJ, ballpark = coordinates kept with accuracy NaN for the datums without an operation, new projections (American Polyconic, Equal Earth, west-orientated Lambert conic), the registry regenerated again | AUD-1 F-01, F-02, F-03, F-12, F-13, F-17 (FGEO-01..06); fixh QC-1 N-1, N-12, N-13, N-14 and the 64 datums without an operation (`docs/QC1_FIX_H.md`); `docs/CRS_DATUMS.md` |
| `positions` | 26 | a bare pair of numbers is never read as Lambert-93, positions build the area in their own UTM zone (`LocationFix.Crs/CrsX/CrsY`), the Earth-anchor note is written from the model's own system, a lone N/S UTM letter is a hemisphere; `RGF93` names the geographic system EPSG:4171, not Lambert-93; the polar grid beyond 84 N / 80 S | fixa AUD-3 M1, AUD-4 F2, F16, AUD-1 F-08, F-11 (FFIXA-06, FFIXA-08); fixh QC-1 N-2, N-3, N-4, N-5 |
| `modules-settings` | 229 | the job, its JSON, the provenance and the options listing gain the groups of the modules added after 1.0.0 (Place, Sun, City, Figures, Materials, Env, Render, Intent), their defaults, and the SHA-256 of the job JSON that follows | modules Sun, City, Figures, Materials, Env, Render, Intent, AnyPlace |
| `modules-text` | 35 | string tables (the key list gains the `sun.`, `render.` and `msg.` keys of the language layer), settings catalogue (the `Height.Mode` description names no country), wizard model, manual chapters ("Start here", plants, city, environment, data finder ...), release notes, panel actions, message-code tables gain the texts of those modules (EN and FR); the manual and `terra options` list them | same modules; fixb F8, F9, F10; fixj (language layer); fixk m-6 (shipped docs list) |
| `ux-text` | 3 | plural marks settled when printed ("1 column(s)" prints "1 column"), manual counts computed from the catalogues, new "Start here" and messages chapters, `terra help` paragraph | fixb F6, F8, F9, F10, F12, F17, F18 (FUX-02..11) |
| `version-stamp` | 335 | the product version is 1.0.1: `Job.Plugin`, the job JSON and its SHA-256, the provenance, the "Plug-in" row and the "job:" line of the reports, the `Terrain Builder 1.0.1` header of OBJ / PLY / FBX, the user agent of the IGN client, `TerraApi.Version`, the manual | fixg (version in job, API, manual, user agents) |
| `localisation` | 47 | the HTML reports carry a `lang` attribute (`<html lang="en">`) | fixg (French output) |
| `geojson-rfc7946` | 8 | GeoJSON follows RFC 7946: WGS 84 longitude/latitude coordinates, the original system in `sourceCrs`, no `crs`, `attribution` or `license` member; the writers' signatures changed (`ContourExport.WriteGeoJson`, `GisExport.ToGeoJson`, `UnderBuildingStage.ToGeoJson`); the 25,356 vertices of the contour file equal PROJ's conversion of the 1.0.0 coordinates to 5e-10 degrees, heights and properties identical | fixf (QC-3) |
| `robustness` | 4 | a bare file name (no folder) and an empty path no longer throw (`Sidecar`, `DataFileFacts`); a WKT is matched by what it is, not by an identifier (`LasCrs`) | fixg (bare file names, WKT/GeoKey matching) |
| `portable-paths` | 30 | the sources recorded in the provenance and the job copy inside it are written as the file's own name (or its folder name as origin), no longer with the absolute folder of the machine that built the model | fixk m-7 (portable provenance paths) |
| `height-conversion` | 3 | the labels of the `Height.Mode` choices are named (`h.asis`, `h.ell2ign`, `h.ign2ell`: ChoiceLabels.AllKeys), E342 says what to give (a grid file covering the area, an offset, or "heights as supplied") and that the shipped grids serve France only, `HeightHandling.Apply` gained the optional parameter `aoi` (the grid must cover the whole area: E342 instead of a late E130), so the 1.0.0 signature no longer exists | fixk M-2 |
| `base-label` | 3 | the label engraved on a base names the coordinate system of the model (`E x N y EPSG:xxxx` or its short name) instead of the fixed "L93"; `BaseLabels.CoordinateText`, `Content` and `Build` gained an optional parameter (the 1.0.0 signatures no longer exist). Base labels are off by default (`BaseLabelOptions.Enabled` is false), so no E2E scenario engraves one and the hashes of the solids are untouched; when they are on, the engraved text changes and the strokes follow it | fixk M-1 |
| `additions` | 9 | members added by the fix rounds show in the reflection dump (`PointCloudSet.Conversions`, foot/US-foot data, `TutorialData` iterator, new projection methods in the `Projection.Create` message, `RasterOpener` overloads) | fixg (public member additions, foot CRS), fixh N-14, N-17 |

## Differences found by this review and fixed (regressions of master, not intended)

Second finding D-3 of the first pass (`terra spot --geojson` wrote `crs: EPSG:2154` for every model, identical in 1.0.0 and master) was fixed in the same way by fix F (RFC 7946) before this merge; the branch's own fix was dropped in favour of it.

| id | what | fix | test |
|---|---|---|---|
| D-1 | with no credit the accuracy contract (HTML and PDF) printed `Source credit: . .` and a PDF footer ` ()`, while the report and the exports said "not recorded" (the AnyPlace change left `ContractReportWriter` as it was) | `ContractReportWriter.CreditText/LicenceText`: same text as the report; a recorded credit prints exactly as in 1.0.0 | `CreditConsistencyTests.ContractSaysNotRecordedInHtmlAndPdfWhenNoCreditIsNamed`, `ContractKeepsTheCreditAndLicenceExactlyAsBefore` |
| D-2 | IGES wrote an empty `Source credit: ` line when no credit is recorded (an IGES card holds 72 characters, the text of the other writers would be cut) | `ExportService.IgesCreditLines`: wrapped at 72; a recorded credit as before | `IgesDescriptionKeepsARecordedCreditAndWrapsTheNotRecordedText` |

No numeric output of the terrain, surface, mosaic, IO, verify or audit pipeline changed. All 1,065 differences were read and are intended; none is disputed.

**Geodesy (the one place where numbers do change, on purpose).** The sweep on the merged tree: no CRS that converted in 1.0.0 refuses now (4,478 directions that 1.0.0 refused
convert); 10,763 of the 18,451 points are bit-identical, among them the common systems checked by id (EPSG:4326, 4258, 2154, 3857, 3035, 3067, 3006, 2180, 2193, the WGS 84 UTM zones
326xx / 327xx and the ETRS89 zones 258xx); the registry entry EPSG:4631 (K0 1949, deprecated) is gone; the other changes are the datums with a shift (NAD27, NAD83, GDA94, Amersfoort / RD, CH1903,
DHDN, S-JTSK, ...): 1,767 directions differ by less than 1e-9, 670 by 1e-9 to 1e-6, 4,409 by 1e-6 to 1e-3, 1,588 by 1e-3 to 1, 1,977 by 1 to 100 and 474 by more than 100 (angles in degrees, projected systems in their unit).
These are the per-area datum operations of F-01/F-02 and fixh N-1/N-12/N-13. Their accuracy against PROJ 9.8.1 is measured by master's own sweep, replayed on every unit-test run
(`tools/CrsRef/sweep_vs_proj.py`, `docs/QC1_FIX_H.md`): 16 of 6,585 systems differ by more than 5 cm from PROJ (270 before fixh, 1,510 before F-01), 5 by more than 5 m (all stated honestly in the
accuracy), none by more than 500 m. A one-off cross-check of this branch before the last merge gave the same picture (NAD27 155 m -> 0 mm, CH1903 1.2 m -> 1 mm, GDA94 1.7 m -> 0 mm).

## Second regeneration (master 545c4cd: fixes I, J and K, neutrality fixes) - what was read

147 differences were new or had changed content (139 entries whose fingerprint moved, 8 new members); each was read in full (original and new text) and explained:

* **E2E, 108 files**: provenance JSON (the portable paths, the empty vertical system and credit, the datum notes of data with no stated vertical system, the groups of the modules, version 1.0.1, the `Bytes` of the files that carry the credit text, the IGES description cards S5 -> S6),
  `.terrahash.json` (only `JobSha256` and `Plugin`: no geometry hash, face count, volume or Euler number moved: the E-1027 figures of the next section are in the output of both sides), contract HTML and the report/contract PDFs
  (text strings compared as a multiset: the version, the credit, the IGN accuracy rows and the sentence about IGN's own TIN only for IGN credits, the job hash; every other number, table and verdict is the same), the audit text (the layout line), the English manual (new chapters and "Start here"; the quick start no longer names one particular building).
* **Fuzz, 39 members**: the key list of the language layer, the settings catalogue / wizard model (the `Height.Mode` description), the manual, `DatumNotes` and the two `RhinoExportReport` dumps (datum notes of an own grid), W330, E342, `XyzOptions` (default vertical system), `AoiImport.LoadGeoJson` (E201 hint), and four members whose 1.0.0 signature is gone (`BaseLabels` x3, `HeightHandling.Apply`: a trailing optional parameter was added, so the old signature is reported missing and is no longer compared).
* **Sweep**: all eight classes are unchanged (same fingerprints, same counts), so the Greek datums EPSG:4120 / 4815 (now datum-shifted), ONGD14 (stated accuracy 1.358 m) and the other fix I changes do not move any sweep entry that differed before; they are checked against PROJ in the next section.
* No difference in `Terra.Mosaic`, in a writer's geometry, in `Terra.Verify`'s or `Terra.Audit`'s numbers; the strict-area source changes since c1c364e are text only (the French variants of AC-1..AC-9, `FrFormat`, the null guards of `SensitivityMath.Compute`, the base label parameters, `HeightHandling` coverage check).
* **Limit of the fuzz**: a member that gained an optional parameter is reported missing and its new signature is not called by the fuzz; for `HeightHandling.Apply` and `BaseLabels` the behaviour with the default arguments is therefore not compared here. The E2E builds run with the height mode "as supplied" and with base labels off (their defaults), so neither is exercised there; the `terra height` scenario prints the conversion of a point and is unchanged against the previous list.

## The coordinate systems against PROJ, 1.0.0 and master side by side (re-run on 545c4cd)

The same points (`sweep_vs_proj.py` points, seed 4242, 3 random points and 4 corner points inset 4 % in the area of use of each of 6,658 EPSG CRS; 46,606 points) were converted WGS 84 -> CRS -> WGS 84 by the ORIGINAL
1.0.0 `Terra.Geodesy` (`recovered_binaries_1.0.0/net8.0`, `CrsTransformer` with `AllowBallpark`, the same call as `tools/CrsRef/SweepProbe` makes on master) and by master, and compared with PROJ 9.8.1 (pyproj 3.8.0, no grids).
6,155 CRS convert on both sides (73 are refused by both: the not-implemented list; 1.0.0 refuses 430 more than master).

| | 1.0.0 | master |
|---|---|---|
| more than 5 cm from PROJ | 1,620 | **17** (20 with the CRS that 1.0.0 refuses; the list of `CrsAboveFiveCentimetresTests`) |
| more than 1 m | 1,341 | 11 |
| more than 5 m | 792 | 7 |
| more than 50 m | 537 | 4 |
| more than 500 m | 89 | 0 |
| round trip open by more than 5 cm | 138 | 6 (at most 0.22 m) |
| stated accuracy below the difference (more than 5 m and 1.5 x) | not stated | 0 |

* **CRS that matched PROJ within 5 cm in 1.0.0 (4,535) and do not on master: 0.**
* CRS farther from PROJ on master than in 1.0.0: by more than 5 cm: **2**, EPSG:4820 (4.70 m -> 5.97 m) and EPSG:5329 (4.70 m -> 8.64 m), prime-meridian variants whose WGS 84 -> variant list holds only a ballpark in PROJ; neither matched PROJ in 1.0.0,
  master applies the operation of the Greenwich datum and states 10 m (the difference is inside the stated accuracy; both are in the pinned list of `CrsAboveFiveCentimetresTests`, reason in `docs/QC1_FIX_H.md`, QC-1 N-13).
  By more than 1 mm: 14 (all at most 5 mm: EPSG:6915 and 6892 5.0 mm with 1 m stated, 3439 4.4 mm with 0.5 m stated, 27391 .. 27398 and 4817 about 2 mm with 3 m stated); by more than 1 micrometre: 624 CRS,
  all but the two above at most 5 mm (most below 0.4 mm, with 4 m stated): 1.0.0 equalled PROJ's answer to the micrometre there and master answers with the registry's operation (EPSG's, regenerated from PROJ's database, `docs/CRS_DATUMS.md`),
  which differs from PROJ's no-grid answer by those fractions of a millimetre. I did not trace each of the 624 to its operation; none is above 5 mm except the two named.
* Master is closer to PROJ than 1.0.0 by more than 5 cm for 1,614 CRS; the two are within 1 micrometre of each other for 3,382.
* The documented ONGD14 figure: 7372 is 1.357 m from PROJ with the stated accuracy 1.358 m (fix I); the Greek datums EPSG:4120 / 4815 are 9.2 m from PROJ with 10.8 m stated (1.0.0: 171 m for 4120, refused for 4815).

## Observed in the first review, since changed

* `Terra.IO/XyzOptions.cs` the default `Vertical` of text grids was `EPSG:5720` (IGN69) in 1.0.0 and master; it is now empty (neutrality fix 7d7bc9f), listed under `crs-not-defaulted`.
* `Terra.IO/RasterOpener.cs` `Describe` opened with `EPSG:2154` / `EPSG:5720` (only to name the format of a file); it no longer names a coordinate system (7d7bc9f). No line lists it: neither the fuzz nor an E2E scenario reaches that member, so it is outside the reach of this suite.

## Fix round L (branch fixl): what changed in this list, and what did not

* Seven lines were re-fingerprinted after reading the difference: the manual text (`terra manual` in English, `Manual.BuildHtml`, `Manual.Markdown`) holds the new panel and words-command chapters; `Localization.Keys` and `MessageLocalization.TranslatedCodes` have the new strings and the new code I1170; `PanelActions.Front` and `PanelActions.More` list the new panel buttons. Their categories are unchanged (`modules-text`, and `modules-text+neutral-wording+ux-text+version-stamp` for the manual).
* No English output of a build, export, audit or report scenario changed: the console text (`stdout`), the job JSON and the geometry files of every scenario still match their listed fingerprints; the English plural fixes and the French number fixes do not reach the 25 scenarios.
* **The clone-path dependence of the job hash is gone (fix round N).** Until then, in a clone other than the one where the list was written, 75 E2E lines that carried the job's SHA-256 (`Terrain.contract.html`, `Terrain.contract.pdf`, `*.report.pdf`, `*.terrahash.json` of ten scenarios) showed as unlisted, because the job text hashed in those files contains the path of the work folder. The normaliser now replaces that hash (`JobSha256`, `Job SHA-256`), the calendar date and the process-numbered output folder, and the work folder is a temporary one, so the list holds in any clone on any day. The line count and the classification are in the paragraph above.
## Fix round O (branch fixo): what changes against the 1.0.0 binaries, and what to regenerate

The differential suite was **not run** in this branch (when that round was written the suite was not part of the solution and wrote into `tests/out`; fix round N changed both, see above; it still needs the recovered binaries and its classification rules are read by a person): the list was regenerated on the merged tree by fix round N with the procedure above. What this round changes on purpose, so that the classification can be done by reading:

* **E2E `height`** (`terra height 2.35 48.85 100`) and **`datumnotes`**: the first line names the model the place chose (`Height system: EPSG:5720, model RAF20 (chosen by the place ...)`) instead of `EPSG:5720 (IGN69), grid RAF20 ... only the French ones ship`; `terra datumnotes` without arguments prints the general notes (no country) instead of the French IGN69 example. Category `neutral-wording`. The numbers (zeta 43.7955 m, H 56.2045 m) do not change.
* **E2E `golden-*` (the `golden` verb) and the `selftest`, `bench` and `prof` verbs** build their synthetic tiles in a UTM zone (EPSG:32631, no vertical system) instead of EPSG:2154 + EPSG:5720: the audit text names the new system (A-02, A-03) and the file names of `golden` do not change. The numbers of the surfaces (vertices, faces, Euler, hash of the geometry in local coordinates) must not change: a changed hash or face count is a regression, not an intended difference. Category `neutral-wording`.
* **Job JSON of every scenario** gains the fields `Env.AutoFetch` and `Sun.SeriesRenderer` (new settings); nothing is removed. The 1.0.0 options text (`terra options`, the manual and the settings list) gains the entries for these two settings and the two new commands in the manual.
* **Library members (fuzz):** `HeightHandling.Apply` converts at any place (a 1.0.0 call with no stated height system and no grid at a non-French place used to fall back to RAF20 and stop with E342; it now converts with EGM96), `HeightModels` and `HeightGrid` gain members (`World`, `ForPlace`, `WrapsLongitude`, `Embedded["EGM96"]`), `Projection.SupportedMethods` gains `col_urban`, `CrsRegistry` knows 32 more CRS (EPSG:6244 to 6275, previously "not implemented"), `DatumNotes.IsFrenchDatum` no longer treats a conversion with no model named as French, `ProviderRegistry` has two more providers (128), `TerraException` texts of E342 changed. These are `neutral-wording` or new members (`new-module`).
* **GeodesySweep** compares only the CRS of the 1.0.0 registry: the 32 new Colombian grids are not in it; the 6,454 CRS give the same bits.

## Fix round R (audit QC-8): what changes against 1.0.0 (to be added to `IntentionalDiffs.txt` by the regeneration after the merges)

None of these touches a number of the terrain pipeline (`Terra.Surface`, `Terra.Mosaic`, `Terra.IO`, `Terra.Verify`, `Terra.Audit` have no source change in this round). What a regeneration will show, by category:

| category | what changes | why |
|---|---|---|
| `modules-text` | the string tables (`Terra.Strings.Strings.en.json` and `.fr.json`) gain the keys `msg.W1220`, `msg.W1221`, `msg.E1222`, `msg.W1223`, `msg.W1224`, `msg.E1225` (each `.en`, `.text`, `.fixen`, `.fix`), `plants.fit.cold.estimated`, `plants.cmd.measuredclimate`, `env.zone.src.Boundary` and `cli.intent.unknownselection`; the texts of `msg.W1101.*` (the clock used at the poles and on the open sea) and `msg.I1079.*` (the climate assumed is an estimate that can be two zones off) change | QC-8 M2, M7, M9, m3, m6, m7, m10 |
| `additions` | `MessageLocalization.Localize(Msg, bool)` (the natural-language layer keeps both texts of a plan) is a new public member of `Terra.Core`; the reflection dump of `Terra.Core` shows it | QC-8 m3 |
| `modules-settings` | none | no setting of the base was added; `Render.AnimationFrames` is now also reachable from a length in seconds by the natural-language layer only |
| `modules-text` (manuals) | the manuals of the modules and `docs/RENDER.md`, `docs/CITY.md`, `docs/PLANTS.md` and `docs/sun/SUN_MODULE.md` change (they are not part of the 1.0.0 comparison files) | QC-8 M1 to M9 |

Changes of behaviour of the new modules (not of 1.0.0, so not in the allow-list, listed so that nobody is surprised): the automatic time zone is the legal one (a new data file, `Terra.Sun.tzgrid.bin`, 337,687 bytes); a glTF export names its buffer and textures after the file; the library materials carry real indices of refraction; round buildings keep a round outline; a coordinate system typed with `--crs` wins over the one inside the file (with a warning); a render option outside its range is refused; hardiness zones from the Koppen class alone exclude a plant for cold only when it is three or more zones too tender.

## Fix round Q (fix agent Q): what changes, to be regenerated by the owner after all merges

Not regenerated in this round (the allow-list `IntentionalDiffs.txt` is rewritten once, after the merges). The differences that fix round Q brings, by kind, so that each new line can be read against this list:

* **Terra.Pipeline `DerivedCommands` (E2E console text, fuzz of `Terra.Pipeline`):** the console lines of `terra contours`, `spot`, `profile`, `section`, `curvature`, `grid` come from the string catalogue; in English they are the same words as before except `{n} run(s)` / `{n} gap(s)` / `{n} section(s)`, which are settled by the number when printed (1 run, 3 runs; the plural marks of fix round L), and "wrote x" is unchanged. French output exists (not in the E2E scenarios, which run in English).
* **Terra.Audit (E2E `golden-audit` text, fuzz):** new A-08 lines "Gap between tiles A | B" for tiles cut apart by a strip of missing nodes (the E2E scenarios with tiles that touch or overlap have none); the A-10 text of a seam of fewer than 2,000 pairs no longer says "few samples (ratio limits not applied)" but "few samples (all of them are used, the ratio limits are widened; lo-hi)"; a flagged seam is a WARN item "Seam outlier"; the A-10 item of tiles that do not touch says "no adjacent tiles" (with the gap sentence when a gap exists). Tiles of two coordinate systems are refused with E1210 instead of E201 (message text and code).
* **Exit code 2 for usage errors** of `terra materials`, `terra aoi` and `terra recent` (and `terra render` with no subcommand), where they returned 1: the exit code of the E2E scenario that exercises them, if any, moves from 1 to 2.
* **`terra help do`** lists the 53 operations with a one-line help and examples; `terra help` for the other verbs is unchanged.
* **Terra.Geodesy (sweep, fuzz):** `Projection.SupportedMethods` has 29 entries instead of 18 (the message of `Projection.Create` for an unknown method lists them); 26 coordinate systems that the registry reported as valid but not implemented now convert (the sweep class "refused" shrinks by those); the registry holds 5,346 projected CRS instead of 5,320; the stated accuracy of three datums (NTF (Paris), Tananarive (Paris), Carthage (Paris)) drops from about 600 km to the EPSG figures; `CrsRegistry.NotImplementedCodes()` is empty; `ProjectedCrs` for the new systems has axis directions "SW" or "NE" as their definitions say.
* **Terra.Flora / Terra.Plants:** `Koppen.FromLatitude` is removed (the 1.0.0 assemblies have no such member: `additions` and removals of members that appeared in an earlier round); `LawnSpec.Longitude`, `PlantingInput.Longitude`, `FloraRecord.Longitude` (JSON "lon", "lonSet"), `FloraSite.Longitude`, `Koppen.ZoneAt`, `KoppenPresetClimate.ZoneFromMap` (was `GuessedZone`) are new; `ClimatePresets.ForZone` refuses an unknown zone (E1211) where it fell back to the latitude band.
* **Terra.Materials:** five example phrases of `MaterialOperations` were replaced (the text of `terra materials` listings and of the help).

## Fix round U (fix agent U, audit QC-7): what changes against 1.0.0, to be regenerated by the owner after all merges

Not regenerated in this round (the allow-list `IntentionalDiffs.txt` is rewritten once, after the merges). The differences that fix round U brings, so that each new line of a regeneration can be read against this list. **No number of the terrain pipeline changed**: the heights, faces, volumes and hashes of every E2E scenario are as before (`Terra.Surface`, `Terra.Verify` (except one text of the printer check), `Terra.IO` have no change of arithmetic).

* **`terra audit` (E2E `golden-audit`, `audit-tutorial`: the last line of the console text):** the HTML sheet is written to the current folder as `terra-audit-<name of the first data file or folder>.html` (or where `--out` says), not to `terra-audit.html` in the temporary folder. The last printed line is that path (QC-7 m-1).
* **Terra.Mosaic, Terra.Audit (E2E text and fuzz of `Terra.Mosaic` / `Terra.Audit`):** tiles in different coordinate systems are refused with E1210 (the two systems named; the evidence is `A vs B`) instead of E201, whose text is that of a file with no coordinate system, and the `Mosaic` row of the audit is in the language of the run (QC-7 m-2). Tiles in different height systems are refused with E202 whose text names the systems found by code and name (`The tiles use different height systems: EPSG:5703 (NAVD88 height) and EPSG:5701 (ODN height); they cannot be mixed in one model.`) and whose evidence lists the tiles of each system; 1.0.0 said "(IGN69 and IGN78C)" and "Do not mix mainland and Corsican tiles" for every country (QC-7 M-1). The audit rule A-21 (tiles of two territories) uses the same message with the two zones named. **Behaviour:** 1.0.0 compared every tile with the first one only, so a first tile that stated no height system let two different systems through; all tiles are now compared (a tile that states none still joins any other), and the mosaic carries the first height system its tiles state, not that of whichever tile sorts first.
* **`terra contours`:** with a contour interval of 0 or less (the job's own interval may be 0) the command says E1282 and writes nothing; 1.0.0 wrote empty GeoJSON, DXF and SVG files. `--interval`, `--index` and `--start` are listed in `terra help contours` (QC-7 m-5).
* **Every command (E2E scenarios whose command line has a mistyped or foreign option):** an argument that begins with two hyphens and is not an option word of the source is refused with E1280 and the usage of the command, exit code 2; 1.0.0 ignored it. `terra golden --tile-nodes N` no longer makes a folder called `--tile-nodes`; `terra materials bake <id> --out <folder>` and `terra materials sky <id> --out <file>` use the folder or file given instead of making a folder called `--out`; a positional name that begins with two hyphens is refused with E1281 (QC-7 m-9).
* **`terra printer` / the readiness check:** the suggested scale is written with two significant digits (`reduce the scale to 0.70 percent`), not rounded to a whole percent (it said `0 percent` for a 0.7 percent scale) (QC-7 m-6).
* **`terra help style`, `terra help datumnotes`:** the usage of `terra style` is the four forms the command accepts (`list`, `export`, `validate`, `apply`); the summary of `terra datumnotes` no longer names the French IGN69 example; `terra style export` with a missing argument is a usage error (E702), not an unhandled exception (QC-7 m-4, m-7).
* **`terra do` in French:** the plan of a plant request shows French words for the light, moisture, soil, layout and goal chosen (`lumière ombre`, not `lumière shade`) (QC-7 m-8).
* **Colours of a curvature recolour (`VertexColors.Compute` with a curvature mode, used by the layer recolour and by the Rhino recolour command):** convex ground is red and concave ground blue, as in the curvature maps and their legend; the recolour had them swapped (QC-7 M-2, found by a known-answer test: the bottom of a bowl came out red). The pipeline's own curvature maps (`DerivedStage`) are unchanged. No scenario of the E2E list builds a curvature recolour, so no existing line is expected to move.
* **Terra.Geodesy `VerticalDatum.TryConvert`:** the reason texts no longer give IGN69, IGN78 and the French grid names as the only systems of a conversion (they name the grids that come with Terra by EPSG code, or tell the person to give a grid file); a generic text for any place (QC-7 M-1, the search of the other French words in generic text).
* **String tables:** `msg.E202.*` are replaced by three variants (two systems, many systems, none named); `msg.E1280`, `msg.E1281`, `msg.E1282` are new; `cli.verb.datumnotes`, `cli.verb.style`, `cli.derived.err.styleusage` change; the manuals gain one sentence each.
* **Dependencies:** `Terra.Mosaic` now references `Terra.Geodesy` (to name a height system by its EPSG code and name); the reflection dump of the assembly references shows it.
