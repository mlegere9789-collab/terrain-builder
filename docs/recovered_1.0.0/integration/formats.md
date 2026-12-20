> Historical branch note; statuses and test counts are those of that branch. Current status: docs/FEATURE_STATUS.md.

# Integration notes: branch `formats` (X-02, X-03, X-04, X-07, Q-05, Q-06, Q-07, A-24)

Everything below is Rhino-independent and tested headless. The only Rhino-side work is wiring (commands, dialogs, DWG).

## New public APIs

### Terra.Core (new files)
| API | Purpose |
|---|---|
| `PdfDocument` (`PdfWriter.cs`) | Dependency-free PDF 1.4 writer. `AddHeading/AddParagraph/AddMono/AddBadgeLine/AddTable(header, rows, widths, statusColumn)/AddPng/AddPageBreak`, `ToBytes()`, `Save(path)`. Helvetica, Helvetica-Bold, Courier with WinAnsi (French accents, euro, quotes), A4, header, footer, "Page n of N". Deterministic bytes (`CreatedUtc`). |
| `ExportUnits` | Unit stamp used by every writer: `Meters`, `Millimeters`, `Centimeters`, `Inches`, `Feet`, `FromName("mm")`, `WithModel(scale, exaggeration)`, `.Stamp` text, `DxfInsUnits`, `ThreeMfUnit`, `FbxUnitScaleFactor`, `IgesUnitFlag`, `FromMeters`. |
| `GeometryFingerprint` | `Canonical(vertices, triangles)` order-independent geometry hash (documented byte layout, `Description`), `JobHash(job)`. `Hashing.GeometryHash` is unchanged (array-exact AC-8 hash). |
| `FormatMessages` | E431 (size guard, plain language), E432, E433, E434, E435, I511. Also E436 (unit), E437 (Rhino-routed format), E438 (no NURBS patch), E439 (report format). |

### Terra.IO (new files)
`AcisSat` (SAT 7.0 writer + independent reader/validator), `DxfAcis` (R2000 DXF with 3DSOLID/BODY, group 1/3 255-char chunks, full HEADER/CLASSES/TABLES/BLOCKS/ENTITIES/OBJECTS, `Inspect` structure validator), `StepFormat` (AP203/AP214/AP242, faceted `FACE_SURFACE`+`POLY_LOOP` or `MANIFOLD_SOLID_BREP` with planar `ADVANCED_FACE`, `WriteSurfaces` for B-spline surfaces, `Read`, `ReadSurfaces`), `IgesFormat` (IGES 5.3: 186/514/510/190/508/504/502/110 faceted B-rep, 128 NURBS surfaces, `Read`), `NurbsGrid` (interpolating B-spline surfaces + evaluation), `ThreeMfFormat`, `FbxFormat` (binary 7.4 + ASCII 7.4, writer and reader), `MeshCompare`, `MeshWeld`. `MeshFormats` gained `WritePlyBinary`, `ReadPlyComments`, `ReadDxfAny`, a `comment` parameter on `WritePly`, an `insUnits` parameter on `WriteDxf`, and `Read` dispatches 3mf/fbx/stp/igs/dxf-with-ACIS.

### Terra.Pipeline
* `ExportService.Export(res, part, path, format, ExportUnits? units = null)` now handles: `obj stl stla ply plyb 3mf fbx fbxa dxf dxfacis step step203 step242 stepadv iges geotiff geojson`. Every file is re-imported with an independent reader and measured: node height vs source, vertex deviation, volume ratio, triangle count, unit stamp read back. Result: `ExportResult.RoundTrip` (`RoundTripError`) with per-format tolerances stated (`Precision`, float32 STL slack, unit-conversion ulps).
* `ExportService.ExportMany(res, dir, formats, units)` and `RoundTripTable.ToText/ToHtml/ToJson/ToPdf(results)` (the per-format error table, Q-06).
* **DWG routing flag:** `ExportFormats.IsRhinoRouted("dwg" | "3dm")`, `ExportFormat.Dwg`, `ExportFormats.RouteOf(...) == ExportRoute.Rhino`. `ExportService.Export` throws `TerraException` E437 for them. The Rhino command must write DWG/3DM with Rhino's exporter and, if wanted, call `ExportService.Finish`-equivalent provenance itself.
* With `Job.Surface.Mode == NurbsPatches`, `step*`/`iges` write interpolating B-spline patches through the exact nodes (IGES entity 128; STEP `B_SPLINE_SURFACE_WITH_KNOTS`) in blocks of `Surface.NurbsBlock`; the check evaluates the re-read surface at the node parameters (`ExportService.BuildNurbsPatches` is public so the Rhino side can build the same patches).
* A 3-line provenance addition: every export now also writes `<file>.report.pdf` (contract report) and `<file>.terrahash.json` (stored-hash file); `*.provenance.json` has `canonical_geometry_hash` and `roundtrip`.
* `Reproducibility`: `RebuildAndCompare(job, stored?, hashFile?, ...) -> RebuildCompareReport` (`ToText/ToHtml/ToJson/ToPdf`, verdict SAME / DIFFERENT / SOURCES CHANGED), `StoreHashes(job, res)` (writes `Job.ExpectedHashes`), `WriteHashFile/ReadHashFile`, `CanonicalHash(part)`. `PipelineRunner.Run` now uses `Job.ExpectedHashes` as the AC-8 reference when no `previousHash` is passed, so AC-8 becomes PASS or FAIL.
* `ContractReports.Meta/Html/Json/Pdf/Write(res, part, basePath, formats)` builds the Q-07 contract report (numbers for every AC row).

