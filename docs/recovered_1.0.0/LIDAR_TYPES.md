# LiDAR and DEM input types: how terrain and contours are produced from each

Audit of the whole path (ingest, audit A-xx, build, contours, export) for every input the plug-in reads, with real runs. Every row was exercised by the developers' automatic tests (they are not part of this package); the fixtures are written by independent tools (GDAL through rasterio, laspy, numpy, pye57 / libE57Format, plyfile, libzstd, libLerc, tifffile, and hand-written PLY, PCD, E57 and text writers in `tools/LidarPy/make_fixtures.py`). Nothing here depends on the file extension.

## 1. The route from an input to contours

| Input | Detected by | Reader | Terrain model | Contours from | Audit items |
|---|---|---|---|---|---|
| National terrain model (GeoTIFF float32 DTM, extension-less or not; for example the IGN MNT of France, the AHN DTM of the Netherlands, swissALTI3D) | TIFF header | `GeoTiffSource` | exact grid or adaptive TIN | the surface built | A-01..A-24 |
| Surface or canopy products (DSM, CHM; for example the IGN MNS and MNH) | TIFF header + name token, or `JobSource.Product` | same | same; `Audit.AcceptedProducts` must list it (A-06b WARN, I-06), never mixed with a terrain model (T-04 BLOCK) | same (heights of the model) | A-06b, T-04 |
| GeoTIFF float32/64, int8/16/32, uint8/16/32 + scale/offset, tiled/strips, LZW, Deflate, PackBits, ZSTD, LERC (versions 1-6, lossless float, Huffman 8-bit; + Deflate/ZSTD), JPEG (compression 7 baseline 8/12 bit and lossless, old-style 6), predictors 2/3, BigTIFF, COG, ModelTransformationTag | TIFF header | `GeoTiffSource` | as above | as above | as above |
| Multi-band GeoTIFF (pixel or band interleaved, any codec above) | TIFF header (`SamplesPerPixel` > 1) | `GeoTiffSource`: band by description or `Input.Band` | as above | as above | Ingest note "n-band" |
| Rotated or sheared GeoTIFF (ModelTransformationTag with rotation) | tag 34264 | `AffineSource` over `GeoTiffSource` | exact grid after the turn (quarter turns and flips are exact) | as above | W804 when interpolated |
| Esri ASCII grid, XYZ lattice | header keys / numeric lattice test | `AsciiGridSource`, `XyzGridSource` | as above | as above | A-02 W800 when no `.prj` |
| Esri BIL/BIP/BSQ/FLT, ENVI | the `.hdr` beside the data whose size matches the file | `HdrRasterSource` (band choice `Input.Band`) | as above | as above | W800 when the header has no CRS |
| Surfer DSAA / DSBB / DSRB | signature | `SurferGridSource` | as above | as above | W800 (no CRS in the format) |
| Erdas IMG (HFA) | `EHFA_HEADER_TAG` | `HfaSource` (blocks, run-length compression, spill files `.ige`, map info, UTM / Lambert / geographic) | as above | as above | W800 when no projection |
| SRTM HGT | exact size + plausible heights | `HgtSource` (placed by file name or `Input.HgtWestLon/HgtSouthLat`) | re-gridded to a metric grid (`WarpedSource`, W804) then as above | as above | W804 |
| LAS 1.0-1.4 (formats 0-10), LAZ, COPC | `LASF` | `PointCloudFile` | PointCloudTin (S-06) or a node grid made from the ground points | the TIN of the ground points, or the grid | A-22 census, A-02/A-03, A-23 |
| PLY, PCD, E57, text points | signatures / numeric table that is not a lattice | `PlyPointCloud`, `PcdPointCloud`, `E57PointCloud`, `TextPointCloud` through `IPointCloudSource` | as LAS | as LAS | A-22 (class census), W800, W801 |
| Mosaic of tiles of several formats | per file | one `MosaicSource` | one exact grid | one contour set, mesh bit-identical to the single-file build | A-04..A-10 |
| Several point-cloud files of several formats | per file | `PointCloudSet` | one TIN | one contour set | A-22 per file |
| Raster base + point cloud beside it | per file | raster wins | terrain from the raster only (L-13: no building or vegetation geometry); the cloud feeds the class census and DG-07 | the raster's | A-22, DG-07 |

Contours never invent geometry: `ContourBuilder` marches the triangles of the surface that was built (every vertex on a triangle edge, higher ground on the left, nodes exactly at a level count as above). `Style.ContourInterval`, `Style.IndexInterval`, `Derived.Contours.Start`, smoothing (off by default, stamped W308), labels (DG-02) and the DXF / Shapefile / GeoJSON exports work the same for every input.

Classes (point clouds): default 2, 66, 9 (`Points.Classes`). Choosing other classes (5, 6, ...) builds a surface that includes them and the audit warns that it is not bare earth (W334 / A-06b, acknowledgement required). A file with no classification (XYZ, PLY, PCD, E57 without a class field) takes `Input.ClasslessAs` (2 by default, -1 keeps class 0) and warns (W801). CRS-less files take the job source's system and warn (W800).

