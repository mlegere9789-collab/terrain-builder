# Fix round U (audit QC-7: the plan coverage re-check at master bcd4b95)

The owner asked for a second, independent look at whether everything of the plan, of the full expansion scope and of the owner's own additions is in the product and works for any place on Earth. QC-7 re-ran the coverage table (286 rows) and found one blocker that is the owner's to remove (the package is unsigned: no code-signing certificate exists), three majors and nine minors. This round (fix agent U) closes everything that code can close. Finding ids are QC-7's.

## M-1: a text of one country in a generic error (FIXED)

The error for tiles in different height systems (E202) said "IGN69 and IGN78C ... do not mix mainland and Corsican tiles" to every user. It now names the systems that were found, by code and name (`EPSG:5703 (NAVD88 height)`), the tiles that carry each, and says what to do (one system, convert in the GIS software, or one model per system), in English and in French; it has a text for two systems, one for three or more and one that names none. `Messages.E202(pairs, describe)` builds it; the mosaic, the audit (A-03, A-21) and the point-cloud audit use it. Along the way: all tiles are compared, not each with the first (a first tile with no stated system used to hide a clash between two others), and the mosaic carries the first stated height system. The search the audit asked for found no other generic text that names IGN, RAF, IGN69, Lambert or Corsica outside labelled provider, recogniser and shipped-grid text (the neutrality review lists those); `VerticalDatum.TryConvert` named IGN69/IGN78 as the only systems of a conversion and was rewritten. A new guard (`FixUNeutralityTests`) fails when a generic message of the catalogue names a country or an agency, or when one of the French height words is used in a file that is not labelled for it: the old guard looked for whole words and did not see "IGN69".

## M-2: the 1.0.0 style and surface extras had no test that checks a number (FIXED, one wrong number found)

138 test methods (300 cases with the theory rows) in `tests/Terra.Tests.Unit/FixU`, with expected values derived by hand from analytic surfaces (a tilted plane has a known slope, aspect and hillshade; a paraboloid, a cylinder and a cone have known curvatures; a shell, a plinth and a stepped base have volumes that follow from the dimensions; a cut against a plane is area times difference; a chunked exact build equals the unchunked one by the canonical hash; and so on). They cover slope, aspect, hillshade, curvature (mean, Gaussian, total, principal, profile, plan), vertex colours and ramp stops, texture draping (UV and sampling), water, layer names and layer trees, style presets, contour labels, footprints, break lines, quad mesh, control surface (measured deviation), smoothing (spike, edge, nodata, report), mesh quality, shell, plinth, stepped base, cut and fill, sea level, chunked build, LOD set, NURBS patches, the tile-name parser, the checksum, the audit rules with real GeoTIFF tiles (A-01, A-05, A-14, A-15, A-21, A-23, A-24, T-04, I-06, I-01), the area tools (B-04, B-05, B-07, B-09, B-10), vertical exaggeration, deterministic parallel loops and point-cloud input by class and area. `docs/traceability.json` now names the 44 tests that existed but were not named, and the eight weak entries of QC-7 (B-04, T-04, Z-06, I-08, G-08, T-05, Z-01, S-03) have real tests.

**The wrong number found: the colours of a curvature recolour were swapped.** `VertexColors.Compute` with a curvature mode (the layer recolour and the Rhino recolour command) coloured the bottom of a bowl red and the top of a dome blue, the opposite of the legend and of the curvature maps built by the pipeline (convex red, concave blue). No number of a surface, a volume or an export is affected; the colours of a recoloured curvature model were. Fixed (one sign) with the failing-first test `TheRecolourPath_ThatUsesVertexColours_GivesTheSameSignsAsTheCurvatureMap`; listed in `IntentionalDiffs.md`.

Other things the tests showed, which are not wrong numbers: the smoothing check for a negative strength is unreachable because a strength of 0 or less switches smoothing off before the check (harmless); `Net` of a cut and fill is fill minus cut (a surplus is negative); the plinth, shell and stepped volumes follow the formulas of the tests; a node of the water check is flat only when its neighbours are too, so the first column of a lake that touches land is not counted (400,000 m2, not 500,000, for a 100 m grid); the tile-name parser does not accept `PTS` as a product, so the names of point-cloud tiles of that provider are not parsed (the point-cloud audit does not need it).

## Minor findings

