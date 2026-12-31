# Fix round AH: the coordinate system of text point files and ASCII grids

Branch `fixah`, from commit `42bbb61`. Rhino was never run: the wizard was not changed, and what it shows comes from headless code with tests. Owner step: CO-106 (fragments in `docs/fragments/fixah/`). No new message code.

These files state no coordinate system (except a text file with an `EPSG:` comment line), so the file beside them is the only evidence.

## AH-1: before and after

| Case | Before | After |
|---|---|---|
| `.prj` present, with an EPSG code or one of a few known names | used; the line did not say where from | used; "from the .prj beside the file" |
| `.prj` present, ESRI text without a code (the usual delivery) | **ignored in silence**: "Needs a coordinate system" | recognised from projection and datum, and used |
| `.aux.xml` with the system | ignored | used when no readable `.prj` is there; "from the .aux.xml beside the file" |
| `.prj` present, unreadable or unknown system | ignored in silence (a code the library does not know blocked the file) | "not known: choose one; tile.prj beside the file cannot be read as a coordinate system", chooser offered |
| no `.prj` | "Needs a coordinate system" | "not known: choose one"; after a choice "chosen by you" |
| two files, different `.prj` | the mix was named only for those `.prj` files that were read | each line names its source; the mix is named |
| chosen system differs from the `.prj` | the `.prj` won in silence | the `.prj` is still used; one note on the line with the next step |

Also corrected in the check of a `.prj` against a LAS/LAZ or raster (round AF): the point compared was built from the wrong entries of the extent.

The readers (`TextPointCloud`, `RasterOpener`) and the line now use the same lookup, `SidecarCrsFile.Find`, so the list cannot name a source that the build does not use.

## Claims and logs

| Claim | Log |
|---|---|
| Failing first: 12 of 12 round tests failed on the base code (4 more cases were added after the change and were not run on the base) | `docs/fragments/fixah/logs/before.txt` |
| After the change the round tests and the guard tests pass | `docs/fragments/fixah/logs/after.txt` |
| Solution build, Release, 0 errors | `docs/fragments/fixah/logs/build.txt` |
| FixZ, FixAF, FixAC, FixF, neutrality, strings, global: 532 passed; the 1 failure is the traceability gate, which wants the fragment rows merged | `docs/fragments/fixah/logs/nearby.txt` |
| Traceability gate with the fragment merged (then reverted) | `docs/fragments/fixah/logs/trace-with-fragment.txt` |
| Rhino and the wizard window | not run (CO-106) |

## Intended differences (for the coordinator)

New public type `SidecarCrsFile` (Terra.IO); new members `DataFileInfo.CrsFromSideOnly/SideFile/SideKind/SideUnreadable/ChosenOver`, `DataProbeResult.CrsFromSideOnly`, `PrjCheck.SameSystem`. A text file or ASCII grid with an ESRI `.prj` or an `.aux.xml` now gets that system (before: the job's system, marked assumed). The basis text of a source may be ".aux.xml sidecar".

## Not merged here

Until `docs/fragments/fixah/traceability.json` is added to `docs/traceability_expansion.json`, the traceability gate fails for the round's tests. CO-106 and the plan-matrix row are fragments too.

## Limits

- The side file wins over a system chosen or named in the job, as a `.prj` already did; the note appears in the data list only, not in `terra audit`, `terra build` or their reports.
- The note compares horizontal positions at the centre of the file (10 units); when the file has no known extent, at a fixed point.
- A system is recognised from an ESRI or WKT text only when the library matches its projection and datum; otherwise the person chooses.
- When a readable `.prj` and an `.aux.xml` disagree, the `.prj` is used and nothing is said.
- A world file (`.tfw`) holds no coordinate system; only the `.prj` beside it counts. GeoTIFF, LAS and LAZ are unchanged.
- Fixtures are small synthetic files written by the tests; no real delivery of text points or ASCII grids was available.
- The French texts were written without a second reader.