## 2. Exact-answer evidence

Fixture surfaces (41 x 41 nodes, 0.5 m, a projected system in metres): the plane z = 100 + 0.25 dx + 0.125 dy (exact in float32, int16 x 0.0625, ASCII) and the cone z = 110 - 0.4 r.

* `LidarContourTests` (about 100 cases): the same plane in 28 raster encodings and 23 point-cloud encodings goes through the real pipeline (audit, build, verification AC-1..AC-10 where they apply, contours). Every vertex of every contour is at its level within 1e-6 m (the formula), lines are open and end on the edge of the area, higher ground is on the left, the length at each level equals the clipped-line length of the formula within 1e-6 m, index contours are every 5th level. For rasters both the exact grid and the adaptive TIN, for clouds both the TIN of the ground points and the exact grid made from them.
* `LidarMixedInputTests`: three tiles in GeoTIFF + ENVI + Esri ASCII give the same geometry hash and contour hash as one file; two clouds (LAS + PLY) give one TIN; raster + cloud keeps the terrain of the raster (hash equal to the raster-only build) and reports the class census; class filters change the TIN as expected; MNS / MNH guard; CRS-less files ask for an acknowledgement.
* `LidarContourOracleTests`: the cone gives closed counter-clockwise rings of the known radius (107, 108, 109 m: 7.5, 5, 2.5 m) on all four routes; scikit-image marching squares on the same file agrees within 0.04 m (8 % of a cell; the two schemes differ inside a cell); interval / start / index / smoothing / labels per input type; shapefile, GeoJSON and DXF written for 19 input types are read back exactly and by pyshp, ezdxf and pyproj; the export carries the data's coordinate system (a UTM 31N Erdas file gives a UTM `.prj`).
* `LidarCliTests`: `terra ingest`, `audit`, `points`, `build --export contour-dxf,shp,geojson`, `contours` on every kind.
* Readers against independent writers: `LidarPointCloudFormatTests` / `LidarRasterFormatTests` (fixtures), `LidarIndependentWriterTests` (pye57, plyfile, libzstd at levels 1-19, libLerc for every data type, error bound and mask, tifffile for ModelTransformationTag), `LidarTiffExtrasTests` (multi-band, rotated, JPEG), `LidarLercTests` (libLerc codec versions 2-6, depth, bands, masks, lossless float, no-data), `LidarJpegLosslessTests`, `LidarZstdDictionaryTests`.

## 3. A real-data cross-check (one French IGN LiDAR HD tile, 1057_6306; a labelled test case, not a default)

`LidarRealDataTests` (fails when the data are missing, like the other real-data tests). Ground points (class 2 and 66) of the 100 m x 100 m box 1057100,6305100 - 1057200,6305200 from the real COPC 1.4 file (31,114,376 points, format 6, 179 MB) are triangulated (PointCloudTin) and contoured at 1 m; the real MNT raster of the same tile is contoured at 1 m.

| Quantity | Result |
|---|---|
| Points in the box (all classes) | 377,228 = 37.7 points/m2, 27.5 pulses/m2 (IGN specification: at least 10) |
| Classes in the box | 1: 1,340; 2: 56,001; 3: 13,177; 4: 17,660; 5: 281,681; 6: 7,369 |
| COPC read | octree nodes visited 1,473, decoded 47; census of the box 1.0 s; whole run including the full-file census and SHA-256 of 179 MB 12.7 s |
| Ground points used (+5 m margin) | 69,969 points, 69,948 vertices, 139,846 triangles; verification (AC-1, AC-3..) PASS |
| TIN minus MNT at 40,401 nodes | mean -0.0076 m, rms 0.068 m, median 0.000 m, 5 % -0.090 m, 95 % +0.060 m, max |d| 1.60 m (building edges) |
| Contours | 192 lines from the points, 110 from the MNT, the same levels 153..228 m; 27,709 vertices compared: mean distance 0.097 m, median 0.048 m, 95 % 0.27 m, max 6.7 m (short noisy lines the points route keeps and the interpolated MNT smooths away) |

The two products agree to the interpolation error of IGN's terrain model, not bit for bit (IGN interpolates its 0.5 m grid with its own method and fills the places without ground points). Finding made by this run: the AC-1 check of the point-cloud TIN compared the height of vertices where the area cuts the surface with a fixed 1e-9 m, below what double arithmetic can do at Lambert-93 magnitudes (1.7e-9 m on this real data); the limit is now 1e-9 m or 16 units in the last place of the area's largest coordinate, whichever is larger.

## 4. Defects found and fixed by this audit

* `Auditor` dereferenced a null raster header for any Esri ASCII or XYZ source (A-06): fixed; all non-TIFF sources now go through `RasterOpener`.
* The E57 file header stores the XML offset before the XML length; the first reader had them swapped (caught by libE57Format files written through pye57).
* Contour exports were labelled with one fixed system whatever the data's system: the `.prj` and GeoJSON `crs` now follow the data (`CrsWkt`, `GisExport`).
* A raster whose name carries no product token (for example the IGN MNS or MNH) ignored `JobSource.Product`, so an MNS or MNH could be built as terrain without the I-06 / T-04 guard: the declared product now counts.
* Point-cloud AC-1 tolerance at real coordinate magnitudes (above).