| id | result |
|---|---|
| m-1 | FIXED: `terra audit` writes `terra-audit-<name>.html` to the current folder or where `--out` says (folder or `.html` file) |
| m-2 | FIXED: tiles in different coordinate systems are refused with E1210 in the mosaic and on the Mosaic row of the audit, in the language of the run |
| m-3 | not mine (QC10-02, fixed by round T) |
| m-4 | FIXED: `terra help style` lists the four forms the verb accepts; a missing argument is a usage error |
| m-5 | FIXED: `terra contours` at an interval of 0 or less says E1282 and writes nothing; `--interval`, `--index`, `--start`, `--out` are in the help |
| m-6 | FIXED: the suggested scale has two significant digits (`0.70 percent`) |
| m-7 | FIXED: the summary of `terra datumnotes` names no country |
| m-8 | FIXED: the French plan of a plant request shows French words for light, moisture, soil, layout and goal |
| m-9 | FIXED: every command refuses an option it does not know (E1280, with the usage), no command makes a file or folder named like an option (E1281), `terra materials bake` and `sky` take `--out`, `terra golden --tile-nodes N` no longer makes a folder called `--tile-nodes`; the vocabulary of the options is written from the source by `tools/fixu/gen_cli_vocab.py` and checked by a test |
| m-10 | FIXED: `docs/traceability.json` names the tests that exist (the generator finds them in the sources) and S-03 no longer rests on the estimate tests |

## Not done here

M-3 (four of the five environment services have never answered a real request) needs the network and is the subject of the owner steps EV-1 to EV-18; B-1 (the package is unsigned) needs a certificate. The Rhino layer was not run (compile-only). Findings of rounds S and T are theirs.

## Limits of the option check

The vocabulary is global: a word that is an option of some command is accepted by every command (a misplaced but valid option is ignored by the commands that do not read it); a word that is no option anywhere is refused. A command-line option added to the source needs `python3 tools/fixu/gen_cli_vocab.py` (the guard test says so when it is forgotten).

## How it was verified

* The whole unit suite at the head of the branch (master with fix round S merged): **8,500 tests, 8,499 passed, 0 failed, 1 skipped** (the jsign signing route needs Java, as before). The Golden project 93 of 93, the Property project 28 of 28, the Rhino structure project 10 of 11 (the one that fails is QC10-02: the owner steps are numbered with a gap at CO-79, which round T fixes). `scripts/test-net48.sh` (the libraries built for .NET Framework 4.8, the suite on the .NET 8 host) was run with a filter, not the whole suite: the FixU tests (300 cases), FixM, Global, Ux, FixG, Neutral and FixQ (823 cases) pass; a full run of the suite on the net48 build was not repeated here.
* Failing first: the tests of the round were also run against the source of master bcd4b95 (a clone with only the test files added). The 17 tests that fail there are the ones for M-1 (the E202 and E1210 texts, the tiles that state no system, the neutrality guard) and the recolour sign; the option sweep also fails there, because `terra serve --no-such-option` on that source starts a server and never returns (the run was stopped), which is the bug m-9 describes. The other known-answer tests (slope, hillshade, curvature, shell, plinth ... 134 passed in that run before it was stopped) pass on the old source too: they are tests of numbers that were already right. The command-line behaviours were checked by hand on the old build: `terra golden --tile-nodes 40` made a folder called `--tile-nodes`, `terra materials bake grass-lawn --out dd` made a folder called `--out`, `terra audit` printed `/tmp/terra-audit.html`.
* The Rhino layer is compile-only, as always: no source of `Terra.Rhino`, `Terra.Plugin` or `Terra.UI` was changed; the plug-in builds.

## Commits

`c1a2f85` (E202, E1210, audit `--out`, style, contours, printer, datumnotes, `terra do`, option check, materials, with their tests), `cf9f4eb` (known-answer tests of the style and surface extras, the recolour fix), `a8061b3` (audit rules, area tools, NURBS), `bdf56eb` (exaggeration, parallel loops, point-cloud input), `dd597c5` (traceability, message codes, manual, differences against 1.0.0, this document), `a3a542b` (master with round S merged in), `cd73d8f`, `cd1fe25`, `70e395d`, `30be5fa` (the owner steps of round S in the plan map, terrain under buildings, the neutrality review, the snapshot tests). The head is named in the report of the round.
