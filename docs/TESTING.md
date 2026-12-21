# Testing: the suite, the global guards and the .NET Framework run

What runs here, how, and what each guard protects. Rhino never runs in this repository: the Rhino layer (`Terra.Rhino`, `Terra.Plugin`, `Terra.UI`, `Terra.Gh`) is compiled against RhinoCommon 8.0.23304.9001 and its decisions are kept in Rhino-independent helpers that the suite tests. What only Rhino can settle is in `docs/RHINO_VERIFICATION.md`.

## Running

| What | Command |
|---|---|
| The unit suite (net8.0 host, the libraries built for net7.0) | `dotnet test tests/Terra.Tests.Unit -c Release` |
| The same suite against the **net48 builds** of every library | `scripts/test-net48.sh` |
| The offline package, checked | `scripts/package.sh` (then `rm -rf dist`); a release: `scripts/package.sh --release --manifest-url https://... --require-signed` (`docs/SIGNING_SETUP.md`) |
| The differential suite (the recovered 1.0.0 binaries against the rebuilt tree), part of the solution | `dotnet test Terrain.sln` runs it; alone: `dotnet test tests/Terra.Tests.Differential -c Release`; it skips with a message when `recovered_binaries_1.0.0` is absent or `TERRA_SKIP_DIFFERENTIAL=1`; strict mode: `tests/Terra.Tests.Differential/IntentionalDiffs.md`. **When it is red because of a difference you intended, ONE command records it after the rules have read it: `scripts/regen_differential.sh`** (dump, classify, prune, then a second unmodified run that must pass; about 20 minutes; `--check` only runs that second step). Every failure message of the suite names this command. A difference no rule explains is never recorded: the script stops and leaves the line `unclassified`, which the suite does not accept. |
| The performance budgets of plan 10.3 | CI sizes: the tests of `FixN/AcceptanceThresholdTests.cs`; the plan's large sizes: `dotnet run --project tests/Terra.Bench -c Release -- --full` (about ten minutes; exit code 3 when a budget is breached); numbers: `docs/ACCEPTANCE_THRESHOLDS.md` |
| The independent numpy reference | `python3 -I tests/Terra.RefPy/run_reference.py --terra "dotnet src/Terra.Cli/bin/Release/net8.0/terra.dll"`; run by `FixN/RefPyTests.cs` when `python3` with numpy is on the PATH (or `TERRA_PYTHON`), skipped with a message otherwise; `tests/Terra.RefPy/README.md` |
| The signing plumbing, end to end with a throwaway certificate | `TERRA_JSIGN_JAR=/path/jsign-7.1.jar scripts/test-signing.sh` (needs Java, openssl, python3); the same test runs from `FixN/SigningAndReleaseTests.cs` when `TERRA_JSIGN_JAR` is set |
| The shell steps of `.github/workflows/release.yml` in six scenarios (not GitHub itself) | `TERRA_JSIGN_JAR=/path/jsign-7.1.jar scripts/test-workflow.sh` (needs Java, openssl, python3 with PyYAML); the workflow's syntax: `actionlint -shellcheck=$(which shellcheck) .github/workflows/release.yml` (`go install github.com/rhysd/actionlint/cmd/actionlint@v1.7.7`, `pip install shellcheck-py`); the PowerShell parts only for syntax |
| The signature reader on files signed with throwaway keys | `tests/signing/fixtures/` (made by `tests/signing/make_fixtures.sh`), read by `FixW/FixWSigningTests.cs`; the local stand-in for Azure's token and signing services is `tests/signing/fake_azure.py` |
| The plan traceability matrix | `python3 scripts/gen_plan_traceability.py` writes `docs/traceability.json` and `docs/TRACEABILITY.md`; the gate is `FixN/PlanTraceabilityGateTests.cs` |
| Property, metamorphic and mutation-style tests (seeded generator, no extra package) | `dotnet test tests/Terra.Tests.Property -c Release` (about 10 s) |
| The golden datasets GD1 to GD10 with the plan's thresholds (generated, nothing stored) | `dotnet test tests/Terra.Tests.Golden -c Release` (about 1 minute; see its README for each dataset) |
| Structure of the Rhino layer (sources read as text, no Rhino needed) | `dotnet test tests/Terra.Tests.Rhino -c Release` |
| The offline package, checked | `scripts/package.sh` (then `rm -rf dist`) |

`dotnet build Terrain.sln -c Release --disable-build-servers -m:1` builds everything; run one dotnet process at a time.

### The .NET Framework run (`scripts/test-net48.sh`)

