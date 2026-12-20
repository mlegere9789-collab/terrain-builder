# Plan requirements matrix (extracted from the plan text layer, audit 2)

Gate: `TraceabilityGateTests` (tests/Terra.Tests.Unit) checks this table against `docs/traceability.json`; S-04 was closed after audit 2 (shapefile break lines).

Source: <work-folder>/plan.txt (text layer of the 54-page plan, SHA-256 d2d6c220b6c50e366f539423182544d8b55a6c4ec3e10a01ccf22f2ff0cf5871). Every row of the feature tables of plan sections 6.1 to 6.16 (174 IDs), the ten guarantees, the 13 commands of 8.3 and the 20 messages of Appendix D, with the status found by audit 2 (commit 96d8840). The plan wording is copied from the text layer with wrapped cells re-joined.

Status: **T** implemented in Rhino-independent code and exercised by an exact automated test; **C** Rhino-dependent, compiled against RhinoCommon 8.0, never run; **P** partial (see `FEATURE_STATUS.md` and `<work-folder>/audit_traceability2.md` for the missing part); **N** not implemented.

Totals (174 IDs): T 126, C 48, P 0, N 0. Priority M (98): T 67, C 31, P 0, N 0.

## Feature IDs
| ID | Pri | Feature | Plan text | Status now |
|---|---|---|---|---|
| I-01 | M | Multi-file and folder import | Drop files, a folder or a zip; recursive scan; progress list with per-file status. | T |
| I-02 | M | Content-based file detection | Identify TIFF, BigTIFF, LAS/LAZ/COPC and ASCII by header bytes; extensions ignored. Your files have none [S21]. | T |
| I-03 | M | Embedded georeference first | Read pixel scale, tiepoint, raster type, CRS and nodata from the file; file name and JSON are cross-checks only. | T |
| I-04 | M | Tolerant IGN name parser | Parses LHD_{zone}_{X}_{Y}_{product}[_{extra tokens}]_{srs}_{vertical}, including your O and 0M50 tokens. | T |
| I-05 | S | Sidecar JSON reader | Mission code, sensor, acquisition dates, edition date, point count, classification provider; stored in provenance. | T |
| I-06 | M | Product-type guard | Distinguish MNT, MNS, MNH; terrain builds accept MNT by default and warn or block others with an explanation. | T |
| I-07 | S | Other raster formats | Float32/Float64/Int16/Int32 GeoTIFF, tiled and compressed (deflate, LZW), BigTIFF, Esri ASCII grid, XYZ lattices. | T |
| I-08 | S | Point-cloud input | LAZ/LAS and COPC.LAZ by area and class filter (2, 66, 9 by default) [S1] [S14]. | T |
| I-09 | C | IGN download assistant | Choose area on a map, list tiles from the tile index service, download with checksums, resume, rate limiting; always optional, offline-first [S18]. | T |
| I-10 | M | Checksums | SHA-256 of every source recorded in the job file and report. | T |
| I-11 | M | Windowed reading | Read only the rows needed; memory-mapped where available. | T |
| I-12 | C | Recent sources and favorites | Quick re-open of recent folders and jobs. | T |
| I-13 | M | Duplicate and overlap detection | Warn when the same tile or overlapping tiles are loaded. | T |
| A-01 | M | File integrity | Header valid, strip offsets within file size, dimensions plausible, no truncation. | T |
| A-02 | M | Embedded CRS present and recognized | EPSG:2154 expected for mainland tiles; unknown CRS is a BLOCK. | T |
| A-03 | M | Vertical datum identified | From name token IGN69, sidecar or file; unknown is WARN; mixed is BLOCK. | T |
| A-04 | M | Grid step equal across tiles | All 0.5 m for your set; mismatch triggers resampling policy. | T |
| A-05 | M | Placement agreement | Embedded tags vs name vs JSON BBOX within 0.001 m. | T |
| A-06 | M | Raster type | PixelIsArea or PixelIsPoint handled explicitly; ambiguity is a BLOCK. | T |
| A-07 | M | Grid alignment | All tiles fall on integer steps of one common grid. | T |
| A-08 | M | Missing tiles | Map of holes in the tile grid (your 1061_6306), with effect on AOI. | T |
| A-09 | M | Overlap or duplicate nodes | Count and handling choice. | T |
| A-10 | M | Seam continuity | Spacing and seam-versus-interior statistics, flag outliers. | T |
| A-11 | M | Nodata census | Count, percentage, bounding box, mask image per tile (your 136,525 nodes) [S21]. | T |
| A-12 | M | Value sanity | Min, max, mean; values far outside expected range; NaN or infinity. | T |
| A-13 | S | Spike and pit detection | Isolated nodes differing from all neighbors by more than a threshold; reported, never auto-removed. | T |
| A-14 | S | Water-surface check | Large flat areas near 0 m flagged as probable water so users understand them. | T |
| A-15 | S | Capture-date census | Acquisition window and edition date from sidecars; WARN if sources differ widely. | T |
| A-16 | M | License and attribution | Detect IGN origin and prepare the required credit line [S3]. | T |
| A-17 | M | Memory and face estimates | Predicted nodes, faces, memory, time for the chosen settings. | T |
| A-18 | M | Rhino environment check | Rhino version, runtime (.NET 8 or Framework), units, tolerance, platform [S5]. | C |
| A-19 | S | Document tolerance check | Compare Rhino absolute tolerance to the data step and advise. | C |
| A-20 | M | Extent versus origin | Warn if the model would sit far from the Rhino origin [S12]. | T |
| A-21 | M | Zone and territory check | Reject mixing mainland with Corsica or overseas systems [S1]. | T |
| A-22 | S | Point-cloud class census | When LAZ is loaded: count per class, density per m2, vs 10 pulses/m2 expectation [S1]. | T |
| A-23 | M | Hash stability | Re-hash on reload to detect changed files. | T |
| A-24 | S | Audit report export | HTML and PDF audit sheet for the project record. | T |
| G-01 | M | CRS library | EPSG:2154 built in; any EPSG code or WKT via the transform library; custom local systems. | T |
| G-02 | M | Project origin choices | AOI SW corner rounded to 1/10/100/1000 m; AOI center; a picked point; custom X, Y, Z; keep Lambert-93 raw (with a precision warning). | T |
| G-03 | S | Height handling | IGN69 as supplied; optional constant offset; optional conversion from ellipsoidal heights using the verified IGN grid (after R-01) [S17]. | T |
| G-04 | M | Earth anchor | Set Rhino EarthAnchorPoint from the origin with an accuracy note [S13]. | C |
| G-05 | M | Round-trip coordinates | Probe tool shows Rhino XYZ, Lambert-93 X Y, latitude and longitude, IGN69 altitude; paste coordinates to jump. | C |
| G-06 | S | Rotation | Optional rotation to align the site grid (true-north vs project north) stored in the job. | T |
| G-07 | M | Units and scale | Meters default; any Rhino unit; scale models for printing; scale applied last and stamped. | T |
| G-08 | M | Vertical exaggeration | Default 1.000; any value; stamped on names, layers and report (AC-7). | T |
| G-09 | C | Location lookup | Enter latitude/longitude or search a place name to center the AOI (offline coordinates always work; online search optional). | T |
| G-10 | S | Datum notes | Plain-language explanation of IGN69 versus ellipsoidal heights in the report [S16] [S17]. | T |
| B-01 | M | Rectangle by dragging, typing corners, or center and size | Snaps to the node grid so no partial cells exist; shows node count. | T |
| B-02 | S | Polygon and circle | Free polygon, regular polygon, circle with radius; rasterized exactly to the node grid. | T |
| B-03 | S | Pick Rhino curve or surface | Closed planar curve defines the AOI. | C |
| B-04 | M | Whole tile(s) | Select tiles from the map; whole-mosaic mode with guard rails. | T |
| B-05 | S | Buffer / margin | Add a border around the AOI to avoid edge effects in derived products; trimmed on output. | T |
| B-06 | S | Multiple AOIs | Build several areas in one job at different detail levels (inner site fine, outer context coarse). | C |
| B-07 | S | Detail zones | Rectangle or polygon inside the AOI with its own error bound e (for example fine near the house). | T |
| B-08 | C | AOI from file | Import a shapefile or GeoJSON boundary. | T |
| B-09 | M | Preview and statistics | Min, max, mean, area, node count, estimated faces for the current AOI. | T |
| B-10 | S | Save and recall AOIs | Named AOIs stored in the job. | T |
| T-01 | M | Exact placement | Integer-offset placement; no resampling when grids agree (AC-2, AC-3). | T |
| T-02 | S | Resampling policies | Block (default), nearest, bilinear, bicubic, with a loud report; used only for off-grid or mixed-step sources. | T |
| T-03 | S | Overlap resolution | Prefer newest edition, prefer highest density, average, or ask; per-seam choice. | T |
| T-04 | M | Mixed product types | Never mix MNT and MNS in one terrain. | T |
| T-05 | C | Seam smoothing | Off by default (the data does not need it, [S21]); optional blend width with report if the user insists. | T |
| T-06 | M | Tile-order independence | Result identical regardless of load order (tested). | T |
| T-07 | S | Mosaic export | Write the virtual mosaic as one GeoTIFF with embedded georeference. | T |
| T-08 | M | Tile map view | Color by elevation range, missing tile hatching, nodata overlay, click to inspect. | C |
| V-01 | M | Leave void | Surface-only output may keep holes; solids block. | T |
| V-02 | M | Fill with constant | User-chosen elevation (for example 0 m for sea); filled nodes flagged in a mask layer. | T |
| V-03 | S | Fill by interpolation | Linear TIN, inverse distance, or minimum-curvature, with a maximum gap size. | T |
| V-04 | C | Fill from another source | Use a coarser model for the hole. | T |
| V-05 | M | Mask layer | Every filled node is on a separate layer and colored distinctly so no one mistakes it for data. | C |
| V-06 | C | Sea-level flattening option | Detect large near-zero water areas and optionally flatten to exactly 0 m, reported (default off). | T |
| V-07 | M | Report | Counts of nodes filled, method, maximum fill distance. | T |
| S-01 | M | Exact grid mesh | One vertex per node; fixed, alternating, shortest-diagonal and best-fit rules (section 5.6). | T |
| S-02 | M | Diagonal-sensitivity report | Median, 99th percentile and maximum center difference between rules for the AOI. | T |
| S-03 | M | Adaptive TIN | Error-bounded simplification; e set by number, by percentage of relief, or by target face count (solves for e). | T |
| S-04 | S | Break-line preservation | Keep chosen curves (roads, walls, ridgelines) as edges in the TIN. | T |
| S-05 | S | Detail by region | Per-region e (see B-07). | T |
| S-06 | S | Point-cloud TIN | Ground-point Delaunay with class filters and thinning. | T |
| S-07 | S | NURBS patches | Degree 3 interpolating patches, size and overlap settings, joined into a polysurface [S10]. | C |
| S-08 | C | Control-point surface | Optional approximating surface with a tolerance for smooth editing (not guaranteed to pass through nodes; labeled). | T |
| S-09 | C | Quad-dominant mesh | Optional regular quad mesh from the grid for subdivision-style editing (exact at nodes). | T |
| S-10 | C | Smoothing | Off by default; if used (Gaussian, median, Laplacian) it is stamped, shows maximum change and breaks AC-1 by design, so the model is labeled SMOOTHED. | T |
| S-11 | M | Mesh quality tools | Remove degenerate triangles (reported), unify normals, weld exactly coincident vertices only. | T |
| S-12 | M | Double-precision vertices | Use double precision if Rhino allows it (R-02); otherwise record the rounding. | C |
| S-13 | S | Level-of-detail set | Build coarse, medium and fine versions on separate layers for modeling and presentation. | T |
| S-14 | M | Face budget | Hard maximum faces; refuses or adapts e when exceeded. | T |
| L-01 | M | Closed mesh solid | Top, walls, base from shared vertices; topology checked before Rhino (5.7). | T |
| L-02 | M | Brep solid | Convert to polysurface and verify IsSolid, validity, volume [S9]. | C |
| L-03 | M | Flat base | Absolute elevation or depth below the lowest point; rounded-number suggestions. | T |
| L-04 | S | Constant-thickness shell | Parallel base offset for light printed models. | T |
| L-05 | S | Plinth | Border of chosen width and height around the terrain. | T |
| L-06 | C | Stepped or contoured base | Base following terrain in layers (for laser-cut stacks). | T |
| L-07 | S | Clean walls | Merge coplanar wall faces to reduce face count. | T |
| L-08 | S | Split into tiles | Divide the solid into a grid of printable or cuttable blocks with shared exact edges and alignment keys. | T |
| L-09 | C | Printer and CNC readiness | Minimum wall thickness, overhang and size checks for a chosen machine profile. | T |
| L-10 | M | Volume, area, centroid | Computed independently and compared with Rhino (AC-6). | T |
| L-11 | C | Cut and fill | Volume between terrain and a design surface or plane. | T |
| L-12 | C | Text labels on base | Optional engraved site name, scale, north arrow, coordinates. | T |
| L-13 | M | Terrain-only guarantee | No building geometry ever; a separate optional MNS-derived context layer is off by default. | T |
| C-01 | M | Hypsometric ramps | Presets (soft, classic atlas, gray, high-contrast, color-blind-safe) and a custom gradient editor with stops at exact elevations. | C |
| C-02 | M | Banded colors | Discrete bands at chosen intervals with legend. | T |
| C-03 | S | Slope map | Degrees or percent; thresholds; ramp editor. | T |
| C-04 | S | Aspect map | Compass-wheel coloring with flat areas neutral. | T |
| C-05 | S | Hillshade | Sun azimuth and altitude, multi-directional option; baked to vertex colors or a texture. | T |
| C-06 | C | Curvature maps | Profile and plan curvature for geomorphology. | T |
| C-07 | M | Vertex colors | Per-vertex colors on the mesh with chosen blend of ramp and hillshade. | T |
| C-08 | S | Texture draping | Drape an orthophoto or map image with world file; UV from planar projection; stored with the model (IGN imagery access is a separate service). | T |
| C-09 | M | Rhino materials | Create named materials (matte, satin, printed, glass-like water) and assign by layer. | C |
| C-10 | S | Water styling | Material and color for filled or near-zero water regions. | C |
| C-11 | S | Legend and scale bar | Generated objects for color legend, scale bar, north arrow, title block. | C |
| C-12 | M | Layer scheme | Standard layer tree with colors, plot widths and names carrying mode, e, exaggeration and verification status. | C |
| C-13 | S | Color-blind and grayscale checks | Preview ramps under common color-vision deficiencies and grayscale. | C |
| C-14 | S | Style presets | Save, share and import style presets as small files. | T |
| DG-01 | M | Contours | Interval, index interval, start elevation; extracted from the exact-grid surface so they match it; smoothing off by default. | T |
| DG-02 | S | Contour labelling | Text at chosen spacing, orientation downhill. | T |
| DG-03 | S | Sections and profiles | Cut by a plane or curve; profile curve with distance and height; exports to 2D. | C |
| DG-04 | C | Spot heights | Local peaks, pits, user points with elevation text. | T |
| DG-05 | S | Grid lines and coordinates ticks | Lambert-93 grid overlay with labels. | T |
| DG-06 | C | Footprint reference | Import a building footprint curve and report ground elevations at its corners and mean slope under it. | T |
| DG-07 | C | Terrain under building | Mark where the MNT was interpolated under buildings if the point cloud shows no ground points [S1]. | C |
| P-01 | M | Fast preview | Coarse adaptive mesh in a display conduit before committing; throttled and cancellable. | C |
| P-02 | M | Live estimates | Faces, memory and build time update as settings change. | C |
| P-03 | M | Elevation probe | Click for XYZ and source node values. | C |
| P-04 | S | Compare modes | Ghost overlay of exact versus adaptive surface; difference heat map. | C |
| P-05 | M | Deviation heat map | After build, show per-node difference color map (AC-1, AC-5). | C |
| P-06 | C | Section probe | Live profile along a dragged line. | C |
| P-07 | M | Light and dark theme | Follows Rhino. | C |
| F-01 | M | Native objects | Mesh, Brep, curves and materials are ordinary Rhino objects the user can edit with any Rhino tool. | C |
| F-02 | M | Object metadata | User text on every object: job id, source hashes, mode, e, rule, exaggeration, verification status. | C |
| F-03 | M | Update from job | Re-run a job after changing a setting; replaces its objects on one undo step. | C |
| F-04 | S | Local re-detail | Select a region of the model and rebuild only that region at a finer e, with seam-matching to neighbors. | T |
| F-05 | M | Protected edits | Warn before regenerating over manually edited objects; offer to keep them. | C |
| F-06 | M | Layer-level re-coloring | Change ramps without rebuilding geometry. | C |
| F-07 | S | Group and lock | Group and optionally lock the verified result to prevent accidental moves. | C |
| F-08 | C | History records | Use Rhino object history if R-11 shows it is robust. | C |
| F-09 | M | Boolean-ready | Result is clean enough for Boolean operations with building solids; tested with unions and differences. | C |
| F-10 | S | Snapshot of source | Embed a compact copy of the exact AOI heights in the .3dm so the model can be re-verified without the original tiles. | C |
| X-01 | M | Native .3dm | Direct from Rhino; plug-in data stored as document user text. | C |
| X-02 | M | DXF/DWG | Through Rhino's own exporter (supports AutoCAD versions through 2018 [S4]), plus the plug-in's own R2000 ACIS solid writer for small solids as a fallback. | C |
| X-03 | S | STEP and IGES | NURBS-friendly exchange; IGES is the recommended format for NURBS geometry in the Rhino documentation [S4]. | T |
| X-04 | M | Mesh formats | OBJ, STL (binary and ASCII), PLY, 3MF, FBX with units and scale stamped. | T |
| X-05 | S | GeoTIFF of the AOI | Write the heights back for GIS use. | T |
| X-06 | C | Contours to GIS | Shapefile and GeoJSON in Lambert-93. | T |
| X-07 | M | Re-verify after export | Re-import the exported file and run verification on it (as done for the DXF in this session [S22]). | T |
| X-08 | M | Provenance sidecar | JSON and HTML report beside every export. | C |
| X-09 | M | Attribution | Embeds "IGN - Programme LiDAR HD" and license text [S3]. | C |
| Q-01 | M | Node re-sampling check | AC-1 and AC-5 at every source node. | T |
| Q-02 | M | Topology check | Closed, oriented, manifold, Euler characteristic, no degenerate faces. | T |
| Q-03 | M | Volume cross-check | Independent integral against Rhino volume (AC-6). | T |
| Q-04 | M | Seam check | Spacing and difference statistics across tile boundaries. | T |
| Q-05 | M | Hash and reproducibility | Geometry hash stored; "Rebuild and compare" checks AC-8 on the current machine; cross-machine runs are covered by release-gate tests. | T |
| Q-06 | M | Export round-trip | Per-format error after re-import. | T |
| Q-07 | M | Contract report | Pass or fail for AC-1 to AC-10 with numbers, versions, hashes, attribution. | T |
| Q-08 | M | Status badge | Layer name suffix VERIFIED or FAILED. | T |
| Q-09 | M | Self-test command | TerrainSelfTest runs a built-in synthetic surface through the whole pipeline and reports; helps support. | C |
| Q-10 | S | Known-answer library | Analytic surfaces (plane, paraboloid, sinusoid) with exact volumes ship with the plug-in for user-side checks. | T |
| Z-01 | M | Parallel computation | Deterministic parallel loops and SIMD where useful. | T |
| Z-02 | M | Budgets and guards | Memory, face and time budgets with plain-language warnings. | T |
| Z-03 | M | Cancellation | Every stage cancellable within one second. | T |
| Z-04 | M | Crash-safe logging | Rolling log, redacted of personal paths on request. | C |
| Z-05 | M | Autosave of jobs | Job saved before every build. | C |
| Z-06 | S | Chunked build | Large areas built in blocks with identical seams. | T |
| Z-07 | S | Benchmark command | Reports machine speed to calibrate time estimates. | C |
| Z-08 | M | Fuzz-hardened readers | Corrupt files produce errors, never crashes (section 10.5). | T |
| N-01 | M | Command-line options | Every wizard setting is available as a Rhino command option so scripts and macros work. | C |
| N-02 | S | Python and RhinoScript access | Public .NET API usable from Rhino's Python. | C |
| N-03 | S | Grasshopper components | Source, AOI, Surface, Solid, Style, Verify components. | C |
| N-04 | C | Headless batch | Run jobs through Rhino.Inside or Rhino.Compute style hosts. | T |
| Y-01 | M | Settings and presets | Per-user defaults, named presets, import and export. | T |
| Y-02 | M | Update path | Yak package updates [S7]; release notes in the plug-in. | C |
| Y-03 | M | Help | Context help (F1), a built-in tutorial using your E-1027 data, and a searchable manual. | T |
| Y-04 | S | Localization | English and French at launch; strings in resource files. | T |
| Y-05 | M | Accessibility | Keyboard navigation, readable contrast, scalable text. | C |
| Y-06 | M | Privacy | No telemetry by default; any online access is opt-in and listed. | T |

