# Scalability (plan 10.3, GD8, P3 step 7)

Criterion (10.3): **no stage worse than linear-times-log at ten times the largest expected input.** Largest expected input: the 55.9 million node mosaic of the 14 IGN tiles (plan 3.1, 9.1).
Two scripted runs and two gating tests check it. Everything is deterministic and uses analytic surfaces, so nothing is stored.

## 1. Stages: `terra scale [--sizes 250,500,1000,2000] [--gate]`

`ScalingBench.RunStages` builds an analytic surface at growing sizes and times every stage that touches each node or face: exact grid, solid, topology check, node resampling / verification,
contours, adaptive TIN, independent volume / area / centroid (AC-6, L-10), OBJ write + read + vertex-deviation (export re-verification, X-07), mesh weld + closure check. A stage is fitted as
`time ~ nodes^k` over the sizes where it takes at least 0.05 s; **the gate is k <= 1.25** (n log n between 60 thousand and 4 million nodes has an exponent of about 1.08 locally; 1.25 leaves room for cache and
GC effects). The exit code is 3 with `--gate` when a stage fails. `ScalabilityTests` runs 62,500 to 1,000,000 nodes (and checks that the criterion can fail: n^1.4 and n^2 are reported as SUPER-LINEAR).

Measured on a 4-core VM (idle), seconds:

| stage | 0.06 M nodes | 0.25 M | 1 M | 4 M (8 M faces) | exponent k |
|---|---|---|---|---|---|
| exact grid | 0.06 | 0.06 | 0.22 | 0.96 | 0.71 |
| solid (walls, base) | 0.11 | 0.28 | 1.50 | 8.23 | 1.05 |
| topology check | 0.18 | 0.36 | 2.43 | 12.90 | 1.06 |
| node resampling / verification | 0.07 | 0.25 | 1.21 | 5.35 | 1.04 |
| contours | 0.01 | 0.02 | 0.07 | 0.28 | 1.00 |
| adaptive TIN | 0.47 | 0.71 | 3.12 | (not measured) | 0.68 |
| independent volume, area, centroid | 0.10 | 0.26 | 1.43 | 7.15 | 1.04 |
| OBJ write + read + compare | 0.71 | 1.93 | 8.58 | 34.96 | 0.95 |
| mesh weld + closure check | 0.09 | 0.16 | 0.69 | 3.06 | 0.86 |

Defects found and fixed by this run: `MeshWeld.VolumeAndClosure` and eleven other edge dictionaries hashed `(a << 32 | b)` with the default `long` hash (`a ^ b`), which collides massively on consecutively
numbered vertices (125 s for one export of the 82,398-face E-1027 solid, now 2 s); the weld used a dictionary of coordinate triples (exponent 1.26, 27 s at 8 M faces) and is now an open-addressing table plus a sorted edge-key check (3 s).

## 2. GD8: `terra scale --mosaic 5x5` (100 million nodes) and `--mosaic 12x12` (576 million nodes)

`ScalingBench.RunMosaic` streams a synthetic mosaic of 2,000 x 2,000 node tiles generated on the fly (`AnalyticSource`; no file, no array): the whole-area census in bands of 128 rows, seam statistics, the
diagonal-sensitivity report, the live estimate, and a verified 600 x 600 window build in the middle of the big mosaic compared with the same window in a one-tile mosaic. The census is compared with a direct evaluation of the analytic
surface at every node (count, min, max, mean and a bit checksum of all float values must be equal).

| | 5 x 5 tiles (100 M nodes) | 12 x 12 tiles (576 M nodes = 10.3 x the 55.9 M mosaic) |
|---|---|---|
| nodes (valid / nodata) | 100,000,000 (99,910,000 / 90,000) | 576,000,000 (575,910,000 / 90,000) |
| open | 0.03 s | 0.03 s |
| census of every node | 3.6 s | 19.4 s |
| seam statistics (40 / 264 seams) | 0.0 s | 0.1 s |
| diagonal sensitivity (all cells) | 13.6 s | 96.9 s |
| estimate of the whole area | 2.5 s | 2.3 s |
| 600 x 600 window build + verify (same in a 1-tile mosaic 1.8-1.9 s) | 2.3 s | 2.2 s |
| peak working set | 494 MB | 504 MB |
| census equals the direct evaluation at every node | yes | yes |

Census time grows 5.4x for 5.8x the nodes, sensitivity 7.1x for 5.8x (three passes over the data, one of them refining the median), the window build does not change, and the process never holds more than a band of rows:
memory is flat at about 0.5 GB whatever the size. (The face count and memory the estimator quotes for a 576 M node adaptive mesh are the estimator's prediction for building the whole area, which the budget guard refuses; the streaming stages above never build it.)

What is NOT streamed and is therefore bounded by the budget guard instead (Z-01, 5.4 "guards"): a single mesh of the whole area. Builds of 4 M nodes (8 M faces) take 8 s (solid) to 13 s (topology) and about 1.6 GB.

Re-run: `terra scale --mosaic 5x5` (about 26 s), `terra scale --mosaic 12x12` (about 2 min).
