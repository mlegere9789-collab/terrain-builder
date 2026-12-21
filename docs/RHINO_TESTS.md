# Rhino tests: what exists, what cannot exist here, and what stands in for it

Plan section 5.2b asks for a test project `Terra.Tests.Rhino` and section 10.5e for Rhino geometry tests (`Rhino.Testing`: solid validity, volume, Booleans, save and reopen, export and re-import),
UI tests and a compatibility matrix (Rhino 8 minor versions, Windows versions, light and dark themes, the .NET 8 and .NET Framework runtimes).

## What cannot exist on the build machine

`Rhino.Testing` runs a test inside a real Rhino 8 process. Rhino 8 runs on Windows and macOS and needs a licence; the build machine is Linux and has neither. So **no test of this repository runs
inside Rhino, and none is described as if it did.** The Rhino layer (`Terra.Plugin`, `Terra.Rhino`, `Terra.UI`, `Terra.Gh`) is compile-only here: it is built against RhinoCommon 8.0.23304.9001 for both Rhino 8
runtimes (.NET 7/8 and .NET Framework 4.8) and has never been loaded by Rhino by the build.

## What stands in for them

1. **Decisions are not in the Rhino layer.** Every decision (what to build, what to refuse, what to say, every number) sits in the Rhino-independent libraries and is tested headless (`Terra.Tests.Unit`,
   `Terra.Tests.Property`, `Terra.Tests.Golden`, the differential suite). The Rhino layer only draws, asks and converts.
2. **`tests/Terra.Tests.Rhino`** (this project) tests the structure of the Rhino layer by reading its C# sources as text, with no Rhino installed: the command set (74 commands, each `Terrain...`,
   unique, sealed, behind the guarded base class that catches a library Windows refuses to load), RhinoCommon pinned to one version, the libraries never touching Rhino, both Rhino runtimes built, one plug-in
   class with its GUID, and that **every command and every Rhino-only behaviour is named by a numbered, well-formed owner step**.
3. **The owner-run steps `docs/RHINO_VERIFICATION.md`** (257 numbered steps, each with *Do and expect* and *Send back*; the smoke test of about 40 minutes is a table at the top) cover what Rhino itself must show:
   install and first load (CO-1), the self-test inside Rhino (CO-5, which includes a validity check of the Brep with `IsSolid`), the wizard, Verify and Export (CO-7, CO-9, CO-10), undo and history, save and reopen,
   both runtimes (.NET and the optional .NET Framework 4.8: CO-15), small screens at a 150 % scale (CO-26), French and English, and one first run of every module (the AP, FL, MA, SU, CY, FG, IN, PL, EV and RN chapters).
   The owner runs them; what comes back is the only evidence of how the Rhino layer behaves.
   **What the steps do not do:** they do not enumerate the compatibility matrix. Which Rhino 8 minor versions and which Windows versions are tried is the owner's choice of machines: the same smoke test is run on each.
   There are no automated Rhino geometry tests (Booleans, save and reopen through a test harness), and no automated UI interaction tests.

## What this means for a release

A release is verified by the unit, property, golden and differential suites **and** by the owner's results sheet for the steps that touch what changed. A build that passes every automatic test and
has not had its steps run is *built and tested outside Rhino*, not *verified in Rhino*.
