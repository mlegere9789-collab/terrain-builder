# Fix round AF: second review of the wizard data step ("Add files" and "Add folder")

Branch `fixaf`, from master `adb45a9`, merged with master `a2a1544` (fix round AD). Rhino was never run: the Rhino and wizard layer is **compiled, not run**; everything it decides is in headless code (`Terra.IO/DataIntake.cs`, `Terra.Core/DataLines.cs`, `Terra.Core/RefreshThrottle.cs`, `Terra.Audit/PrjCheck.cs`) with tests. Owner step: **CO-105** (CO-104 belongs to fix round AD; fragments for the guides and the plan-matrix row I-01 are in `docs/fragments/fixaf/`). No new message code.

## What the owner reported and what this round did

The owner reported: buttons that did nothing, files silently dropped, details empty. Fix round Z rebuilt the list and the details, but nothing in it ever ran in Rhino. This round took every file of the owner's upload, ran it through the Rhino-independent core of the data step (the same calls the wizard makes: `Ingest.Expand`, `FileCheck.Run`, `DataFileFacts.Describe`, `DataLines.Build`, `DataLines.CheckLines`; helper `tests/Terra.Tests.Unit/FixAF/AfKit.cs`), then built the edge cases of the brief and looked for what is still dropped or unexplained.

## AF-1: the owner's files, one by one

The owner's upload held (under `/root/.claude/uploads`): a zip of **11 DXF map layers**, the side files of the JPEG 2000 raster `Lidar_Elevation_2013to2021.jp2` (`.jp2.xml`, `.jp2.aux.xml`, `.jp2.vat.dbf`, `.vat.dbf.xml`, `.vat.CPG`, `.lyr`, `.lyrx`), the product zip and the plan PDF. **The 3 GB raster itself, and any LAS/LAZ or other point cloud of the owner, are not in the upload**; the LAS/LAZ results below are for the project's synthetic fixtures (`tests/data/lidar_delivery/clouds`), and `tests/data/jp2/massgis_like` has an invented raster with the real side files. The 11 DXF and the 7 side files are committed as `tests/data/lidar_delivery/owner_upload` (provenance lines in `tests/data/PROVENANCE.md`).

| What | Files | Status before (log) | Status after (log) |
|---|---|---|---|
| Owner's 11 map layers (Add folder and Add files one by one) | 11 | all Skipped with reason; **9 of them told the person "A map of tile outlines ... use it to find the tile names you need"**, which is wrong for census blocks, parcels, soils, flood zones (finding AF-01) | all Skipped; the 2 LiDAR index layers say "Use Find data for my place"; the other 9 say "Not needed for the terrain: leave it out, or add the elevation data ... of your area" (`dump_after/af1_owner_upload_add_folder.txt`) |
| Owner's 7 side files of the raster | 7 | 6 Skipped and 1 Note with **no next step** and no hint that the raster is missing (AF-02) | each says "It goes with Lidar_Elevation_2013to2021.jp2, which is not next to it. Add that data file too" |
| Clouds fixtures (LAS/LAZ, with and without a coordinate system) | 26 | 7 Ok, 18 NeedsCrs, 1 Cannot (all points unclassified), each with a next step where one is needed; none without status, reason or details | unchanged (the test passed before and after: a regression guard) |
| `nondata` fixtures (README, shapefile parts, KML, GeoJSON ...) | 11 | no empty status, reason or details | same; skipped files now have a next step |

Per-file tables (status, reason, next step, details): `/home/user/status/fixaf-logs/dump_before/af1_*.txt` and `dump_after/af1_*.txt`. No file of the owner's upload had *no* status, an empty reason or empty details; the owner's real complaints were reproduced only as the wrong and missing advice above, and as the intake problems below (AF-03 to AF-09), which are where files were dropped without a word.

## Findings

