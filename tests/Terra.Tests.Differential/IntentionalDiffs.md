# Intentional differences of master against the 1.0.0 binaries

The differential suite (`Terra.Tests.Differential`) runs the ORIGINAL 1.0.0 assemblies (`recovered_binaries_1.0.0`) and the
rebuilt tree side by side: the CLI end to end (`E2E`: 25 scenarios, every output file byte for byte after normalising dates,
timings, PDF stream lengths and absolute paths) and a reflection-driven fuzz of every method family of the nine library
assemblies (`DiffFuzz`, identical generated arguments on both sides, bit-exact comparison of results, out/ref arguments,
instance state and exception type + message).

* **Pure recovery tag `recovered-1.0.0`** (branch `recovery-pure`, worktree `/home/user/agents/recover-pure`): the suite runs
  in **strict** mode (`TERRA_STRICT=1`, or simply no allow-list file): zero tolerated differences. It is green there.
* **master** contains the modules added after 1.0.0 (Sun, Flora, Materials, City, Figures, AnyPlace). Their intended output
  changes are listed in `IntentionalDiffs.txt`, one line per difference:
  `kind|scope|item|fingerprint|category` where `fingerprint` is the SHA-256 (first 16 hex digits) of the **complete**
  normalised original and new content of that item. A difference is tolerated only if kind, scope, item and fingerprint all match, so
  any new or changed difference (even inside an already listed file) fails the suite.
* Regenerate after an intended change: `TERRA_WRITE_ALLOWLIST=1 dotnet test tests/Terra.Tests.Differential` (appends the unlisted
  differences), review the diff of `IntentionalDiffs.txt` before committing. Never regenerate to silence an unexplained difference.
  Entries of a scenario or library that is no longer different can be deleted; they do no harm.

## What is allow-listed (categories of `IntentionalDiffs.txt`)

| category | where | reason |
|---|---|---|
| `place` / AnyPlace | job JSON (new `Place` group, empty `Attribution`), `terra options`, `terra manual` text, Audit A-03 and credit wording, no France CRS defaults in IO option defaults (`GeoImage`, `ImageLoadOptions`, `XyzOptions`, `FootprintReader`, `ImageLoader`, `GisExport`), release notes | AnyPlace removes the hard-wired French defaults and credit text |
| `attribution` | provenance JSON, DXF / GeoJSON / shapefile credit lines, `Verify.VerifyOptions.*`, Audit/Pipeline credit strings | credit wording generalised by AnyPlace |
| `sun` | `Job.Sun`, `Sun.*` options, wizard steps, settings catalog, manual, localisation keys, presets, validators | module Sun |
| `flora`, `materials`, `city`, `figures` | new options / panel actions / style functions / manual topics / strings | modules Flora, Materials, City, Figures |
| `sensitivity` | `Surface.SensitivityReport` sentence, report tables built from it (Pipeline reports), sensitivity CLI | wording of the diagonal-sensitivity sentence changed |
| `w380` | message W380 replaced by I1120 (`PolicyMessages`, `MessageLocalization.TranslatedCodes`) | intended |
| `geodesy-fix` | `Terra.Geodesy` fuzz (65 members whose arguments or results hold a `GeodeticDatum` or a registry CRS) | audit AUD-1 F-01, F-02, F-03: `GeodeticDatum` gained `Operations` (area-aware datum shifts) and `HasShift`, which the reflection dump lists; the registry is regenerated (852 geographic CRS, per-datum shifts), `VerticalCrs` gained `DatumId`; intended, see `docs/CRS_DATUMS.md` |
| `module-additions` | files / texts that differ only because the job JSON, the report text or the manual list the new modules (reports, `terrahash.json` `JobSha256`, contract HTML/PDF, OBJ/STL/STEP **headers and credit lines**) | consequence of the above |

The category is a keyword guess made when the line was generated; the authority is the fingerprint. What is NOT different on master and
is asserted on every run: the documented E-1027 results (82,398 faces, Euler 2, volume 199,151.53 m3, geometry hash c6866ad2...,
80,806 faces / 3a28da45..., adaptive 994b0c7e... / 337dfb71...) appear in the output of both sides.
