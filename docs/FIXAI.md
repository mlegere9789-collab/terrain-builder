# Fix round AI: the differential suite stall and crash (recorded by the coordinator)

Evidence: the verification folder of the coordinator (full1.log, full2.log, regen*.log, stacks.txt; the hang dump stall.dmp is not kept in the repository).

| Symptom (master, before) | Cause (evidence) | Fix | Where |
|---|---|---|---|
| Host idle at 0 % CPU for 33 min inside E2E `export-all-formats` | Hang dump: the test thread waits in `Task.Result` of `StreamReader.ReadToEndAsync` in `Cli.Run`; both CLI runs had finished writing all their files; no child process left; threadpool not starved. A lost end-of-file in the async pipe read. | `Cli.Run` waits at most 60 s for the end of both streams and then reports a visible failure instead of hanging | tests/Terra.Tests.Differential/Cli.cs (harness, not shipped code) |
| `Test host process crashed` / `DirectoryNotFoundException` for the working folder | `HarnessDeterminism` and `DiffFuzz` both change the process-wide current directory and ran in parallel; one deleted the folder the other was in | One xUnit collection for `DiffFuzz`, `HarnessDeterminism` and `E2E` (serial) | DiffFuzz.cs, HarnessDeterminism.cs, E2E.cs |
| `Handle is already used by another Socket` in E2E (seen once while E2E ran in parallel with the fuzz families) | A file descriptor reused while another reader of a CLI pipe was registered; serial collection removes the overlap | same collection | E2E.cs |

Not shipped code: no product file was changed; the stall and crash were in the test harness. A real spin in the product was not found (host at 0 % CPU, not spinning).
Differences: the list was regenerated with `scripts/regen_differential.sh` (all lines classified by the rules, none unclassified, second unmodified run 39 of 39 passed, 15 min 53 s for the whole script, source: regen8.log of the coordinator). The read-back node tolerance printed by `export-all-formats` (STL) grew from 1.884E-05 to 0.0001556 with the same deviation 0: it is the slope term of the node tolerance (QC-11 M-2); the STL files are byte-identical in every vertex (max difference 0.0, measured on this machine).
Tried and dropped: making the fuzz pick the same enum member on both sides (FileKind grew); it exposed 25 older differences the rules do not cover, so it was reverted.
Not tested: Rhino and Windows.

## Second finding: the global language flag in the unit tests

Source: one gate pass on a child machine reported 24 unit-test failures (French text where English was expected and the reverse, comma decimals); the same commit passed in three other full passes and in a re-run of that machine, so the failure depends on timing. Cause found by reading the code: `Localization.French` is one global flag, and the command line, the render command line and the city report set it for a moment. Test classes that run these paths in the same process, but are not in an exclusive collection, can run in parallel with other tests and see the flag flipped.

Fix (tests only): 65 test classes that run those paths, or set the flag, are now in the exclusive `Localization` collection. No shipped code changed. Not measured: how often the race happened before; the 24 failures were seen once.

## Third finding: a stopwatch reading in the fuzz dump

Source: one gate pass reported one difference in the differential fuzz of Terra.Core, `BuildGuard::get_MaxSeconds()`: the returned value was equal, but the dump of the object differed in `Elapsed`, the reading of a running stopwatch in microseconds. Five other full passes on the same commit did not see it. The harness skips a call as "nondeterministic" when two runs on the same side differ; two stopwatch readings are only rarely equal, so the call was sometimes compared and then differed.

Fix (harness only): `Dump` writes `<clock>` instead of the value of a double or TimeSpan property whose name ends in `Elapsed`; all other members are still compared. A test in `HarnessDeterminism` checks that two different readings give the same dump and that another member still counts. No shipped code changed. Not measured: how often the flake happened (it was seen once).