### Terra.Verify / Terra.Audit
* `ContractReportWriter.ToHtml/ToJson/ToPdf(VerificationReport, ContractMeta)` (new file `ContractReport.cs`; the old `ReportWriter` is untouched).
* `AuditSheet.ToHtml/ToPdf(AuditReport, AuditSheetInfo)` (A-24), English or French (`Language = "fr"`).

### Options added to `Job` (Options.cs)
* `Job.ExpectedHashes` (`Dictionary<string,string>?`, null by default, omitted from JSON).
* `Verify.ReverifyExports` (`string[]`, default `dxf, step, 3dm`) and `Verify.ReportFormat` (`"html,pdf"`). The built-in writers always re-verify; the Rhino side re-imports 3DM/DWG itself and should honour the list for those.

### CLI (`terra`)
```
terra export <job> --format obj,stl,stla,ply,plyb,3mf,fbx,fbxa,dxf,dxfacis,step,step203,step242,stepadv,iges,geotiff,geojson [--units m|mm|cm|in|ft] [--out dir]
terra rebuild-compare <job> [--hash file] [--out dir]        exit 0 same, 5 different or sources changed
terra report <job> [--out dir] [--report-format html,pdf,json] [--lang en|fr]
terra build <job> ... [--units mm] [--report-format html,pdf,json] [--store-hashes]
```

## What the orchestrator must wire in Rhino / UI / commands
1. **TerrainExport** (`Commands.cs` around line 292): add the new formats to the file-type list (`ExportFormats.AllPure`, extension via `ExportFormats.Extension(ExportFormats.Parse(fmt))`), add a units choice (`ExportUnits.FromName`), pass it as the 5th argument, show `RoundTripTable.ToText(results)` after the export and `Message` (E403) on failure. For `dwg`/`3dm` call Rhino's exporter (`ExportFormats.IsRhinoRouted`). When the export is DXF and the solid is small, offer `dxfacis` as the "ACIS fallback" (E431 explains the face limit, default `AcisOptions.MaxFaces = 20000`).
2. **Rebuild and compare** command: `Reproducibility.RebuildAndCompare(job)` (job from the document's stored `.terrajob`), show `ToText()`; save `ToHtml()`/`ToPdf()` beside the model. After a build, call `Reproducibility.StoreHashes(job, res)` before saving the job so the hashes travel with it.
3. **Reports:** replace the HTML-only report save by `ContractReports.Write(res, part, basePath, job.Verify.ReportFormat.Split(','))` and the audit export by `AuditSheet.ToPdf/ToHtml` (`AuditSheetInfo.RhinoVersion`, `Operator`, `Project`).
4. **UI settings page:** expose `Verify.ReverifyExports` and `Verify.ReportFormat` (they appear in `JobOptions.All` automatically).
5. **Layer/user text:** nothing new; the hash user text can use `Reproducibility.CanonicalHash(part)` next to the existing geometry hash.

## Validation performed (python venv `<work-folder>/formats_venv`; scripts in `tools/FormatOracles/oracles.py`, called by the xUnit tests, skipped silently if the venv is missing, override with `TERRA_PYTHON`)
| Format | Independent validator |
|---|---|
| DXF 3DSOLID / ACIS SAT 7.0 | `ezdxf` 1.4.5: `readfile`, `audit()` (0 errors), `acis.load_dxf`, `mesh_from_body` (faces, vertices, volume match) |
| DXF 3DFACE | `ezdxf` (`audit`, `$INSUNITS`, vertices) |
| STEP AP203/AP214/AP242, faceted and advanced B-rep, B-spline surfaces | `steputils` Part 21 parser (syntax, 1912 instances read) and OpenCASCADE 8.0 via `cadquery-ocp` (`STEPControl_Reader`, volume, face and solid count, vertices, units converted to metres) |
| IGES 5.3 solid and 128 surfaces | OpenCASCADE `IGESControl_Reader` (faces, solid, volume, bbox, area against sampled surface area) |
| 3MF | `lib3mf` 2.5 (unit, objects, colour group, vertices, volume) and `trimesh` (watertight, volume) |
| FBX binary and ASCII | `ufbx` 0.0.5 (parses both; unit, up axis, vertices, faces, vertex colours) |
| OBJ, STL ascii/binary, PLY ascii/binary | `trimesh` (watertight, volume, vertex positions) |
| PDF | `pypdf` (pages, text with accents, page numbers, info title, images) and `pikepdf` (`check_pdf_syntax`) |
Not available in this sandbox: LibreCAD, ODA converter, FBX SDK, Rhino. DXF ACIS import in Rhino 8 remains plan item R-05.

## Notes
* Tolerances: every exact format is checked at 0 (plus 1e-15 relative per unit conversion for in/ft/mm/cm); binary STL gets the stated float32 slack (relative 1.2e-7 of the largest coordinate); volume tolerance is 1e-12 plus (slack x surface area / volume) for float formats. 3MF is written with full doubles; third-party 3MF readers keep float32.
* `ExportService.ExportLegacy` (old private method) now only serves geotiff and geojson; its mesh branches are no longer reached.
* The ACIS writer writes one planar face per triangle (no coplanar merging) and refuses more than 20,000 faces with a plain-language message (E431).