## 5. Layouts and codecs beyond one north-up band

Each is read from files written by an independent tool and compared with that tool's own decoding (`rasterio`/GDAL 3.12, libLerc 4.2, libjpeg-turbo through imagecodecs, tifffile, libzstd), exactly unless the codec is lossy.

* **Several bands** (pixel interleave, band interleave, tiles, strips, every codec and predictor): the elevation band is the first whose GDAL description matches `elev|height|altitude|dem|dtm|dsm|mnt|mns|mnh|terrain|ground|z`, else band 1; `Input.Band` (default 0 = automatic) chooses another and an out-of-range band is E110. Each band keeps its own GDAL `SCALE` / `OFFSET`. A multi-band 8-bit RGB file stays a photo (Ingest).
* **Rotated or sheared grids** (GeoTIFF `ModelTransformationTag`; `ModelTiepoint` + `ModelPixelScale` cannot rotate, a negative pixel scale is a flip): `AffineSource` makes the north-up lattice. Quarter turns, transposes and flips with square pixels map nodes onto nodes and are exact. Any other angle: the target nodes lie on whole multiples of the step (the smaller pixel side, the same rule as `WarpedSource`, so tiles of one project fit), each node is bilinear between its four source nodes, a node whose stencil touches nodata or the outside is nodata. **Error bound**: for a surface whose second derivatives are at most M, the interpolation error is at most M step^2 / 4 (zero for a plane); the test measures a rotated cone (M = 0.4 / 3 at r = 3 m, step 0.5 m, bound 0.0083 m) below it. The audit reports the angle and the bound as W804.
* **JPEG in TIFF**: compression 7 (abbreviated streams plus `JPEGTables`, strips and tiles) and old-style 6 (one stream at tag 513, tables inline or in tags 519-521); baseline and extended sequential, 8 and 12 bit, libjpeg's integer "islow" IDCT, so the decoded samples equal libjpeg's to the sample (including its range-limit wrap-around). **Lossless JPEG** (SOF3, 2 to 16 bits, predictors 1-7, point transform, restart intervals) is read too: GDAL and libtiff cannot read it (verified), so only DNG-style and tifffile / imagecodecs files have it; streams written by a small encoder written from ITU T.81 annex H are decoded by libjpeg-turbo and by this reader identically. One to four components without subsampling (the bands of a multi-band raster). Lossy JPEG changes the elevations by its loss: that is the file's content, not the reader's error. GDAL's 12-bit writer leaves the last partial column undefined (it differs run to run), so tests do not compare that column. Progressive, arithmetic-coded and hierarchical JPEG (never produced for TIFF) and subsampled colour components are reported with E110.
* **LERC** (TIFF 34887 and bare blobs), ported from the Esri LERC reference: Lerc2 versions 1 to 6 (checksum verified; the pre-version-3 bit stuffing), constant, raw, bit-stuffed and look-up-table tiles, difference coding between depths, Huffman coding of 8-bit data (delta and plain), the version-6 lossless float / double coding (predictor 0 / 1 / 2, byte planes, delta levels, Esri Huffman / run-length / PackBits / stored planes), several values per pixel (`nDepth`, a pixel-interleaved multi-band TIFF), several concatenated blobs (`nBands`), masks and a mask shared by several blobs, and the pass-through no-data value. About 200 blobs written by libLerc 4.2 (`lerc_encodeForVersion`, versions 2 to 6; version 1 shares the code path and no writer remains) for every data type, depth, band count, mask and error bound decode bit-identically to libLerc's own decoding, and 21 GeoTIFFs written by GDAL (version 4), libLerc through tifffile / imagecodecs (version 6) and GDAL's LERC_DEFLATE / LERC_ZSTD equal GDAL's reading band by band.
* **Erdas spill files**: an `.img` that stores a layer in an external raster (`ImgExternalRaster`) is read from the `.ige` of the same name beside it (block-interleaved layers; the `.ige` alone is classified as a sidecar of the `.img`).
* **zstd dictionaries**: TIFF compression 50000 and LERC_ZSTD are the only zstd users (LAZ / COPC use LASzip, not zstd). libtiff's codec (`tif_zstd.c`: `ZSTD_initDStream`, no dictionary call) and the TIFF tag set cannot carry or name a dictionary, so no TIFF has a dictionary frame; a test verifies that every zstd strip and tile of the fixtures has `Dictionary_ID_Flag` 0. A frame that does name one (RFC 8878 section 3.1.1.1.2) is reported with the dictionary id; an id field of 0 means "none" and decodes.

Not data forms of elevation, so not read: E57 image records and scans without coordinates, PLY vertex elements with list properties (face lists are skipped, a mesh PLY gives its vertices), HGT tiles other than the SRTM sizes in `HgtSource.Sizes`.
