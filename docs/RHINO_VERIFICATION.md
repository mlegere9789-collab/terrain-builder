# What only you can verify in Rhino 8

The Rhino parts of Terrain Builder were compiled against RhinoCommon 8.0.23304.9001 but were never run by the builder: only you have Rhino. Everything the program decides without Rhino is covered by automatic tests; this file lists what only Rhino can show. It works on Rhino 8 for Windows and for Mac.

## How to use this file

- Every step has the same shape: **a number** (a module prefix and a number, for example `SU-5`), **a title**, **Do and expect** (what to click or type and what you should see) and **Send back** (what to send me: a screenshot, the text of the command line, or yes/no). When you answer, say the number: "SU-5 failed: I see 9 h 40".
- Start with the **smoke test** below (about 40 minutes). If it passes, do the sections of the modules you care about, in any order; each section says how long it takes.
- The core steps (CO) are numbered in blocks: CO-1 to CO-78, CO-80 to CO-86, CO-90 to CO-99 and CO-100 to CO-110. The numbers between the blocks are not used; nothing is missing.
- A step that needs the internet says so. Everything else works offline.
- **Sample data for the special cases.** Several steps need a data set with one particular fault or feature (two tiles with a gap, a seam, a coordinate system in feet, heights in a stated height system, a surface with buildings, an old job file, LiDAR of a city). You do not have to find them: open a terminal in the folder of the package and type `terra sample terra-samples` (on Windows `terra.exe sample terra-samples`; add `--no-city` to leave out the 19 MB of city LiDAR). It writes the folder `terra-samples` with the files named in the steps and a `README.txt` that says which step uses which file. Everything in it is invented (smooth surfaces and cities of invented buildings, named only as test cases): none of it is a real place. The same folder is the answer to "I have no data" for the steps CY-1 to CY-17, CO-71, CO-75, CO-81, CO-90, CO-91 and CO-92.
- The names of Rhino's own menus, windows and options (for example *Tools > Options > Appearance > Language*, `SetDotNetRuntime` and its *.NET Core* choice, the Units list) are written from memory of Rhino 8 and could not be checked, because nobody here could run Rhino: if one is different on your Rhino, say so in your answer; it is a mistake of this guide, not of the plug-in.
- Paths are given for Windows and for Mac where they differ. Rhino's own commands (typed in the command line) are the same on both.
- Copy the *results sheet* at the end of this introduction into an e-mail or a note and fill it in as you go.

## Before you start

- Rhino 8 (Windows or Mac), with Terrain Builder installed (step CO-1), and the panel open: **Panels > Terrain Builder** (in a French Rhino: *Panneaux*).
- A new file with **Document Properties > Units** set to metres, unless a step says otherwise.
- **Small-screen test** (several steps ask for it): make the screen small and the text big, and check that nothing is cut off. Windows: *Settings > System > Display*, resolution 1366 x 768 and scale 150 %. Mac: *System Settings > Displays*, choose the *Larger text* scaled resolution. On any computer, even without changing the screen: in Rhino run `TerrainSettings`, press *Presets, log, text size and language...*, choose *TextSize* and set it to 150 %, then drag the edge of the wizard window to make it as small as it will go (its smallest size is 760 x 520 pixels, or 90 % of the screen when the screen is smaller; it does not shrink below that). The whole window must stay on the screen, the content must scroll (a scroll bar) rather than be cut, and the buttons *Back*, *Next* and *Exit* must stay reachable.
- The commands and windows follow Rhino's language; to test French either run `TerrainSettings`, press *Presets, log, text size and language...*, choose *Language* and then *French* (no restart needed, the panel title changes at the next start), or start Rhino in French (Windows: *Tools > Options > Appearance > Language*, then restart; on a Mac use the *Language* entry of *Rhino > Settings*, then restart).
- No step needs data from one particular country. Where a step needs a terrain, use the data of your own place (any elevation tile or LiDAR file; `TerrainProviders` finds some) or the example the plug-in ships with (`TerrainTutorial`).

## The smoke test (about 40 minutes)

| Step | What it checks | Minutes |
|---|---|---|
| CO-1 | Install and first load | 5 |
| CO-5 | Self-test inside Rhino | 3 |
| CO-7 | The wizard: your data, your area, Build | 8 |
| CO-9 | Verify: VERIFIED | 3 |
| CO-10 | Export, every file read back | 4 |
| AP-2 | The *Where?* box for six places | 4 |
| FL-4 | One tree standing on the ground | 3 |
| MA-2 | One material on one wall | 3 |
| SU-3 | The Rhino sun moved to a place and a moment | 4 |
| RN-3 | A first picture | 5 |

## Results sheet

Copy this table, and write PASS, FAIL or SKIP and one line of notes for every step you did.

| Step | Result | Notes |
|---|---|---|
| CO-1 | | |
| CO-5 | | |
| CO-7 | | |
| CO-9 | | |
| CO-10 | | |
| AP-2 | | |
| FL-4 | | |
| MA-2 | | |
| SU-3 | | |
| RN-3 | | |

## Core: install, wizard, build, verify, export (CO)

About 60 minutes for the whole section. These are the first things a beginner does; they carry over what was checked for the first release, written for any place on Earth.

### CO-1. Install and first load

**Do and expect:** Close Rhino. Unzip the package once into a permanent folder and always install from there (installing the same plug-in from several unzipped copies can make Rhino answer "ID already in use"). Either run `_PackageManager` in Rhino 8, search *Terrain Builder*, press *Install* and restart Rhino; or run `_PlugInManager`, press *Install...*, choose `TerrainBuilder.rhp` from the folder `net8.0` (try `net7.0` if Rhino refuses it: the two folders hold the same files; which .NET each Rhino 8 release uses is McNeel's statement and is not checked here; `net48` is for the optional .NET Framework runtime on Windows) and restart Rhino. After the restart, type `TerrainAbout`: it prints the product name, its version, the Rhino version and the runtime in use. The *Panels* menu lists *Terrain Builder*. Known load errors and what they mean: "Object reference not set to an instance of an object" means the plug-in has no identity (a build error, report it); "ID already in use" means Rhino already holds this plug-in from another copy (close Rhino completely, delete the older unzipped folders, reopen, install once).

**Send back:** the text printed by `TerrainAbout`; for any error dialog, its exact text and, if there is a *Details* button, the text behind it.

### CO-2. Install from the package file with Yak

**Do and expect:** On a machine without Terrain Builder, open a terminal in the folder that holds `terrain-builder-<version>-rh8_0-any.yak` and run Yak, which ships with Rhino 8: on Windows `"C:\Program Files\Rhino 8\System\Yak.exe" install terrain-builder-<version>-rh8_0-any.yak`; on a Mac `/Applications/Rhino\ 8.app/Contents/Resources/bin/yak install terrain-builder-<version>-rh8_0-any.yak`. Restart Rhino, then `TerrainAbout` prints the version. Install a newer version the same way: the old one is replaced.

**Send back:** the output of `TerrainAbout` and what Yak printed.

### CO-3. Install from the .rhi file

**Do and expect:** With Rhino 8 closed, double-click `terrain-builder-<version>.rhi`. Rhino's installer asks to install the plug-in; restart Rhino; `TerrainAbout` works. The `.rhi` has the same layout and the same files as the `.yak` (the same bytes under two names, by design: the builders know no other layout that Rhino's `.rhi` installer requires). If double-clicking does nothing, say so: this is the one file layout in the package that could not be tried without Rhino, and the `.yak` (CO-2) or `terra package install` (CO-4) do the same job.

**Send back:** yes/no, and what appeared.

### CO-4. Install without Yak

**Do and expect:** Unzip `TerrainBuilder-<version><label>-offline.zip` (for this package `TerrainBuilder-1.0.2-recovered-offline.zip`) and open a terminal in the unzipped folder: on **Windows** a Command Prompt, on a **Mac** the Terminal. Run `terra package install <path of>\terrain-builder-<version>-rh8_0-any.yak` (on a Mac `./terra package install <path of>/terrain-builder-<version>-rh8_0-any.yak`). On Windows `terra` is `terra.exe` of that folder, one program that needs nothing installed; if the folder does not hold it, `terra.cmd` does the same but needs the free .NET 8 Runtime from Microsoft. On a Mac it is the script `terra` (if the Mac says permission denied, run `chmod +x terra` once; it needs the .NET 8 Runtime too, not only the one inside Rhino). It prints the folder it installs into (on Windows below `%APPDATA%\McNeel\Rhinoceros\packages\8.0\terrain-builder\<version>`, on a Mac below `~/Library/Application Support/McNeel/Rhinoceros/packages/8.0/terrain-builder/<version>`). Restart Rhino: the plug-in loads (`TerrainAbout`). `terra package uninstall` removes it.

**Send back:** the folder the tool printed, the output of `terra --version` (and which of `terra.exe`, `terra.cmd` or `./terra` you used; on Windows, whether Windows asked for confirmation before running `terra.exe`), and the output of `TerrainAbout`.

### CO-5. Self-test inside Rhino

**Do and expect:** Type `TerrainSelfTest`. Every line says `PASS` and the last line is `SELF-TEST PASSED` (in a French Rhino: `AUTO-TEST RÉUSSI`). It builds a plane, a paraboloid and a sinusoid solid through the whole pipeline, converts them to Rhino meshes and Breps and checks `IsValid`, `IsClosed`, `IsSolid`, the heights and the volume against an independent value. It also runs the object-history check: if it prints `HISTORY WORKS`, you may set `Document.UseHistory` with `TerrainSet`, pick the area with `TerrainPickArea` and watch the terrain rebuild when you move the area curve.

**Send back:** the whole output of the command (select the command history and copy it).

### CO-6. The research probe `TerrainSpike`

**Do and expect:** Type `TerrainSpike`. It writes `terrain-spike-report.txt` in the temporary folder (Windows `%TEMP%`, Mac `$TMPDIR`) and prints it. It answers: **R-02** whether mesh vertices stay in double precision, in memory and after saving and reopening a `.3dm`; **R-03 / R-04** the time and accuracy of building Breps and solids for 10 000 to 500 000 faces; **R-05** whether Rhino imports a DXF and an OBJ written by this plug-in; **R-09** the platform line (operating system, processor, runtime; on a Mac no unmanaged file is expected in the plug-in folder); **R-10** that the map control can be created; **R-14** where Yak was found.

**Send back:** the printed report (or the `terrain-spike-report.txt` file).

### CO-7. The wizard: your data, your area, Build