## Accuracy contract
| ID | Guarantee | Status now |
|---|---|---|
| AC-1 | Every model vertex that sits on a source node has the node's exact horizontal position and exact height | T |
| AC-2 | Tiles are placed from their embedded georeference; file name and JSON sidecar must agree or the build is blocked (0.001 m) | T |
| AC-3 | Adjacent tiles join with no duplicated or missing node rows and no half-pixel shift | T |
| AC-4 | Nodata is never silently turned into elevation; every filled or voided node is reported | T |
| AC-5 | The surface between nodes is defined by the chosen mode; adaptive modes keep every source node within e | T |
| AC-6 | A solid is closed, oriented and manifold, and its volume equals an independent calculation (Brep.IsSolid and Rhino volume: C) | T |
| AC-7 | Vertical exaggeration defaults to 1.000; any other value is stamped on every object name, layer and report | T |
| AC-8 | The same inputs and job file produce identical geometry on the same Rhino build (same machine only) | T |
| AC-9 | The report never claims better than the source accuracy (fixed wording) | T |
| AC-10 | By default the terrain is ground only (MNT product check; point classes 2, 66, 9) | T |

## Commands (8.3)
| Command | Status now |
|---|---|
| Terrain | C |
| TerrainAudit | C |
| TerrainBuild | C |
| TerrainUpdate | C |
| TerrainVerify | C |
| TerrainRedetail | C |
| TerrainProbe | C |
| TerrainContours | C |
| TerrainSection | C |
| TerrainExport | C |
| TerrainSelfTest | C |
| TerrainSettings | C |
| TerrainAbout | C |

## Message catalogue (Appendix D)
| Code | Severity | English and French text present | Status now |
|---|---|---|---|
| E101 | BLOCK | yes | T |
| E102 | BLOCK | yes | T |
| E201 | BLOCK | yes | T |
| E202 | BLOCK | yes | T |
| E203 | BLOCK | yes | T |
| E204 | BLOCK | yes | T |
| E205 | BLOCK | yes | T |
| W301 | WARN | yes | T |
| W302 | WARN | yes | T |
| W303 | WARN | yes | T |
| W304 | WARN | yes | T |
| W305 | WARN | yes | T |
| W306 | WARN | yes | T |
| W307 | WARN | yes | T |
| W308 | WARN | yes | T |
| W309 | WARN | yes | T |
| E401 | BLOCK | yes | T |
| E402 | BLOCK | yes | T |
| E403 | BLOCK | yes | T |
| I501 | INFO | yes | T |