| Id | Finding | Before | After | Tests (FFIXAF row) |
|---|---|---|---|---|
| AF-01 | Every map layer was "a map of tile outlines" | `data.skip.tile.next` for any DXF layer | only a layer or file whose name says tile or index keeps it; others get `data.skip.map.next` | AF1_MapLayers... (02) |
| AF-02 | A companion or metadata file of a raster that is not in the folder said nothing | "Skipped: not elevation data (metadata, XML)", no step | `Companion` names the data file and whether it is next to the file and in the list | AF2_08 (06) |
| AF-03 | An empty folder gave no line, no message: nothing happened | no line | notice "The folder X has no files in it, and none in its sub-folders." + next step | AF2_01 (03) |
| AF-04 | A file added twice was dropped in silence (and a different spelling of the path counted as another file) | `AddFile` skipped it | notice "X is already in the list, so it was not added again"; paths compared by `PathKey` | AF2_06 (05) |
| AF-05 | An input that was gone gave "E101 This file is not a recognized elevation format" | wrong reason | "X was not found" + next step; **every** message of the reading is shown (only the first Block message was) | AF2_07 (05) |
| AF-06 | Esc in the middle of a folder threw the files already read away; the text "what was already read stays in the list" was never shown | `Ingest.Expand` threw; the wizard returned | `DataIntake.ExpandKeepingPartial` keeps the items; notice "Reading X was stopped: N of M files were read"; those files are listed as **Not checked** (before, a file whose check Esc stopped read "Checking..." for ever) | AF2_14, AF2_16 (09) |
| AF-07 | A zero-byte file read "not an elevation grid, a point cloud or a photo that the plug-in knows" | wrong reason | "this file is empty (0 bytes)" + next step | AF2_03 (04) |
| AF-08 | A LAS cut inside its header read "not a recognized elevation format"; a file open in another program showed the .NET text with the full temp path, and the next step was "download it again" | raw text, wrong step | "this file was cut short"; "this file is open in another program" + "Close the program ..."; `PlainReason` maps exceptions to plain sentences and is used everywhere the data step used `ex.Message` (ingest, folder scan, `FileCheck`, `DataProbe`, wizard) | AF2_04, AF2_05, AF3_PlainReason, AF3_TheWizard (04, 11) |
| AF-09 | A folder with sub-folders did not say it had read them | label only | hint under the buttons (`intake.folder.rule`) and a result line "Read 4 files from X: 1 in the folder itself and 3 in the sub-folders below it (3 sub-folders in all)" | AF2_15, AF2_15b (10) |
| AF-10 | A `.prj` beside a LAS/LAZ or raster that names another system than the file's header was ignored in silence | nothing | note "tile.prj next to it names ..., but the file itself says ...; the file's own system is used". Compared by transforming the extent's centre between the two systems (names differ between registries), tolerance 10 units | AF2_09, AF2_09b (06) |
| AF-11 | With hundreds of files the wizard rebuilt the whole list, the counts and the details once per finished file (quadratic) | every file | `RefreshThrottle`: at most once per 150 ms and always for the last file | AF2_13, AF2_13b (08) |
| AF-12 | No guard on the messages of the data step | none | EN and FR keys exist, are not empty or placeholders, same argument slots; the wizard methods of the data step contain no `.Message` | AF3_TheMessageKeys, AF3_TheWizard (11) |

Kept as they were and tested (no change needed): mixed coordinate systems in one folder are named with their counts (AF2_10); a 519-character path and non-ASCII names are listed by their file names (AF2_11, AF2_12); a folder of only unsupported files gives one line per file and offers Find data (AF2_02).

## Measured (headless core, this machine: 4 cores shared with other agents)

- 300 point-cloud files of 5 KB, Add folder equivalent (`Expand`, `FileCheck.Run`, `Describe`, lines): **308 ms** (`dump_after/af2_hundreds_timing.txt`). The Rhino window, the list control and the file dialog were not timed: "compiled, not run".
- List rebuilds while 300 files finish within 300 ms: **3 with the throttle, 300 without** (same file; the 3 rebuilds of the lines took 3 ms in all). What a rebuild costs inside the Eto list control is not measured.

## Claims and logs

| Claim | Log or place |
|---|---|
| Failing first: 24 of the 33 round tests failed on the stub of the old behaviour (the stub is commit `022ef99`; the old wizard logic was extracted unchanged into `DataIntake` with no notices; the tests for wording, zero-byte, locked, cut files, the wizard source scan and the string keys failed on the real old code); 9 passed (regression guards) | `/home/user/status/fixaf-logs/t1_af_before.log` |
| After the change: all 33 round tests passed except the 3 fixed afterwards (.prj comparison by names, an over-strict check of an informational notice) | `/home/user/status/fixaf-logs/t1_af_after1.log` |
| After the change: round tests, FixZ, FixAC, Global, Traceability, Strings, Neutrality: 322 passed, 2 failed (traceability rows, provenance rows of the new test data) | `/home/user/status/fixaf-logs/t1_af_after2.log` |
| Final T1 run | `/home/user/status/fixaf-logs/t1_af_final.log` |
| Preflight | `/home/user/status/fixaf-logs/preflight.log` |
| Rhino and the wizard window | **compiled, not run** (owner step CO-105) |

## Intended differences against fix round Z

New public types for the coordinator's differential allow-list: `DataIntake`, `IntakeNote`, `PartialIngest`, `IntakePlan`, `PlainReason` (Terra.IO), `PathKey`, `RefreshThrottle`, `Companion` (Terra.Core), `PrjCheck` (Terra.Audit); new members `DataFileInfo.NotChecked/PrjFile/PrjCrsName`, `DataLineStatus.Stopped/Notice`, `DataLineSummary.Stopped`; `Ingest.ExpandInto` is internal. The notes of `Ingest` for unreadable files gain an optional code ("file that cannot be read (locked): ...") and a zero-byte file is now `Other` with "(empty)". `IntentionalDiffs` were not regenerated (coordinator).

## Limits and not done

- The wizard, the list control, the file dialogs, Esc and the window staying responsive with hundreds of files were not run (CO-105).
- `.prj` comparison needs the registry to resolve both systems; when it cannot, nothing is said. Only the first `.prj` found (same stem, or file name + `.prj`) is compared. Not done for text point clouds and ASCII grids, which read the `.prj` themselves.
- `PlainReason` maps the common file-system exceptions; any other exception reads "the file could not be read". Terra's own error texts (from the readers) are shown as they are, in English.
- Companion hints cover world files, `.prj`, and raster metadata whose name contains the data file name; a metadata file with an unrelated name gets only "Nothing to do: ...".
- The `ingest.cancelled` string of the old code was never used and still is not; the stop is said by the notice `intake.stopped`.
- The French texts of the new keys were written without a second reader.
- Strings were added as one trailing block in both Strings JSON files (the tests read them from there), also as `docs/fragments/fixaf/`; traceability rows are one block at the end of `docs/traceability_expansion.json` (the gate reads only that file), also as a fragment.