**Do and expect:** Type `Terrain`. The wizard opens on the **quick screen** with three cards and one big *Build* button. *1 Your data*: press *Add folder...* or *Add files...* (or drop files on the window) and choose elevation tiles or a LiDAR file of **your own place, in any country and any coordinate system** (find some with `TerrainProviders`, or use the plug-in's example data with `TerrainTutorial`). One line says how the check went (*All N checks passed* or *N notes - review*); Rhino must never show "not responding" while a big folder is read, and *Cancel* stops within a second. *2 Your area*: one tile of at most 4 million nodes is chosen for you; for anything larger, or several tiles, no area is guessed and *Build* is greyed with the reason written under it until you choose one (draw on the map, select a closed curve in Rhino, or use one whole tile). A data set with no coordinate system stops with the message E201 and tells you where to name one; it never assumes a country. *3 What do you want?*: *Terrain surface* or *Solid block*, contours, photos, and the detail level *Fast*, *Balanced* or *Exact* described in words ("Surface stays within 5 cm of your data. About 31,000 faces..."). Press *Preview*, then *Build*. A result card says in words what was checked (*Checked: matches your data exactly* or *Checked: within 5 cm of your data*), offers the report and *What next?*, and every view zooms to the terrain. Enter never builds. *Back*, *Next*, *Exit*, Esc and F1 (the manual at the right section) work on every page; the Level list (Beginner, Standard, Expert) changes how much is shown.

**Send back:** a screenshot of the quick screen before *Build* and of the result card, and the text of the check line.

### CO-8. The tutorial

**Do and expect:** Run `TerrainTutorial`. It first lists the two examples on the command line and asks which one to build (Enter takes `SyntheticMetres`; the options are `SyntheticMetres` and `SyntheticAlbers`, in French `SynthetiqueMetres` and `SynthetiqueAlbers`). Pick `SyntheticMetres` first. It builds a solid of about 100 m (100 x 100 cells) from an **invented** terrain with three invented flat-roofed buildings of 5, 8 and 11 m (WGS 84 / UTM zone 35S, a transverse Mercator grid in the southern hemisphere), one explained step at a time; each step says plainly that the data is synthetic. Expected: every step prints without an error, **20,004 faces**, the word `VERIFIED`, the report opens in the browser, and the three buildings stand out of the surface as steps. The same area built with *Clean walls* switched off gives 20,788 faces (one wall quad per boundary edge) with the same shape.

Then run `TerrainTutorial` again and pick `SyntheticAlbers` (GDA94 / Australian Albers, an equal-area conic grid, about 90 m): expected **16,204 faces** (16,908 with *Clean walls* off), `VERIFIED`, and the three buildings standing out as steps. These examples are only samples; every other step of this file works for any place.

**Send back:** the face count and the command-line text.

### CO-9. Verify

**Do and expect:** Select the terrain you built and run `TerrainVerify`. The command line prints the ten guarantees with numbers and the word `VERIFIED`; the panel header shows the green badge VERIFIED, the name, the mode, the largest error, a 12-character hash, the face count and the area. Move one vertex of the terrain by hand and run `TerrainVerify` again: it says what differs (the number of nodes and the largest difference) and does not say VERIFIED. Press Undo: VERIFIED again.

**Send back:** the two command-line outputs.

### CO-10. Export, every file read back

**Do and expect:** Run `TerrainExport` and export one after another: `obj`, `stl`, `step`, `dxf` and a format written by Rhino itself (`3dm` or `dwg`). Each file is read back and measured against the model; the command line prints a table with one line per format and `PASS` or `FAIL`; a `.report.html` and a `.provenance.json` appear next to every file, and the credit of your data is written in them (the provider you chose, or "not recorded"). The DXF asks which writer to use (Rhino's or the plug-in's); open the plug-in's DXF with `_Import` and check that the solid arrives.

**Send back:** the table printed by the command, and what you see after importing the DXF.

### CO-11. Contours, sections and the profile probe

**Do and expect:** `TerrainContours` with an interval of 1 m: curves with labels appear on their own layer, index contours thicker. `TerrainSection` with two points (or a curve) writes `terrain-profile-*.csv`, `.dxf` and `.svg` next to the saved file (or in the temporary folder when the file is unsaved) and draws the 2D profile beside the model. `TerrainSectionProbe`: drag a line and the profile follows live.

**Send back:** a screenshot of the contours and of the profile, and the names of the files written.

### CO-12. The probe: a point by its coordinates

**Do and expect:** Run `TerrainProbe` and choose the option *Coordinates*. Paste a latitude and longitude such as `-33.05 -71.60` (decimal degrees; also try degrees-minutes-seconds). The command line prints the point in your model's coordinate system, its latitude and longitude and its height with the name of the vertical system the data states (or says it states none), and a marker is drawn on the terrain at that point when it lies inside the model.

**Send back:** the command-line text.

### CO-13. Settings, presets and the panel quick settings

**Do and expect:** `TerrainSettings` opens a window with the list of every setting and a search box (the same list as the wizard's *Show every setting as a list*): type a word (for example *contour*) in the search box and the matching settings are listed (hover a setting to see its tip); changing a setting and closing the window changes the next build. Press its button *Presets, log, text size and language...*: the command line then offers *AllSettings*, *SavePreset*, *LoadPreset*, *ResetDefaults*, *Log*, *LogLevel*, *LogRedact*, *ExportPreset*, *ImportPreset*, *TextSize* and *Language*; typed with a dash, `-TerrainSettings` shows that same list of options at once and opens no window (say if the window opens instead: the dash form is meant for scripts). `TerrainSet` with `List` prints every setting; `TerrainSet Surface.MaxError=0.05` sets one, and `TerrainSet Surface.MaxError` alone asks for the value. In the panel change *Max error* in the quick settings, press *Apply*, then run `TerrainSet` > `List`: the new value is the default. `TerrainStylePreset` saves the style as a preset and loads it again. *Reset to recommended* on step 3 of the wizard puts the changed settings back.

**Send back:** yes/no for each.

### CO-14. The Earth anchor and north

**Do and expect:** After a build, run the Rhino command `EarthAnchorPoint` (a window with the latitude, longitude and elevation; the same data is also on a page of *Document Properties*): the latitude and longitude of the model origin are filled in, and the north direction is the model rotation plus the grid convergence of the map projection at the site (zero on the central meridian of the map zone, a few degrees at the edge of a zone; the sign is positive east of the meridian in the northern hemisphere). Check the sign with Rhino's compass in a top view: true north must lie slightly west of +Y when the site is east of the central meridian of its zone (northern hemisphere).

**Send back:** the place, the latitude and longitude shown, the north angle and what the compass shows.

### CO-15. Both runtimes (Windows)

**Do and expect:** Rhino 8 for Windows can run plug-ins on .NET (the default) or on the optional .NET Framework 4.8 runtime. Do CO-1, CO-5 and CO-8 once on each: type `SetDotNetRuntime`, choose *.NET Core* (then *.NET Framework*), restart Rhino and repeat. `TerrainAbout` names the runtime in use. The tutorial build must print the **same geometry hash** on both runtimes (compare the two with each other). On .NET Framework check also that the Rhino log shows no "could not load System.Text.Json / System.Memory" message and that Grasshopper shows the Terrain Builder tab. On a Mac only one runtime exists: just do CO-1, CO-5 and CO-8.

**Send back:** the runtime line and the geometry hash for each runtime.

### CO-16. Grasshopper

**Do and expect:** Copy `TerrainBuilder.Gh.gha` into Grasshopper's components folder (in Grasshopper: *File > Special Folders > Components Folder*; on Windows this is `%APPDATA%\Grasshopper\Libraries`; on a Mac the same menu shows the folder), restart Rhino, open Grasshopper: a *Terrain Builder* tab holds Source, Audit, Area, Surface, Solid, Style, Build and Verify. Wire Source, Area, Surface and Build on a 300 m x 300 m area and set `Run` to true: Build shows `working` at once, Grasshopper stays responsive, and the outputs are the verification data, the HTML report and the provenance JSON. Every setting of a group is an optional input named by its path (`Surface.MaxError` ...).

**Send back:** a screenshot of the canvas and the Build outputs.

### CO-17. Keyboard, language and text size

**Do and expect:** In the wizard Alt+1, Alt+2 and Alt+3 open the three steps, Alt+F searches the settings, F1 opens the manual at the matching section, Esc closes (with a question after changes). `TerrainSettings`, the button *Presets, log, text size and language...*, then *TextSize* scales the text from 75 to 200 %. Start Rhino in French: the wizard, the panel, the messages and the prompts of the commands are in French with no English left, and numbers in the messages use the decimal comma.

**Send back:** any English text you still see in French, as a screenshot.

### CO-18. Esc, Undo and a big model

**Do and expect:** Build a model of more than 100,000 faces with *Output* set to *Both* (or a NURBS model). The command line forecasts that converting this many faces to a Brep can take minutes; press Esc during the conversion: within a second it says the conversion was stopped and the document was not changed (the one Brep call that cannot be interrupted finishes in the background and its result is thrown away); the Undo list shows no new record, no object or layer appears, and a second `TerrainBuild` right afterwards works and gives the same hash as an uncancelled build. After 10 seconds without Esc it says the step is taking long. One Undo after a complete build removes the whole terrain in one step, and the zoom is not an undo step. Look at the *Edit* menu before that Undo: Rhino names the step after the command (for example *Undo TerrainBuild*), because a command is one undo record and the plug-in cannot rename it from inside; say what it shows.

**Send back:** the command-line text and the Undo list before and after.

### CO-19. Command-line options in your language

**Do and expect:** Start Rhino in French. Run `TerrainBuild`: the prompt, the lines it prints and the option names are in French (for example *Zone*, *ErreurMax*, *Solide*, *Courbes*, and *Oui* or *Non* after an option), and Enter starts the build. Type the first letters of a French option name to choose it. Then run the same command from a macro with the English names: `-_TerrainBuild Area ...` or `-_TerrainSet Surface.MaxError=0.05` still works, because the English name is always accepted. Do the same in an English Rhino: the names are the English ones. Option names have only letters and digits, no accents.

**Send back:** a screenshot of the `TerrainBuild` prompt in French, and yes/no for the macro with English names.

### CO-20. Does Rhino load the plug-in? (App Control)

Steps CO-20 to CO-23 are for a computer that enforces App Control for Business (Windows only; on a Mac, or on a computer without such a policy, write SKIP for all four). The package you were given may be unsigned (the build can only sign when its builder has a certificate; `terra package check` tells which). These steps find out what really happens. The background and the options are in `docs/APP_CONTROL.md`. Nothing below turns a policy off: do not ask anyone to.

**Do and expect:** Install the package (Package Manager, or `Yak.exe install terrain-builder-<version>-rh8_0-any.yak`, or the `.rhi`) and start Rhino 8. Type `TerrainAbout`. Expected: a line `Terrain Builder <version> - Rhino ...` and a second line starting with *Code signing:* (or *Signature du code :*) that says how many of the Terrain Builder files carry a signature. If Rhino says at start-up that it could not load the plug-in, or `TerrainAbout` is an unknown command, that is the result: do not retry with other tricks, go on to CO-21.

**Send back:** yes/no (does `TerrainAbout` print?), the two lines, and for a failure the exact text of Rhino's message and of Terrain Builder's message if it shows one.

### CO-21. The start-up report

**Do and expect:** Type `TerrainDiagnose`. Expected: a short report (English or French as Rhino's language) with the file it names, the folder, how many Terrain Builder files carry a signature, the Event Viewer places to look and what to ask IT for; the last line says where the report was written (on Windows `%LOCALAPPDATA%\TerrainBuilder\startup-report.txt`; on a Mac the last line of the command gives the folder). If the plug-in could not load at all, look for that file by hand (it exists when Terrain Builder's own diagnostic could run), or run `terra package diagnose "<the folder of TerrainBuilder.rhp>"` from the `cli` folder of the package: it makes the same report from the files.

**Send back:** the whole report text (or the file).

### CO-22. What Windows recorded

**Do and expect:** Open Event Viewer, **Applications and Services Logs > Microsoft > Windows > CodeIntegrity > Operational**, and look at the time of the failure (or of the first start of Rhino after the installation). Events numbered **3076**, **3077**, **3033** or **3034** are the ones to look at; they name the file and the policy. There may be none: that is also a result. If your policy uses AppLocker, look in **Applications and Services Logs > Microsoft > Windows > AppLocker**.

**Send back:** a screenshot of the events of the failure, or the sentence "no events".

### CO-23. After IT has allowed it

**Do and expect:** When your administrator has added a rule (a signer rule for your certificate, or a supplemental policy), restart Windows apps as they ask and repeat CO-20. Expected: `TerrainAbout` prints; then run `TerrainSelfTest` (it ends with `SELF-TEST PASSED`) and open the wizard with `Terrain`.

**Send back:** yes/no for each, and whether a library was refused only later (for example when a command was first used: Terrain Builder names the file in its message then).

### CO-24. Option names in the scripted menus of every module

**Do and expect:** Type `-_TerrainSun`. At the first prompt a list of choices appears (for example *Action*). Press Enter, and when the next prompt lists options, check that every option has a one-word name made of letters and digits (for example `LatitudeDegreesNorth=47.0`, `DistanceBetweenMeasuringPoints=20`), and that none is missing: latitude, longitude, date, time, the series options. Do the same for `-_TerrainSunStudy`, `-_TerrainSunSeries`, `-_TerrainReport`, `-_TerrainEnvCache` and `-_TerrainRenderImage`. Switch Rhino to French and repeat once: the names are French words joined together (`JourDeLEtude`), still letters only. Click a numeric option, type a number, press Enter: the value stays.

**Send back:** a screenshot of one menu in English and one in French, and any option that is missing or cannot be clicked.

### CO-25. A rebuild keeps the exact-height snapshot

**Do and expect:** Build a terrain with the exact-height snapshot on (*Snapshot* in the wizard) and, if you can, the photo texture embedded. Run `TerrainUpdate` (or rebuild with the same name). Then `TerrainExport` to OBJ after moving the tile files away: it still re-measures against the embedded heights and does **not** print *NOT VERIFIED*. Undo the rebuild: the snapshot of the first build is back.

**Send back:** the export's command-line text.

### CO-26. Every window on a small screen

**Do and expect:** Do the small-screen test (see *Before you start* at the top of this file) at 1366 x 768 and a scale of 150 %. Open `TerrainFigure` (person), the material window (`TerrainMaterial`), the Sun, Site report, Render, Plants, Flora, City and `TerrainDo` windows, and the block-fix window (build something that fails the audit). In each: everything is reachable by scrolling, the **Back/Exit/Place/Apply buttons are always visible under the scrolling area** (the block-fix window has no Back: it has its fix buttons and *Exit*, which does the same as Esc), and the figure picture is smaller in a small window and larger when you enlarge the window. In the material window the buttons stay in view on the *Material* and the *Sky* tab.

**Send back:** a screenshot of the figure window and of the material window.

### CO-27. The choices of the TerrainBuild options

**Do and expect:** Run `-_TerrainBuild`. Pick *Nodata* repeatedly: it goes Void, Constant, Interpolate, Tin, Idw, MinCurvature, then back to Void (OtherSource appears only after a fill source file is set). Pick *Mode* repeatedly: ExactGrid, AdaptiveTin, PointCloudTin, NurbsPatches, back to ExactGrid.

**Send back:** the two sequences you see.

### CO-28. One version everywhere

**Do and expect:** `TerrainAbout` prints the same version as the package file name (for example `terrain-builder-1.0.2-rh8_0-any.yak` for version 1.0.2), and the text "working title" appears nowhere. `TerrainSelfTest` and the report footers print the same version too.

**Send back:** the first line of `TerrainAbout`.

### CO-29. Units of the file

**Do and expect:** In a file whose units are *None* (new file, set `Units` to none) run a small build: the command line says that metres are assumed. In a file in millimetres or feet the terrain has the right size (a 300 m area is 300 000 mm, 984 ft). Run `TerrainPrinterCheck` in millimetres and in inches: the sizes it quotes agree.

**Send back:** the command-line text.

### CO-30. Document history follows the area curve

**Do and expect:** Build a terrain with *Keep Rhino history* on (in the wizard; in the `TerrainBuild` command it is the option *Use history*), then move a grip of the area curve. The terrain follows without freezing Rhino; on a large terrain it follows as a coarser preview and the command line says so (*updated as a quick preview ...*); Esc stops a rebuild and the object keeps its shape; `TerrainUpdate` gives the full-quality terrain.

**Send back:** yes/no and the command-line text.

### CO-31. The project origin: `TerrainOrigin`

**Do and expect:** Choose an area (CO-7), then run `TerrainOrigin`. The menu offers `SouthWestCorner`, `AreaCentre`, `PickedPoint`, `CustomXYZ`, `RawCoordinates` and `Default`. Choose `SouthWestCorner`: it asks for the rounding in metres (1, 10, 100 or 1000; 100 is offered, Enter keeps it) and prints `Origin choice stored.`. Build the terrain: the south-west corner of the area lies within one rounding step of the point (0, 0) of the Rhino file. Run `TerrainOrigin` again with `AreaCentre` and 10 m: after the next build the middle of the terrain lies within 10 m of (0, 0). With `PickedPoint` you click a point on the terrain and that point becomes the origin; with `CustomXYZ` the command asks three numbers (X and Y in the coordinate system of the model, and the altitude). With `RawCoordinates` the model keeps the map coordinates and the command prints the warning W340: how far the model then is from the Rhino origin, and that single-precision values round there. `Default` prints `Origin: default (area south-west corner rounded to 100 m).` Esc at any prompt leaves everything as it was.

**Send back:** the command-line text of the `SouthWestCorner` and `RawCoordinates` runs, and the position of the corner of the terrain after the build (select it and read its bounding box).

### CO-32. Height handling: `TerrainHeights`

**Do and expect:** Run `TerrainHeights`. The prompt is `Height handling` with a list `Mode` and a number `Offset`. Set `Offset` to 2.5 and press Enter: the command prints `Heights: <mode>, offset 2.5 m.` followed by a short note on the height system. Build the terrain and probe the same point (`TerrainProbe`) with and without the offset: the height is 2.5 m higher with it. Run `TerrainHeights` again and set `Offset` back to 0. The three modes are: heights as supplied, ellipsoidal heights converted to heights above the geoid, and the reverse. The conversion model is chosen by the place of the model (a national grid that is ready for it, otherwise the world geoid EGM96; see CO-71, `docs/HEIGHT_GRIDS.md` and the chapter on coordinates and heights in the manual); if you do not know the height system of your data keep the first mode and only test the offset.

**Send back:** the two command-line lines (offset 2.5 and offset 0) and the two probed heights.

### CO-33. Detail zones: `TerrainZones`

**Do and expect:** With a terrain built from an area (CO-7), draw two closed curves on the terrain (one rectangle, one free shape) and an open curve. Run `TerrainZones`: the prompt says `Detail zones: 0 stored`. Choose `Add`, accept the offered maximum vertical error (0.005 m), and select the three curves. The open curve is refused with `<name>: not closed, skipped.`; the command prints `2 detail zone(s) stored.` and, if the surface mode was not the adaptive TIN, says that it was switched to it. Run `TerrainBuild` or `TerrainUpdate`: inside the two curves the mesh is finer than outside. Run `TerrainZones` again and choose `Clear`: `0 detail zone(s) stored.`

**Send back:** the command-line text and a screenshot of the mesh edges (wireframe) with the two zones.

### CO-34. Break lines: `TerrainBreakLines`

**Do and expect:** With a terrain built, draw a curve along a ridge, a road edge or a wall foot. Run `TerrainBreakLines`: the prompt says `Break lines: 0 stored`. Choose `Add` and select the curve: `1 break line(s) stored.` and, if needed, the note that the surface mode was switched to the adaptive TIN. Run `TerrainUpdate`: the mesh has edges along the curve (check in wireframe). Choose `FromFile` and open a small GeoJSON, WKT, CSV or Shapefile of lines of your own place; the count grows by the lines of the file; a file that cannot be read gives a message and changes nothing. `Clear` empties the list.

**Send back:** the command-line text and a screenshot of the edges along the curve.

### CO-35. Footprints: `TerrainFootprint`

**Do and expect:** With a terrain built, draw two closed curves on it (for example two building outlines of your own place) and run `TerrainFootprint`. Select them. For each curve the command prints its area, the ground elevation at every corner, the lowest, highest and mean ground, and the mean slope; a file `footprints-<job>.geojson` is written next to the saved file (or in the temporary folder) and the outlines are drawn on the layer `Terrain::Footprints`. Running the command again replaces the outlines instead of doubling them. With no closed curve selected it says `No closed curve selected.`; in a file without a terrain it says that no terrain job was found.

**Send back:** the printed report of one footprint and the name of the GeoJSON file.

### CO-36. Compare with the exact surface: `TerrainCompare`

**Do and expect:** Build a terrain as an adaptive TIN with a maximum error of 0.05 m (CO-7, surface page of the wizard), run `TerrainCompare`, and select the terrain mesh. Choose `Ghost`: an orange copy of the exact surface appears over the model. Press Enter to close. Run it again with `HeatMap`: the mesh is coloured from blue (no difference from the exact surface) to red (a difference of e or more). Choose `Both`. Enter closes the preview and the model is unchanged.

**Send back:** a screenshot of the heat map and the command-line text.

### CO-37. Deviation heat map: `TerrainDeviation`

**Do and expect:** With a terrain built, run `TerrainDeviation` and select the terrain. It asks for the colour scale in metres (the default is the maximum error of the build, at least 0.01 m). Enter 0.05: a heat map appears, blue where the model equals the source and red where it differs by 0.05 m or more; the command line says that Enter closes it. After closing, the model and its colours are unchanged. Move one vertex of the terrain up by 1 m by hand and run the command again: that spot is red.

**Send back:** a screenshot of both heat maps.

### CO-38. Recolour without rebuilding: `TerrainRecolor`

**Do and expect:** Select a terrain mesh and run `TerrainRecolor`. The options `Ramp`, `Mode`, `Bands` and `ColorVision` show their current value. `Ramp` steps through the six ramps (terrain, soft hypsometric, classic atlas, gray, high contrast, colour-blind safe), `Mode` steps through the colour modes, `Bands` asks for a band interval in metres (0 = off) and `ColorVision` steps through off, protanopia, deuteranopia, tritanopia and grayscale. Press Enter: the colours change at once and the command line says `Recoloured without rebuilding geometry.`; the number of faces, the shape and the stamps of the object do not change (`TerrainVerify` still says VERIFIED). Undo gives the old colours back.

**Send back:** a screenshot before and after, and yes/no for Undo and for `TerrainVerify`.

### CO-39. The ramp editor: `TerrainRampEditor`

**Do and expect:** Run `TerrainRampEditor`. A window with a gradient editor opens, with the lowest and highest height of the current terrain (or 0 and 100 when there is none). Change one colour and one position, press OK: the command line says `Custom colour ramp stored.` and that `TerrainRecolor` or the next build uses it. Run `TerrainRecolor`: the ramp is yours. *Back* or *Exit* in the window changes nothing. Run the command from a script or macro (`-_TerrainRampEditor`): it says that the editor needs a window and that `Style.CustomRampJson` can be set with `-_TerrainSet`. The window must fit and scroll on the small screen (see *Before you start*).

**Send back:** a screenshot of the window and of the recoloured terrain, and the macro message.

### CO-40. Is the colour ramp readable by everyone: `TerrainRampCheck`

**Do and expect:** Run `TerrainRampCheck`. The command line prints a report on the colour ramp of the current style (with the heights of the current terrain, or 0 to 100 without one): for normal vision and for each kind of colour-vision deficiency, the smallest and the mean colour difference (CIEDE2000) between neighbouring classes, the pair of heights where it is smallest, whether the lightness rises steadily, a verdict, and a final line with the score and PASS or FAIL. A picture `terrain-ramp-check.svg` is written to the temporary folder and opens in the browser. Run it for the ramp `colorblind-safe` and for the ramp `terrain` (choose the ramp with `TerrainRecolor`, option `Ramp`, or in the style settings): the report of a ramp that fails names the heights where two classes are too close.

**Send back:** the report text for two ramps and the picture of one.

### CO-41. Preview for colour-vision deficiencies: `TerrainColourVision`

**Do and expect:** Select a terrain mesh that has colours and run `TerrainColourVision`. Choose the list `Vision` (protanopia, deuteranopia, tritanopia, grayscale...) and press Enter: the terrain is shown as that viewer would see it, the command line says `Preview: <kind>. The model is unchanged.` and Enter closes it. The original object comes back (it was only hidden) and its colours are as before. On a mesh without vertex colours the command says that there are none to simulate.

**Send back:** screenshots of two kinds and the closing state.

### CO-42. Group and lock the result: `TerrainLock`

**Do and expect:** With a terrain (and anything else) built by Terrain Builder, run `TerrainLock`. The command line says how many terrain objects were grouped and locked and that `TerrainUnlock` edits them. Try to move the terrain: it is locked and does not move. In a file without a terrain the command says that no terrain job was found.

**Send back:** the command-line text and yes/no for "could not be moved".

### CO-43. Unlock: `TerrainUnlock`

**Do and expect:** After CO-42 run `TerrainUnlock`: the command line says how many terrain objects were unlocked and ungrouped; the terrain can be selected alone and moved (Undo puts it back). A build whose settings ask for grouping and locking the result comes out locked; `TerrainUnlock` opens it the same way.

**Send back:** the command-line text and yes/no for "could be moved".

### CO-44. Optional: download tiles from the French national source: `TerrainDownload`

**Do and expect:** This step needs the internet and an area in metropolitan France; the command works for no other place. Without the internet, or for another country, do only the first part. First part (offline): with *Online data* off (the default) run `TerrainDownload` with an area chosen: the command refuses and says that online data is off, and nothing is sent. With no area chosen it says to choose one first (`Terrain`, `TerrainPickArea` or `TerrainLocate`). With *Online data* on and an area outside metropolitan France it says that the area is not covered. Second part (France, online): switch *Online data* on, choose a small area (a few hundred metres), run the command and choose the list `Product` (MNT, MNS, MNH, PointCloud or Imagery). It lists the tiles with their sizes and whether a checksum is published, asks for a folder, downloads, and prints the data credit; Esc stops it and the partial files resume the next time. Add the folder in the wizard and build (CO-7).

**Send back:** the command-line text of the first part, and (France only) the list of tiles and the credit line.

### CO-45. Check the files before building: `TerrainAudit`

**Do and expect:** Run `TerrainAudit` and choose one or more files of your place (a tile, a LAS/LAZ, a ZIP). Nothing is added to the model. The command line prints one line for every check (id, PASS, WARN, BLOCK or INFO, name and the evidence with numbers) and an HTML report opens in the browser. A file that cannot be used makes a line say BLOCK with its reason and the command ends with an error. Esc or Cancel in the file dialog does nothing.

**Send back:** the command-line lines and a screenshot of the report.

### CO-46. The audit sheet: `TerrainAuditSheet`

**Do and expect:** After CO-45 or CO-7 run `TerrainAuditSheet`. If the document holds no sources it first asks you to choose files. It then asks where to save an HTML file and writes the sheet (HTML, and a PDF of the same name beside it); the command line says `Audit sheet written:` with the two names and the HTML opens. In both the checks, their status and their evidence are listed, with the Rhino version, the file name, your user name and the version of the plug-in. Cancel in the save dialog writes nothing.

**Send back:** the two file names and a screenshot of the sheet.

### CO-47. Recent sources and favourites: `TerrainRecent`

**Do and expect:** After you have loaded a source or a job (CO-7), run `TerrainRecent`: the list shows the recent sources, with `*` before the pinned ones. With nothing loaded yet the command says `No recent sources yet.` Choose one: the options `Use`, `Pin` (or `Unpin`) and `Remove` appear. `Use` loads it into the defaults and says to run `Terrain` or `TerrainBuild`; `Pin` puts it at the top of the list in the wizard (Data page) too; `Remove` deletes the entry only, never the file. A source whose file has moved says `Cannot open:` and changes nothing.

**Send back:** the command-line text for `Pin` and `Use`.

### CO-48. The estimate before a build: `TerrainEstimate`

**Do and expect:** With sources and an area chosen (CO-7) run `TerrainEstimate`. It prints `Estimate:` with the expected number of faces, the memory and the time, any warning about the limits of your settings, and a note on how far two ways of cutting a grid cell into triangles can differ at most. It builds nothing. Choose a much larger area and run it again: the numbers grow and a warning appears when a limit would be passed. Without sources or an area it says to choose them first.

**Send back:** the printed estimate for a small and a large area, and the time and the faces of the real build for the small area.

### CO-49. Make part of the terrain finer: `TerrainRedetail`

**Do and expect:** With a terrain built, draw a closed curve around a part of it and run `TerrainRedetail`. Select the curve (or a surface), enter a finer maximum error (for example 0.01 m) and a name. The command says that the model is rebuilt as an adaptive TIN where needed and that `Region '<name>' stored in the job`; only the part inside the curve is replaced and its edge to the rest of the terrain is exact (`TerrainVerify` still says VERIFIED). The options `List`, `Remove`, `Clear` and `EditedObjects` list, remove and clear regions; a name that exists already is refused; overlapping regions say that the finer one wins. Selecting the terrain itself says to select the outline instead.

**Send back:** the command-line text, and a screenshot of the mesh edges inside and outside the curve.

### CO-50. Cut and fill: `TerrainCutFill`

**Do and expect:** Select a terrain and run `TerrainCutFill`. Choose `Plane` and pick a point at the design level: the command prints `cut`, `fill` and `net` volumes in m3 with the areas in m2, and the area without a design surface. Choose `TiltedPlane` and pick three points; three points on one line say that they do not define a usable plane. Choose `DesignMesh` and select a mesh or surface of your own. Check with a box: a terrain that is flat at 10 m cut by a plane at 9 m over 100 m x 100 m gives a cut of 10 000 m3 over 10 000 m2 and no fill. In a file in feet or millimetres the printed values are still in m3 and m2.

**Send back:** the printed line of two runs and the result of the flat-terrain check.

### CO-51. Legend, scale bar, north arrow and title block: `TerrainAnnotate`

**Do and expect:** With a terrain built, run `TerrainAnnotate`. The options `Legend`, `ScaleBar`, `NorthArrow` and `TitleBlock` are toggles (all four on); Enter adds them and the command line says how many annotation objects were added on the layer `Terrain::Annotations`. Run it again with `ScaleBar` off: the old annotations are replaced, not doubled. The north arrow follows the north of the model (CO-14) and the scale bar is as long as it says (measure it). Undo removes the annotations in one step.

**Send back:** a screenshot of the annotations and the measured length of the scale bar.

### CO-52. The release notes: `TerrainReleaseNotes`

**Do and expect:** Run `TerrainReleaseNotes`. The command line prints the title, the product name and the version, then the notes of every version, newest first. Start Rhino in French and run it again: the same notes appear in French.

**Send back:** yes/no for the version printed and the language.

### CO-53. The builders' tools: `TerrainKnownAnswer`, `TerrainBenchmark`, `TerrainRebuildCompare`

**Do and expect:** These three are for the people who build the plug-in; run them only if asked, and each changes nothing in your file. `TerrainKnownAnswer` runs the built-in known-answer checks and prints one line for each, then a PASS or FAIL summary. `TerrainBenchmark` measures the speed of your computer for a few seconds (Esc stops it) and prints the time and the rates; the estimates of `TerrainEstimate` use it afterwards. `TerrainRebuildCompare`, with a terrain built (CO-7), rebuilds it from the stored job and compares the geometry fingerprints with the objects in the file: the report says whether they are the same.

**Send back:** the printed text of each.

### CO-54. A first visit from any place: Find data for my place, Online data, the IGN button

**Do and expect:** On a computer that has never run Terrain Builder (or after *Reset to recommended* and deleting nothing else), run `Terrain` and answer the offer of the tutorial (a line of the command history that ends with the choice *Skip* / *RunTutorial*) with Enter, which takes *Skip*. The data card of the quick screen (and the Data step) shows a sentence about adding files or finding data, the button *Find data for my place...*, the check box *Online data (allow the internet to find and download files)* with the sentence about what is sent, and **no** IGN button. Hover the check box: the tip says that only the rectangle of your area is sent, never your files. Press *Find data for my place...*: a window with the *Where?* box opens; type `Nairobi, Kenya` (or a town of your own), press *Go*, then *Centre the area here*, then *Show the data for this place*: the command history lists the elevation, LiDAR, building and image data for the place and, with *Online data* off, says that nothing is sent and where to tick it. Tick *Online data* (in the wizard, or in the window) and try *Find* on a provider: it searches. Back in the wizard the area is the one you centred. Now choose an area inside metropolitan France (for example with the tutorial's data): the button *Download tiles from IGN France (France only)...* appears; with an area elsewhere it is gone. With *Online data* off and an area in France, pressing it says that online access is off, not the other way round.

**Send back:** a screenshot of the data card before and after you typed a place, and the command-line text of the list.

### CO-55. The settings list, the language and the dash form

**Do and expect:** Run `TerrainSettings`: a window opens with the list of every setting and a search box. Type `contour`, then `fuseau`, then `neige`: matching settings are listed under their groups; hover one to see its tip. Change *Max error* to a different value, close the window with *Back*: the command line says the settings were saved as defaults. Run `TerrainSet` and type `Surface.MaxError` alone: it asks for the value; type `Surface.MaxError=0.05` too. Run `TerrainSettings` again and press *Presets, log, text size and language...*: the command line offers *AllSettings*, *SavePreset*, *LoadPreset*, *ResetDefaults*, *Log*, *LogLevel*, *LogRedact*, *ExportPreset*, *ImportPreset*, *TextSize* and *Language*. Choose *Language*, then *French*: the next window and message are French; choose *Auto* to follow Rhino again. Finally type `-TerrainSettings` (with the dash): the same options appear at once and no window opens.

**Send back:** yes/no for each, and what `-TerrainSettings` did.

### CO-56. Esc at the first offer, the live progress line, a custom-unit file and the contour default

**Do and expect:** (a) On a computer that has never run `Terrain` (the offer of the tutorial is made only once), run `Terrain` and press Esc at the offer: the command ends and no wizard opens; run `Terrain` again: the offer comes back. Answer *Skip* (or press Enter) once: the wizard opens and the offer does not come back. The offer says that the tutorial has three examples, two invented and one real, and does not say that it is in one place. (b) Run a build of a few minutes: the progress ("Reading the data 12 %, about 40 s left (Esc cancels)") changes in place on the command prompt line, and the command history does not fill with one line per percent. (c) In *Document Properties > Units* choose *Custom units* with 0.3048 metres per unit and run `TerrainBuild`: the model is built at the right size (a 100 m area is about 328 units across) and no "metres assumed" line appears; with a custom unit whose scale Rhino cannot give, the line "...so metres are assumed" appears. (d) Build a terrain with 600 m of relief and run `TerrainContours`: the default interval offered is 20 or 25 or similar, not 1; a value you type is kept.

**Send back:** what happened for each of (a) to (d), and the command-line text of (b) and (c).

### CO-57. Undo of a first build takes the stored snapshot out of the document

**Do and expect:** In a new Rhino file, switch the setting `Extras.Snapshot.Enabled` on (`TerrainSettings`, search "snapshot") and build any small terrain once with `TerrainBuild` (a first build: no earlier build of the same job is in the file). Run `_DocumentProperties`, page "Document User Text", and note the entries that start with `Terra.Snapshot.` (and `Terra.Texture.` if you built with a photo texture). Then press Undo once. Expected: the terrain is gone **and** the `Terra.Snapshot.` / `Terra.Texture.` entries are gone from the document text (they can be megabytes); Redo brings both back. Do the same with a second build of the same area (a rebuild): one Undo returns to the first build's snapshot entries, a second Undo to none.

**Send back:** the list of `Terra.` entries before the first Undo and after it.

### CO-58. The coordinate-system box of the settings is a list you can search and type in

**Do and expect:** Run `Terrain` (the wizard) or `TerrainSettings` and find *Coordinate system you name for the model* (`Place.Crs`; type "coordinate system" in the search box). Expected: a drop-down with a text area, not a plain text box. Type `utm zone 19s`: after a moment the list shows systems whose name has those words, `EPSG:32719  WGS 84 / UTM zone 19S` among them; pick one and the text shows the name under the box. Type `EPSG:32737` and press Tab: accepted, the name appears. Type `EPSG:99999` and apply: a red sentence says it is not a coordinate system Terra knows, and the value is not kept. Type `EPSG:6244` (MAGNA-SIRGAS / Arauca urban grid, Colombia): it is accepted like any other, and the name under the box says so; no red sentence. Empty text is accepted (the files' own system is used). In a French Rhino every sentence is French. The box and its list stay fully visible at 1366 x 768 and 150 %.

**Send back:** a screenshot of the open list and of the two red sentences.

### CO-59. Four Rhino calls that were replaced (sun and skylight, blocks by name, ground meshing, NURBS patches)

**Do and expect:** (a) Run `TerrainSun` and apply a date and time: the sun moves and the document's skylight is on (in the Sun and Skylight settings of Rhino the skylight box is ticked); run it again for another moment: nothing complains. (b) Place a person or a tree with `TerrainFigure` or `TerrainTree` twice in the same file: open Rhino's Block Manager (`_BlockManager`): each block name appears once and the second placement uses the same block, with no message about a block that already exists. (c) Draw a closed surface (a box or a polysurface) as ground, run `TerrainTree` or `TerrainLawn` on it: the trees or the lawn appear on it (the plug-in turns the surface into a mesh to find the ground height). (d) Build a terrain with the surface mode *NURBS patches* (Surface page, or `Surface.Mode=NurbsPatches`): a NURBS surface appears in the document and `TerrainVerify` says VERIFIED.

**Send back:** for each of (a) to (d), yes/no and the text of any message; for (b) a screenshot of the Block Manager.

## Any place on Earth: the *Where?* box, `TerrainLocate`, `TerrainProviders` (AP)

About 40 minutes.

Before you start: Rhino 8 open, **Panels > Terrain Builder** open. The first four steps need no internet. Steps AP-8 to AP-11 use the internet and only run after you tick *Online data*.

### AP-1. The Where? box

**Do and expect:** At the top of the panel, above *Current terrain*, there is a heading *Where?*, a text box, a *Go* button, a status line, a number box for the area side, a check box *Online place search*, a check box *Online data*, and the buttons *Centre the area here* (greyed) and *Find data...*. Make the panel as narrow as it goes and do the small-screen test (see *Before you start* at the top of this file): nothing is cut off, the text wraps, the panel scrolls. The first time the panel ever opens, a one-time hint (*New here? Type a place...*) is shown under the heading; close and reopen the panel: it is gone.

**Send back:** a screenshot at the narrowest size, and yes/no for the hint.

### AP-2. A place by name

**Do and expect:** Type `Utrecht, Netherlands` and press Enter (or *Go*). Expected: one status line that names the place, its position and the map zone, like *Found: Utrecht, Netherlands - 52.09070, 5.12140 - map zone EPSG:32631 (WGS 84 / UTM zone 31N)*, and under it one short line, Data listed: LiDAR n - Elevation n - Buildings n - Images n (the number of providers of each kind; *Find data...* shows their names, the Dutch ones first). *Centre the area here* is now active. Repeat with `Valparaíso, Chile`, `Nairobi, Kenya`, `Kyoto, Japan`, `Bern, Switzerland`, `Austin, TX`: each gives its own country and its own zone (UTM zones 19 south, 37 south, 53 north, 32 north and 14 north: EPSG:32719, 32737, 32653, 32632, 32614).

Then the way a person types: `boston, ma`, `Boston MA`, `BOSTON ,  Massachusetts`, `austin tx`, `new york, ny`, `portland, or` (Oregon, zone 10) and `portland, me` (Maine, zone 19), `cambridge, ma` and `cambridge, uk` (England), `toronto, on`, `vancouver, bc`, `sydney nsw`, `perth, wa`, `london, england`: each is understood at once, in any case and spacing, and the status line names the state or country. Type `portland` alone: the box does not choose; it shows *Which one?* and a short list (the most populous first, at most eight) with `Portland, OR, US`, `Portland, ME, US`; one click on a line (or Enter, or a double click) uses it and the status line follows. Do the same with `springfield`, `paris` and `cambridge`. A name with one match (`boston`) is understood at once.

Then postal codes: `02139 US`, `us 02139`, `02139, USA` and `Cambridge, MA 02139` all give Cambridge, Massachusetts, United States, and the status line names the place, postal code 02139, the country and the zone. `02139` alone gives a list of the countries that use that number (the United States first or among them), to choose from. `SW1A 1AA` (United Kingdom), `M5V 3L9` (Canada), `1012 AB` (the Netherlands), `D02 X285` (Ireland) and `100-0001` (Japan) need no country word. A code that no table knows (`00000`) gives one short line.

**Send back:** a screenshot of two of them, and any place whose zone or country looks wrong.

### AP-3. Coordinates in every spelling

**Do and expect:** Try, one after the other: `52.0907, 5.1214` - `33.0472 S 71.6127 W` - `35°0'41.76"N 135°46'5.16"E` - `31U 500000 5770000` - `18S UJ 23387 07396` - `8FVC9G8F+6X` - `https://www.openstreetmap.org/#map=16/-1.2921/36.8219`. Each is understood (the status line says how: decimal degrees, UTM, MGRS, plus code, map link). Then try `hello world`: the status line is one short line, I do not know "hello world" offline. (E1041), with the way out (try "City, Country", coordinates, or tick Online place search; it sends only the name you typed to the place service). Try `100 100`: one short line that says it is not a place or position it can read, with "the latitude must be between -90 and 90" (E1040). Try `10, 200`: the same, with "the longitude must be between -180 and 180" (E1040). Nothing breaks. (A first number above 90 such as `91, 10` is read as longitude 91, latitude 10, which is a valid position: this is the documented rule.)

**Send back:** yes/no, and any spelling that is refused.

### AP-4. French

**Do and expect:** Set the language to French (`TerrainSettings`, its button *Presets, log, text size and language...*, *Language*, *French*; or Rhino's own language setting and a restart), open the panel: the box is titled *Où ?*, the button *Aller*, the options *Recherche de lieu en ligne* and *Données en ligne*, the area label *Côté de la zone (m)*. Type `Kyoto, Japon`: the answer is in French (*lieu connu*, *Pays : Japon (JP)*, *Zone de carte automatique*).

**Send back:** a screenshot.

### AP-5. No coordinate system: stop, do not guess

**Do and expect:** Start with a new file and no terrain. In the panel type `Bern, Switzerland`, press *Go*, then *Centre the area here* with *Use the automatic map zone* NOT ticked. Expected: the status line says that no coordinate system is known yet (it names the settings and the automatic zone). Nothing is drawn or stored. Now tick *Use the automatic map zone (EPSG:32632)* and press *Centre the area here* again: the status line gives the area (X, Y, EPSG:32632). Run `TerrainSet Place.Crs`: it says EPSG:32632.

**Send back:** the two status lines.

### AP-6. The command `TerrainLocate`

**Do and expect:** Type `TerrainLocate`. The prompt asks for a place or position; the option *OnlineSearch* is shown with No. Type `San José` (ambiguous): the command lists the numbered places and asks which one. Type `Nairobi, Kenya`, area 300: the command asks you to choose between *AutomaticZone* and *TypeCode* (no system is named), you choose *AutomaticZone*: it prints the area in EPSG:32737, the line that the zone was chosen automatically, and the next step. Run it again with `TypeCode` and `EPSG:21035`: it uses that system. Press Enter at any prompt: it never starts building by itself.

**Send back:** the command-line text.

### AP-7. Offline provider list

**Do and expect:** Type `TerrainProviders`. With *Online data* off it prints the plan, then for the first kind (LiDAR) the numbered providers with their access type, licence, credit and either *Address checked ...* or *Address taken from the provider's documentation*. Use the option *Kind* to cycle through the four kinds and *Provider* to pick a number. Choose *Find* on a provider that needs the internet: it says that online data is off and sends nothing. Choose *OpenPage* on a web-page provider: your browser opens its page.

**Send back:** the command-line text for Bern and for Nairobi.

### AP-8. Find data online (switzerland)

**Do and expect:** With `Bern, Switzerland` as the place (area 1000 m), run `TerrainProviders`, set *OnlineData* to Yes, pick Elevation and provider P1 (swissALTI3D), choose *Find*. Expected within a few seconds: *swisstopo swissALTI3D ...: N tile(s), X MB*, and up to 12 tile names such as `swissalti3d_2019_2599-1199` with sizes. Then LiDAR, provider P1, *Find*: swissSURFACE3D tiles.

**Send back:** the printed lines, and how long the search took.

### AP-9. Download one tile

**Do and expect:** Same place, choose *Download*: a question gives the number of files, their size, the provider, and the credit and licence; answer Yes. Expected: a progress line per file, then *N file(s) in <folder>* where the folder is `<your Terrain Builder output folder>/terrain-data/<place>/<provider> (backslashes on Windows)`. In that folder each file has a `.provenance.json` beside it showing the provider, the credit, the licence, the address and a SHA-256. The files are already in the job (open the wizard: they are listed as sources). Run the same download again: the files are reported as already there and nothing is fetched again.

**Send back:** the folder listing and one `.provenance.json`.

### AP-10. A model from downloaded data with another country's credit

**Do and expect:** Place `Nairobi, Kenya`, Elevation, provider *Copernicus DEM GLO-30*: *Find* lists one tile (computed offline: it needs no internet for this step) and *Download* fetches it (about 25 MB). Run `Terrain` (the wizard), choose the area around the place (300 m), build with default settings. Expected: the audit shows the tile's coordinate system and no France or IGN wording, the model is built in the UTM zone 37S, and the report ends with *Source credit: Contains modified Copernicus DEM GLO-30 data ...*. The report does not say anything about IGN, Lambert-93 or RAF20.

**Send back:** the report (HTML) and a screenshot of the audit list.

### AP-11. A place with no national data

**Do and expect:** Choose a place in the middle of the Pacific (`-40, -140`) and press *Go*: the answer lists only world-wide providers and says that there is no country. Choose a place near the 180 degree meridian, `-16.85, -179.95` with area 40000: the status line or the command warns (W1046) that the area crosses the date line and the zone of its centre is used. Choose `89.95, 10` and `-89.99, 0`: the automatic zone is the polar grid (EPSG:5041, EPSG:5042). Choose `Bergen, Norway` and `Longyearbyen`: the zones are 32V (EPSG:32632) and 33X (EPSG:32633).

**Send back:** yes/no for each.

### AP-12. Online place search

**Do and expect:** Tick *Online place search*, type `Hönggerberg` (not in the built-in list), press *Go*: the status line shows a result found online, in Zürich (or a list of alternatives), and the credit *Place search by Nominatim, data (c) OpenStreetMap contributors*. Untick the box and repeat: the answer is the short line I do not know "Hönggerberg" offline., with the advice to try "City, Country", coordinates, or tick Online place search. With the box unticked, Rhino's network log (or your firewall) shows no request.

**Send back:** yes/no.

### AP-13. The commands exist and the panel buttons run them

**Do and expect:** Type `Terrain` and Tab: `TerrainLocate`, `TerrainProviders`, `TerrainPanel` and `TerrainReport` are listed. In the panel, open *More tools*: under *Data* there are *Download tiles*, *Locate* and *Find data*. *Find data* runs `TerrainProviders`. `TerrainPanel` opens the panel and `TerrainReport` opens the report of the current terrain (or says there is none).

**Send back:** yes/no.

### AP-14. The list for a place puts the state or territory first

**Do and expect:** In the *Where?* box type `42.3704 -71.9467` (a place in the state of Massachusetts) and press *Go*; the plan text shows a line `Region: Massachusetts (US-MA)` and, for each kind, one provider per line with `[Massachusetts, web page]`, `[Massachusetts, automatic]`, `[US, automatic]` or `[world, ...]`. Expected order: first the Massachusetts lines (the MassGIS LiDAR Terrain Data page, the MassGIS data hub and, for images, the MassGIS aerial image index, which is automatic), then the lines of the whole country (USGS 3DEP, The National Map, NOAA Digital Coast, NAIP ...), then the world-wide ones. Below the four kinds a block `More data for this place (web pages)` lists flood hazard (FEMA), boundaries (Census), soils (NRCS) and similar pages. Run `TerrainProviders`: the same order; with *Kind* = images and provider P1 choose *OpenPage*: the browser opens the MassGIS page. Then try `58.3019 -134.4197` (Alaska), `21.3069 -157.8583` (Hawaii), `18.4655 -66.1057` (Puerto Rico), `13.4757 144.7489` (Guam) and `43.6532 -79.3832` (Toronto, Canada): each gets its own state or territory first (Alaska: the 5 m radar elevation model, which is automatic), and Toronto gets **no** United States state line at all. Switch the language to French: the same lists read `[Massachusetts, page web]`, `Autres données pour ce lieu (pages web)`.

**Send back:** the command-line text for the Massachusetts place and for Toronto, and any state page that does not open.

## Trees and lawns: `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit` (FL)

About 40 minutes.

Before you start: open a new file, set **Document Properties > Units** to metres (some steps change it), and build any terrain with `Terrain` (or draw a plane and use it as the terrain: the commands ask you to select it when no Terrain Builder terrain exists).

### FL-1. The commands exist

**Do and expect:** Type `Terrain` then Tab: `TerrainTree`, `TerrainLawn` and `TerrainFloraEdit` are listed. Type `TerrainTree` and press Enter. A window titled *Plant trees* opens.

**Send back:** yes/no.

### FL-2. The window fits and scrolls

**Do and expect:** Do the small-screen test (see *Before you start* at the top of this file; otherwise just shrink the window by hand). Check: the whole window is visible, a scroll bar appears when it is too short, the buttons *Exit*, *Back* (greyed out here), *Reset to recommended* and *Next: choose where* stay visible at the bottom, the window can be resized and never becomes smaller than the buttons. Open *More settings*: a search box and the extra settings appear. Type *tolerance* in the search box: only the matching settings remain.

**Send back:** a screenshot at the smallest size.

### FL-3. Species search

**Do and expect:** Type *oak*, then *chêne*, then *quercus*, then *palm*: the list narrows each time, the first line is the best match, and the lines below the list show the height range, the origin and a sentence such as *Suits the climate here* or *Not suited to this climate*. Press Exit: nothing is created.

**Send back:** yes/no and any wrong match.

### FL-4. One tree, standing on the ground

**Do and expect:** Choose *English oak*, height 15, Season *Summer*, detail *Medium*, count 1, press *Next: choose where*, click a point on the terrain, press Enter. Expected: an oak appears at the clicked point, its trunk base touches the terrain surface (zoom in on the foot: no floating, no sinking), it is 15 m tall (use `Distance` from the trunk foot to the top, or Properties > Details > bounding box), it is on the layer `Terrain::Trees`, and `Properties` of the tree shows its name and, under *Attribute user text*, the keys `Terra.Flora.Kind` and `Terra.Flora.Data`. Press Undo: the tree disappears.

**Send back:** the measured height and a close-up screenshot of the foot.

### FL-5. Many trees, few blocks

**Do and expect:** Run `TerrainTree`, species *Small-leaved lime*, height 14, Count 200, pattern *Random, natural*, detail *Medium*; select a closed curve that covers a part of the terrain; press Enter at the "holes" question. Expected: about 200 trees, built in a few seconds with a progress text on the command line, and a message like "200 trees were placed using N shared block definitions" with N below 100. Open `_BlockManager`: the blocks are named `Terra.Flora.Tree....`. Save the file: its size grows by a few megabytes at most. Try again with a hole curve (a pond): no tree stands in it.

**Send back:** the command-line text, N, and the file size before and after.

### FL-6. Back and Exit

**Do and expect:** Run `TerrainTree`, press *Next*, and at the pick step choose the option **Back**: the window opens again with your settings. Press *Next* again and choose **Exit**: the command ends and nothing is created. Press Esc at the pick step: same.

**Send back:** yes/no.

### FL-7. Seasons and hemisphere

**Do and expect:** In the Rhino command `EarthAnchorPoint` (a window with the latitude, longitude and elevation; the same data is also on a page of *Document Properties*) set the latitude to 52 (north) and the longitude to 5, then plant an *English oak* with Season *Automatic* in July and again with *Winter*: the winter tree is bare. Now set the latitude to -33 (south) and plant with *Automatic*: in July the tree is bare (it is winter there), in January it is in leaf (change the computer date or use *Tree.Date* in *More settings*). Plant a *Japanese cherry* with Season *Spring* and detail *High*: pink blossom on a nearly bare crown. Plant a *Red maple* with Season *Autumn*: red leaves.

**Send back:** a screenshot of each.

### FL-8. Leaf shape and colour

**Do and expect:** Switch the viewport to **Rendered**. Leaves should look like leaf shapes (not square cards) and autumn trees should be coloured.

**Send back:** if you see opaque square cards: open the material *Terrain Flora - Leaf* (Properties > Material) and tell me what the Transparency slot shows (a bitmap named `leaf-broad.png`, written to the temporary folder: on Windows `%TEMP%\TerrainFlora`, on a Mac the folder `TerrainFlora` inside `$TMPDIR`) and whether inverting the map helps. If a tree is all one green in Rendered mode but coloured in Shaded mode (or the other way round), tell me which. screenshots of both modes.

### FL-9. Planting patterns

**Do and expect:** Row: select the pattern *Row along a curve*, spacing 10, and select a curve: trees stand exactly 10 m apart along it, the first at the start of the curve. Grid: pattern *Grid (orchard)*, spacing 20, species *Apple tree*, height 6: a regular grid inside the outline.

**Send back:** yes/no.

### FL-10. Units

**Do and expect:** Change *Document Properties > Units* to **feet** (and later to **millimetres**) in a new file with a terrain, plant a 10 m tree and measure it: it is 32.8 ft (or 10 000 mm) tall. In a file whose units are *None* the command refuses with a clear sentence.

**Send back:** the two measurements.

### FL-11. A lawn

**Do and expect:** Run `TerrainLawn`, select a closed curve, then one closed curve inside it as a hole. In the window press *Suggest a mixture for this climate*, set Watering *Sprinklers*, the stripe strength to 1 and *Lawn detail* to *Fine*, and read the *Yearly plan*: twelve months, a water volume, mowings per year, the seed to buy. Press *Make lawn*. Expected: a green mesh follows the terrain (zoom: it floats about 1 cm above it, no flicker), the hole is empty, in Rendered mode light and dark stripes are visible, it is on the layer `Terrain::Lawns`. Check the area printed on the command line against `Area` of the lawn mesh (they should agree). Undo removes it.

**Send back:** a screenshot and the two areas.

### FL-12. Lawn far from the origin

**Do and expect:** Move the terrain and a lawn to coordinates around 1 000 000 m (or use a terrain built from real data in a projected system) and make a lawn on it: the edges are straight and the surface is smooth (no vertex jitter: the lawn is built with double precision vertices).

**Send back:** yes/no.

### FL-13. Edit trees

**Do and expect:** Plant 30 trees (FL-5). Select all and run `TerrainFloraEdit`: the window shows the settings of the first tree. Change *Season* to *Winter* and press *Apply changes*: all trees turn bare, the command line says "30 tree(s) updated", and `_BlockManager` shows the new blocks and no unused old ones. Undo restores the leaves. Select two trees, change the height from 14 to 15 only: they are rescaled (no new block when the change is within the size tolerance) and still stand on the ground. Select one tree and change the species: it is replaced by the new species at the same place. Try selecting a tree and a lawn together: a sentence explains that they cannot be edited together.

**Send back:** the command-line text.

### FL-14. Edit a lawn

**Do and expect:** Select the lawn and run `TerrainFloraEdit`: change the grass mixture (the colours change), the cutting height (only the plan changes; nothing visible), the stripe angle (stripes turn), and the detail to *Coarse* (fewer triangles; check with `_What`).

**Send back:** yes/no for each.

### FL-15. Save, close, reopen

**Do and expect:** Save the file with trees and a lawn, close Rhino, reopen: the trees are still instances of blocks, `TerrainFloraEdit` still works on them (the records live in the object's user text), and a lawn can still be edited.

**Send back:** yes/no.

### FL-16. Cancel a long job

**Do and expect:** Plant 1000 trees at detail *High* and press Esc while the progress text runs: the command stops within a second or two, nothing is added to the file, Rhino stays responsive.

**Send back:** yes/no and how long it took to stop.

### FL-17. French

**Do and expect:** Start Rhino in French (or `_Language`): the three windows, the command-line prompts and options (*Retour*, *Quitter*) and the messages are in French; the option names typed on the command line still work in English.

**Send back:** a screenshot of the French window.

### FL-18. Scripted use

**Do and expect:** In a Rhino script (`RunScript "-_TerrainTree"` or a Python `rs.Command`) the window does not appear; the saved settings are used and the command asks for the points on the command line.

**Send back:** yes/no.

### FL-19. Speed

**Do and expect:** On your machine, plant 1000 trees at *Medium* detail in one go and report how long it took and how much memory Rhino uses before and after. The expectation is under 30 seconds and under 300 MB more.

**Send back:** the two numbers.


## Materials and sky: `TerrainMaterial`, `TerrainSky` (MA)

About 40 minutes.

Use Rhino 8 with a fresh document in metres unless the step says otherwise.

Everything below was compiled against RhinoCommon 8.0.23304.9001 and its decisions are covered by headless tests, but the Rhino-facing code has never run. Each step says what to click, what you should see, and what to send back if it differs.

### MA-1. The panel group

**Do and expect:** Run `TerrainPanel`. In the panel open the section "More" (the small arrow). You should see a heading **Materials and sky** with two buttons, **Materials...** and **Sky...**. Click Materials...: the command line asks "Select surfaces to cover with a material". Press Esc.

**Send back:** yes or no, and the button texts if different.

### MA-2. One click on a wall

**Do and expect:** Run `Rectangle`, draw 10 by 3 m on the floor, then `ExtrudeCrv` 3 m upwards with the solid option off (or draw a vertical surface with `PlanarSrf` on a rectangle in the Front view). Select the vertical surface, run `TerrainMaterial`. The command line shows the prompt with options (Material, Window, Ask, Undo, Sky, Scale ...). With a surface already selected the command should apply at once (**Red brick**). Switch the viewport to **Rendered**. You should see brick courses running along the wall, level, not tilted or mirrored, and the bricks should look about 21 cm long (compare with a 21.5 cm line drawn next to the wall).

**Send back:** a screenshot.

### MA-3. Real size in other units

**Do and expect:** Make a new document in **millimetres**, draw a 10 000 by 3 000 wall, apply the same brick. Do it again in **feet** (wall 32.8 by 9.84). The bricks must be the same real size in all three documents (a brick about 21.5 cm, 7.5 cm per course including the joint).

**Send back:** same size yes or no.

### MA-4. No units set

**Do and expect:** In a document whose units are "None", apply a material. A warning "The model has no usable length unit, so metres were assumed" must appear.

**Send back:** the exact text.

### MA-5. Roof slope

**Do and expect:** Draw a sloped rectangle (30 degrees) and apply **Clay roof tiles** (type `tile` in the Material option, or the window). The rows must run along the eaves (the horizontal edge) and the courses must climb the slope; the tile edges must not run diagonally.

**Send back:** a screenshot from above and from the side.

### MA-6. Whole building

**Do and expect:** Draw a `Box` 8 by 5 by 6 m rotated 30 degrees about Z (use `Rotate`). Select it, run `TerrainMaterial`, switch on the toggle **Auto** (so the walls and the top may differ) or just apply Red brick. The pattern must follow the rotated walls (courses level, joints vertical on all four walls) with no visible stretching at the corners.

**Send back:** a screenshot.

### MA-7. No seams

**Do and expect:** On a large wall (30 m) look at it in Rendered mode from the front. You should not see regular lines every 1.8 m (the tile repeat) other than the brick joints.

**Send back:** seams visible yes or no.

### MA-8. Textures are embedded in the file

**Do and expect:** Save the document, copy it to another computer (or, on any computer, send it to a friend and open it there), open it and switch to Rendered. The brick colour, relief and shine must still be there. In the Materials panel, the material named `Terra brick-red ...` must show textures in Base color, Roughness and Bump.

**Send back:** still textured yes or no.

### MA-9. Look in Raytraced

**Do and expect:** Switch to Raytraced for 30 seconds on the wall. The joints should look recessed (bump), the brick slightly rough. Apply **Calm water** to a plane: it should look smooth and see-through, with soft ripples. Apply **Clear glass** to a vertical plane in front of the brick: you should see the brick through it.

**Send back:** screenshots or a word on each.

### MA-10. Undo

**Do and expect:** After MA-2 press Ctrl+Z: the wall goes back to its old material. Apply again, then run `TerrainMaterial` and choose option **Undo** with the wall selected: the previous material comes back. Save, close, reopen, select the wall and run `TerrainMaterial` > Undo again after applying a new material: it must still restore the one before.

**Send back:** all three worked yes or no, and what failed.

### MA-11. Picking a face

**Do and expect:** Select one face of a box with Ctrl+Shift+click, run `TerrainMaterial`. With the setting **Split** on, only that face must become brick and the box becomes two objects (check with `SelAll`); with Split off the whole box becomes brick and a warning appears.

**Send back:** what happened in each case.

### MA-12. Say it in words

**Do and expect:** Run `TerrainMaterial` with a wall selected, choose **Ask** and type, one after another: `make the selected wall red brick, twice as big`, `20 percent smaller`, `rotate 45 degrees`, `make it shinier`, `make the wall green`, `don't make it brick`, `pierre`, `undo`. The first five must change the wall as said, the sixth and seventh must only ask a question and change nothing, the last must undo. Then with Rhino in French: `mets le mur en brique rouge`, `toit en ardoise`, `annule`.

**Send back:** anything that did the wrong thing.

### MA-13. The window

**Do and expect:** Run `TerrainMaterial` with nothing selected and press Enter. The window must open at a size that fits your screen, with a search box, a category list, the material list, a lit preview of two by two tiles, and sliders. Type `brique` in the search: bricks come first. Drag the window smaller than 700 by 450: scroll bars appear and nothing is cut off with no way to reach it. Click Apply (it asks you to pick surfaces), then *Back* (it returns to the command line where surfaces are picked) and open the window again and press *Exit*.

**Send back:** a screenshot of the window.

### MA-14. French

**Do and expect:** Set Rhino's language to French and restart. The panel group, the command prompts, the option names, the window and the messages must be French with no English left.

**Send back:** any English text you still see.

### MA-15. Sky and its direction

**Do and expect:** Run `TerrainSky`, choose **Golden hour** (the sun is low in the west, direction 262 degrees) and press **Set as the environment**. In a Rendered viewport the sky must appear as the background. Look at the model from above with the compass in view (the north direction is the one set in `EarthAnchorPoint`): the sun must be where west is. Also check that **Clear noon** puts a bright sun high in the south.

**Send back:** if it is somewhere else, send back the compass direction you saw the sun in (for example "north-east"): the plug-in then has one number to correct for the direction of the sky image.

### MA-16. Sky lighting

**Do and expect:** With a box on a plane in Rendered mode, set **Clear noon** with "Also use the sky as the lighting" on: a sharp shadow falls away from the sun. Set **Overcast**: the shadow almost disappears. Set **Moonlit night**: the scene is dark but not black.

**Send back:** a screenshot of each.

### MA-17. Document size warning

**Do and expect:** Apply 12 different materials at texture quality 2048 to 12 objects. A warning about the document growing must appear (more than 20 MB).

**Send back:** the message and the file size after saving.

### MA-18. Speed

**Do and expect:** Apply Red brick at 1024 to a selection of 200 boxes: it should take well under a minute and Rhino must stay responsive (Esc cancels). Apply Lawn grass to a 1 000 000 face mesh (a Terrain Builder terrain).

**Send back:** both times.

### MA-19. Terrain Builder objects stay verified

**Do and expect:** On a terrain built by Terrain Builder run `TerrainVerify`, apply Lawn grass with `TerrainMaterial`, run `TerrainVerify` again: it must still say VERIFIED (a material does not change the geometry).

**Send back:** the two results.

### MA-20. Settings

**Do and expect:** Open `TerrainSettings` or the wizard, Style step, **Materials and sky**: the settings of the group. Type `brick` in the settings search: the material setting is found. Set `Materials.PatternScale` to 2 with `TerrainSet` (type `Materials.PatternScale=2`) and run `TerrainMaterial`: the bricks are twice as big.

**Send back:** found yes or no, and the size result.


## Sun and shadow: `TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries` (SU)

About 45 minutes.

Use an empty file in metres unless a step says otherwise. For steps with a model, draw a box 20 m x 20 m x 20 m with corners (0,0,0) and (20,20,20) and a second box 10 m x 10 m x 8 m with corners (40,0,0) and (50,10,8).

### SU-1. The dialog opens and fits

**Do and expect:** Type `TerrainSun`. A window titled *Sun and shadow* shows "Step 1 of 3: Place and time" with the buttons Back (grey), Next and Exit. Do the small-screen test (see *Before you start* at the top of this file) and run it again: the whole window must be on the screen, the content must scroll with a scroll bar rather than be cut, and Next and Exit must stay reachable. Press Exit: nothing changes in the file.

**Send back:** a screenshot if any button is off screen.

### SU-2. Place from the Earth anchor

**Do and expect:** Type `EarthAnchorPoint`, choose *Set* and enter latitude 46.95 N, longitude 7.45 E (Bern). Run `TerrainSun`. The place must be *Automatic*, the time zone list must show *Automatic (nearest place)*, and the line under the controls must read "Sun on <date> <time> in Europe/Zurich (UTC+01:00 or +02:00)". Pick the date 2026-06-21, press *Solar noon*: the line must say azimuth close to 180 deg (south) and about 66.5 deg above the horizon; sunrise about 05:3x, sunset about 21:2x, daylight 15 h 53 min.

**Send back:** the line if it differs by more than 2 minutes or 0.3 deg.

### SU-3. Set the sun

**Do and expect:** Choose *Show the sun at this time and move the Rhino sun there* and press *Set the sun*. The command line prints the position, the twilight and golden-hour times and "The Rhino sun is now at this moment". Type `Sun` (or open the Sun panel) and check: enabled, manual control on, latitude 46.95, longitude 7.45, time zone +1, summer time on 60 minutes for June, the date and time you chose, the north angle equal to 90 (Rhino counts it from the X axis; 90 means +Y is north). Set a viewport to *Rendered* with shadows on: the two boxes must show light from the south and a shadow towards the north.

**Send back:** a screenshot of the Sun panel.

### SU-4. Restore

**Do and expect:** Run `TerrainSun`, pick *Put the Rhino sun back as it was*, press the run button. The Sun panel must show the values it had before SU-3 (the first time the plug-in moved the sun). Run `TerrainSun` again: the restore choice must no longer be offered until the sun is moved again.

**Send back:** the line the Sun panel shows before and after, if they differ from what you set in SU-3.

### SU-5. A place in the southern hemisphere

**Do and expect:** Run `TerrainSun`, choose *Manual*, latitude -33.05, longitude -71.60, leave the zone automatic (it must show America/Santiago), date 2026-12-21, press *Solar noon*. The sun must be in the north (azimuth near 0 or 360) about 80 deg high; the day about 14 h 20 min long. Change the date to 2026-06-21: the sun at noon is in the north about 33 deg high and the day about 9 h 58 min long.

**Send back:** the two readout lines (sun height, sunrise, sunset, day length) if the day length differs by more than 2 minutes or the sun height by more than 0.3 degrees.

### SU-6. A time that does not exist

**Do and expect:** Zone Europe/Zurich (place Bern), date 2026-03-29, move the slider to 02:30. Run *Set the sun*: the command line must say the clock time does not exist and use the time after the jump (03:30 summer time).

**Send back:** the command-line text.

### SU-7. Sun path diagram

**Do and expect:** With the boxes and Bern, run `TerrainSun`, choose *Draw the sun path diagram of the year*, style *Flat on the ground*, projection *Stereographic*, hour lines on. A circle with N/E/S/W labels (N pointing to +Y), twelve coloured day curves with the solstices thick, grey hour lines labelled 05h to 21h and a text for each solstice must appear on the layers `Terrain::Sun::Path`. The command line gives the path of an SVG file: open it in a browser, it must show the same diagram. Run again with *Dome around the model*: the curves must lie on a half sphere above the ground. Run `Undo` once: the diagram disappears in one step.

**Send back:** a screenshot of the flat diagram and of the dome, and the SVG file if it looks different from the drawing.

### SU-8. North angle

**Do and expect:** Run `EarthAnchorPoint`, set the north direction to 30 deg (the compass in the dialog turns). Run the diagram again: the N label must turn 30 deg counter-clockwise from +Y (towards -X); the shadows of SU-9 must turn with it.

**Send back:** what you see if the label turns the other way.

### SU-9. Shadows

**Do and expect:** Date 2026-06-21, time 16:00, action *Show the shadows*. Outlines appear on `Terrain::Sun::Shadow` on the ground (z = 0 here: the lowest point) plus a dark blue patch; the command line says what share of the ground is in shadow. Measure the length of the shadow of the tall box with `Distance`: it must equal 20 / tan(sun height) to within a few percent (the command line printed the sun height). Select the small box first and run the action again: a copy of it, a hair above the original on the layer `Terrain::Sun::Shadow view`, must show its west face in shadow of the tall box in the afternoon, its top lit and its north faces dark blue-grey, and the command line says how many objects were coloured. Choose a time before sunrise (04:00): "no direct light and no shadow", nothing is added.

**Send back:** the length you measured, the sun height the command line printed and the percentage in shadow; a screenshot of the coloured copy of the small box.

### SU-10. Shadows on terrain

**Do and expect:** Build a terrain with Terrain Builder (the tutorial `TerrainTutorial` is enough), draw a 20 m box standing on it, run the shadow action: the outlines must follow the terrain surface (they lie on it, not on a flat plane) and nothing may be hidden under it.

**Send back:** a screenshot of the outlines on the terrain.

### SU-11. Sun hours

**Do and expect:** Select the 20 m box, action *Measure the hours of direct sun*, surfaces *Facades*, first and last day 2026-03-21 (equinox), step 10 minutes. The command line prints how many points it measures; a progress percentage shows; press Esc once: "Cancelled; the document was not changed". Run it again to the end: the four walls of the box get colours (south wall the most hours, about 12 h, north wall about 0 h at 47 N in March, east and west walls about 6 h each), a legend with six classes appears at the side, the share of the area per class is printed, and a CSV with the hours is written in the folder `TerrainBuilder-sun` next to the file. With the second box 20 m east of the tall one, the west wall of the small box gets fewer hours than its east wall in the morning.

**Send back:** the numbers if the south wall differs from 12 h by more than 0.5 h.

### SU-12. Big model

**Do and expect:** Open a file with a large city or terrain (more than 200 000 faces), select a few buildings, and run the sun-hours action for a whole year with a 5 minute step. A message must say the step was made coarser (W1107) and the run must finish in a few minutes while Rhino keeps responding (the command line redraws and Esc cancels).

**Send back:** the time it took and the number of faces.

### SU-13. Series of pictures

**Do and expect:** Set the viewport you want to render, choose *Make a series of pictures*, kind *The story of a day*, 1600 x 900. For each picture the command line shows "Picture n of 9 - <moment> - <date time>", the Rhino render window opens, is saved and closes. The folder `TerrainBuilder-sun/series_...` must hold `picture-01-of-09_...png` to `picture-09-of-09_...png`, `series.json`, `series.csv` and `contact-sheet.html` (double-click it: nine pictures with captions, the sun's colour dot and temperature). The pictures must differ: low warm light at sunrise and sunset, blue at the blue hours, high white light at noon. Press Esc during the series: it stops after the picture in progress and still writes the manifest. After the series the Rhino sun is back to what it was before (the behaviour of SU-4).

**Send back:** which of the two happened: the render window was saved, or the viewport was captured instead.

### SU-14. Series kinds

**Do and expect:** Repeat with *Four seasons* in Bern (spring equinox, summer solstice, autumn equinox, winter solstice) and in Valparaiso (autumn equinox, winter solstice, spring equinox, summer solstice), and with *Equal steps* (8), *Every so many minutes* (90) and *At chosen clock times* (09:00,12:00,18:30). In Tromso (69.65 N, 18.96 E) on 2026-06-21 the day story must say "Polar day" and use the height of the sun; on 2026-12-21 it must make one picture at midday twilight.

**Send back:** the command-line text of each kind, and the Tromso day story for both dates.

### SU-15. French

**Do and expect:** Set the language to French (`TerrainSettings`, its button *Presets, log, text size and language...*, *Language*, *French*; or Rhino's language setting, Windows *Tools > Options > Appearance > Language*, Mac the *Language* entry of *Rhino > Settings*, then restart Rhino). Run `TerrainSun`: every label, button, hint, message and the SVG/CSV/manifest text must be in French ("Étape 1 sur 3 : Lieu et heure", "Retour/Suivant/Quitter", "Image 3 sur 9").

**Send back:** any English text you see.

### SU-16. Other kinds of objects and units

**Do and expect:** Make the tall box a block instance, then an extrusion, a polysurface and a SubD box: each must cast the same shadow. Set the units to feet (`Units`) and repeat SU-9: the percent in shadow is the same and the area in m2 is correct. Set the model to millimetres and repeat.

**Send back:** yes/no for each kind of object and unit, and the percentage in shadow each time.

### SU-17. Settings

**Do and expect:** Type `TerrainSettings`, search for *time zone*, *fuseau*, *latitude*, *ombre* in its search box: the `Sun.…` settings must be listed (hover one to see its tip) under the group title *Sun and shadow* / *Soleil et ombres*; changing `Sun.StepMinutes` changes the step of the next study; `TerrainSet Sun.Supersample=4` is accepted and `Sun.Supersample=9` is refused with a range message.

**Send back:** yes/no for each of the four settings checks, and the error text of `Sun.Supersample=9`.

### SU-18. Scripted use

**Do and expect:** `-_TerrainSun Action Hours Date 2026-03-21 FirstDate 2026-03-21 LastDate 2026-03-21 Enter` with a selected box runs without a dialog (the option menu shows the settings; press Enter to accept).

**Send back:** the command-line text of the run.

### SU-19. Series pictures are real renders

**Do and expect:** Run `TerrainSunSeries` with the default day story and a picture size of 640 x 360: each picture is a real render (the render window opens and closes), the files `001..` appear in the folder named on the command line, and the series ends with the line "N of M pictures saved in <folder>" **after** the last file exists. Then open **Document Properties > Render** before and after: the render size is the one you had. Run the series again from `TerrainSun` (the window, action *Series*): it uses the active viewport and says so (*Rhino renders pictures only from the TerrainSunSeries command*, then the rest of the sentence).

**Send back:** yes/no for each, the folder listing and the command-line text.

### SU-20. Shadows and pictures of a model with many solids

**Do and expect:** In a file with some hundreds of NURBS solids run `TerrainSunStudy` (*Shadows*) and `TerrainRenderImage`: Rhino shows a progress text (*Preparing the model geometry ...*) while it works, Esc cancels it, and the result is the same as before.

**Send back:** how long the preparation took and whether Esc worked.

## The city: `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport`, `TerrainCityReport` (CY)

About 50 minutes.

Before you start: open a new file and set **Document Properties > Units** to metres. Have a LAS or LAZ file of any place with LiDAR (a few hundred metres across is enough; classified or not). The plug-in ships no LAS or LAZ sample for this section: you supply the file. If you have none, get a small public tile of your own place with `TerrainProviders` (*Find data*), or ask the person who sent you this file for one. A file in feet and without a building class is a good test of the units and of the self-classification; if yours is in metres, skip the feet checks.

### CY-1. The commands exist

**Do and expect:** Type `Terrain` then Tab: `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport` and `TerrainCityReport` are listed. Type `TerrainCity` and press Enter. A window titled *Terrain Builder: city* opens on the page *1 Data*. For the steps that follow, the point-cloud files are in `terra-samples/city-lidar/` (invented cities in EPSG:28992, 32719, 32737, 6674 and 2277; write them with `terra sample terra-samples`), or use LiDAR of your own place.

**Send back:** yes/no.

### CY-2. The window fits and scrolls

**Do and expect:** Do the small-screen test (see *Before you start* at the top of this file; otherwise drag the window edge to make it as small as it will go: 760 x 520 pixels at the smallest, or 90 % of a small screen). Check: every button (*Back*, *Next*, *Exit*) stays visible, and a scroll bar appears on a page that is taller than the window.

**Send back:** the screen size and scale you used, and yes/no.

### CY-3. Add data and the coordinate system

**Do and expect:** Press *Add files...* and choose the file. If the file names its coordinate system the page says "The files name ..."; otherwise it shows a box asking for one: type the code of the coordinate system your own file's supplier states (for example `EPSG:32631` for UTM zone 31 north, or the code of the national grid or state plane zone of your place); nothing is assumed, and *Next* stays off until one is there.

**Send back:** what the page said about the coordinate system.

### CY-4. Back, Next and Exit

**Do and expect:** Press *Next* (page 2 opens), *Back* (page 1 returns with your file still listed), *Next* twice (page 3 opens, the button now reads *Build the city*). Press *Exit*: because you changed something the window asks *Leave without building?*; press *Stay*, then *Exit* and *Leave*: the command ends and nothing is added to the model.

**Send back:** yes/no.

### CY-5. Choose what to build

**Do and expect:** On page 2 try each drop-down: the level of detail, the point classes, the base. Tick and untick the five switches. Open *All settings (search)* and type *roof*, then *clôture* (or *fence*): the list narrows to the matching settings and each has a tip.

**Send back:** yes/no.

### CY-6. The advice

**Do and expect:** On page 3 the page lists in plain words what will happen: the units converted (if your file is in feet, "converted to metres"), whether the classes are used or worked out, the memory and time, and whether the area will be cut into tiles.

**Send back:** the lines you see.

### CY-7. Build

**Do and expect:** Press *Build the city*. A progress line shows each step ("Sorting ground, buildings and plants", "Fitting the roofs" ...); Rhino stays responsive. When it ends the model holds one mesh per building on layers under *Terrain Builder::City* (*Buildings*, *Sheds*, *Towers*, *Walls*, *Fences*, *Bridges* in English Rhino; *Bâtiments*, *Annexes* ... in French), roofs and walls in different colours, and the command line prints the report. The top layer is spelt *Terrain Builder* (with the *rr*), like the layer of the figures. To check that a file written with the old, misspelt name is repaired: in the *Layers* panel rename the top layer *Terrain Builder* to *Terra Builder* (one *r* less), keep its *City* layers, and press *Build the city* again: the buildings are on *Terrain Builder::City* again, no layer named *Terra Builder* is left, and *TerrainDo* with "hide the buildings" hides them in both cases.

**Send back:** the report text and a screenshot, and for the rename check the layer names after the second build.

### CY-8. Are the buildings where the data is?

**Do and expect:** Build a terrain over the same area first with `Terrain` (same data or a DEM of it) and run `TerrainCity` again, choosing the same coordinate system: the buildings stand on the terrain, wall bottoms touching the ground. In a document with no terrain they start near the document origin.

**Send back:** yes/no for both cases.

### CY-9. Undo

**Do and expect:** Press Undo once after a build: every city object disappears (and the stored city with it); Redo brings them back.

**Send back:** yes/no.

### CY-10. Esc

**Do and expect:** Start a build on a big file and press Esc while the progress text runs: it stops within a couple of seconds, nothing is added, Rhino stays responsive.

**Send back:** yes/no and how long it took.

### CY-11. Properties of an object

**Do and expect:** Select one building and open *Properties > Attribute User Text*: `Terra.City.Id`, `Kind`, `Roof`, `Height`, `BaseZ` are there.

**Send back:** yes/no.

### CY-12. Edit

**Do and expect:** Run `TerrainCityEdit`, select a building, choose *Height* and type 12: the building becomes 12 m high and only its mesh changes. Then *Roof* then *Hip*, slope 30: the roof becomes a hip roof. *Outline*: select a closed curve you drew: the building takes that outline. *Lock*: a second *Height* now says the object is locked. *Undo* and *Redo* inside the command step back and forth. Press Enter to finish; one Undo of Rhino undoes the whole session.

**Send back:** yes/no for each.

### CY-13. Update

**Do and expect:** Run `TerrainCityUpdate` straight after a build: the command says 0 replaced, 0 added, 0 removed. Change the data (replace a building's points, or delete a building's point cloud object if the source was the document), run it again: only that building is replaced, the others are not touched (select one of the others before and after and check its mesh id stays the same), and your edits and locks are kept when you answer *Yes* to keeping them.

**Send back:** the line the command prints each time.

### CY-14. Export

**Do and expect:** Run `TerrainCityExport` once for each of CityJSON, IFC, OBJ, GLTF, GLB and DXF. Open the files: CityJSON in ninja (cityjson.org) or QGIS, IFC in an IFC viewer, OBJ/GLB in Blender or any glTF viewer, DXF with `_Import` in Rhino. Each shows the same buildings, solid, roofs and walls separate. Select two buildings first and choose *Selected*: only those two are in the file.

**Send back:** what each viewer showed (screenshot of one) and any viewer that refused a file.

### CY-15. Units

**Do and expect:** Repeat CY-7 in a document set to **feet** and then **millimetres**: a 10 m high building is 32.8 ft (or 10 000 mm) high. In a document whose units are *None*, the command says it assumed metres.

**Send back:** the measured height in each.

### CY-16. French

**Do and expect:** Switch Rhino to French (the quickest way, the same on Windows and Mac: run `TerrainSettings`, press *Presets, log, text size and language...*, choose *Language*, then *French*; or change Rhino's own language: Windows *Tools > Options > Appearance > Language*, Mac the *Language* entry of *Rhino > Settings*) and repeat CY-1 to CY-7: every label, tip, option and message is in French, with no English left; option names on the command line are accent-free.

**Send back:** a screenshot of page 3 and of the command line.

### CY-17. Save, close, reopen

**Do and expect:** Save the file with a city, close Rhino, reopen: `TerrainCityEdit` and `TerrainCityReport` still work on the same city (the city is stored in the file; the sources are remembered for `TerrainCityUpdate`).

**Send back:** yes/no.


## People, animals and crowds: `TerrainFigure`, `TerrainCrowd`, `TerrainFigureEdit` (FG)

About 40 minutes.

Use a new file in metres unless a step says otherwise. Everything in the library (poses, sizes, meshes, crowds) is covered by headless tests; these steps check what only Rhino can show: the window, the click-to-place preview, block definitions, materials and textures, undo, terrain snapping and units.

### FG-1. The window opens and fits

**Do and expect:** Type `TerrainFigure`. A window titled *People, animals and crowds* shows "1  What do you want to add?" with three big buttons (A person, An animal, A crowd) and the buttons Exit at the bottom. Do the small-screen test (see *Before you start* at the top of this file) and run it again: the whole window must be on the screen. Choose *A person*: the picture of a figure appears on the left, the settings on the right with a scroll bar, and the buttons Back, Exit and *Place in the model* stay reachable. Press Back, then Exit: nothing is added.

**Send back:** a screenshot if anything is cut off.

### FG-2. A person, live picture

**Do and expect:** Choose *A person*, preset *Adult man*. Move the Age slider to 6: the picture becomes a child of about 1.15 m (the line under the picture says "6 years, 115 cm"); the head looks relatively larger and the legs shorter. Turn the *Turn* slider and press Front, Side, Back. Change Activity to *Kicking a ball*, then *Running*, *Reading, sitting*, *Lying on the back*: the picture must show that activity each time, with its ball, chair or book.

**Send back:** a screenshot of two of them.

### FG-3. Place it

**Do and expect:** Press *Place in the model*. The window closes and the command line asks "Click where the figure stands". A shaded figure follows the cursor. Click: a figure appears on the layer `Terrain Builder::Figures`, the command line says "Placed ... (height ... m). Triangles: ...". Measure its height with `Distance` from its feet to its head: it must equal the height printed within 1 cm. Run `Undo`: the figure disappears in one step; `Redo` brings it back.

**Send back:** a screenshot of the placed figure next to a 1.8 m box, and the command-line text.

### FG-4. Units

**Do and expect:** Repeat FG-3 in a file in millimetres and in a file in feet: the figure must again be 1.75 m (1750 mm, 5.74 ft) tall.

**Send back:** a number if not.

### FG-5. Block sharing

**Do and expect:** Place the same person five times (Enter at the click prompt puts it at the origin; click elsewhere each time). `BlockManager` must list one block named `TerrainFigure_...` with five instances, and the file must grow by far less than five times the size of one figure. With the setting `Figures.ReuseBlocks` = No the blocks are separate.

**Send back:** the number of block definitions in `BlockManager` and the file size after saving.

### FG-6. Colours and materials

**Do and expect:** In Rendered mode the skin, hair, shirt, trousers and shoes must show the chosen colours; open the Materials panel: materials are named `Terrain figure Skin #...` etc. and are shared between figures. Change the top colour to Red and place again: only the shirt material is new.

**Send back:** a screenshot in Rendered mode.

### FG-7. Textures

**Do and expect:** Switch on *Paint textures on the figure* (or `TerrainSet Figures.UseTexture=true`) and place a figure. In Rendered mode the skin must show a fine grain, the shirt a weave, the hair strands. The PNG is written in the folder `TerrainFigureTextures` next to the saved file (or the temp folder when the file is not saved).

**Send back:** yes/no: do the textures survive when you save the file and open it on another computer that does not have the texture folder (they are referenced by file; if they do not, say so).

### FG-8. Edit a figure

**Do and expect:** Select the figure and run `TerrainFigureEdit`. The window opens on step 2 with the same settings (age, clothes, activity). Change the age to 70 and the activity to *Walking*, press *Update the figure*: the figure is replaced at the same place and direction, still one object (check with `SelAll`). `Undo` brings the old one back. Select a box and run `TerrainFigureEdit`: the command line says it is not a Terrain Builder figure (E1323).

**Send back:** yes/no, and the command-line text if the figure could not be edited.

### FG-9. Facing

**Do and expect:** Set *Facing direction* to 90 and place: the figure must look towards +X (east of the model); with 0 towards +Y (north); with -90 towards -X.

**Send back:** a screenshot from above showing which way the figure looks.

### FG-10. An animal

**Do and expect:** Run `TerrainFigure`, choose *An animal*, Dog, pose *Walking*, move the *Moment of the movement* slider: the legs move. Try Horse > Running (gallop), Cat > Sitting, Cow > Grazing, Pigeon > Flying, Duck > Floating, Crow > Pecking. Choose a pose the species cannot take through the command line (`-TerrainFigure Species Dog Pose Fly Enter`): a note says the pose was replaced by Standing. Place a Duck floating: its waterline must be at the ground level (the lower third of the body below the plane) and a flying gull must be above the ground.

**Send back:** a screenshot.

### FG-11. Terrain

**Do and expect:** Build a terrain with Terrain Builder (`TerrainTutorial` is enough). Place three people on slopes at different heights with *Put on the terrain surface* on: each stands on the terrain surface, not at height zero. With the option off they stand at the height of the click. Place one outside the terrain: the command line says it stays at height zero (W1334).

**Send back:** a screenshot of the figures standing on the terrain and the command-line text.

### FG-12. A crowd

**Do and expect:** Draw a closed curve (a 40 m x 25 m rectangle). Run `TerrainCrowd` and select it. The window shows the top view with dots; set Density 0.3: about 300 people. Press *Place*. The command shows a progress while the figures are built (Esc cancels), then says how many people and different figures were placed. Rhino must stay responsive. Every person must stand inside the curve, no two overlapping, with different clothes, ages and sizes.

**Send back:** how the display feels when you orbit with 300 people at Medium detail (smooth, slow, unusable), and the file size.

### FG-13. Crowd arrangements

**Do and expect:** Repeat with *Walking in one direction* (flow 90): everyone walks east. *Gathering around the centre*: everyone faces the centre. *Standing in a queue*: a line along the flow direction. Profile *Children*: mostly children (some running and jumping). The same value of *Random seed (same seed, same crowd)* used twice gives the same crowd; another value gives another.

**Send back:** a screenshot of each arrangement.

### FG-14. A crowd outline that is not a polyline

**Do and expect:** Use a closed circle and a closed spline: the people stay inside; an open curve gives the message that a closed outline is needed (E1322).

**Send back:** yes/no for the circle and for the spline, and the command-line text.

### FG-15. Many people

**Do and expect:** Ask for 5,000 people in a 200 m x 100 m outline at Low detail with 20 different people. It must finish within a few minutes without freezing Rhino; Esc during the build must stop it and leave the document unchanged.

**Send back:** the time and the file size.

### FG-16. French

**Do and expect:** Switch Rhino to French and restart. The window, the buttons (Retour, Quitter, Placer dans le modèle), the activities, species, colours, command prompts, option names (type `-TerrainFigure` and look at the option list), messages and the manual chapter must be French.

**Send back:** any English text you still see.

### FG-17. Settings

**Do and expect:** Open `TerrainSettings` (or the wizard's settings list) and search `grey hair`, `percentile`, `chien`, `densité` in the search box: the `Figures.…` settings are found (hover one to see its tip). `TerrainSet Figures.Person.Age=500` is refused with a range message; `TerrainSet Figures.Person.Age=61` is accepted and the next window opens with 61. Colours as `#336699` are accepted, `Plaid` is refused.

**Send back:** the list of settings found by the search, and the error text of a refused value.

### FG-18. Manual

**Do and expect:** Run `TerrainHelp`: the chapter *People, animals and crowds* is at the end of the manual with its table of commands, in English and (after switching) in French.

**Send back:** yes/no, and a screenshot of the chapter if its pictures or tables are broken.

### FG-19. Keyboard and prompts

**Do and expect:** Run `-TerrainFigure`, press Enter at once: the figure of the saved defaults is built and you are asked to click; Esc cancels cleanly. At the click prompt Enter puts the figure at the origin.

**Send back:** the command-line text of each run.

### FG-20. Scale check against a known object

**Do and expect:** Draw a 1.9 m door (a box 0.9 x 0.05 x 2.0 m) and place a default adult next to it: the top of the head must reach about 1.75 m, below the door top; compare with an adult of 201 cm height (`Height 201` in the options): the head must touch the top of the door.

**Send back:** a screenshot.


## Say it in words: `TerrainDo` (IN)

About 45 minutes.

Use a new file in metres unless a step says otherwise. The language itself (numbers, units, times, negation, questions, plans, rotation maths, the language-model rules) is covered by headless tests with exact numbers; the Rhino layer has never been run. These steps check what only Rhino can show: the window, clicks and picks, undo, units, the objects the commands change. For every step: say yes/no and send back what is asked. Steps 1-3 need no model.

### IN-1. The window opens and fits

**Do and expect:** Type `TerrainDo`. A window titled *Terrain Do: say what you want* shows a box, a line "Example: ...", the selection line, a result area with a scroll bar, an *Online language model (optional)* section that is folded, and the buttons Back, Exit, *Undo the last plan*, *Apply the plan* (greyed). Do the small-screen test (see *Before you start* at the top of this file) and run it again: the whole window must be on the screen and every button reachable.

**Send back:** a screenshot if anything is cut off.

### IN-2. The example changes and names other places

**Do and expect:** Leave the box empty for 30 seconds: the example under it must change at least three times, and over a minute or two you should see sentences naming Valparaiso, Nairobi, Bern, Utrecht, Perth, Austin, Kyoto or Cusco. Press *Another example* and *Use this example*: the box fills. Switch to French (`TerrainSettings`, *Language*, *French*) and run it again: all labels, examples and the help are French.

**Send back:** the places you saw.

### IN-3. A plan is shown first, nothing changes before Apply

**Do and expect:** Type `add a woman of 35 walking` and press *Understand*. The result area shows "The plan" with one numbered step "Add a person (female, 35 years old, walking); you click where to put them", the line "I am sure I understood.", and "Nothing has changed yet." The Rhino document must still be empty (check with `SelAll`). Press *Back*: the plan disappears. Type it again, press *Understand*, then *Apply the plan*: the window closes, the command line asks for a point, click: a person appears on the layer `Terrain Builder::Figures`.

**Send back:** yes/no.

### IN-4. One Undo takes the plan back

**Do and expect:** Reopen `TerrainDo` and press *Undo the last plan* (it is greyed in a new session: run `TerrainDo`, ask `add a woman and a man`, apply and click twice, reopen and press it). Both people must disappear in one step, and Rhino's own `Undo` must also have a single entry named "Terrain Do: ...".

**Send back:** what `Undo` list shows.

### IN-5. Change the selected person

**Do and expect:** Place a person with `TerrainFigure` (age 35). Select it, run `TerrainDo`, type `make him 2 years older`. The plan is written in the language of the phrase (CO-65): here, in English, it says "Change the selected person: age +2 years (35 → 37 years)"; with the French phrase `rends-le 2 ans plus âgé` it says "Modifier la personne sélectionnée : âge +2 ans (35 → 37 ans)". Apply: the person is replaced at the same place and direction and looks older; `TerrainFigureEdit` on it shows age 37. Then `make her 20 percent taller` (the plan must show the new height), `give her a red jacket`, `remove the glasses`.

**Send back:** the age shown by `TerrainFigureEdit`.

### IN-6. Nothing selected

**Do and expect:** Deselect everything and ask `make him 2 years older`. The window must ask "Select a person first, then ask again" with a *Select objects in the model...* button; press it, pick the person, press Enter: the same request is read again and the plan appears. Select a tree instead and ask the same: it must say the selected object is not a person.

**Send back:** the text the window shows.

### IN-7. Plant trees

**Do and expect:** With a terrain model in the file (or any mesh), ask `plant 5 olive trees in a row`. The plan names "Olive tree" and the row. Apply: the command line asks for a row curve (or points), then the terrain if none was found; five trees appear at the right ground height. Ask `plant an oak`: the window must list several oaks as buttons; choose "English oak" and apply. Ask `plant a tree`: it asks which tree.

**Send back:** yes/no.

### IN-8. Lawn

**Do and expect:** Ask `make a lawn mowed to 30 mm`, apply, pick a closed curve: a lawn is made. Select it and ask `mow the lawn to 25 mm`, then `irrigate the lawn with drip irrigation`: the lawn is updated in place (`TerrainFloraEdit` shows 25 mm and Drip). Ask `mow the lawn to 3`: the window asks which unit.

**Send back:** yes/no.

### IN-9. The sun

**Do and expect:** Ask `set the sun to 5.30 pm on June 21`: the Rhino sun (Properties > Sun, or the document sun) moves to 17:30 on 21 June in the document's place and the command line prints the position (compare with `TerrainSun` for the same moment). Ask `set the sun to 5.30`: the window must ask "5:30 in the morning or in the evening?" with two buttons. Ask `when does the sun set in Valparaiso on December 21`: an answer line appears (nothing in the model changes).

**Send back:** the sunset time printed and whether it is plausible (about 20:55 local summer time).

### IN-10. Shadows and hours

**Do and expect:** Ask `sun hours on June 21` and `shadow study for the summer solstice` (the window must pick the right day for the hemisphere of the document's place; with no place it asks). The same results as `TerrainSunStudy` appear.

**Send back:** yes/no.

### IN-11. Materials

**Do and expect:** Select a wall surface and ask `make the selected wall red brick`: the plan names "Red brick" and "the selected objects"; apply: the wall shows brick. Ask `make it shinier`, then in the window press *Undo the last plan* twice: the earlier materials come back. Ask `all the roofs in clay tiles` with nothing selected: it applies to every roof-like surface (layers named roof/toit or sloping surfaces).

**Send back:** yes/no.

### IN-12. City

**Do and expect:** After building a city (`TerrainCity`), select a building and ask `make it 3 m taller`, `change the roof to hip`, `delete the selected building`; each is one plan and `Undo` brings the building back. Ask `export the city as CityJSON`: a file dialog opens and the document is not changed.

**Send back:** yes/no.

### IN-13. RotateToPeers

**Do and expect:** Draw four fence panels (boxes about 2 m x 0.1 m x 1.2 m) in a row, 2.05 m apart, group them or put them on one layer named Fence, and rotate the fourth by 3 degrees about its centre. Select the fourth panel and ask `rotate the selected part to line up with the other parts of the fence`. The plan must say "Turn the selected part 3.00 degrees clockwise about its own centre ... (3 other parts, same group)". Apply: the panel lines up with the others (check with `Properties` > rotation or `Dir`), its centre did not move, and `Undo` restores the 3-degree tilt. Repeat in French: `tourne la pièce sélectionnée pour l'aligner avec les autres pièces de la clôture`.

**Send back:** the panel centre before and after.

### IN-14. RotateToPeers: refusals and curves

**Do and expect:** Ask the same with one panel selected and the others in another file layer and no group: the window says it found no other parts. Select a square post (0.2 x 0.2 m): the plan fails with "as wide as it is long". Make a curved fence of panels on an arc and tilt one by 7 degrees: the plan says it follows the line through the nearest neighbours and turns it by about the right angle.

**Send back:** yes/no for each.

### IN-15. Units

**Do and expect:** Repeat IN-5 (height), IN-13 and `move it 5 ft east` / `move it 2 m north` in a file in millimetres and in a file in feet: the object must move exactly 1.524 m (1524 mm, 5 ft) east; the panel must still line up.

**Send back:** the measured distance in each file.

### IN-16. Places

**Do and expect:** Ask `go to Kyoto`, then run `TerrainLocate`: the place box already holds Kyoto's position. Ask `zoom to 47.37, 8.54` and the French `zoome sur 47,37 ; 8,54`: both give 47.37, 8.54. Ask `what data is available for Nairobi`: a line lists providers (or says none are listed).

**Send back:** yes/no.

### IN-17. Refusals

**Do and expect:** Ask `don't add a dog`, `never plant trees`, `ne ajoute pas de chien` (it says it did nothing and why). Ask `add a man without a hat` and `add a dog, not a cat`: a man with no hat, a dog only.

**Send back:** yes/no.

### IN-18. Site report, rendering and plants

**Do and expect:** Ask `give me the site report` (or `what is the weather like here`): the plan says it opens the site report window; apply: the `TerrainReport` window opens and asks before any online service is used. Ask `render an image`, `make a turntable animation`, `export the scene as glTF`, `switch to the real-time look`: the plan names the render command; apply opens it. Ask `which plants suit my garden`: the plan names the garden tools and apply opens `TerrainGarden`.

**Send back:** yes/no for each.

### IN-19. The online language model is off, and stays quiet

**Do and expect:** With the section folded as it starts, type nonsense (`frobnicate the thing`) and press *Understand*: "I did not understand ... nothing was changed". Watch the network (a firewall log or a proxy): **nothing** must leave the computer. Unfold the section: the status says the model is off. Tick *Use the online language model...* without agreeing: it says to read and agree first. Press *Show exactly what would be sent*: the text names the address and model, lists what is and is not sent, and shows the exact body without a key.

**Send back:** confirmation that nothing was sent, and the text.

### IN-20. The online language model, with your own key

**Do and expect:** Only if you want to test it: set the environment variable `TERRAIN_LLM_API_KEY` to your own key, restart Rhino, tick the agreement and the switch, and type a sentence the grammar cannot read (`a good boy resting on his haunches`). The window must show a plan marked "I think I understood. Please check the plan." (never "I am sure"), nothing is applied before *Apply the plan*, and *Requests sent so far* rises to 1. A sentence the grammar understands must not be sent (the counter stays). Remove the variable: the status says no key was found.

**Send back:** yes/no and the counter.

### IN-21. Scripted use

**Do and expect:** In a script or with `-TerrainDo`, the command asks "Type your request", prints the plan, then offers Apply / Cancel (in French: Appliquer / Annuler). Cancel leaves the document unchanged.

**Send back:** yes/no.

### IN-22. Cancelled picks

**Do and expect:** Ask `add a woman`, apply, and press Esc at the point prompt: the command says nothing was added and the Undo list has no stray entry. Do the same with `plant 3 ginkgos`.

**Send back:** yes/no.

### IN-23. Undo and roll-back of a plan

**Do and expect:** Draw a box (A). Type `TerrainDo`, type `plant 3 trees` and, on the plan window, *Apply* (place the points when asked). Then click *Undo* in the window: the trees are gone, **box A is still there**. Now type a request with two steps where the second cannot work (for example `plant 3 trees and make the city of bricks` in a file with no city): Terrain Builder says the first step was taken back and the document is as before; if something could not be taken back it says so and names it, and Rhino's own `Undo` then returns to the state before the command. Apply two plans in one window and press *Undo* once: only the second plan goes.

**Send back:** yes/no for each, and the command-line text of the failed plan.

### IN-24. A step that starts another command

**Do and expect:** In `TerrainDo` type `show the site report` and apply: the message says the report window opens **as soon as this command ends**; after you close the plan window the report window opens.

**Send back:** yes/no.

### IN-25. The whole sentence on the command line

**Do and expect:** `-_TerrainDo` and type `add 10 olive trees near the river` (with spaces): the plan lists "Plant 10 × Olive tree; you pick the area" and says that "near the river" only tells you where to click (the whole sentence was read, not only `add`). With just `add 10 trees` the answer is the question "Which tree?", because the species is not named. Same for the question in `TerrainMaterial` (*Ask*).

**Send back:** yes/no.

## Plants and gardens: `TerrainGarden`, `TerrainGardenSchedule` (PL)

About 40 minutes.

Before you start: Rhino 8 open, a new file in metres with a terrain built by `Terrain` (any place; or a plain surface you can select). Nothing needs the internet. The plant table is a curated approximation; you are checking the program, not the botany. Steps PL-1 to PL-18. For each step send back what is asked.

### PL-1. The window opens

**Do and expect:** Type `TerrainGarden`. A window titled *Garden planner* opens with the heading *1. The site*, an intro line, drop-downs and check boxes, a grey line that tells the climate class, hardiness zone, region, rain and frost dates, an expander *More settings* with a search box, and the buttons **Exit**, **Back** (greyed), **Reset this page** and **Next**. Make the window as small as it goes (and do the small-screen test, see *Before you start* at the top of this file): it scrolls, nothing is cut off.

**Send back:** a screenshot at the smallest size.

### PL-2. A place the program knows

**Do and expect:** In a file whose terrain sits at Utrecht, Kyoto, Valparaiso or Nairobi (use `TerrainLocate` first, or the document's earth anchor point), the grey line gives a plausible class and zone (for Utrecht Cfb, zone 8; for Nairobi Cwb, zone 10) and the region (Europe, East Asia, Temperate South America, East Africa). Change *Climate of the site* to another class: the line changes at once.

**Send back:** the grey line for two places, and any that looks wrong.

### PL-3. No position: the window asks

**Do and expect:** In a new file with no terrain and the earth anchor point at its default, run `TerrainGarden`. The window asks for the latitude (it never assumes a country); *Next* stays greyed until you type one (try `-33.05`).

**Send back:** yes/no.

### PL-4. Pick plants and suggest

**Do and expect:** Press *Next* to *2. The plants*. Type `lavender` then `lavande` then `quercus`: the list follows. Select a plant: the information box shows height, hardiness, light, water, where it is native, the suitability line for the site and the confidence of the row. Press *Add*; set its share and number; press *Remove*. Press *Suggest plants*: about ten plants appear, one per genus, in three layers. Tick *Native plants only* on page 1 and suggest again: only native plants appear.

**Send back:** a screenshot of the list and the chosen plants.

### PL-5. Back and Exit

**Do and expect:** On each page after the first press *Back*: you return one page (on the first page *Back* is greyed); press *Exit* at any time: the command ends with nothing created. After you have drawn the bed outline, press Enter instead of selecting a curve at the first prompt: the command ends without creating anything.

**Send back:** yes/no.

### PL-6. Layout and calendar pages

**Do and expect:** Press *Next* to *3. The layout* and change the style, view, density, size at planting, age and detail; then to *4. The calendar*: a table with twelve months and the tasks of each month, and a line with the number of tasks.

**Send back:** a screenshot of the calendar page.

### PL-7. Draw the bed

**Do and expect:** Press the last button (*Draw the bed*). The command line asks to *select the closed curve that outlines the garden bed*: draw a closed curve of about 8 by 5 metres on the terrain first (or select one), then select it. It asks for island curves (press Enter for none). If the terrain was not made by Terrain Builder it asks you to select the surface or mesh.

**Send back:** the command-line text.

### PL-8. The result

**Do and expect:** Expected: a brown ground patch on the layer `Terrain::Garden beds` and many plants on `Terrain::Plants`, standing on the terrain (not floating, not buried) and all inside the curve, with the tall plants at the back and a natural look. The command line prints warnings (if any), *Planted N plants in the bed*, a line with the pollinator value and the share of native plants, and *The garden calendar has N tasks for N plants*. Use the Rendered display mode: leaves, flowers and soil have materials.

**Send back:** a screenshot in Rendered mode and the command-line text.

### PL-9. Shared blocks

**Do and expect:** Open Rhino's BlockManager (`BlockManager`): there are definitions named `Terra.Plants.<species>.v<variant>.h<size>...`, far fewer than plants. Edit one block (move a vertex or change its colour) and press *Update*: every plant that uses it changes.

**Send back:** the number of plants and the number of block definitions.

### PL-10. Undo

**Do and expect:** Run `Undo` once: the whole bed (patch and plants) disappears; `Redo` brings it back. The block definitions stay or go without error.

**Send back:** yes/no.

### PL-11. Seasons and hemispheres

**Do and expect:** Run again with the *Show the garden after (years)* set to 5 and the date (under *More settings*) 2027-01-15 in a model at a northern place: deciduous plants are bare and perennials cut back; for a model at a southern place the same date shows them in full leaf; change the date to 2027-07-15 and the pictures swap. Set the age to -1: every plant is fully grown, and larger.

**Send back:** two screenshots (northern and southern, same date).

### PL-12. Feet and other units

**Do and expect:** Set the model units to feet (Document Properties) and run the command with the same bed: the plants have the same real size (a lavender about 0.6 m tall is about 2 feet tall). Then try millimetres and centimetres.

**Send back:** yes/no for each unit.

### PL-13. A bed with an island and a bent outline

**Do and expect:** Draw a kidney-shaped bed with an island curve inside: no plant is inside the island or outside the outline, and the plants keep away from the edge by the *Free edge* setting.

**Send back:** a screenshot.

### PL-14. Warnings

**Do and expect:** Choose a coconut palm and a butterfly bush for a bed in a cold place and a thirsty plant in a dry place: the command line prints warnings W1069 (not hardy), W1070 (invasive in the region) and W1071 (needs watering), each in plain words with a fix. Press *Esc* while a large bed is being prepared: the command stops and leaves the document unchanged.

**Send back:** the warning lines.

### PL-15. The calendar command

**Do and expect:** Select the bed (or run with nothing selected) and run `TerrainGardenSchedule`. A window shows the calendar page only, with *Back*, *Exit* and *Save the calendar*. Choose *Both files*: two save dialogs ask for a spreadsheet file and a calendar file. Open the CSV in a spreadsheet (dates are year-month-day) and the ICS in your calendar app: all-day events, each with a note.

**Send back:** both files.

### PL-16. French

**Do and expect:** Set Rhino to French and restart: the window, the buttons (*Retour*, *Quitter*, *Suivant*, *Dessiner le massif*), the command prompts, the warnings and the calendar notes are in French; plant names show French names where known and the Latin name otherwise.

**Send back:** a screenshot of the plants page and the calendar page in French.

### PL-17. Reopen the file

**Do and expect:** Save, close and reopen the document; run `TerrainGardenSchedule` again: it finds the bed and gives the same calendar (the recipe is stored in the document). Select one plant object and read its user text (`Properties > Attribute User Text`): `Terra.Plants.Kind` and `Terra.Plants.Data` are there.

**Send back:** yes/no.

### PL-18. Scripted use

**Do and expect:** Type `-_TerrainGarden` in a script (or run it from a macro): it uses the last saved settings without opening the window.

**Send back:** the command-line text.


## Site data and report: `TerrainReport`, `TerrainEnvCache` (EV)

About 40 minutes.

Use Rhino 8 with a fresh document unless the step says otherwise. Steps EV-3 and EV-4 need the internet and are the first time the readers meet the real services: nothing in this module was ever run against them.

### EV-1. The command and the window

**Do and expect:** Type `TerrainReport` and press Enter. A window titled *Site data and report* opens on "Step 1 of 3: Where is the site?". *Back* is greyed out; *Next* and *Exit* are visible. Resize it small (and do the small-screen test, see *Before you start* at the top of this file): a scroll bar appears, the buttons stay visible, the window never becomes smaller than the buttons.

**Send back:** a screenshot at the smallest size.

### EV-2. Nothing goes online by default

**Do and expect:** In a new profile (or after `TerrainSet Env.OnlineConsent=false`) go to page 2. The box *Allow Terrain Builder to use the internet for site data* is **not** ticked and *Work offline* is not ticked. The text under *What going online means* lists the services (Open-Meteo, ISRIC SoilGrids, USGS), what each receives and its licence. Page 3 shows the line "Online use is not allowed: only saved copies and calculation are used." Press *Make the report* without ticking anything. Expected: a report opens in the browser; the parts that need the internet say "This part could not be loaded" with message E1050; the time zone, the sunrise and sunset and the day lengths are there. While it runs, watch the network (a network monitor: Windows Resource Monitor, macOS Activity Monitor > Network; or simply disconnect the network): nothing is sent.

**Send back:** the command-line text and the report page.

### EV-3. The first online report

**Do and expect:** Tick the permission, keep rounding at 2 decimals, set the place to coordinates you know (Austin: 30.27, -97.74; or Nairobi: -1.29, 36.82) and press *Make the report*. Expected: a progress text on the command line (Esc must stop it, see EV-9), then the report with the weather now, a forecast of 7 days, a climate diagram, a wind rose, the soil and the hazards; the *Network use* section lists the five addresses (and the coordinates in them are rounded).

**Send back:** the text of any message that says "could not be understood" (E1052) or "did not answer" (E1054), and the report page. This is the first time the readers meet the real services.

### EV-4. Numbers that you can check

**Do and expect:** In the report compare with something you know about the place: the time zone and its offset, sunrise and sunset today (a weather site), the elevation (within about 30 m for flat ground), the climate zone (for example Cfa for Austin, Cfb for Nairobi), the monthly temperatures and rain (within a few degrees and about 20 percent of a local table; the values are for a 9 to 25 km grid cell).

**Send back:** the differences that look wrong.

### EV-5. Saved copies and offline

**Do and expect:** Make the same report again: the command-line text says 0 requests went over the network and *Data sources* says "saved copy of ..." (the weather is asked again after one hour). Now tick *Work offline* and make it again: the numbers are the same and nothing is sent. Run `TerrainEnvCache`, *Show what is saved*: it lists the number of files, the size and the folder.

**Send back:** the command-line text.

### EV-6. Offline with nothing saved

**Do and expect:** Run `TerrainEnvCache`, *Delete the saved copies* (answer Yes), then make a report with *Work offline* ticked. Expected: message E1051 "Offline mode is on and no saved copy exists" for each part, the report still has the time zone and the sun, and the climate part says that no climate data was loaded and that the bundled world map of climate classes puts the place in a class (for example Cfb for Nairobi), "an indication, not the measured climate of the site"; over the open sea (try latitude 0, longitude -30) it says the climate zone is "unknown offline" and that nothing is guessed from the latitude. Nothing is sent.

**Send back:** the command-line text.

### EV-7. Places everywhere

**Do and expect:** Make the report for: Valparaiso (-33.04, -71.62; southern hemisphere: the season now must be summer in December and the warmest months January and February), Kyoto, Bern, a place in Tromso (69.65, 18.96: in December the report says polar night and a day length of 0 h; in June 24 h), and a place near the antimeridian (-17.7, 178.0 and -17.7, -179.9: both give the zone Pacific/Fiji). Also set *Where the place comes from* to *A place name* and type `Utrecht`, then `Nairobi`: known places work without the internet; a small town that is not in the built-in list needs the permission and says so before it goes online.

**Send back:** a line per place with what looked wrong.

### EV-8. The Earth anchor point

**Do and expect:** In the Rhino command `EarthAnchorPoint` (a window with the latitude, longitude and elevation; the same data is also on a page of *Document Properties*) set a latitude, longitude and elevation (metres). Run `TerrainReport` with *From the Rhino file*: the place and the elevation are those of the anchor, the elevation service is not asked (the *Network use* section lists four addresses, none for the elevation), and the weather addresses contain `&elevation=`. With no anchor and no Terrain Builder model the window says the place is not known and asks for coordinates.

**Send back:** the command-line text.

### EV-9. Esc

**Do and expect:** Start a report with the permission on and press Esc while the command line shows the loading text: the command stops within a second or two, says the report was cancelled, writes nothing and leaves Rhino responsive.

**Send back:** yes/no and how long it took to stop.

### EV-10. Back and Exit

**Do and expect:** On page 3 press *Back* twice: the settings you typed are still there. Change a setting and press *Exit*: a question asks whether to leave; answer No, then Yes: nothing is written.

**Send back:** yes/no.

### EV-11. Units

**Do and expect:** Make the report in metres and then in feet and in millimetres (the file units): the note added to the model (`Add a text note to the model`) is always about 4 m high on the layer `Terrain::Site`; measure it. Set *Units in the report* to Imperial: degrees Fahrenheit, inches, miles per hour and feet appear in the report, and the JSON data stays in metric units.

**Send back:** the measured height and a screenshot of the Imperial report.

### EV-12. Summary in the file, Undo

**Do and expect:** With *Keep a summary of the site in the Rhino file* on, run `TerrainReport`, then `_What` or Document Properties > Document User Text: the keys `Terra.Env.Summary` and `Terra.Site.TimeZone` exist. Run `TerrainSun`: the time zone it uses is the one of the report. `Undo` removes the keys (and the note, if any).

**Send back:** yes/no.

### EV-13. The verification report of the build

**Do and expect:** Build a terrain (`TerrainTutorial` is enough), then run `TerrainReport` and press *Open the verification report of the last terrain build instead*: the verification report opens as it did before. In a script (`-TerrainReport`) the option list offers *Report* and *BuildReport*.

**Send back:** yes/no.

### EV-14. French

**Do and expect:** Start Rhino in French. The window, its buttons (*Retour*, *Quitter*, *Établir le rapport*), the consent text, the command-line prompts and the report (make it with the French interface) are all in French, with the decimal comma; the option names typed on the command line still work in English.

**Send back:** a screenshot of the French window and the first lines of the French report.

### EV-15. Scripted use

**Do and expect:** In a script (`-TerrainReport` through `RunScript` or Python `rs.Command`) the window does not appear: you get the action list and then a menu of the settings; Enter makes the report with the saved settings. The report is not opened in the browser.

**Send back:** yes/no.

### EV-16. Settings search

**Do and expect:** Open the settings list or *More settings* on page 3 and search `consent`, `soil`, `météo`, `earthquake`: the `Env.*` settings are found, each with an English and a French tip; `TerrainSet Env.PrivacyDecimals=9` is refused with the range 0 to 4. A settings preset you save (`TerrainStylePreset` or the preset list) does not contain `Env.OnlineConsent` or the place.

**Send back:** yes/no.

### EV-17. The command line

**Do and expect:** In a terminal opened in the unzipped offline folder (Windows: `terra` is `terra.exe` or `terra.cmd`; Mac: `./terra`; see CO-4 for the .NET 8 Runtime they may need): `terra env --lat 52.09 --lon 5.12` prints a text report with E1050 messages and exit code 3 (nothing is allowed); `terra env --lat 52.09 --lon 5.12 --online --out report` writes the files; `terra env providers` lists the services and the consent text; `terra env cache --clear` empties the saved copies.

**Send back:** the output and the exit codes.

### EV-18. The charts

**Do and expect:** Open the HTML report in a dark-mode browser and print it: the climate diagram and the wind rose are readable in both, the page fits a phone width, nothing is loaded from the internet (open the browser's network panel).

**Send back:** a screenshot of the dark-mode page.


## Pictures and scenes: `TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView` (RN)

About 60 minutes.

The Rhino layer of this module has never run: it was compiled against RhinoCommon 8.0.23304.9001 and everything it decides is tested without Rhino. Use an empty file in metres unless a step says otherwise. For a model, run `TerrainTutorial` (or build any terrain with `Terrain`), and draw a box 12 m x 9 m x 8 m on it with `Box` (corners (0,0,0) and (12,9,8) if the terrain is flat). Pictures go to the folder `TerrainBuilder-render` next to the saved file.

### RN-1. The window opens and fits

**Do and expect:** Type `TerrainRenderImage`. A window titled *Render* shows "Step 1 of 3: Place and time" with the buttons Back (grey), Next and Exit. Do the small-screen test (see *Before you start* at the top of this file) and run it again: the whole window is on the screen, the content scrolls, Back and Exit stay reachable on every step. *Exit* closes with nothing changed.

**Send back:** a screenshot of each step at that scale.

### RN-2. Place and time are the sun's

**Do and expect:** `EarthAnchorPoint` > Set, latitude 46.95 N, longitude 7.45 E (Bern). Run `TerrainRenderImage`: the place says *Automatic*, the zone list shows *Choose for me*, and the line under the controls reads like the one of `TerrainSun` (sun height, direction, sunrise, sunset). Pick *Manual*, latitude -33.05, longitude -71.60 (Valparaiso), date 2026-12-21, press *Solar noon*: the sun must be in the north, about 80 degrees high.

**Send back:** the two readout lines.

### RN-3. A first picture

**Do and expect:** Step 2: *A realistic picture of the model*, Next. Step 3: Quality *Draft*, width 960, view *Aerial*. The window shows "Estimated time: about N seconds. The scene has about M triangles." Press *Make the picture*. The command line shows the estimate, then progress in percent, then "Saved ...png". The PNG opens in your image program: terrain, the box, a sky behind, shadows.

**Send back:** the picture, the estimate and the real time it took (stop-watch).

### RN-4. The shadow is where the sun is

**Do and expect:** For Bern, 2026-06-21, 15:00, view *Top*: the shadow of the box falls towards the north-east side (away from the south-west sun). Now `EarthAnchorPoint` and set the north direction to 90 degrees; render again: the shadow turns with it by 90 degrees. Also switch to Valparaiso at 2026-06-21 15:00: the sun is in the north-north-west (about 25 degrees high) and the shadow is long and falls to the south-south-east.

**Send back:** the three pictures and which way each shadow points.

### RN-5. Esc cancels

**Do and expect:** Start a *Best* picture of 3840 pixels, press Esc after a few seconds. The command line says the render was cancelled, no file is written, Rhino stays responsive during the work (you can orbit a view while the percentage runs), nothing in the document changed (`Undo` list unchanged).

**Send back:** what happened.

### RN-6. Materials

**Do and expect:** Select the box, `TerrainMaterial`, *Red brick*. Render at *Good*: courses of brick, level, about 21 cm long (compare with a 21.5 cm line you draw next to the wall); the roof of a second box with *Clay roof tiles* shows tiles; a pane (`PlanarSrf` on a rectangle) with the Rhino *Glass* material is clear and reflects the sky.

**Send back:** the picture.

### RN-7. Trees follow the date

**Do and expect:** `TerrainTree`: an oak (*Quercus robur*) 12 m high, planted at (30,0,0). Render 2026-01-15 at latitude 47: the tree is bare; 2026-07-15: full green; 2026-10-25: autumn colours; then set the place to latitude -33 (Valparaiso) and 2026-01-15: full green (southern summer). The tree in the Rhino view does not change.

**Send back:** the four pictures.

### RN-8. People

**Do and expect:** `TerrainFigure`, an adult of 35 years next to the box door, and `TerrainCrowd` in a closed curve. They appear in the picture with skin, hair and clothes, standing on the ground, at the height typed (compare with the 1.75 m height of the figure in the Rhino view).

**Send back:** the picture.

### RN-9. Snow

**Do and expect:** Place Oslo (59.91 N, 10.75 E), 2026-01-15 noon: the ground, the roofs and the trees are white, the walls are not, people are not. The command line says that snow covers some percent of the ground. Nairobi (-1.29, 36.82) on the same date: no snow. Switch *Show snow* off in Oslo: no snow.

**Send back:** the three pictures.

### RN-10. Night and twilight

**Do and expect:** Oslo 2026-12-21 at 12:00 gives a very low sun and a warning (W1087 appears only when the sun is below the horizon: try 02:00 for the warning). At 02:00 the picture is dark but not black. Sunset time (use the *Sun* readout) minus 20 minutes gives a warm light.

**Send back:** the pictures.

### RN-11. Views

**Do and expect:** *The active Rhino view* with a Perspective view looks like that view; with a Parallel (Top) view it is a flat orthographic picture; *Street level* stands at the edge at 1.7 m; *Panorama* gives a 360 degree picture (twice as wide as high). A narrow lens (`Camera` > lens length 100 mm in the view) gives a narrow view.

**Send back:** four pictures.

### RN-12. Units and shift

**Do and expect:** Repeat RN-3 in a file set to millimetres (`Units`), then feet, with the model scaled to the same real size: the picture is the same and the sizes (a 1.75 m person next to the box) are right. In a file whose terrain lies at large map coordinates (x about 650000, y about 6860000, as in a national grid) the picture has no jitter or wobble on edges.

**Send back:** the pictures and the units used.

### RN-13. Selected objects only

**Do and expect:** Select only the box and render: only the box (and the ground to the horizon) appear. Hide the terrain layer: the picture follows what is visible.

**Send back:** the pictures.

### RN-14. Other objects and blocks

**Do and expect:** A red `Sphere` with a Rhino material of 50 % transparency, a polysurface, an extrusion, a SubD box and a block instance of the box (`Block`, then `Insert` twice with a rotation) all appear, in the colours of their materials, with the block copies rotated correctly.

**Send back:** the picture.

### RN-15. A turntable

**Do and expect:** `TerrainRenderAnimation`, *Turntable*, 12 pictures, *Draft*. The folder gets `frame_0001.png` to `frame_0012.png`, `frames.csv` and `animation.png`: open `animation.png` in a web browser: it plays one full turn. Run it again: the folder name gets -2, nothing is overwritten.

**Send back:** whether it plays and turns once.

### RN-16. A year of seasons

**Do and expect:** *A year*, 12 pictures, trees from RN-7 present, place Kyoto (35.01 N, 135.77 E), start 2026-01-01: bare, then budding, green in summer, colours in October-November, bare again, snow in January and February only if the model is high enough (Kyoto city rarely has snow: that is correct). Then Valparaiso: the same sequence six months shifted.

**Send back:** `animation.png` or six frames.

### RN-17. A day

**Do and expect:** *A day*, 12 pictures at Bern 2026-06-21: the first picture is twilight, the sun rises in the east (right side of a south-looking view) and sets in the west; the shadows rotate and shorten, then lengthen. `frames.csv` lists the sun height of each picture. Esc after 5 pictures: the five pictures and `animation.png` of five frames remain.

**Send back:** the strip of pictures.

### RN-18. A 3D file

**Do and expect:** `TerrainExportScene`, *GLB*, then *glTF*, *USDZ*, *USDA*. Open the GLB in any glTF viewer (for example https://gltf-viewer.donmccurdy.com, or Blender): terrain, the brick box with bricks, trees, people, the sun's light and shadow direction as in the picture. Open the USDZ on an iPhone or Mac (Quick Look): it opens, materials are there. Open the glTF in Blender (*File > Import > glTF*): the objects have the right size (the box is 12 m by 9 m) and the Sun lamp points as the sun does.

**Send back:** a screenshot of each viewer and any error message.

### RN-19. Simplify far objects

**Do and expect:** Plant 200 trees (`TerrainTree` scatter) and export with *Simplify far objects in the file* on and off: the file with it on is clearly smaller and the picture from the same view is nearly the same.

**Send back:** both file sizes.

### RN-20. The animation in the file

**Do and expect:** Export a GLB with *Put the animation in the file* and the turntable: the viewer (for example the Blender timeline or the glTF viewer's animation menu) plays a camera orbit; with *A day* the sun rotates.

**Send back:** what plays.

### RN-21. The real-time look

**Do and expect:** `TerrainLook` for Bern 2026-06-21 08:00: the Rhino sun moves (Sun panel shows the date, time, place and manual control on), the background becomes a sky of that moment, the active view switches to *Rendered*, the box casts a shadow. Choose *Raytraced*: the view switches to Raytraced. `TerrainSun` > *Put the Rhino sun back* restores the sun.

**Send back:** whether `Undo` after `TerrainLook` brings the background and the sky lighting back to what they were (they may not: the sky is an environment you can change in the Environment settings). If the sun looks to come from the wrong compass direction in the Rendered view, also send the direction you see (for example "from the south-west") and the place and time you used.

### RN-22. Levels of detail

**Do and expect:** `TerrainLodView` in a view of a large scene: boxes appear around the objects, green near, yellow, orange, red far; the command line says how many objects are at each level and how many triangles the picture would use. Press Enter: the boxes vanish and nothing in the document changed.

**Send back:** a screenshot and the line.

### RN-23. A big model

**Do and expect:** Open a file with 500 000 or more faces, run `TerrainRenderImage` at *Draft*: a message says the scene was simplified (W1085) or warns about memory (W1098), the run finishes, Rhino stays responsive, memory stays reasonable. A scene of more than 60 million triangles is refused with E1099 and no crash.

**Send back:** the messages, the time and the memory in the Windows Task Manager or the macOS Activity Monitor.

### RN-24. French

**Do and expect:** Set the language to French (`TerrainSettings`, its button *Presets, log, text size and language...*, *Language*, *French*; or Rhino's language setting and a restart). Run `TerrainRenderImage`: every label, hint, button, estimate, message and the command-line text are in French ("Étape 1 sur 3 : Lieu et moment", "Retour/Suivant/Quitter", "Durée estimée").

**Send back:** any English text you find.

### RN-25. Settings and scripts

**Do and expect:** `TerrainSettings`, search *neige*, *snow*, *glb*, *flou* in its search box: the `Render.…` settings are listed (hover one to see its tip) under the group *Render and export* / *Rendu et export*; `TerrainSet`, then `Render.Quality=Best` (or just `Render.Quality`, then `Best` when asked) changes the preselected quality of the next window. Scripted: `-_TerrainRenderImage Action Image Quality Draft Enter` shows the option menu (press Enter) and renders without a window.

**Send back:** what you see.

### CO-60. The footprint file is a standard GeoJSON file

**Do and expect:** With a terrain built for a place of your own in any country (for example around Utrecht, Valparaiso, Nairobi or Kyoto), draw a closed curve on it and run `TerrainFootprint`, select the curve. The command works as in CO-35 (the area, the ground heights, the outline on the layer `Terrain::Footprints`). Open the file `footprints-<job>.geojson` that it wrote next to the saved file in a text editor: it must start with `{"type":"FeatureCollection","name":"footprints","sourceCrs":"EPSG:...`, there must be **no** `"crs"` member, and the numbers of the first corner must be a longitude and a latitude of your place (for Utrecht about `5.1` and `52.09`), not metres. Drag the file into a web map viewer (geojson.io, QGIS): the outline must land on your place. Run `TerrainFootprint` again on the same curve: the outline in Rhino is replaced, not doubled, and lies on the same place.

**Send back:** the first 300 characters of the file and whether the outline landed on the right place in the viewer.

### CO-61. `terra.exe` on a computer that enforces App Control (Windows only)

**Do and expect:** On a Windows computer that enforces App Control for Business (on a Mac or any other computer write SKIP: there is no equivalent folder), unzip the offline folder, open a terminal in it and run `terra.exe --version`, then `terra.exe audit tutorial\Synthetic_UTM35S_metres.tif`. Expected, if the package is signed and the policy trusts the signature: `terra 1.0.2` and the audit lines. If the package is unsigned: Windows refuses `terra.exe` (that is the policy working, say so). Then, whether it started or not, look in `%TEMP%\.net` (on a Mac there is no such folder) and in the folder named by the environment variable `DOTNET_BUNDLE_EXTRACT_BASE_DIR` if you have set one. `docs/APP_CONTROL.md` (section 6) says `terra.exe` extracts nothing to disk, so no folder `terra` should appear there; `terra package check-folder` has read that from the file, this step is the only run.

**Send back:** the text printed, whether Windows refused the program (the exact message), and whether a folder named `terra` appears under `%TEMP%\.net` (Windows only; on a Mac write SKIP).

### CO-62. The manual keeps the chapters of the other libraries; the height choices read honestly

**Do and expect:** (a) In Rhino 8 run `TerrainHelp` (or `TerrainManual`) and open the manual page: besides the main chapters it has the chapters of the natural-language commands (`TerrainDo`), of the people, animals and crowds, and of rendering. The manual now looks for those libraries by their names instead of opening every `Terra.*.dll` of the plug-in folder, so a chapter missing here is the result to send back. (b) In `TerrainSettings` search *heights*: *What the source heights mean* offers *Heights as supplied (no conversion)* and two conversions whose labels say that the model is chosen by the place (the world geoid EGM96 is built in, a national grid where one exists); the tip says the same and *Height conversion grid* names EGM96, the file of a national grid listed for your place, or the file of your own grid. (c) Run `TerrainHeights`: the *Mode* list shows the same three labels (not words such as Ign69AsSupplied) in English and in French.

**Send back:** yes/no for the three chapters in (a), a screenshot of (b), the command-line text of (c).

### CO-63. The panel offers the city, trees, lawns, garden, people, sun, site report, pictures, materials and the words command in two lists

**Do and expect:** Open the panel (**Panels > Terrain Builder**). Under the big buttons find the heading *What do you want to do?* with two drop-down lists, *Kind of work* and *Tool*, and a *Start* button. Open the first list: it holds, in this order, *Data*, *Build*, *Inspect*, *City (buildings)*, *Materials and sky*, *Trees, lawns and garden*, *People and animals*, *Sun and shadows*, *Site data and report*, *Pictures and 3D scenes*, *Output*, *In words*, *Tools*. Choose each kind in turn: the second list changes (for example *City (buildings)* gives *City from LiDAR...*, *Update the city...*, *Edit a building...*, *Export the city...*, *City report*) and the sentence under the lists changes to what the chosen tool does and names its command. Press *Start* for: *City from LiDAR...* (`TerrainCity` starts), *Add a tree...* (`TerrainTree`), *Add a lawn...* (`TerrainLawn`), *Plan a garden...* (`TerrainGarden`), *Add a person or animal...* (`TerrainFigure`), *Put the sun...* (`TerrainSun`), *Site report...* (`TerrainReport`), *Render a picture...* (`TerrainRenderImage`), *Materials...* (`TerrainMaterial`), *Say it in words...* (`TerrainDo`); cancel each one with Esc. Also open the collapsed *More tools* section: every kind of work is a heading there with its buttons. In a French Rhino every name and sentence is French (*Ville (bâtiments)*, *Arbres, pelouses et jardin*, *Personnes et animaux*, *Soleil et ombres*, *Données et rapport du site*, *Images et scènes 3D*, *Avec des mots*). Make the panel narrow and the screen 1366 x 768 at 150 %: the lists and the button stay usable and the panel scrolls.

**Send back:** a screenshot of the two lists open for *City (buildings)* and for *Pictures and 3D scenes*, and for each *Start* above yes/no (did the right command start?); a screenshot of the panel in French.

### CO-64. The finish card of the wizard: add to your terrain, and Back and Exit in every window of one page

**Do and expect:** (a) Build a small terrain with the wizard (`Terrain`). When the result card appears, find the heading *Add to your terrain* with the same two lists, limited to *City (buildings)*, *Materials and sky*, *Trees, lawns and garden*, *People and animals*, *Sun and shadows*, *Site data and report*, *Pictures and 3D scenes*, *Output* and *In words*. Choose *Sun and shadows* then *Put the sun...* and press *Start*: the card closes and `TerrainSun` starts. Build again, and press *Back* on the card: the wizard opens again with your settings; press *Exit*, or Esc, on the card: it closes. At 1366 x 768 and 150 % the card scrolls (it has a scroll bar) and its *Back* and *Exit* buttons stay in view. (b) In the wizard open *Show every setting as a list*: the window has *Back* and *Exit* (and no *Close*); *Back* returns to the wizard with your changes kept, *Exit* closes it and then asks the usual question of the wizard's own *Exit* when something changed. (c) Run `TerrainSettings` (typed): *Back* and *Exit* both end the command; *Presets, log, text size and language...* still opens the option menu. (d) In the wizard press *Find data for my place*: the window has *Back*, *Exit* and *Show the data for this place*; *Back* returns to the wizard, *Exit* leaves the wizard. (e) Open the colour ramp editor (`TerrainRampEditor`, or the pencil of the *Colour ramp* setting): *Back* closes it without changing the ramp, *Exit* too (and, inside the wizard, leaves the wizard), *OK* keeps the ramp. (f) Run `TerrainMaterial`, choose *Window* on the command line: the window has *Back* and *Exit* on both pages (*Material* and *Sky*); *Back* returns to the command-line line where surfaces are picked (the options you set are kept), *Exit* ends the command.

**Send back:** a screenshot of the card with the two lists and of its buttons at 1366 x 768 / 150 %; for (a) to (f) what *Back* and *Exit* did, in one line each.

### CO-65. Say it in words: the terrain itself, and the values that used to be dropped

**Do and expect:** Run `TerrainDo` in each language and type the phrases below; each shows a plan (nothing changes before you confirm). (a) `build the terrain with a vertical exaggeration of 2 as a surface only`: the plan says it sets the exaggeration and the solid off, then starts `TerrainBuild`; after Apply, `TerrainSettings` shows *Exaggerate the relief* at 2 and *Make a closed solid* off. (b) `draw contour lines every 5 m`: after Apply `TerrainContours` starts and its question already holds 5 (a decimal such as *25 cm* arrives as 0.25: say what Rhino showed). (c) *export the terrain as STL* then *export the terrain*: the first starts `TerrainExport` with `stl` already typed and goes on to ask the units and the file name; the second asks `In which format?` first. (d) `hide the contours`, `show the contours`, `hide the trees`, `show all layers`: the layers of Terrain Builder with those names go off and on; `hide everything` asks which layers instead; one Undo of the plan brings back what a hide changed. (e) `set the exaggeration to 3`, `turn the solid off`, `use a shell base`: nothing starts; the settings are saved (see `TerrainSettings`). (f) `render an image at 1920 x 1080 in draft quality at 5 pm in Kyoto`: `TerrainRenderImage` opens with width 1920, height 1080, quality Draft, time 17:00 and the place of Kyoto already in the window. (g) `give me the site report in imperial units for Nairobi`: `TerrainReport` opens with imperial units and the place of Nairobi, and still asks before using the network. (h) `design a garden for pollinators in rows with 12 plants`: `TerrainGarden` opens with those choices already made. (i) `undo the terrain build` and *redo*: Rhino's own Undo and Redo run. (j) `do not build the terrain` and `set the exaggeration to minus 2`: nothing happens; the second asks for a positive value. Say the same things in French (`construis le terrain avec une exagération verticale de 2`, `trace les courbes de niveau tous les 5 m`, `cache les courbes de niveau`, `fais un rendu à 17 h à Kyoto`...). Every plan, question and message is in the language of your phrase.

**Send back:** for each of (a) to (j) the text of the plan and what happened after Apply, and for (b), (c) and (f) a screenshot of the command line or the window.

### CO-66. `TerrainManual` opens the manual

**Do and expect:** Type `TerrainManual`: it asks for a topic exactly like `TerrainHelp` (press Enter for the start of the manual) and opens the manual in the browser, in the language of Rhino. Type `TerrainManual` then a topic such as `panel`: the manual opens at that chapter. `TerrainHelp` still works.

**Send back:** yes/no for each, and the text printed on the command line.

### CO-67. Site data fetched automatically after a build

**Do and expect:** (a) Open `TerrainSettings`, search *Fetch site data automatically*: it is **off**, and *Allow the internet for site data* is off. Build any terrain (any place of your own). Nothing goes on the network and no site report appears. (b) Switch *Fetch site data automatically* on (in the settings, in the wizard's data card, or in the `TerrainReport` window). Build again: **one** window asks, in your language, whether to fetch the site data after each build, lists the services that are contacted and says that only the rounded coordinates are sent; its three answers are *Yes* (always), *No* (never) and *Cancel* (not now). Answer *Yes*: after the build the site report is written next to the Rhino file and the command line says so (message I1190); the report opens only if you run `TerrainReport` yourself. Build again at the same place: nothing is fetched again in this session. (c) In `TerrainSettings` both *Fetch site data automatically* and *Allow the internet for site data* are now on: switch the second off and build: nothing is fetched. (d) Switch both on, tick *Work offline*, build: nothing is fetched. (e) In a file with no place (no Earth anchor, a model whose place cannot be found) build with the setting on: the message W1191 says the place is unknown and nothing is fetched. (f) Change Rhino to French and repeat (b): the window and the messages are in French.

**Send back:** what the window said in (b) and in (f), whether (a), (c), (d) and (e) fetched nothing, the report file names, and whether the build itself ever looked different.

### CO-68. The live picture: `TerrainRenderLive`

**Do and expect:** Open a model with the Rhino view in Perspective. Run `TerrainRenderLive`. A window opens beside Rhino (it does not block Rhino): a grainy small picture appears within a few seconds, then it gets sharper; the status line counts the samples and says *Preview* while the picture is still reduced. Orbit the Rhino view: the picture starts again from the new view within a second or two. Move the *Time of day* slider: the light changes and the picture starts again. *Pause* stops the work and *Resume* continues it; *Save picture* writes a PNG next to the Rhino file and says where. Change *Quality* to *Draft* and *Best*: the target of the status line changes. Press **Esc** in the window: it closes; reopen it and use **Exit**, then again and use **Back** (it must return to the render window). Resize the window small and large (down to 560 x 420): the picture scrolls and nothing is cut off. Change Rhino to French: all texts are French. The hint line must say that this is progressive rendering on the processor, not a real-time graphics-card engine.

**Send back:** the time from opening to the first picture and to a clean-looking picture (your computer, the size of the model), whether the picture started again after an orbit and after the slider, whether Esc, Back and Exit all closed it, a screenshot of the window.

### CO-69. A light series by the Terra renderer: `TerrainSunSeries`

**Do and expect:** `TerrainSunSeries`, kind *Four seasons*, set *Renderer of the series pictures* to *The Terra path tracer*, size 800 x 450. On a computer where Rhino's own renderer is not installed or not chosen this must still work. Expected: the command line says the pictures are made by the Terra path tracer with their number of samples, then one picture per moment (the progress line shows each), the folder has `series.json`, `series.csv`, the contact sheet and the pictures; the winter picture of a place with snow shows snow, the sun is on the side that fits the date and the place (check the southern and the northern hemisphere), and the trees follow the season. *Esc* during a picture stops the series cleanly. With the setting on *The renderer of Rhino* the old behaviour is unchanged.

**Send back:** the folder listing, one picture from two different seasons, the time per picture.

### CO-70. One click: `TerrainRealistic`

**Do and expect:** In a model of a place of your own (try one in the northern and one in the southern hemisphere) run `TerrainRealistic`. No question is asked. Expected: the command line says the date, the clock time and the height of the sun (about 40 degrees in the afternoon where the sun gets that high), the Rhino view switches to the sun and sky of that moment (as `TerrainLook`), and the live window of CO-68 opens. At a polar place in the polar night (for example 78 degrees north on 21 December) the line says that the sun does not rise high enough and which time is shown. `Undo` brings the sun back as after `TerrainLook`.

**Send back:** the command line text for two places, a screenshot of the live window, whether `Undo` restored the sun.

### CO-71. Height conversion anywhere: the methods of the place and the download of a national grid

**Do and expect:** (a) Build a model from `terra-samples/surface-with-buildings/Synthetic_Albers_metres.tif` (an invented surface that lies in Australia; for a place of your own in the United States, Canada, the United Kingdom, Germany, Japan or any country listed by `terra grids list --lon X --lat Y` the same applies) and run `TerrainHeights`: the command line prints *Height methods that cover the place of the model*, and the Method option lists Automatic, EGM96 (built in, about 0.5 to 1 m) and the national grid of the country with the accuracy its source states and the words "needs a download of" and its size in MB. A neighbouring country's grid must not be listed. (b) Choose the national grid with *Online data* **off**: the command says the internet is off and downloads nothing. Switch *Online data* on, choose it again (for the smallest download use `terra-samples/surface-with-buildings/Synthetic_UTM35S_metres.tif`, an invented surface that lies in South Africa, and its national grid `za_cdngi_sageoid2010.tif`, 0.3 MB; the Australian grids are 3.7 to 58 MB): a window shows the file, its size and the host `cdn.proj.org` and asks; *No* downloads nothing; *Yes* downloads, says the grid is downloaded and checked, and the Method now reads "ready (already downloaded)". (c) Set *What the source heights mean* to the first conversion and build: the result lines name the grid (for example `us_noaa_g2018u0`) and give the range of N over the area; the Rhino heights are the LiDAR heights minus N. (d) In a place with no national grid (for example the invented Chilean city `terra-samples/city-lidar/cl-valparaiso.las` or the invented Kenyan one `ke-nairobi.las`; check with `terra grids list --lon X --lat Y`) only *Automatic* and *EGM96* are listed and a build with the conversion uses EGM96 and says its accuracy. (e) The same in French.

**Send back:** the command line text of (a) and (d), whether (b) asked before downloading, the result lines of (c) and the file `terra grids path` shows (the grid and its size), and any place where the list looked wrong.

### CO-72. Data from any country: the provider chosen by the place, and sheets found automatically

**Do and expect:** (a) `TerrainDownload` in a model outside France: it does not say "metropolitan France"; it names the provider the place chose (the registry) or says that none covers the place and points to `TerrainProviders`. Inside the Netherlands the provider list of Find data contains "AHN terrain model 0.5 m, tile files" and finding its tiles lists the sheets of the area (name, size, footprint) without you opening a web page, then (do not download them: each sheet is hundreds of MB) stop at the list; to check the download itself use the small tile of AP-9 (about 25 MB). (b) For a provider that is link-only (for example a German state portal) Find data opens its web page, as before. `docs/PROVIDER_AUTOMATION.md` says, for every provider, which of the two it is. (c) The same in French.

**Send back:** the provider named in (a) for two countries, the sheets listed in the Netherlands (names and sizes), whether the download wrote readable files, and which providers of your country you tried.

### CO-73. The climate of a lawn, trees and a garden comes from the place, and is never guessed from the latitude

**Do and expect:** (a) Open a model whose place Terrain knows (a terrain built from data with a coordinate system, or the document's Earth anchor point set) in Valparaiso, Chile, run `TerrainLawn`, draw a closed outline, and read the line "Climate zone read from the world map for this place: Csb" above the plan in the dialog. Do the same in a model in Utrecht (Cfb), Kyoto (Cfa) and Nairobi: each place gives its own class, and two places at the same latitude (Valparaiso and Sydney) give different ones. (b) In a Rhino file with no place at all (new file, Earth anchor at 0, 0, no terrain built by Terrain), run `TerrainLawn`: the dialog asks for the latitude; once you type one the plan says "Climate not known: choose a climate zone above (it is read from the world map by the place, never guessed from the latitude)" and shows no table; choose a zone in the "Climate zone" list and the plan appears. Leave the zone empty and press Make: the command line says "The climate of the site is not known." with the fix "Name the climate class of the site ...". (c) `TerrainTree` with the climate check on, in the model of (b) with only a latitude typed: no "not usually grown in this climate" warning is shown (the climate is unknown), and the same planting in the Utrecht model of (a) with a species of the tropics shows it. (d) `TerrainGarden` in the model of (b): the same refusal "The climate of the site is not known."; in the Valparaiso model the climate line names Csb. (e) Select a lawn made in an older session and change its mowing height with `TerrainFloraEdit`: it is rebuilt without any question; make a new lawn in the Valparaiso model, save, reopen and edit it: still Csb.

**Send back:** the climate lines of (a) for the four places you tried, the plan text of (b) before and after you chose a zone, the command-line text of the refusals of (b) and (d), and whether (c) warned in the Utrecht model only.

### CO-74. The derived-geometry commands speak French when Rhino does

**Do and expect:** (a) With Rhino's language set to French, run `TerrainContours`, accept the default interval, then `TerrainSection` with one line across the terrain and `TerrainSectionProbe` on the terrain: every line they print is French, the numbers use the decimal comma ("longueur 80,0 m, montée 7,7 m, descente 7,6 m"), there is no "Section end", "ascent" or "contour lines" left, and a plural agrees with its number ("1 section enregistrée", "3 sections enregistrées"). (b) With Rhino in English the same commands print the English text as before. (c) In a terminal opened in the folder of your job, `terra contours job.terrajob --lang fr`, `terra spot job.terrajob --lang fr` and `terra profile job.terrajob --from x,y --to x,y --lang fr` (coordinates inside your data) print French with the decimal comma and "écrit : file" for the files; `terra materials` with no argument, `terra aoi list` with no job and `terra recent nonsense` each print their usage and exit with code 2 (`echo %errorlevel%` on Windows, `echo $?` elsewhere).

**Send back:** the French lines of (a), a yes/no for (b), the output of the three commands of (c) and the three exit codes.

### CO-75. The audit names a gap between tiles, judges a short seam, and refuses tiles of two coordinate systems with their own text; a coordinate system of the Equi7 family is accepted

**Do and expect:** (a) Add the two elevation tiles of `terra-samples/tiles-with-a-gap/` (`gap-A.tif` and `gap-B.tif`: the same grid, cut one node apart, the second starts two steps after the end of the first) and run `TerrainAudit`: rule A-08 lists "Gap between tiles gap-A.tif | gap-B.tif: 1 node(s) (1.0 m) missing between the two tiles", and A-10 says "no adjacent tiles; 1 pair(s) of tiles are cut apart by a gap of a few nodes". In French the names read "Trou entre les dalles". (b) The two tiles of `terra-samples/tiles-with-a-seam/` that touch, `seam-A.tif` and `seam-B-step-3m.tif` (the second raised by 3 m: a cliff at the join; 100 nodes along the join): A-10 shows a warning "Seam outlier ... over n pairs" and the build is refused at AC-3; `seam-A.tif` with `seam-B-flat.tif` (the same tile without the 3 m step) shows A-10 PASS. (c) The two tiles of `terra-samples/tiles-in-two-systems/` (EPSG:32631 and EPSG:32632, two UTM zones): the audit blocks with "The tiles use different coordinate systems: EPSG:32631 and EPSG:32632; reproject them to one system." and the fix names what to do; it no longer says "No coordinate system found in the file". (d) In the wizard, type EPSG:27704 (WGS 84 / Equi7 Europe) in "Coordinate system you name for the model" for a place in Europe: it is accepted as a valid system (it was "valid, but not implemented"), the model builds, and `TerrainProbe` on a point gives coordinates in metres that agree with `terra crs transform` of the same point.

**Send back:** the audit lines of (a) to (c) in English and in French, whether (b) was refused at AC-3, and the message you got for (d).

### CO-76. The time zone follows the legal border, and a clock change is said

**Do and expect:** (a) Open a new model, set *Place of the sun study* to Manual in `TerrainSun` and enter, one after the other, Beijing (39.90, 116.40), Delhi (28.61, 77.21), Mumbai (19.08, 72.88), Shiraz (29.59, 52.58) and Austin (30.27, -97.74), with *Time zone* empty. Expected: the command line names Asia/Shanghai (UTC+8), Asia/Kolkata (UTC+5:30, for both Delhi and Mumbai), Asia/Tehran (UTC+3:30) and America/Chicago, and **no** time-zone warning. (b) Enter Raxaul (26.98, 84.85), which is 3 km from Nepal: the zone is Asia/Kolkata **with the warning W1220** (a zone with another clock lies within a few kilometres) and the dialog lets you type the zone. (c) For a place in Europe pick a day with a clock change, for example 2026-03-29 at 02:30 in Utrecht (52.09, 5.12): the line says the time does not exist and which time is used (W1223); 2026-10-25 at 02:30 says it happens twice and that the first one is used (W1224). (d) `TerrainRenderImage` at the same places and times gives the same warnings, and a picture whose shadows point where the sun is at that legal time.

**Send back:** the zone line for each of the five places and for Raxaul, the text of the two clock-change warnings, and any place of your own where the zone is not the legal one (name the place and the zone you expected).

### CO-77. The garden uses the climate of the site report in the file

**Do and expect:** In a model of a place of your own run `TerrainReport` (online allowed, once) so that the file holds a site report. Then run `TerrainGarden` for a bed in the same place. Expected: before the plants are chosen the command line says *The plants use the climate of the site report saved in this file (place, hardiness zone ...)*, and the hardiness zone shown in the dialog is the one of the report. Run `TerrainGarden` again in a file **without** a site report: the message *The climate was assumed from the position ... (an estimate from the class: it can be two zones off)* appears (I1079) and a plant that is two zones too tender is listed but marked as needing winter protection, not left out. Compare the two zones if you know your place's real hardiness zone.

**Send back:** the two command line messages, the hardiness zone of the report, the zone of the estimate and your own idea of the real zone of the place.

### CO-78. Two scenes exported into one folder, and the live window kept open

**Do and expect:** (a) Run `TerrainExportScene` twice into the same empty folder, once for one model and once for another place or another time, choosing the glTF format both times and the names "first" and "second". Expected: the folder holds `first.gltf`, `first.bin`, `first_textures`, `second.gltf`, `second.bin`, `second_textures` (no `scene.bin`), and both open in a glTF viewer (Windows 3D Viewer, Blender or https://gltf-viewer.donmccurdy.com/) with their own geometry and textures. A name with a space or an accent (for example "Valparaíso 1") works too. (b) Open `TerrainRenderLive` and leave it on a view for ten minutes while orbiting the view now and then; watch the memory use of Rhino in the Windows Task Manager. Expected: it stays flat (it does not grow with every picture).

**Send back:** the folder listing of (a), a screenshot of both files in the viewer, and the Rhino memory at the start and after ten minutes of (b).
## Steps for plan features that had no step (CO-80 to CO-86)

These seven steps cover the Rhino-only features of the original plan (section 6) for which no earlier step existed. Like every step of this file they are run in Rhino 8 by the owner; nothing here has been run yet.

### CO-80. The tile map of the wizard: colours, a missing tile, nodata, click to inspect

**Do and expect:** In a terminal of the offline package write 14 invented tiles: `terra golden golden-tiles --tile-nodes 500` (on Windows `terra.cmd golden golden-tiles --tile-nodes 500`; the files are labelled synthetic; one tile of the 3 x 5 layout is missing and one tile holds a block of nodata). In Rhino run `Terrain`, add the folder `golden-tiles` on page *1 Your data* and go to *2 Your area*. Expected: the map shows each tile as a rectangle coloured by its elevation range, the missing position drawn differently (hatched or outlined, not as data), the tile with nodata marked, and a click on a tile writes its name and facts (size, range, nodata count) in the line under the map. Pan and zoom the map and draw an area across two tiles.

**Send back:** a screenshot of the map after a click on the tile with nodata, and yes/no for each of: colours by elevation, the missing tile drawn differently, the nodata marked, the click line.

### CO-81. Filled nodes are never mistaken for data

**Do and expect:** With the tiles of CO-80 (written by `terra golden`; step CO-80 says how), choose an area that covers the tile with the nodata block (the audit says which tile: the "Nodata census" line), set the nodata rule to a fill (the Nodata rule on the Surface page: fill by interpolation, or a constant) and build. Expected: the filled region is a different colour (default magenta, `#E000E0`), the layer `Terrain::Filled (not data)` exists, the report names how many nodes were filled, and `TerrainVerify` still says VERIFIED (guarantee AC-4: every filled node is reported). With the rule *Leave void* the same area builds with a hole and no layer of filled nodes.

**Send back:** a screenshot of the model with the filled region, the layer list, and the AC-4 line of `TerrainVerify`.

### CO-82. Native objects and their user text

**Do and expect:** After a build select the terrain, open *Properties > Attribute User Text*. Expected: the entries `Terra.JobId`, `Terra.GeometryHash`, `Terra.Verification`, `Terra.Mode`, `Terra.MaxError`, `Terra.Exaggeration` and `Terra.SourceHashes` are there, with the job id, the 64-character geometry hash, the status (`VERIFIED`), the surface mode, the error bound, the vertical exaggeration and the source hashes. The terrain is an ordinary mesh (or Brep): move it, scale it, `_Explode` or `_ShrinkWrap` it with Rhino's own tools without any message from the plug-in, then Undo.

**Send back:** a screenshot of the user text list and yes/no for "edited with Rhino's own tools".

### CO-83. Protected edits: an update does not destroy what you changed

**Do and expect:** Build a terrain, then move one vertex of the terrain mesh by hand (`_PointsOn`, drag one point). Run `TerrainUpdate`. Expected: the command line says how many objects you had edited by hand and were kept (and, if you chose to replace them, which); your edited mesh is still there next to the new terrain, never silently deleted. Undo restores the state before the update in one step.

**Send back:** the command-line text of the update and a screenshot of the Layers panel before and after.

### CO-84. Rhino materials and layers of the result

**Do and expect:** After a build open the Layers panel and the Materials panel. Expected: the result sits on the layers of the layer scheme (`Terrain::...`), each with a colour, and the terrain objects carry a Rhino material (the colours of the ramp) that you can change in Rhino without rebuilding. If the model has a water layer, its material is glass-like. Run `TerrainRecolor` (CO-38): the colours change and the material assignment stays.

**Send back:** a screenshot of the Layers and Materials panels, and yes/no for the water layer (or "no water in this model").

### CO-85. Light and dark theme

**Do and expect:** Switch Rhino's appearance to Dark (Rhino 8: Tools, Options, Appearance, Colors; or the Windows / macOS dark mode when Rhino follows it), restart Rhino if it asks, and open `Terrain`, the panel (Panels, Terrain Builder), `TerrainSettings` and the result card. Expected: every window follows the theme: text readable against its background, no white block on a dark window and no dark text on a dark one, the VERIFIED badge and the map readable. Switch back to Light and repeat.

**Send back:** a screenshot of the wizard in Dark and in Light, and any text that is hard to read.

### CO-86. The job is saved before every build

**Do and expect:** Save the Rhino file (so that it has a name), start a build of a large area and press Esc after a second. Open the folder `<file name>_terrain` next to the saved file (for an unsaved file the temporary folder). Expected: a file `last-build.terrajob` is there, written when the build started, although the build was stopped. Open a terminal and run `terra build last-build.terrajob --out check` (on Windows `terra.cmd`): it builds the same model from the saved job.

**Send back:** yes/no for the file, its modification time, and the last line of the `terra build` output.

## Steps for the any-place checks (CO-90 to CO-92)

These three steps are the parts of the any-place checks that only Rhino can show; the rest is settled by tests that run without Rhino. Like every step of this file they are run in Rhino 8 by the owner; nothing here has been run yet.

### CO-90. The height mode has neutral names, and an old job still opens

**Do and expect:** (a) Run `TerrainHeights`: the *Mode* list shows three plain labels (heights as supplied; ellipsoidal heights to heights above the geoid; heights above the geoid to ellipsoidal heights), in English and in French, and no word of one country (no "Ign69"). (b) In a terminal open a job file that an earlier version wrote: `terra-samples/old-job/old-height-mode.terrajob` (from `terra sample`) holds `"Height": { "Mode": "Ign69ToEllipsoidal" }`, the old name; run `terra build terra-samples/old-job/old-height-mode.terrajob --out check`: it builds, and the job that Rhino shows with `TerrainSettings` has the same mode selected; save the job from Rhino and open the file: the mode is written as `GeoidToEllipsoidal` (or `EllipsoidalToGeoid`). (c) In a model in Kyoto, Valparaiso or Nairobi set the mode to ellipsoidal heights to heights above the geoid and build: the report names the world geoid EGM96 (or a national grid you have fetched for the place) and never a French grid.

**Send back:** a screenshot of the Mode list in English and in French, the first line of the build of (b) and the Mode text of the saved job, and the model name line of the report for the place you tried in (c).

### CO-91. A GeoTIFF and an OBJ of an area given in feet, and a roof that does not depend on where the building stands

**Do and expect:** (a) Open `terra-samples/area-in-feet/texas-feet.tif`, an invented elevation tile in EPSG:2277 (a US state plane counted in US survey feet; the data is invented, the system is real; your own LiDAR or grid in any system in feet works the same way); in `Terrain` choose an area by typing its limits in feet (for the sample: X 3110050 to 3110250 and Y 10070050 to 10070250, 200 feet each way), build, then use `TerrainExport` to write the OBJ and the GeoTIFF together: both are written (before this round the GeoTIFF said "the requested area is empty or outside the data"), the GeoTIFF opens in QGIS or Rhino's `_Import` in the same place as the model, and its width in metres is the width you typed times 0.3048 (0.3048006 for the US survey foot): for the sample 200 feet are 60.96 m. (b) Run `TerrainCity` twice on `terra-samples/city-lidar/us-austin.las` (invented houses in a system counted in feet; any city LiDAR file of yours works too): the houses of one kind and size give the same roof form each time and in every part of the tile (gable roofs gable, flat roofs flat); no plain house is a flat block labelled "roof form not supported (cross or curved roof)" while its neighbour of the same shape is a gable.

**Send back:** the two file names of (a), the width in metres read in QGIS (or in Rhino) and the width you typed, and for (b) the number of buildings by roof form of both runs.

### CO-92. The STL of a surface with walls, and the height system in the files

**Do and expect:** (a) Build a terrain from `terra-samples/surface-with-buildings/Synthetic_UTM35S_metres.tif` (a digital surface model with three invented buildings that stand out of the ground as steps; any DSM of your country with buildings, a quarry or a cliff works too) and write `TerrainExport` as STL and as OBJ: both say PASS in the round-trip table, and the STL no longer ends with "Export check failed: re-imported file differs by 0.0000xx m". (b) Build a model from `terra-samples/heights-in-a-height-system/nap-heights.tif` (an invented tile whose heights are stated in the NAP height system, EPSG:5709; any data with a stated height system such as N2000, NAVD88 or EGM96 works too), write the GeoTIFF with `TerrainExport`, and open it in QGIS: its properties name the vertical system (VerticalCSTypeGeoKey) or its compound system. (c) Run `TerrainCity` on `terra-samples/city-lidar/nl-utrecht.las` (an invented city in EPSG:28992, whose height system is NAP) and export CityJSON: the `referenceSystem` in the file is the compound address of the plan and the height system; open the IFC in a viewer if you have one: the map conversion states the unit of the plan system, which is the US survey foot for a state plane in US feet.

**Send back:** the round-trip lines of (a), the vertical system QGIS shows for (b), and the `referenceSystem` line of (c).

## Steps for the live picture, the grid download and the layers (CO-93 to CO-95)

These three steps are the parts of the live picture, the grid download and the layers that only Rhino can show; the rest is settled by tests that run without Rhino. Like every step of this file they are run in Rhino 8 by the owner; nothing here has been run yet.

### CO-93. The live picture has the right colours, the right way up, and does not freeze Rhino for long

**Do and expect:** (a) Open a model with a clear sky (any place of your choice: Utrecht, Valparaiso, Nairobi or Kyoto) with the Rhino view in Perspective, run `TerrainRenderLive` and let the picture settle. Expected: the sky is **blue** and the grass or terrain colour is what the same view shows in Rhino (a red sky and blue grass would mean red and blue are swapped), and the picture is **not upside down**: the sun side and the horizon are where the Rhino view shows them. Click *Save picture* and open the PNG: same colours and same way up. (b) With the window open, change something in the model (move an object, change a material) and watch Rhino: it may pause while the scene is read again; note how many seconds it paused, and that the picture starts again afterwards. Make three quick changes one after the other: the scene must be read once, a moment after the last change, not three times. (c) Open a second Rhino document and edit it while the live window of the first stays open: the picture of the first must **not** restart. (d) Click *Save picture* many times while you orbit the view: nothing may stop or show an error. Close the window with Esc while a pass is running: Rhino stays responsive and no error appears.

**Send back:** yes/no for the blue sky and the right way up (a screenshot of the window next to the Rhino view), the seconds Rhino paused in (b) for a model of your size (say how many objects and how large the terrain is), yes/no for (c), and any message that appeared in (d).

### CO-94. The height grid download can be cancelled, shows its progress, and a place beside a border gets the right height model

**Do and expect:** (a) In `TerrainHeights` open the model of a place for which a national grid is listed (Method option; for example a place in Japan, Mexico, South Africa or the Netherlands) and choose a grid that says *needs a download*. Answer *Yes* to the question. Expected: the command line shows "Downloading the grid ...: x of y MB (Esc cancels)" and the numbers grow; press **Esc**: the download stops with "The download of the grid ... was cancelled; nothing was kept", Rhino stays responsive and no half file stays in the grid folder (folder of the grid settings, no file ending in `.part`). Start it again and let it finish: "The grid ... is downloaded and checked." (b) Switch Windows off the network (airplane mode) and start a download: the answer must be a message that names the cause (no answer from the server, E1261 or the download error), never a Rhino error window. (c) For two places on the two sides of a border that is **not** the one of your own country (for example Geneva and the French side of the lake, Basel and Mulhouse, Kehl and Strasbourg, Luxembourg and Thionville, Irun and Hendaye) run `TerrainHeights` on a model of each and read the list of methods: the French quasi-geoid RAF20 is listed **only** on the French side, the other side lists the world geoid EGM96 and its own country's grid (as a download). (d) With a height grid file of your own that does not name its system (any `.gtx` or text grid), give it in the Height grid setting for a model whose data state no height system, build: the report says *unknown vertical system* and **never** names IGN69 or any other national system.

**Send back:** the command-line lines of (a) with the numbers shown, yes/no for Esc, Rhino staying responsive and no `.part` file left, the message of (b), the first method listed for the two sides of the border you tried in (c), and the line of the report of (d).

### CO-95. Hiding the current layer says why, and *Back* then *Build* again

**Do and expect:** (a) Make a Terrain Builder layer current in the Layers panel (click it, for example `Terrain::Contours`), then run `TerrainDo` and type « hide the contours » (or « masque les courbes de niveau » in French). Expected: the answer says how many layers were hidden and **names** the layer that was not hidden because it is the current layer, and tells you to make another layer current first. Make another layer current and repeat: the contours are hidden and the answer lists no skipped layer. (b) Run `Terrain`, go to the last page and click *Build*, then use *Back* to go to the first page, change nothing and *Build* again. Expected: say whether the second build **replaces** the first terrain or leaves **two** terrains on top of each other, and whether one `Undo` removes exactly one of them.

**Send back:** the answer line of (a) with the layer name, and for (b) the number of terrain objects in the file after the second build and after one `Undo`.

## Steps for the downloaded package and the install questions (CO-96 to CO-97)

These two steps are only for Rhino and Windows: nothing in the tests of the project can show them.

### CO-96. What Windows says about the downloaded zip, what Unblock changes, and the checksums

**Do and expect:** On a Windows computer, download the offline zip with a browser (or take it from a mail or a chat; not from a USB stick, which leaves no mark). Do not open it yet. (a) Right-click the zip > *Properties* > *General*: is there a line **Security: This file came from another computer and might be blocked...** with an **Unblock** box? (b) In PowerShell in the folder of the zip: `Get-Item .\<name of the zip> -Stream *` (is there a `Zone.Identifier` stream?), then `Get-FileHash -Algorithm SHA256 .\<name of the zip>` and, in a Command Prompt, `certutil -hashfile <name of the zip> SHA256`: do both give the number written for that zip in `SHA256SUMS`? (c) Make a second copy of the zip. For the first copy, tick **Unblock** if the box exists, press *OK*, then right-click > *Extract all* into a folder `B`. For the second copy do *not* unblock: extract into a folder `A`. (d) Open a Command Prompt in `A` and run `terra.exe --version`: does anything appear before the version (an *Open File - Security Warning*, a blue *Windows protected your PC*, a message that the program was blocked), and what do the buttons say? Do the same in `B`: what is different? (e) In each folder run `terra.exe package check-folder .`: the last line should say *complete, every file matches SHA256SUMS.txt* (it also prints the checksum of `SHA256SUMS.txt`: does it match the line that ends in `/SHA256SUMS.txt` in the release's `SHA256SUMS`?). (f) Install the plug-in from `A` and then from `B` (step CO-4 or `_PlugInManager`): does Rhino load both? Does one of them fail with a message about access? If the package was built signed, run `TerrainAbout` and say how many files it reports as signed.

**Send back:** for (a) to (f) yes or no and the exact text of each window or message (a screenshot is best), the two checksums of (b) next to the `SHA256SUMS` line, the last lines of both `check-folder` runs, the browser you downloaded with, and whether the package was signed.

### CO-97. Two install questions: a `.yak` file from disk, and the `net7.0` and `net8.0` folders with one plug-in identity

**Do and expect:** (a) With Rhino closed, run `yak install` with the path of the `.yak` file (the commands are in CO-2): does Yak accept a package file that is in a folder? Copy what it prints. If it refuses, say so and use the `.rhi` (CO-3) or `terra package install` (CO-4) instead; that refusal is a result, not a failure of yours. (b) After an install by any of the three ways, start Rhino and open `_PlugInManager`: how many entries are named Terrain Builder, one or two? Select one and note the path of the file it shows (a `net48`, `net7.0` or `net8.0` folder?). Look at Rhino's command history right after start-up: is there a message such as "ID already in use", "plug-in already loaded" or a duplicate warning? Then run `TerrainAbout` and note the runtime it prints. (c) Repeat (b) after an install by a second way, with the first one removed (`terra package uninstall`, or *Remove* in `_PlugInManager`).

**Send back:** the text Yak printed in (a), the number of entries and the file path in (b), the text of any message, the `TerrainAbout` line with the runtime, and which of the three install ways you used for each result.


## Steps for the data list and the coordinate-system chooser (CO-98 to CO-100)

These three steps are the parts of the data list that only Rhino can show: the window itself, the file dialogs, the speed on a big folder. The decisions behind them (which line a file gets, the counts, the suggestions) are settled by tests that run without Rhino. Like every step of this file they are run in Rhino 8 by the owner; nothing here has been run yet. Use files of your own deliveries: the folder of map layers that the first report was about, and LAS or LAZ files of a LiDAR delivery; the steps say what to look for in each.

### CO-98. Every added file has a line, and map layers say so instead of "cannot be used"

**Do and expect:** (a) Run `Terrain` and go to the page "Quick start". Press *Add folder...* and choose the folder of the files of a delivery that holds only map layers (DXF files of tile outlines, parcels, census areas, as downloaded from a state GIS office). Expected at once: the progress line says "Reading N files..." and then the results, Rhino stays usable. In the data list there is **one line per file**, each "Skipped: a map layer of polygon outlines (name of the layer, N shapes), not elevation data"; the sentence above the list says "No elevation or LiDAR data in these N files. They are map layers."; for the file of the LiDAR index it adds that it shows which tiles cover which area and that *Find data for my place...* gets the LiDAR itself, and that button is on the list. (b) Open *Details of the check* (press *Review*): it is **not empty**, one line per file; click a line: a plain explanation appears. Press *Accept all notes*: it must not claim anything was accepted for files that are not data. (c) Add a mixed delivery folder (a shapefile of tile outlines with its other parts, a README, metadata, a PDF report, a table): the shapefile parts, the README, the metadata, the PDF and the table are "Skipped", the numbers in the sentence add up to the number of lines. (d) Add a point-cloud file that you cut in half with a file manager (a damaged copy): its line says "Cannot be read:" with one sentence and what to do, the other files of the folder are still listed and usable. (e) Add the same folder again: no line is doubled. (f) Press *Add files...* and choose three files at once: the progress line says "Reading 3 files..." at once.

**Send back:** a screenshot of the Quick start page after (a), one of the open *Details of the check* from (b), the sentence of (c) with the number of lines, the line of the damaged file in (d), and yes/no for (e) and (f).

### CO-99. A point cloud without a coordinate system: set it, or let the program suggest, and the heights keep their unit

**Do and expect:** (a) Add a LAZ or LAS file whose header states no coordinate system (`terra audit` says "no coordinate system in the file" for it). Expected: the line says "Needs a coordinate system", with what to do, and *Set the coordinate system...* is enabled when you select it. (b) Type a place in the *Where?* box first (any place: Utrecht, Valparaiso, Nairobi, Kyoto, Bern or Austin, as fits the file), then press *Set the coordinate system...* and *Suggest from the data*. Expected: at most five systems, each with its unit (metres, US survey feet, feet), the nearest first, a sentence that says they are **suggestions**, and nothing is applied until you press *Use this system*. Does the right one of your file come first, or among the five? (c) Search by name instead: type the name of a state, a country or `UTM 19N`; the unit is written beside each result. (d) Under "What are the heights counted in?" the default is "Same unit as the horizontal system" with the unit named in the hint; choose another unit, press *Use this system*. Expected: the line becomes "OK: ... CRS ... (named by you)"; the audit shows the row "CRS assumed" as a note and, if you chose a unit, the row "Height unit named by you". (e) Build and open the report: it names the system and the unit as named by you. (f) Select two files without a coordinate system and press *Use the same for all files*. (g) Save the job, close and open the wizard again with it: the choice is still there.

**Send back:** a screenshot of the chooser after *Suggest from the data* (with your place), the five lines it listed and which one was right, the lines of the audit and of the report that name the system and the unit, and yes/no for (f) and (g).

### CO-100. Files of several coordinate systems, points never classified, and stopping a long reading

**Do and expect:** (a) Add two files that state different coordinate systems (for example tiles of two different UTM zones, or one in metres and one in feet). Expected: a note says that they are in different systems and cannot make one terrain, with the number of files per system, and the button *Keep only the files of this system*; press it with one line selected: the files of the other system leave the list and the message says how many. The audit row "Same CRS on every point-cloud file" names the files of each system. (b) Add a LAS or LAZ file in which every point is class 0 (a file that was never classified): the line says that no point is classified and what to do; in the details press *Fix* on the row A-22: the line becomes usable and says that every point is used as ground. (c) Add a folder with many files (a few hundred tiles, or a whole delivery): the progress line says "Reading N files...", Rhino stays responsive (note how many seconds, if any, it pauses), and **Esc** or the "Cancel" button stops the reading within about a second; the files read so far stay in the list. (d) Add a LAS file whose header states no extent (some scanner exports do) after giving its system: the list shows the true extent of its points, not 0, 0.

**Send back:** the sentence and the button of (a) and the audit row, the line of (b) before and after Fix, the number of files of (c), the seconds of any pause and the seconds Esc took to stop it, and the extent shown in (d), if you had such a file.

## Steps for JPEG 2000 rasters (CO-101 to CO-103)

These two steps are the parts of reading a JPEG 2000 elevation raster that only Rhino can show: the file list in the wizard, the area step on a very large raster, and a model in Rhino measured against the known size of something real. What the files say (the coordinate system, the unit, the no-data value, whether the values are heights or classes) is decided by tests that run without Rhino. Like every step of this file they are run in Rhino 8 by the owner; nothing here has been run yet. Use a JPEG 2000 elevation raster from an agency of your own region (a state or national LiDAR delivery), with the files that came with it in the same folder (the `.aux.xml`, `.xml`, `.prj`, `.vat.dbf`, layer files).

### CO-101. A JPEG 2000 elevation raster and the files that come with it are listed, not "cannot be used"

**Do and expect:** (a) Run `Terrain`, go to the page "Quick start" and press *Add folder...* and choose the folder of the delivery. Expected: one line for the raster that starts with "JPEG 2000 raster, W x H cells, 1 band 16-bit ..." and gives the cell size, the coordinate system, the range of the values, the no-data value and where each fact came from; one line for each file that came with it, each saying "sidecar of NAME (used for ...)"; **no** line that says "cannot be used" for any of them. (b) Open *Details of the check* (press *Review*) and read the rows that start with "JPEG 2000": the raster, the no-data value, the height unit and, if the heights are whole numbers, the warning "Heights are stored as whole ...: the terrain will have ... steps". Compare each fact with what the agency's own page or metadata says. If the unit or the no-data value is not stated anywhere, the row must say so and must not guess. (c) If you have a raster whose values are classes (a land-cover map) in JPEG 2000, add it too: it must say "This raster looks like classes, not heights" and no terrain is built from it.

**Send back:** a screenshot of the file list after (a), the text of the JPEG 2000 rows of (b), what the agency says about the unit and the no-data value, and yes/no for (c) with the line it showed.

### CO-102. A very large JPEG 2000 raster: an overview first, then only the area you choose, at full detail

**Do and expect:** (a) Add a JPEG 2000 raster of billions of cells (a whole state or country at 1 m or finer; a file of several gigabytes). Expected: the first time the check reads an index of the whole file (this can take a minute or more for several gigabytes; note how long) and stops within about a second when you press **Esc**; the second time you add the same file it is instant. The row "JPEG 2000 detail" says the whole raster is read at a lower detail (every second, fourth, eighth ... cell) and asks you to choose an area. Note how long the first reading took. (b) Choose an area of a few hundred metres on the map and press *Review* again: the row now says the area was read at full detail. Press *Build*: Rhino stays usable and the result is verified. (c) Measure the model: the width of the area in Rhino must equal the width you chose, and the height of a known object (a building or a hill whose height you know from a map) must match to within the whole-number step of the data. If the heights were stated in feet, the model is still in the unit of your Rhino file (the audit row on units says what was converted).

**Send back:** the size of the file, the seconds the first reading took and the seconds the second took, whether Esc stopped it, the text of the row "JPEG 2000 detail" before and after the area, the measured width and height of (c) against the known values, and the unit your Rhino file counts in.

### CO-103. The first opening of a very large JPEG 2000 raster: the seconds at each part, the memory, and Esc

**Do and expect:** (a) Close other big programs so that the timing is fair, and note how much memory your computer has and how much of it is free (Windows: Task Manager, Performance tab, Memory) and how many cores it has. (b) Make the first opening really the first: delete the folder `TerrainBuilder\jp2index` inside `%LOCALAPPDATA%` (Windows) or inside the local application data folder of the user (Mac); it only holds the index that makes the second opening quick. (c) Run `Terrain`, press *Add files...*, choose the JPEG 2000 raster and start a stopwatch when you press Open in the file window. In the work row you should see the line **Reading the JPEG 2000 index: N %**; it climbs in three parts, to about 4 % (the pass over the file), to about 30 % (the checksum of the file, which reads all of it once) and then to 100 % (the packet headers of the file). Write down the seconds at which the line first shows 4 %, 30 % and 100 %, and the seconds at which the file appears in the list. While it runs, open Task Manager (Details tab), find Rhino and write down the largest "Memory" figure it reaches, and its figure before you began. (d) Remove the file from the list and add it again. When the line shows about 50 % (in the last part) press **Esc** once (or the cancel button of the work row). Expected: the line stops within about a second and says that the reading was cancelled; write down the seconds from your key press to the stop (more than 3 seconds is a failure to report). (e) Add the file once more and let it finish. Choose an area of a few hundred metres and press *Review*: the line "Reading the JPEG 2000 index: N %" shows again (the packet headers of the whole file are walked once for an area at full detail); write down the seconds until the area is read. Press *Review* again with the same area: expected a few seconds at most. Move the area by a few kilometres and press *Review*: write down the seconds (expected about as long as the first area, not longer). (f) If the line is replaced by a message that says the file has "N code-blocks in one band", that it needs "MB of memory to read its packet headers" and that it has to be written again with precincts, do not repeat the step: send the sentence, it is the case to report.

**Send back:** the size of the file in GB; the seconds of (c) at 4 %, at 30 %, at 100 % and until the file appears in the list; the largest memory figure of Rhino during (c) and its figure before; the seconds Esc took to stop in (d); the seconds of (e) for the first area, the same area again and the moved area; the memory, the free memory and the number of cores of the computer; and the text of the message of (f) if it appeared.

## Steps for the nearest place (CO-104)

This step is the part of the nearest-place line that only Rhino can show: the line in the *Where?* box of the panel. Which place is the nearest, how far and in which direction is decided by the headless code and its tests; Rhino was not run for it.

### CO-104. A position that you type gets the populated place nearest to it

**Do and expect:** (a) Open the panel (`TerrainPanel`) and type `42.37, -71.95` in the *Where?* box, press *Go*. Expected: under the "Found" line a line that starts with "Nearest place: " and names a place in Massachusetts with a distance and a direction ("160 m W of Rutland, Massachusetts" or the like). (b) Press *Centre the area here* (with a model that has a coordinate system, or tick the automatic zone). Expected: the line "Area set around the place" is followed by a second "Nearest place: " line for the centre of the area. (c) Type `Utrecht, Netherlands` and press *Go*. Expected: no "Nearest place" line (the name is a place already). (d) Type `0, -140` (open sea). Expected: "Nearest place: none within 500 km". (e) Run `TerrainLocate`, type `-33.0472, -71.6127`. Expected: the command line prints "Nearest place: " with a place of Chile after the "Recorded" line.

**Send back:** the status text of (a), (b), (c) and (d) as text or a screenshot, and the command-line lines of (e).

## Steps for adding files and folders in the wizard (CO-105)

This step is the part of the data list that only Rhino can show: the window, the file dialogs, Esc and the speed on a big folder. What each file and each mistake is called in the list is decided by tests that run without Rhino; the wizard window was compiled, not run.

### CO-105. Add files and Add folder in the wizard: what the list says for every file, folder and mistake

Why this step: the wizard window never ran in Rhino here. The decisions behind the list are tested without Rhino; only you can see the window.

**Do and expect:** (a) Run `Terrain` and go to the first page (Quick start). Under the buttons read the grey line: it must say that *Add folder* reads every file in the folder and in all of its sub-folders. (b) Press *Add folder...* and choose a folder that holds LiDAR or GeoTIFF files in two or three sub-folders. Expected: *Reading ...* with a bar at once; then one line per file with a plain status (usable, needs a coordinate system, cannot be read, skipped); a line that starts with "Read N files from ..." and says how many were in the folder itself and how many in its sub-folders; the sentence above the list counts the same files; *Details of the check* is not empty and a click on a line explains it. (c) Press *Add folder...* and choose an empty folder. Expected: a line "The folder ... has no files in it" with a next step. (d) Press *Add files...* and choose a file that is already in the list. Expected: a line "... is already in the list, so it was not added again", and no second line for the file. (e) Choose a folder of a few hundred files. Note the seconds from the choice until the list is complete. The window must stay usable (you can scroll the list and move the window while it fills). Press Esc in the middle. Expected: what was already read stays in the list; a line says "Reading ... was stopped: N of M files were read"; files that were not checked say "Not checked: you stopped the check"; adding the folder again reads the rest. (f) Add a file with 0 bytes, a file that another program has open (copy it while it is being written, or open it in another program that locks it), and a file whose name has accents or characters of another script. Expected: "this file is empty (0 bytes)", "this file is open in another program", and the name shown as it is; each with a next step and no technical text. (g) Add the metadata file of a raster (for example `name.tif.xml` or `name.jp2.xml`) without the raster. Expected: the line says which data file it goes with and that it is not there.

**Send back:** a screenshot after (b), after (c), after (d) and after (e) with Esc; the seconds of (e) and the number of files; the exact text of the lines of (f) and (g); and, if any line was empty, said only "cannot be read" without a reason, or showed technical text (a path, "Exception", a code), a screenshot of it.

### CO-106. Text point files and ASCII grids: which coordinate system the list says, and from where

Why this step: the wizard window never ran in Rhino here. The decisions are tested without Rhino; only you can see the window and the chooser.

**Do and expect:** Take one small text point file (`.csv`, `.xyz` or `.txt`) and one ASCII grid (`.asc`), with their `.prj`. (a) Add them on the first page. Each line must end with "(from the .prj beside the file)" and name the system. (b) Rename the `.prj` files away, take the files out of the list and add them again. Each line must say "Coordinate system not known: choose one" and offer *Set the coordinate system...*. Choose a system: the line must say "(chosen by you)". (c) Put a `.prj` that holds any other text, for example the word "test". The line must say that the `.prj` beside the file cannot be read as a coordinate system, with no technical text. (d) With the good `.prj` back, use a job that already names another system for the file (in the job file or with `Place.Crs`), or add the files after using *Use the same for all files* with another system. If a note "you chose ..." appears, it must appear once on the line and say what to do.

**Send back:** a screenshot after (a), (b) and (c), and the exact text of the line in (d) if a note appeared.

### CO-107. Picture effects: lens blur, white balance, glow, corners, fog and clouds

Why this step: these were checked only on pictures made without Rhino. The Rhino window and dialogs never ran here.

**Do and expect:** Open a model with terrain, a few buildings and trees, set a perspective view that shows some sky, and run *TerrainRenderImage* with Draft quality. Under *More settings* look for *Focus distance*, *White balance*, *Glow around bright light*, *Darkened corners*, *Fog visibility* and *Drawn clouds*. (a) All at 0: the picture is as before. (b) *Drawn clouds* 0.5: separate clouds in the sky. (c) *Fog visibility* about three times the size of the model: far things fade, near things stay clear. (d) *White balance* 3000, then 10000: bluer, then warmer. (e) *Darkened corners* 0.4 and *Glow around bright light* 0.4 with *Brightness* +1. (f) A *Lens size for blur* above 0 with a *Focus distance* equal to the distance of one building: that building is sharp, others are not. (g) Run `TerrainRenderLive` and change one of these settings: the picture follows.

**Send back:** the pictures of (a) to (f), and any setting that is missing from the dialog or does nothing.

### CO-108. Panorama, cube map and walkthrough pictures made by the command line

Why this step: these files are made by the command line, not inside Rhino. This step only says what to look at beside Rhino; the pictures were checked without Rhino.

**Do and expect:** (a) Open `panorama.png` (made by `terra render panorama`) in a 360-degree viewer, or map it on a sphere in Rhino and look from the middle: no visible line straight behind you, the horizon level. (b) Put the six `cube_*.png` files on the inside of a box in Rhino: the edges meet, up and down are turned the right way. (c) Open `walkthrough.gif` (made by `terra render walkthrough`) in a web browser: it loops, the camera moves smoothly, no flicker of colours.

**Send back:** a screenshot of (a), (b) and (c), and any edge or seam you can see.

### CO-109. Stereo pictures and the lens flare seen by a person

Why this step: the pictures are made by the command line, and they were only compared pixel by pixel. Nobody has looked at them in a headset.

**Do and expect:** (a) Make a side-by-side picture with `terra render image --view street --stereo` (with your place) and open it in a stereo picture viewer of a headset, set to side by side: near things stand in front of far things, no double vision on the main subject, left and right not swapped. (b) Make `terra render panorama --stereo` and open it as a 360 degree over and under picture: depth is good looking forward; note how it looks to the sides and behind (it is expected to be weak at the sides and reversed behind). (c) Turn the view towards a low sun and add `--flare`: streaks and round ghosts appear around the sun; turn away: none.

**Send back:** what you saw for (a), (b) and (c), the headset or viewer used, and one screenshot of (c).

### CO-110. Cloud shadows on the ground and stars at night

Why this step: these were checked only on pictures made without Rhino. The Rhino window and dialogs never ran here.

**Do and expect:** Open a model with a large terrain (several hundred metres or more) and a few buildings, set a perspective view that shows the ground and some sky, and run `TerrainRenderImage` with Draft quality. (a) Choose a summer *Day of the study* and a *Time of day* of 12:00. Make one picture with *Drawn clouds* at 0 and one at 0.5 (under *More settings*). With clouds, parts of the ground can be in shadow. The patches are hundreds of metres wide: if the whole model looks the same, try other values of *Random seed*. (b) Choose a *Time of day* of 23:00, with *Drawn clouds* at 0 and *Clouds* at 0: small points of light show in the dark sky. (c) Set *Clouds* to 1: no points of light.

**Send back:** the pictures of (a), (b) and (c), and say if the points of light look like noise or if a shadow has a hard or odd edge.
