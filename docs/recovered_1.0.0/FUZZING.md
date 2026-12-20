# Fuzzing the readers (Z-08, plan 10.5)

Every reader listed below (40 targets: the first 27 and the 13 LiDAR / DEM input readers added later) is fed thousands of deterministic mutations of valid files. A reader passes when each mutated file is either read or refused with a `TerraException`
(plain-language message), within 20 s, and without allocating more than `96 MB + 4 KB per input byte` on the reading thread. Anything else is a defect: a raw exception
(IndexOutOfRange, Format, InvalidData, Argument, XML, JSON ...), a hang, an out-of-memory, unbounded allocation, or a crash of the process.

## How

* `Terra.Pipeline.Fuzzer` (library): SplitMix64 PRNG (same seed, same files on every platform); mutations = bit flip, byte set, run of 0x00/0xFF, little- and big-endian integer replaced by
  0 / 1 / 2 / 3 / 0x7F / 0x80 / 0xFF / 0x100 / 0x7FFF / 0x8000 / 0xFFFF / 0x10000 / 0x7FFFFFFF / 0x80000000 / 0xFFFFFFFF / ..., delete range, insert bytes, duplicate block, swap blocks, truncate, append garbage;
  half of the point mutations land in the first 512 bytes, where sizes and counts live. A worker thread does the read, so a hang is detected and the campaign abandons the thread.
* `Terra.Pipeline.FuzzTargets`: 40 readers. The first 27: LAS, LAZ, COPC, JPEG, PNG, BMP, GIF, TIFF (photo), JPEG 2000, GeoTIFF, ESRI ASCII grid, XYZ, shapefile (AOI and footprints), GeoJSON, break-line CSV/WKT/GeoJSON,
  STEP, IGES, 3MF, FBX (binary and ASCII), OBJ, PLY (ASCII and binary), STL (ASCII and binary), DXF, DXF with ACIS solid, `.terrajob`, sidecar JSON. The 13 added with the LiDAR / DEM input formats (docs/LIDAR_TYPES.md): `ply-points` (PLY point cloud, ASCII and both binary byte orders), `pcd` (ASCII, binary, binary_compressed), `e57`, `text-points` (delimited text), `surfer` (DSAA, DSBB, DSRB), `hgt`, `erdas-img` (HFA, plain and run-length compressed), `hdr-raster` (the ENVI / Esri BIL header, with a valid data file beside it), and the decoders reached through TIFF: `lerc-tiff`, `zstd-tiff`, `jpeg-tiff` (baseline, 12-bit and old-style JPEG), plus the raw decoders `lerc-blob` (one LERC2 blob) and `zstd-frame` (one Zstandard frame). Seeds: the fixtures of `tools/LidarPy` and small files written by `FuzzSeeds`.
* `terra fuzz <reader|all|list> --seeds <dir> [--iterations 2000] [--seed N] [--save dir] [--timeout-seconds 20]` runs a campaign in its own process (set `DOTNET_GCHeapHardLimit` to cap memory);
  exit code 3 on failures; failing inputs are saved with the iteration number.
* `FuzzTests` (xUnit) spawns that process per reader with a 1.5 GB heap cap (so a stack overflow or runaway memory fails one test instead of the run), 2,000 mutated files per reader by default
  (`TERRA_FUZZ_ITER`, `TERRA_FUZZ_SEED` for longer campaigns). The seeds are the committed fixtures and files written by our own writers (`FuzzSeeds`); a second test checks that every unmutated seed is accepted
  and that the fuzzer itself reports raw exceptions, hangs, unbounded allocation and refused seeds.

## Defects found and fixed

