# Mutation pass 2: the code added since 1.0.0 (27ff408)

Second mutation campaign, on the code of the headless gap rounds (F-04, L-04, Q-07, DG-01/03, credit/provenance, X-07, T-07, I-13, Z-01, S-02, V-05, IGN client and imagery, the new input readers and decoders, the new option ranges).
Method as in the first campaign (section "Mutation testing" of `AUDIT_AND_QC_LOG.md`): every mutant is one change (a flipped comparison, an off-by-one bound, a dropped term, swapped axes, a removed check, a widened tolerance, an ignored option) compiled into a build behind the environment switch `TERRA_MUT=<id>` (`Terra.Core.Mut.On(id)`, a file that is not part of the product), mutants whose source spans do not overlap share a build (5 builds), and each mutant is run against the tests that should catch it (a narrow per-area filter, stage 1). Survivors were classified; every real gap got a new test (`tests/Terra.Tests.Unit/Mutation2*.cs`, category `Mutation`) that passes on the original and fails on the mutant (stages 3 to 5). The 15 survivors of that round were closed in a follow-up (section "The 15 survivors, closed" below). The full suite per mutant is too slow (14 min), so "killed by existing tests" means the narrow filter only. Tooling and the per-mutant results: `<work-folder>/mut2_tools` (`m2_*.py` the 376 mutants, `results.jsonl`, `final_classification.json`).

## Result

376 single-point mutants (25 areas below); 192 killed by the existing tests, 154 more by the 140 new test cases, 17 equivalent, 13 redundant defences, **0 gaps still open**.

| area | mutants | killed by existing tests | gap, now killed by a new test | equivalent | redundant defence | gap still open |
|---|---|---|---|---|---|---|
| F-04 re-detail (stage, delta, options validation, LocalRedetail) | 82 | 39 | 37 | 5 | 1 | 0 |
| L-04 normal-offset shell (field, smoothing, printed thickness, independent shell volume) | 79 | 44 | 25 | 7 | 3 | 0 |
| Z-01 parallel blocks (topology, solid, exact grid, Par) | 19 | 10 | 5 | 3 | 1 | 0 |
| Q-07 rebuild check (AC-8 second build) | 8 | 3 | 5 | 0 | 0 | 0 |
| DG-01 contour source selection | 6 | 3 | 3 | 0 | 0 | 0 |
| DG-03 sections and profile export | 11 | 7 | 3 | 1 | 0 | 0 |
| credit / provenance (Credit, DerivedOutput) | 9 | 2 | 7 | 0 | 0 | 0 |
| ReimportVerifier | 10 | 3 | 5 | 0 | 2 | 0 |
| Estimates.Quick / rebuild surcharge | 6 | 5 | 1 | 0 | 0 | 0 |
| MosaicExport (T-07) | 9 | 5 | 4 | 0 | 0 | 0 |
| I-13 duplicate detection | 8 | 5 | 3 | 0 | 0 | 0 |
| S-02 sensitivity table | 7 | 4 | 3 | 0 | 0 | 0 |
| IGN tile index client + throttle | 10 | 3 | 7 | 0 | 0 | 0 |
| IGN imagery client + ImageryStage | 14 | 9 | 5 | 0 | 0 | 0 |
| LercDecoder | 13 | 6 | 7 | 0 | 0 | 0 |
| ZstdDecoder | 6 | 1 | 5 | 0 | 0 | 0 |
| ElevationJpeg (incl. lossless) | 8 | 6 | 2 | 0 | 0 | 0 |
| AffineSource | 7 | 3 | 4 | 0 | 0 | 0 |
| UtmDatum | 7 | 1 | 6 | 0 | 0 | 0 |
| HGT / Surfer / ENVI-EHdr readers | 9 | 4 | 5 | 0 | 0 | 0 |
| E57 / PLY / PCD / text point readers | 11 | 2 | 2 | 1 | 6 | 0 |
| CutVertexLimit (AC-1 tolerance) | 8 | 7 | 1 | 0 | 0 | 0 |
| JobValidator / OptionRanges (new options) | 10 | 4 | 6 | 0 | 0 | 0 |
| TutorialData resolver | 5 | 3 | 2 | 0 | 0 | 0 |
| ComponentSettings | 6 | 5 | 1 | 0 | 0 | 0 |
| RhinoStamp keys (StampKeys, UserDrawnKinds) | 8 | 8 | 0 | 0 | 0 | 0 |
| **total** | **376** | **192** | **154** | **17** | **13** | **0** |