Rhino 8 on Windows can load the plug-in on .NET Framework 4.8, so every library is compiled for `net48` as well as `net7.0`. `tests/Terra.Tests.Net48Assemblies` compiles the **same test source files** (linked from `tests/Terra.Tests.Unit`, nothing is copied) into an assembly that references the `net48` output of every library (`SetTargetFramework="TargetFramework=net48"`), and runs them on the .NET 8 host. The script checks, byte for byte, that the libraries in the test folder are the `net48` builds before it runs.

What this proves: the code paths that `#if TERRA_NETFX` selects, the polyfills, the `System.Text.Json` 8.0.5 and `System.Memory` builds the net48 package ships, culture and zlib behaviour of the `net48` binaries, and the whole suite on them. What it cannot prove: behaviour of the real .NET Framework runtime (the host is .NET 8 with the `net48` assemblies loaded on it; `Net48Host.cs` hands the NuGet assembly versions the net48 builds ask for to the framework's own assemblies, which hold the same types). Windows-only APIs are not exercised, as in the net8 run.

## The global guards (`tests/Terra.Tests.Unit/Global`)

They scan **all of `src/`** through a small C# lexer (`SourceTree.cs`: comments, string and character literals, verbatim, interpolated and raw strings are separated from code, so a `//` or a brace inside a string cannot fool a rule). The module guards of each module stay and check that module's details. Every rule is a detector function in `Detectors.cs` with a self-test that feeds it a bad snippet and a good one.

| Guard | Rule |
|---|---|
| CommentSwallow | no statement written inside a `//` comment, none left unfinished in front of one |
| StampKeys | every object added to a Rhino document goes through `RhinoStamp` (or copies the attributes of a stamped object, or goes to a private file) |
| BackgroundWork | work handed to `Task.Run`, `NativeStage`, `*Work.Run`, `RhinoWait`, a thread creates no `Progress<T>`, touches no document, command line, prompt or control (marshalled `InvokeOnUiThread` / `Invoke` bodies run on the UI thread and are allowed); `WorkContext.Step` is the one thread-safe progress channel |
| PluginAssemblyIdentity | one Guid for the assembly and the plug-in, no duplicate Guid, every command sealed, derived from `TerraCommand`, class name = English name = `Terrain...`, unique |
| UiLayout | every dialog resizes, scrolls, has a way out (Esc or an Exit/Close button), is sized by `WindowPlacement` and uses no fixed size above 910 x 512 (1366 x 768 at 150 %); the one compact card is named in the test |
| ModelUnitScale | `RhinoMath.UnitScale` only in `RhinoUnits` |
| OptionLabel | command options are `Ui.Opt(name)` / `LocalizeStringPair`: letters-and-digits names, localised labels |
| AcceptNothing | every prompt accepts Enter (`AcceptNothing(true)` or a condition) |
| NoEnglishLiteral | no English sentence in a prompt, command-line line, control text or message box of the Rhino layer: `Loc.T` / `Loc.F` with an English and a French string |
| CultureInvariant | every regular expression `RegexOptions.CultureInvariant`; no number, date or case change with the computer's culture (formats, parses, `Convert`, `string.Format`, interpolated holes with a format, `ToLower()`) |
| NoPlace | no country, city or national system named in code, except the labelled files of `PlaceAllowLists.cs` (examples and test matrices, synthetic generators, the unchanged French 1.0.0 data tools, coordinate-system and datum registries, provider records); an entry that is no longer needed fails too |
| Localisation | English and French string tables have the same keys and placeholders, no sentence left in English, every `Loc.T("key")` of the code exists in both, every settings catalog entry has label, tip and keywords in both languages, paths unique across catalogs |
| Manual | every command has a row or heading in the English and in the French manual (module chapters included); both manuals have the same chapters |
| RhinoVerification | every command appears in a numbered step of `docs/RHINO_VERIFICATION.md` (or of the recovered 1.0.0 document) |
| Notices | `docs/PROVIDER-NOTICES.md` (generated by `scripts/gen_provider_notices.py`) has a row, with the licence and the credit of the record, for every provider of both registries; every bundled data file is recorded in the provenance documents |
| RhiPackage / YakManifest | the manifest, the build script and `Directory.Build.props` agree on the version; a package built from a layout passes the checker and is deterministic; a layout without a runtime folder is refused |
| MessageCodeAudit | see below |
| TraceabilityGate | `docs/traceability_expansion.json` has one array `rows`; ids are unique; every named test exists; **every Fact and Theory of the suite is named by a row** |

### Message codes (`MessageCodeAuditTests`, `docs/MESSAGE_CODES.md`)

The document holds the final allocation table (a range per project), the table of shared codes and the generated list of the 1.0.0 base codes. The audit fails on: a code defined (built from a literal) outside the range of its project; a code defined by two projects that is not in the shared table; overlapping ranges; a code used in `src/` but not documented, or documented but used nowhere; a code without its four catalog texts (`msg.CODE.en/.fixen/.text/.fix`) in both languages; a legacy row that disagrees with the catalog. `scripts/gen_message_codes_doc.py` rewrites the legacy section.

### The test projects and what each one is for

| Project | Plan section | What it holds |
|---|---|---|
| `Terra.Tests.Unit` | 10.5a | Unit tests of everything, including `FixM/` (fix round M): known-answer tests of the 1.0.0 core on analytic surfaces (plane, paraboloid, sinusoid, saddle, cone, steps) whose expected numbers are derived in the test, the fault-injection and AC-1..AC-10 mutation tests of the verifier, the reader-hardening regressions and the documented 1.0.0 results of the tutorial sample (labelled as the original 1.0.0 sample, not a default place). It also runs against the net48 builds. |
| `Terra.Tests.Property` | 10.5b | Properties checked for many seeded random cases (translation, scale, rotation and diagonal-rule invariance, order independence, split-and-merge identity, resampling idempotence, export round trips, a damaged vertex is always refused, monotone error bound). A failure names the seed; the same seed redraws the same case. |
| `Terra.Tests.Golden` | 10.4 | The ten golden datasets, generated by `GoldenKit` (GD1: only what the repository holds, and it says so; GD2 analytic; GD3 cliffs; GD4 nodata; GD5 and GD6 mosaic traps; GD7 hostile files; GD8 a hundred-million-node procedural mosaic; GD9 raster-type twins; GD10 overlap and gap) with the thresholds of plan 10.3. |
| `Terra.Tests.Rhino` | 5.2b, 10.5e | Structure tests of the Rhino layer that need no Rhino. Tests inside Rhino cannot run here: `docs/RHINO_TESTS.md` says why and what stands in for them. |
| `Terra.Tests.Differential` | 10.5c | The rebuilt libraries against the recovered 1.0.0 binaries (not in `Terrain.sln`; see its `IntentionalDiffs.md`). |

The traceability gate (`Global/TraceabilityGateTests`) reads the sources of the property, golden and Rhino projects too: every test of every project needs a row in `docs/traceability_expansion.json`.

### Defects of the 1.0.0 core that these tests found (fix round M)

Each was found by a test that failed first, was fixed minimally, and keeps that test as its regression (`docs/traceability_expansion.json`, rows FFIXM-26 and FFIXM-27; mutation sanity: 14 deliberate one-token breaks of the code under test (a flipped comparison, a swapped branch, a changed constant ...) were each caught by at least one new test):

| Defect | Where | What happened | Now |
|---|---|---|---|
| Verifier crash on a non-finite coordinate | `Terra.Verify/TriangleIndex` | a vertex with NaN or infinite x or y made `Verifier.Verify` throw `OverflowException` instead of reporting AC-5 as failed (the verifier already counts non-finite coordinates for that report) | such a triangle covers no node; AC-5 FAILs and names the count |
| FBX reader: unbounded allocation | `Terra.IO/FbxFormat` | one damaged array count allocated up to 4.4 GB for a 7 KB file; one damaged property count looped billions of times logging an error each | sizes are checked against the data before allocating; an unreadable property list stops the node |
| FBX reader: stack overflow | `Terra.IO/FbxFormat` | 100,000 nested empty nodes ended the process (a stack overflow cannot be caught: it would end Rhino) | nesting deeper than 64 levels is an error |
| 3MF, E57 and WMS-capabilities parsers: hang | `Terra.IO/ThreeMfFormat`, `E57PointCloud`, `Terra.IO.Download/WmsCapabilities` | 100,000 nested XML elements: no result within 20 s | a linear pre-pass refuses XML nested deeper than 64 levels (a clean refusal; the WMS parser says the answer is not XML) |
| STEP reader: stack overflow | `Terra.IO/StepFormat` | 200,000 nested parentheses in one entity ended the process | lists nested deeper than 64 levels are a parse error of that entity |
| Fuzz targets that never reached the parser | `Terra.Pipeline/FuzzTargets` | the footprint, area and shapefile readers were fuzzed with no model coordinate system, so every valid seed was refused at its first position (E201) and nothing deeper was exercised | the targets pass a neutral metre grid (`FuzzTargets.FuzzModelCrs`) |

### Findings of fix round M that were left as they are, and fixed in fix round Q

* A tile that leaves a **one-node gap** between two data tiles was not named by audit A-08 or A-10. Now A-08 names every strip of missing nodes between two tiles of the same step that is narrower than a tile ("Gap between tiles A | B: 1 node(s) (0.5 m) missing between the two tiles, east-west, along 101 nodes", message W1212) and A-10 says "no adjacent tiles; 1 pair(s) of tiles are cut apart by a gap of a few nodes (see A-08)"; the build still refuses a solid over such a gap (E401) and a surface build keeps the void and counts it (AC-4). `tests/Terra.Tests.Golden/FixQAuditTests.cs`, `Gd9Gd10Tests`.
* Audit **A-10 with fewer than 2,000 sample pairs** along a seam printed the figures and did not judge them: a 3 m jump over 101 pairs was shown (3.06 m against 0.06 m) and not flagged. Now every pair is used and the ratio limits (0.8 to 1.25 for 2,000 pairs or more) are widened by the square root of 2,000 divided by the number of pairs, so a short seam is judged as strictly as a long one (0.11 to 2.1 for 101 pairs); a seam of fewer than 4 pairs is not judged, and a flat interior with a step at the seam is an infinite ratio. The 3 m jump is flagged at 101, 40 and 12 pairs, the same tiles without it are not, and AC-3 fails on a flagged seam.
* Tiles in **different coordinate systems** were refused with code E201, whose text is the one for a file with no system. Now E1210: "The tiles use different coordinate systems: EPSG:A and EPSG:B; reproject them to one system." (three or more are listed), with the fix "Reproject the tiles to one coordinate system (for example the UTM zone of the place) before adding them, or build each coordinate system in its own model", in English and French.

### When you add a test or a command

* a new test: run `python3 scripts/gen_traceability_foundation.py` for the foundation tests, or add a row to `docs/traceability_expansion.json` naming it (the gate fails otherwise);
* a test that captures `Console.Out` (to read what the tool prints) takes `lock (Terra.Tests.FixM.ConsoleGate.Lock)` around the swap: xunit runs classes in parallel and, in the .NET Framework run, the child process's text is written to the same `Console.Out`; before this one lock each helper had its own, and two tests read another test's output;
* a new provider: `python3 scripts/gen_provider_notices.py`;
* a new message code: take it from the range of your project, add its four catalog texts and a row in `docs/MESSAGE_CODES.md`;
* a new command: a row in the manual table (both languages) and a numbered step in `docs/RHINO_VERIFICATION.md`.

## The reproducible build (`scripts/repro-check.sh`)

The package is built by `scripts/package.sh` inside a `git clone`; a person who unpacks a source archive builds in a directory that has no `.git`. For the same commit both must give the same bytes, and the same bytes wherever the folder is. `scripts/repro-check.sh` builds `Terra.Core` (net7.0 and net48) in a git clone and in an extracted source archive (`git archive`) in two differently named, differently deep folders and compares the SHA-256 of the assemblies; it also looks for the build folders in the assemblies and in the `.pdb` files. `--project`, `--tfm` and `--dll` check another library (for example the plug-in: `--project src/Terra.Plugin/Terra.Plugin.csproj --tfm "net7.0 net48" --dll TerrainBuilder.dll`); `--worktree` compares two copies of the working tree, committed or not, without `.git`.

What made the two differ before (QC-6 m-5): in a git working tree the .NET 8 SDK embeds the untracked generated sources (`AssemblyInfo.cs`, the target-framework attribute file) and a source-link record in the `.pdb`, and the PDB id, the PE time stamp and the MVID of the assembly follow from them. `Directory.Build.props` now sets `EmbedUntrackedSources`, `EnableSourceLink`, `EnableSourceControlManagerQueries` and `PublishRepositoryUrl` to false, so nothing of git reaches the bytes; `ReproducibleBuildTests` pins those settings and the shape of the script, and the script itself is the proof. A source archive and a clone of one commit give the same `Terra.Core.dll` and the same `TerrainBuilder.dll`; the package files (zip, `.yak`, `.rhi`) differ between commits only through the sources, never through the way the folder was made.

## Tests that cannot share the processor or the language

Test classes run in parallel. A test that switches the interface language (`Localization.French`) belongs to `[Collection("Localization")]`; a test that sets the render estimator's calibration or compares a calculated time with a measured one belongs to `[Collection(TimingCollection.Name)]` (`RenderTimingTests`). Both collections run alone after the parallel ones. Process-wide caches have an injectable store (`MaterialBank.BakeStore`), so a test that counts cache entries gets its own.