| reader | defect | fix |
|---|---|---|
| sidecar JSON, 3MF, DXF, PLY, break lines, job file, STEP/IGES/FBX/OBJ/STL boundaries, XYZ, ESRI ASCII grid, GeoTIFF header and window reads, point cloud open / census / read | raw `JsonException`, `InvalidDataException`, `XmlException`, `FormatException`, `ArgumentException`, `OverflowException` ... escaped from deep inside the parsers (e.g. 264 of 300 mutated sidecars, 275 of 300 3MF) | `ReaderGuard` (Terra.Core) at the boundary of every reader: any non-environmental exception becomes `TerraException` E104 "This file could not be read as X: it is damaged or not valid." (English and French in the catalogue). Callers that skipped a damaged sidecar still do |
| BMP | palette entry count and header size taken from the file (286 MB for a 102-byte file); RLE size, pixel data beyond the file | palette <= 2^bits entries, header <= 256 bytes, RLE canvas <= 128 pixels per byte, pixel data must fit in the file |
| PNG | chunk length taken from the file (up to 2 GB for a 227-byte file); header size beyond what deflate can produce | chunk must fit in the file; raw size <= 1,100 x file length |
| GIF | canvas of 65,535 x 65,535 for a 401-byte file (540 MB) | canvas and frame <= 2,800 pixels per byte (LZW maximum) |
| JPEG | frame size 65,535 x 65,535 for a 997-byte file (1.3 GB) | <= 1,000 pixels per byte (a block costs at least 2 bits) |
| TIFF photo | tag value, strip and tile sizes from the file (up to 976 MB for 4.7 KB); width 4,259,888 | tag value must lie in the file; pixel bytes <= file length (uncompressed) or 3,000 x length (codecs); JPEG-in-TIFF 1,000 pixels per byte |
| JPEG 2000 | image size / tile count from SIZ (1.3 GB, two hangs of more than 10 s for ~800-byte files) | <= 65,535 tiles, <= 2,048 pixels per byte |
| GeoTIFF | directory entry count from BigTIFF (overflow); chunk size claims (289 MB for 10.9 KB) | directory must fit in the file; chunk pixels <= 3,000 x compressed bytes; chunk must lie in the file |
| LAZ / COPC | EVLR length (unsigned 64-bit) read as a negative `long` slipped through the bounds test and allocated 1.2 GB; block point count taken from the COPC hierarchy | sign and range check before every allocation (`Rd`), block points <= 16 M and <= 20,000 per compressed byte |
| contours | the contour extractor never polled for cancellation (found by the Z-03 pre-cancelled-token test) | polls per 65,536 triangles and per level |

Final campaign of the first 27 readers (4,000 mutated files each, seeds 1, 2, 3, 777 and the default): no failure.

## Defects found in the LiDAR / DEM readers and fixed (campaign: 13 readers x 20,000 to 30,000 mutated files, seeds 1, 2, 3, 777 and the default)

| reader | defect | fix | regression test |
|---|---|---|---|
| Surfer (DSAA) | a garbled number escaped as a raw `FormatException` (558 of 2,000 mutated files); the guard at the top of the constructor was empty. A header that declared up to 100 million nodes allocated 400 MB for a 40-byte file | the whole constructor is inside the reader boundary (E104); a grid that declares more nodes than the file could hold (two bytes per value) is refused (E102) before the array is allocated | `FuzzRegressionTests` (garbled number, 81-million-node claim) |
| Erdas IMG (HFA) | an entry without data (or a string field at the very end of its entry) escaped as a raw `ArgumentOutOfRangeException`; an entry could claim up to 64 MB of data in a 10 KB file (allocated before the read failed); block sizes of any size (a 30,000 x 30,000 block is 3.6 GB) were allocated per block read | string fields are bounds-checked; entry data must lie inside the file before the buffer is allocated; blocks are limited to 65,536 pixels per side and 8 MB; the constructor and `Read` are inside the reader boundary | `FuzzRegressionTests` (entry without data, entry beyond the file, enormous blocks) |
| JPEG in TIFF (compression 7 and 6) | the frame size from the JPEG header was trusted up to 2^29 samples: a 1.5 KB file allocated 1 GB | a frame must be fillable by its own data (at least 2 bits per 64 samples for baseline, 1 bit per sample for lossless) before its planes are allocated | `FuzzRegressionTests` (17-byte stream claiming 400 million samples; the four real JPEG TIFF fixtures still read) |
| E57 | the XML length from the file header (up to 256 MB) was allocated before it was compared with the file (128 MB for a 34 KB file) | the XML must not be longer than the file | `FuzzRegressionTests` (200 MB of XML claimed by a 34 KB file) |

No defect was found in PLY point clouds, PCD, delimited text points, SRTM HGT, ENVI / BIL headers, or the LERC and Zstandard decoders (through TIFF and raw) in these campaigns; "no defect found" is not a proof, and the fuzzer's limits apply: one mutated file at a time (the data file beside an ENVI / BIL header and the `.ige` spill file of an Erdas image are not mutated), 20 s per file.