Score of the existing suite on these mutants (narrow filters): 192 / 376 = 51 %. With the new tests all 346 killable mutants (376 less 17 equivalents and 13 redundant defences) are killed: **100 %**, with no gap left open. Caveat as before: a survivor of the narrow filter may be caught by another existing class (no per-mutant full runs), and 376 is above the 250 to 350 planned because the list of areas is long.

## What the new tests cover (140 cases in 10 files)

* `Mutation2RedetailTests`: each ignored field of the re-detail delta alone, ordinal order of the first difference, trimmed region names, the face budget for a region, a fine e of 0 (every node), non-finite fine e, the seam / face limit / zone bookkeeping of `LocalRedetail` (zone nodes are exactly the non-vertex nodes of the fine-e band, achieved error is the max, successive patches keep their zones, non-dyadic grids), every kind of broken region (E192 wording), order of overlapping regions, `RedetailRegion.From`.
* `Mutation2ShellTests`, `Mutation2ShellVerifyTests`, `Mutation2ShellPipelineTests`: the offset directions against an independent implementation (area-weighted normals, Jacobi smoothing, fold test) over thicknesses that need 0, 2, 8, 32, 128 and 512 passes, the maximum angle, the exaggeration fallback, welding by height, the up-direction of an unused vertex, bottom vertices and base elevation, offsets 100 nm too long or short, 50 nm sideways, folded exact offsets, split-block seams, the 0.1 to 500 m gate of the printed thickness, W391, sorted-key topology (smallest key duplicated, edge counts, a closed fan around vertex 0).
* `Mutation2PipelineTests`: when the AC-8 second build is wanted, its failure path, duplicate tiles by content with failed loads in the list, section names / file set / exaggeration / credit, `Credit` helpers, DXF and SVG polyline counters, the sidecar of a derived file.
* `Mutation2OutputTests`: re-import measuring (E403, file units, volume with a stated slack, vertex deviation in the verdict, slack in source metres), mosaic tile unions / area priority / warning policy, the DG-01 memory guard (half the budget at 220 bytes a face).
* `Mutation2IgnTests`: tile-index paging (stated total, short and full pages, pages the server shortens), sliver filter, retried statuses, http upgrade of the service host only, extent from the tile name, FILENAME; imagery: blank test, assembly limit, service size limit (smaller side), cache entries stored for another address, the buffer of the imagery area.
* `Mutation2ReaderTests`: the UTM datum table, geographic datum names, HGT sizes / plausibility / void / hemisphere, Surfer 7 rows and columns, the ENVI size guard, text and PCD clamping and northing-first detection, constant LERC2 blobs of every micro-block size, `Unwrap` growth and cap, zstd skippable frames, affine pixel sides / grid start / non-finite transforms.
* `Mutation2GapTests` (17 cases, fixtures in `tests/Terra.Tests.Unit/fixtures/codec_gaps`, regenerated by `make_fixtures.py` there): see the next section.
* `Mutation2MiscTests`: rebuild surcharge fractions and limit, the diagonal table (band size, area mask, non-square cells), the ranges of all new options, validator rules, tutorial search and the embedded-copy folder, `CutVertexLimit`, component prefixes.

## Survivors that remain

Equivalent (no observable change): 9 (stable `OrderBy` makes the index tie-break redundant), 26 (a setting absent in one job JSON and null in the other cannot happen with one serializer), 39 and 40 (a seam edge's last node is the first node of the next edge of a closed loop; a gcd of two zeros never occurs), 48 (the first patch column is on the seam, never in the zone), 101 and 167 (a bottom triangle of exactly zero area), 119 (a repeated directed edge never comes out of the surface builders), 124 and 126 (edge counting and open-edge counting are symmetric in direction), 138 (print scale 1 equals the fallback 1), 153 and 154 (the layout checks cannot be reached with a terrain count of 0 or beyond the faces: the case is not selected), 168 and 175 (the lateral diagonal rule is consistent for both neighbours; the head vertex of a boundary edge is the tail of the next), 196 (replacing '_' by '_'), 337 ("Infinity" parses on every runtime).

Redundant defence (a second, independent check fails the same input): 43 (internal assertion after the greedy insertion), 105 (the outer loop polls cancellation), 127 (the zero cross product also counts the degenerate face), 139 (an infinite print scale is refused by the validator), 157 (the exact-direction check catches a perpendicular offset), 233 and 234 (a missing vertex or a non-finite vertex fails the vertex deviation as well), 329, 331, 333 and 334 (guards that only refuse earlier a file whose reading fails later anyway), 332 and 339 (class and intensity are clamped once more for every reader in `ScannedPointCloud`).

## The 15 survivors, closed

Every one of the 15 was compiled into a build (`TERRA_MUT=<id>` as above) and run against `Mutation2GapTests`: the new case fails on the mutant and passes on the original (the other 16 cases pass on every mutant but their own). Nothing was reclassified as equivalent; the two that were called "measure-zero" were constructible. The encoded fixtures are written by independent libraries (libLerc 4.0 through `lerc`, libzstd through `zstandard`, liblj92 through `imagecodecs`, `numpy`); where no encoder writes the form (a mutant needs a stream a hostile or exotic writer could produce) the file is patched or hand-made, its checksum is recomputed by the generator, and the independent library is asked as well: it decodes every file that must decode, and refuses the ones that must be refused unless noted below.

| id | mutant | what kills it |
|---|---|---|
| 289 | LERC float predictor 3 accepted | `lerc_f32_lossless_predictor3.lerc2`: a libLerc lossless float blob with the predictor byte set to 3 and the Fletcher-32 recomputed; libLerc itself refuses it (error 1), the decoder must throw "unknown float predictor" (the mutant read it as the row predictor and returned numbers) |
| 290 | duplicate byte plane accepted | `lerc_f32_lossless_duplicate_plane.lerc2`: two planes with one index (libLerc does not check this and returns data; the decoder refuses it, the mutant does not) |
| 291 | bit-stuffer count size class 0 | `lerc_f32_lossy_count4.lerc2`: a libLerc blob whose tile count is rewritten into the four-byte class (header bits 6-7 = 0, a legal form no encoder writes for 64 elements); libLerc decodes it to the same values as the original, the mutant (3 count bytes) misreads the tile |
| 293 | zstd match length code 52 refused | `zstd_match_length_code52.zst`: libzstd compresses 140,000 bytes of "ab" repeated into one match of 131,070 bytes |
| 294 | zstd offset code 31 refused | `zstd_offset_code31.zst`, hand-made (RLE tables, one sequence, 31 offset bits; libzstd refuses it too) and its legal twin `zstd_offset_code2.zst` (decoded by libzstd to "abcdcdc"). No output buffer can hold an offset of 2^31, so the code-31 frame is always an error: the mutant refuses it at the code ("sequence code out of range"), the original reads the code and fails at the distance ("match offset before the start"). The only observable difference is that message, which the test asserts |
| 295 | Huffman depth 12 accepted | `zstd_huffman_depth11.zst` (weights 11 to 1, libzstd decodes it) must decode; `zstd_huffman_depth12.zst` (weights 12 to 1) must be refused ("Huffman depth over 11", the RFC 8878 limit). libzstd's own decoder tolerates 12 and decodes the file; the product keeps the stricter RFC rule (no compressor writes depth 12: libzstd compresses with at most 11) and the test pins it |
| 297 | empty fourth literal stream accepted | `zstd_four_streams_empty_fourth.zst` (jump table that leaves no byte for stream 4; libzstd refuses it) next to its legal twin `zstd_four_streams.zst`. The mutant fails later ("bitstream has no end marker"), so the test asserts the message "stream sizes overrun" |
| 302 | lossless JPEG difference category 16 | `ljpeg_16bit_category16.jpg` (liblj92): 16-bit rows 0, 32768, 0, 32768 ... with the first sample 0 (predicted 32768): differences of 32768 modulo 65536 are coded as category 16 (the Huffman table of the file holds symbol 16) |
| 304 | lossless frame-fill limit 1 sample per byte | `ljpeg_16bit_constant_270x300.jpg` (liblj92, 10,177 bytes for 81,000 samples = 1 bit per sample): between the limits of 1 and of 8 samples per byte |
| 311 | affine stencil corner checked with weight 0 | `manifest.json` "affine": two sheared rasters (X = u + v/2, and Y = u/2 + v) with nodata nodes at the lower right corner of cells whose target nodes lie exactly on a source row or column; the expected grid and values come from an independent numpy re-implementation of the rule (a zero-weight corner is not part of the stencil) |
| 131, 132 | volume sums without compensation | `Topology.SignedVolume` of 344,064 faces: one face of 9 x 2^56 (ulp 128) first, 16,383 faces of 1/8 in its block and 20 blocks of faces of 1/512 (block sum 32, under half an ulp), vertices symmetric about the origin so the centroid is exactly 0. Exact value T + 2688. The plain sum gives T; the compensated block sum with a plain combination (131) is 640 short, a plain block sum with the compensated combination (132) is 2048 short; the original is exact. Runs with 1 and with 4 threads. (The earlier note that this needed more than a million faces and extended precision was too pessimistic: a handful of face values with a huge dynamic range and exact binary terms is enough, and the oracle is exact integer arithmetic) |
| 180 | second build keeps the job's thread limit | a test seam: `RebuildCheckStage.SecondBuildProbe` (internal, `InternalsVisibleTo` for the test assembly added to `Terra.Pipeline`; null in a product run, called once with the second build's job and the degree in force right before it starts). The test asserts that the job carries the new thread count and the ambient scope uses it (first build with 3 threads: second with 1; first with 1: second with max(2, cores)), and the text of AC-8 |
| 123 | one open edge tolerated | `Topology.Check` of a soup with exactly one directed edge without its opposite: two sheets over the edge 0-1 (0->1 and 1->0 twice each), 0->2 / 2->0 and 0->3 / 3->0 matched, and 2->3 alone. The repeated edges balance the in/out count of every vertex, which is why the earlier argument ("an open edge always comes in a boundary loop") did not exclude it; found by exhaustive search over the soups of 4 vertices (24 with 5 faces). Not closed, not oriented |
| 158 | smoothed: horizontal offset accepted | a smoothed shell whose bottom copy of one vertex is moved to exactly its top vertex's height, a thickness away to the side (dz = 0): AC-6 must name it "on the wrong side" (the real shell passes the same check) |

No product defect was found by these 15. Two observations on the independent libraries: libLerc does not detect a repeated byte-plane index (the product refuses it, which is stricter), and libzstd accepts a Huffman depth of 12 where RFC 8878 allows 11 (the product follows the RFC).

## Product defect found

One, minor: `Aoi.Polygon(xy)` threw `IndexOutOfRangeException` for an array with an odd number of values (a stray last number), where every caller expects the validators to refuse the shape with E192. Found by the test of "odd polygon array accepted" (mutant 76); fixed in `src/Terra.Core/Options.cs` (the bounds loop stops at the last complete pair) with a regression test (`APolygonMadeFromAnOddNumberOfCoordinatesIsRefusedByTheValidatorInsteadOfCrashing`). No importer produces such an array, so no shipped path was affected; the CLI parsers already check the count.

No mutant, including the 15 closed later, revealed a wrong result of the shell, re-detail, rebuild-check, mosaic, section, credit or reader code: the independent re-implementations written for the new tests (offset directions, diagonal table, mosaic windows, datum codes) agree with the product.
