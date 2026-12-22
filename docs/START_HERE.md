# Terrain Builder: START HERE

This is the easy guide for someone who has never used Terrain Builder, and who may never have used a map program. It tells you what the plug-in is, how to put it into Rhino 8, what to do in the first ten minutes, and where to look when something does not work. A French version is in `START_HERE.fr.md`.

You do not need to read it all. Read part 1 (it is short and important), then part 4 (install), then part 5 (the first ten minutes). The rest is there when you need it.

## 1. Read this first: what has and has not been tested

Terrain Builder has two layers.

- The **calculation layer** reads your data, builds the surface, checks it, finds the sun, writes the files and makes the reports. It does not need Rhino. It has automatic tests that run without Rhino.
- The **Rhino layer** is everything you see inside Rhino 8: the commands, the windows, the panel, the objects it puts in your file. It was written against Rhino's programming documentation (RhinoCommon 8.0.23304.9001) and it **compiles**, but **its builders have never run it inside Rhino**, on Windows or on a Mac. Nobody has seen these windows on a real screen yet.

What that means for you:

- If you are a tester, you are the first person to run the Rhino layer. Expect some things to be wrong: a window that is cut off, a button that does nothing, a label in the wrong language, a command that stops with an error. That is what the testing is for. Your report is the product of the test, not a complaint.
- Nothing in this guide says "this works in Rhino". It says what the plug-in is meant to do and which step in `docs/RHINO_VERIFICATION.md` checks it. When a step passes for you, then it works.
- Windows 11 and macOS are both intended. Neither has been tried by us. On a Mac the plug-in runs on Rhino's .NET runtime; it has not been loaded there.
- **Licence.** The licence is not chosen yet: until the owner chooses one, this copy may not be redistributed. The `LICENSE` file says the same (all rights reserved, licence to be chosen by the owner); the libraries and data that are built in keep their own licences, listed in `THIRD-PARTY-NOTICES.md`.
- The plug-in files are not signed. On a computer that only allows signed programs, Rhino may refuse to load it (see part 4.4).
- Where data, a website or a service is involved, the plug-in only says what a registry or a provider says. We did not check every provider for every place. If a place has no data, the plug-in says so and does not invent any.

## 2. What Terrain Builder is

Terrain Builder turns **elevation data** into a **3D terrain model** inside Rhino 8, and then helps you work on it.

- **Elevation data** is a list of heights. It comes as pictures of heights (a raster, for example a GeoTIFF) or as a **point cloud** from a LiDAR survey (a flying laser scanner that measures millions of points; the files are LAS, LAZ or COPC).
- The model can be a **surface** or a closed **solid** (for example a block for 3D printing).
- Every model comes with a **check**: the plug-in compares the model with your data and writes a report that says, with numbers, what is exact and what was estimated. A green **VERIFIED** badge means that the check passed. It does not mean that the data itself is right.
- Around the terrain it can also: find where data is published for a place anywhere on Earth, build **buildings** from a point cloud, plant trees and gardens, place people, put in the sun and the shadows for any place and date, make pictures, write a **site report** (weather, climate, soil, hazards), and let you ask for things in plain words.

Nothing in it belongs to one country. You say where, and it works with what is published for that place. The examples in this guide go round the world on purpose: Utrecht, Valparaíso, Nairobi, Kyoto, Bern, Austin. The plug-in never assumes a country and never guesses a coordinate system: when your data does not say which one it uses, the plug-in stops with message E201 and asks you.

## 3. What you need

- **Rhino 8**, for Windows 11 or for macOS. Rhino 7 and older cannot load the plug-in. Rhino is McNeel's program; check their page for its own requirements.
- **No internet for most things.** All of this is designed to work offline: reading your files, building, checking, exporting, the sun, trees, materials, the city and the pictures. A small sample of data ships with the plug-in (`TerrainTutorial` uses it). The internet is only used for the parts listed in part 9, and each of them is off until you switch it on.
- **A place with data**: your own elevation files, or a LiDAR tile of any place on Earth (part 13 lists where to look).
- **A computer that is not too small.** The windows are meant to fit a 1366 x 768 screen at 150 % and to scroll. If one does not, that is a bug: report it.

## 4. Install

You have one of three things: a `.yak` package, a `.rhi` file, or the offline folder (the unzipped offline folder, named `TerrainBuilder-<version><label>-offline`; for this build the label is `-recovered`, so the folder is `TerrainBuilder-<version>-recovered-offline`; the label says the source was recovered from the binaries of the first delivery). Pick one way; do not mix them.

### 4.1 The Yak package (Package Manager)

If the plug-in is published in Rhino's package server, type `_PackageManager` in Rhino 8, search for *terrain-builder*, press *Install* and restart Rhino. If you only have the file `terrain-builder-<version>-rh8_0-any.yak`, use Yak, the small program that ships with Rhino 8: open a terminal in the folder that holds the file and run `yak install` with the file name (the full steps for Windows and for a Mac are in step CO-2 of `docs/RHINO_VERIFICATION.md`). Restart Rhino.

### 4.2 The .rhi file

Close Rhino. Double-click `terrain-builder-<version>.rhi`. Rhino's installer asks whether to install the plug-in. Say yes and restart Rhino. The `.rhi` and the `.yak` hold the same layout and the same files (the same bytes under two names; both carry the `LICENSE`): this is by design, because the builders know no other layout that Rhino's `.rhi` installer requires. If double-clicking does nothing, say so in your report (step CO-3): this is the one layout that could not be tried without Rhino, and the `.yak` does the same job.

### 4.3 The manual folder install

Unzip the offline package **once**, into a folder you will keep, and always install from that folder (installing the same plug-in from several unzipped copies can make Rhino answer "ID already in use"). In Rhino type `_PlugInManager`, press *Install...* and choose `TerrainBuilder.rhp` from the folder that matches your Rhino:

- `net8.0` or `net7.0`: Rhino 8 runs plug-ins on .NET (on Windows by default, on a Mac always). The two folders hold the same files, because a .NET 7 build also runs on the .NET 8 runtime, so use `net8.0` unless Rhino refuses it and then try `net7.0`. McNeel's documentation says which version of .NET each Rhino 8 release uses; we have not checked that here, and `TerrainAbout` prints the runtime Rhino really uses,
- `net48` for the optional .NET Framework runtime on Windows.

Restart Rhino. The same package holds `TerrainBuilder.Gh.gha`, the Grasshopper components (step CO-16). The offline folder also holds a small command-line tool, `terra`; you do not need it to use the plug-in. On **Windows** open a Command Prompt in that folder and type `terra help`: it starts `terra.exe`, one program that needs nothing installed (if the folder has no `terra.exe`, `terra.cmd` starts the same tool but needs the free .NET 8 Runtime from Microsoft). On a **Mac or Linux** type `./terra help` (it needs the .NET 8 Runtime too; if it says permission denied, run `chmod +x terra` once).

### 4.4 Windows App Control

Some Windows computers (usually at work or at school) only run programs that are signed by a publisher the administrator trusts. This is called **App Control for Business** (it used to be called WDAC). Unless your copy was built with a signing certificate (`TerrainAbout` tells how many files carry a signature; `docs/SIGNING_SETUP.md` explains how the owner does it), the Terrain Builder files are **not signed**, and we have never run them on a computer that enforces such a policy. If Rhino refuses to load the plug-in, do not look for a way round the policy. Read `docs/APP_CONTROL.md`: it says what to ask your administrator for, and where Windows records what it refused. You can also run `TerrainDiagnose` (if the plug-in loaded) to get a short report that names the files and their signature state.

### 4.5 Does Rhino load the plug-in?

Do this after every install. It takes one minute.

1. Restart Rhino 8.
2. Type `TerrainAbout` and press Enter. You should see a line with the product name, its version, the Rhino version and the runtime in use, and a line about code signing.
3. Open the **Panels** menu (in a French Rhino: *Panneaux*). **Terrain Builder** should be in the list.

If `TerrainAbout` prints, the plug-in loaded. If Rhino says at start-up that it could not load it, or if `TerrainAbout` is an unknown command, that is a result too, not a failure of yours: go to step CO-20 of `docs/RHINO_VERIFICATION.md`, then CO-21 (`TerrainDiagnose`), CO-22 (what Windows recorded) and CO-23 (after your administrator has allowed it), and send back what they ask for. Do not retry with other tricks.

The language of the commands and windows follows Rhino's language. To change it, change Rhino's language and restart Rhino (step CO-17).

### 4.6 What Windows may show when you open a downloaded file (nobody who wrote this has seen it)

Windows marks a file that comes from the internet (a browser download, a mail attachment, a file from a chat or a cloud drive) with a hidden label, the *Mark of the Web*. Everything that *Extract all* unzips from a marked zip is marked too. What the mark leads to depends on the computer and on its settings, and cannot be predicted from here. These are the possibilities that Microsoft's documentation describes:

- Explorer may show **Open File - Security Warning** ("The publisher could not be verified") when you start `terra.exe` or another program of the folder.
- **Microsoft Defender SmartScreen** may show a blue window, **Windows protected your PC**. *More info* then shows a **Run anyway** button; on some computers the choice is not offered.
- **Smart App Control** (when it is on) and **App Control for Business** (when a policy is set) may refuse unsigned program files without any button to override: part 4.4 and `docs/APP_CONTROL.md`.
- **Rhino** may refuse to load `TerrainBuilder.rhp`, or a library next to it, that still carries the mark: the message says that access is refused, and `TerrainDiagnose` explains it (step CO-21).

What you can do, from the simplest:
1. **Unblock the zip before you extract it.** Right-click the `.zip` file > *Properties*. If the *General* tab has a line **Security: This file came from another computer and might be blocked to help protect this computer**, tick **Unblock** and press *OK*, then extract. If the box is not there, the file is not marked. In PowerShell the same is `Unblock-File -Path .\<name of the zip>.zip`. Do this **before** extracting: files that were already extracted keep their mark.
2. **Or install through Rhino and not through the zip:** `_PackageManager`, search *terrain-builder* (part 4.1). Rhino itself puts the files in place; we expect that Windows has no reason to mark files that a program wrote, but we have not tried it.
3. **Or, if you are the owner,** build a signed package (`docs/SIGNING_SETUP.md`).

What a **signed** package changes: with a signature from a certificate that Windows trusts, Smart App Control and App Control can allow the program files, and the dialogs name the publisher instead of "unknown publisher". What it does not change: a publisher that Windows has not seen before can still get the SmartScreen question for a while (Microsoft's reputation system; nobody can say how long), and a marked file still carries its mark.

**The authors have never seen any of these dialogs**: they have never run Terrain Builder on Windows. This part is what the documentation says. Step CO-96 of `docs/RHINO_VERIFICATION.md` asks you to look, and to tell us what really appears.

### 4.7 Check that the files are the ones that were published

The release comes with `SHA256SUMS`, a text file with one *checksum* per released file. A checksum is a long number computed from a file: if one byte changes, the number changes. Windows computes it without any extra program. Do this **before** you unzip:

- PowerShell: `Get-FileHash -Algorithm SHA256 .\TerrainBuilder-<version><label>-offline.zip`. Compare the `Hash` it prints with the line for that zip in `SHA256SUMS` (capital or small letters do not matter).
- Command Prompt: `certutil -hashfile TerrainBuilder-<version><label>-offline.zip SHA256`. The long number on the second line is the checksum.

After unzipping, check the whole folder with the tool that is in it: open a terminal in the folder and type `terra.exe package check-folder .` (Windows) or `./terra package check-folder .` (Mac, Linux). It reads `SHA256SUMS.txt` inside the folder and says if a file was changed, deleted or added, and if a file that every package holds (the licence, the plug-in libraries of the three layouts, the guides) is missing. On its last lines it prints the checksum of `SHA256SUMS.txt` itself: compare it with the line that ends in `/SHA256SUMS.txt` in the release's `SHA256SUMS` (or give it to the tool: `--sums-sha256 <that value>`); then you know that the folder is the published one. **What it cannot do:** a list of checksums inside the folder it describes only shows that the folder is complete and consistent. Against someone who changed both the files and the list, only the comparison with the published value and the signatures of the program files help. (`sha256sum` does not exist on Windows: use the two commands above.)

### 4.8 Two install questions only Rhino can answer

Two things in the way this plug-in is installed could not be tried without Rhino. We name them instead of hiding them:

1. **Installing a `.yak` file that is on your disk with Yak** (`yak install <the file>`, part 4.1). Yak is made for packages that come from Rhino's server; we have not seen it accept a package file from a folder, and it may need another form of the command.
2. **Two folders with the same plug-in.** The package holds a `net7.0` and a `net8.0` folder with the same files, and so the same plug-in identity (its GUID), next to `net48`. Rhino should load one of them, for the runtime it uses; we do not know whether it accepts two folders with one identity without a message such as "ID already in use" or a second entry in its plug-in list.

Step CO-97 of `docs/RHINO_VERIFICATION.md` asks you to look at exactly that and says what to send back. If either goes wrong, your report is the result we need (part 12).

## 5. Your first ten minutes

All of this is meant to work offline. Do it in this order, in a new Rhino file whose units are metres (*Document Properties > Units*).

1. **`TerrainAbout`** (step CO-1). It prints the version and the runtime. This is what you quote when you report something.
2. **`TerrainSelfTest`** (step CO-5). It builds three small test surfaces through the whole pipeline inside Rhino and prints one line per check. Every line should say PASS and the last line should say `SELF-TEST PASSED` (in a French Rhino: `AUTO-TEST RÉUSSI`). Copy the whole output if anything is different.
3. **`TerrainTutorial`** (step CO-8). It first asks which example to build (Enter takes `SyntheticMetres`, the first of the list): two **synthetic** examples, `SyntheticMetres` (WGS 84 / UTM zone 35S, a southern-hemisphere UTM zone) and `SyntheticAlbers` (an Albers equal-area conic grid), both in metres, each an invented terrain with three invented buildings that is no real place. It builds a solid of about 100 m from the example you chose, one explained step at a time, and ends with the word VERIFIED and a report in your browser. The examples are only samples, and every other step works for any place. The face count it should print is written in step CO-8.
4. **`Terrain`** (step CO-7). This opens the **wizard**. On the quick screen there are three cards and one big button:
   - *1 Your data*: press *Add folder...* or *Add files...* and choose elevation tiles or a LiDAR file of your own place. One line tells you how the check of the files went. Rhino must never freeze while a big folder is read, and *Cancel* must stop it within a second.
   - *2 Your area*: if your data is one small tile, the area is chosen for you. If it is large, or several tiles, nothing is guessed: *Build* stays grey and a sentence under it says why, until you draw the area on the map, select a closed curve in Rhino, or use one whole tile.
   - *3 What do you want?*: a surface or a solid block, contours or not, and a detail level: **Fast**, **Balanced** (the recommended one) or **Exact** (every data point kept). A sentence under the choice tells you the accuracy, the number of faces and the time.
   - Press *Preview* to see a coarse version, then *Build*. **Enter never builds.** *Back*, *Next*, *Exit*, Esc and F1 (help for this page) work on every page.
5. **`TerrainVerify`** (step CO-9). Select the terrain and run it. It prints the ten guarantees with numbers and the word VERIFIED. If you move one point of the terrain by hand and run it again, it must say what differs and must not say VERIFIED. Undo takes the point back.
6. **`TerrainExport`** (step CO-10). Export one format, for example `stl` or `obj`. Every file is read back and measured against the model; a table says PASS or FAIL for each.

The *Level* list in the wizard header (**Beginner**, **Standard**, **Expert**) decides how much you see. Start as Beginner. Everything stays reachable through the search box.

## 6. The main jobs

The plug-in has many commands. You need only a few of them. The manual (`TerrainHelp`) lists every one; this table is the map. Each job names the steps of `docs/RHINO_VERIFICATION.md` that check it (the same list in French, with the same step numbers, is `docs/RHINO_VERIFICATION.fr.md`).

| I want to... | Commands | Needs | Checked by |
|---|---|---|---|
| Say where my site is | `TerrainLocate` (or the *Where?* box in the panel) | nothing | AP-1 to AP-6 |
| Find and fetch data for a place | `TerrainProviders` | a place; the internet only for *Find* and *Download* | AP-7 to AP-11 |
| Download tiles from one national source, IGN France (optional helper) | `TerrainDownload` | the internet and *Online data* on; only for metropolitan France | CO-44 |
| Check files before building | `TerrainAudit`, `TerrainAuditSheet`, `TerrainRecent` | your files | CO-7, CO-45 to CO-47 |
| Make a terrain | `Terrain` (wizard), `TerrainBuild`, `TerrainPickArea`, `TerrainEstimate` | your data | CO-7, CO-48 |
| Check, rebuild or refine a terrain | `TerrainVerify`, `TerrainUpdate`, `TerrainRedetail` | a terrain you built | CO-9, CO-25, CO-49 |
| Contours, sections, a point | `TerrainContours`, `TerrainSection`, `TerrainSectionProbe`, `TerrainProbe` | a terrain you built | CO-11, CO-12 |
| Export for 3D printing or other CAD | `TerrainExport`, `TerrainPrinterCheck`, `TerrainCutFill`, `TerrainAnnotate` | a terrain you built | CO-10, CO-50, CO-51 |
| Buildings from a point cloud | `TerrainCity`, `TerrainCityEdit`, `TerrainCityUpdate`, `TerrainCityExport`, `TerrainCityReport` | a LiDAR point cloud | CY-1 to CY-17 |
| Materials and sky | `TerrainMaterial`, `TerrainSky` | objects in the file | MA-1 to MA-20 |
| Trees, lawns, gardens | `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit`, `TerrainGarden`, `TerrainGardenSchedule` | a place, ideally a terrain | FL-1 to FL-19, PL-1 to PL-18 |
| People and crowds | `TerrainFigure`, `TerrainFigureEdit`, `TerrainCrowd` | nothing | FG-1 to FG-20 |
| Sun and shadows | `TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries` | a place (the Earth anchor point, or typed) | SU-1 to SU-20 |
| Pictures and 3D scene files | `TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView`, `TerrainRenderLive`, `TerrainRealistic` | a model, a place and a moment | RN-1 to RN-25, CO-68 to CO-70 |
| A site report (weather, climate, soil, hazards) | `TerrainReport`, `TerrainEnvCache` | a place; the internet only if you allow it | EV-1 to EV-18 |
| Say it in words | `TerrainDo` | nothing | IN-1 to IN-25 |
| Settings and help | `TerrainSettings`, `TerrainSet`, `TerrainStylePreset`, `TerrainPanel`, `TerrainHelp` (or `TerrainManual`, the same command), `TerrainReleaseNotes` | nothing | CO-13, CO-52 |
| More control, when you are ready | `TerrainOrigin`, `TerrainHeights`, `TerrainZones`, `TerrainBreakLines`, `TerrainFootprint`, `TerrainCompare`, `TerrainDeviation`, `TerrainRecolor`, `TerrainRampEditor`, `TerrainRampCheck`, `TerrainColourVision`, `TerrainLock`, `TerrainUnlock` | a terrain you built | CO-31 to CO-43 |
| Check the install | `TerrainAbout`, `TerrainSelfTest`, `TerrainDiagnose`, `TerrainTutorial` | nothing | CO-1, CO-5, CO-8, CO-21 |

**Four commands you can ignore:** `TerrainSpike`, `TerrainKnownAnswer`, `TerrainBenchmark` and `TerrainRebuildCompare`. They are for the people who build the plug-in. You only run one of them if a test step asks you to (for example CO-6 asks for `TerrainSpike`); step CO-53 says what the other three print.

### The Earth anchor point

The sun, the site report, gardens, trees and pictures all need to know where on Earth your model is, and where north is. Rhino keeps that in the **Earth anchor point** of the file (Rhino's own command `EarthAnchorPoint` opens it; the same data is on a page of *Document Properties*). A terrain built by Terrain Builder sets it for you (step CO-14 checks this). If your file did not come from Terrain Builder, set the latitude and longitude of your site there. Without it the sun commands ask you to type a place instead, and say so.

### A few examples of the same job in different places

- **Say where.** In the *Where?* box or `TerrainLocate`, type `Utrecht, Netherlands`, `Valparaíso, Chile`, `Nairobi, Kenya`, `Kyoto, Japan`, `Bern, Switzerland` or `Austin, TX`; or a city with its state, as you would say it (`Boston, MA`, `portland or`, `Toronto, ON`, `sydney nsw`, `London, England`); or a postal code (`02139 US`, `SW1A 1AA`, `M5V 3L9`, `1012 AB`); or a latitude and longitude such as `52.0907, 5.1214`; or a UTM position such as `31U 500000 5770000`. A name that several places share (Portland with no state, for one) is never guessed: you get a short list and click the one you mean. It works without internet for the places in its built-in list (about 5 million named places, villages and hamlets included) and for the postal codes of 122 countries (docs/POSTAL_COVERAGE.md).
- **The southern hemisphere.** In Valparaíso December is summer. The sun and the garden calendar follow the hemisphere of the place (SU-5 and PL-11 check this).
- **A place without national data.** The plug-in lists world-wide data only and says that there is no national source (AP-11).

## 7. How to read the messages and codes

Terrain Builder talks to you in short messages. Each one has a **code**: a letter and a number.

- **E** (error) stops what you asked. Read it, do what it says, try again.
- **W** (warning) is a note. You can accept it, and the report keeps a record of it.
- **I** (information) just tells you something.

Messages are in your Rhino's language. Select the text in Rhino's command history and copy it when you report a problem, with its code. The 25 you are most likely to meet:

| Code | What it means | What to do |
|---|---|---|
| E101 | The file is not a format the plug-in knows | Add a GeoTIFF or other raster, or a LAS, LAZ or COPC point cloud |
| E201 | Your data does not say which coordinate system it uses | Type it in the box *Coordinate system you name for the model* (setting `Place.Crs`, for example an EPSG code), or tick the automatic map zone in the *Where?* box. The plug-in never guesses |
| E203 | A tile's position, its name and its companion file disagree | Download the tile again, or remove the companion file of another tile |
| W800 | The file states no coordinate system | Check that the one you named is the one of the data |
| W801 | The point cloud has no classification | Use a file with a ground class, or be sure the points are bare ground |
| E805 | The file does not say where an elevation tile lies | Give the tile its usual name (for example `N45E006.hgt`), or set its position by hand |
| E150 | Some places in your area have no data | In the window that appears press *Fill the gaps (recommended)*, or *Keep them as holes*, or choose a smaller area |
| W302 | Some nodes have no data | Accept it, or choose how gaps are treated |
| W120 | Two tiles overlap | Accept it (the rule that was used is written down) |
| W305 | Your area is far from Rhino's origin | Use a local model origin (the centre of the area) |
| E140 | Too many faces | Press *Lower the detail*, or choose a smaller area |
| E050 | Notes must be accepted before building | Accept them in the check list, or fix their cause |
| E051 | Notes are set to block the build | Fix their cause, or change *What a warning does* (setting `Audit.WarnPolicy`) |
| E402 | The check failed | Nothing is marked verified; open the report to see which nodes differ |
| E180 | The saved job comes from a newer version | Update the plug-in, then open the job again |
| E603 | A tile index answered in a format the plug-in does not know | The service may have changed: use a saved index or download tiles by hand |
| E1040 | The place or the position was not understood | Type for example `Bern, Switzerland`, `46.95, 7.45` or a UTM position |
| E1041 | The place is not in the built-in list | Add the country, type coordinates, or switch on the online place search |
| W1046 | Your area is wide for one map zone | Choose a smaller area, or name a coordinate system that fits |
| E1050 | A service needs the internet and you have not allowed it | Tick the permission in the site report window (setting `Env.OnlineConsent`) |
| E1051 | Offline mode is on and nothing is saved for this place | Switch offline mode off and allow online use once |
| W1087 | The sun is below the horizon at that moment | Choose a time when the sun is up, or accept the night look |
| E1081 | The camera cannot be used | Choose another view |
| E1082 | A quality, view or file format is not known | Choose one of the names listed in the message |
| E1099 | The scene is too large to render | Render a smaller area, or choose the Draft quality |

If your code is not here, the manual (`TerrainHelp`, then *Troubleshooting*) and `docs/MESSAGE_CODES.md` list more.

**The window that stops a build.** For a few problems (E150, E140) a small window appears with buttons instead of just a code. Choose a button; the build runs again at once.

## 8. Where your files go

- **Next to your Rhino file.** When the file is saved, the build writes its exports, reports and provenance files in a folder named after it, ending in `_terrain`. Data you download goes in `terrain-data`, then a folder per place, then a folder per provider, inside that folder; each file has a `.provenance.json` beside it that says the provider, the credit, the licence and a checksum. Pictures go in `TerrainBuilder-render`, sun diagrams and series in `TerrainBuilder-sun`, both next to the Rhino file.
- **Unsaved file.** Save the file first. If it is not saved, Terrain Builder uses your computer's temporary folder, which is cleared from time to time.
- **Saved copies of online answers** (site report): a folder `TerrainBuilder/envcache` in your user profile (the full path is shown by `TerrainEnvCache`). `TerrainEnvCache` shows it, opens it or deletes it.
- **The log.** `TerrainSettings`, the button *Presets, log, text size and language...*, then *Log*, opens the folder. The log can contain folder names. Read it before you send it, and cut out what you do not want to share.
- **Start-up report.** If Rhino could not load the plug-in, `TerrainDiagnose` writes `startup-report.txt` and its last line says where.

## 9. What is online and what is not

**Everything that can use the internet is off until you switch it on, and there is no telemetry.** Shared job and preset files cannot switch any of it on. The complete list is generated from the plug-in's own provider lists, so it cannot drift from the code: `TerrainAbout` prints a summary of it (the counts and the hosts of the place search, IGN, the national height grids, the site report and the language model), and the full list of the provider hosts is written at the end of the troubleshooting chapter of the manual (`TerrainHelp`). In short, the plug-in can reach:

| What | The switch | What is sent |
|---|---|---|
| Place search | *Online place search*, in the *Where?* box (off by default) | only the place name you typed, to `nominatim.openstreetmap.org`. Coordinates and names of the built-in list never leave your computer |
| The data finder and downloads | *Online data*, in the *Where?* box (off by default) | the rectangle of your area, rounded to 6 decimals of a degree, to the host of the provider chosen for your place. Before a download you are told the number of files, their size, the provider and its licence, and you confirm |
| IGN France | *Online data*, and the job's imagery setting | the tile index and the tile and imagery download on `data.geopf.fr`, only for an area in metropolitan France |
| National height grids | *Online data*, and your *Yes* in a window that names the file, its size and the host (the *Method* option of `TerrainHeights`, or `terra grids get <file> --online`) | only the request for the file of the grid you chose, on `cdn.proj.org`: no position and nothing about your model. The file is kept only when its SHA-256 matches the catalogue |
| The site report | the permission in the report window (setting `Env.OnlineConsent`), and *Work offline* off (setting `Env.OfflineMode`) | the rounded position to the weather, elevation, soil and earthquake services of the report: `api.open-meteo.com`, `archive-api.open-meteo.com`, `rest.isric.org` and `earthquake.usgs.gov` |
| The language model for `TerrainDo` (optional) | *Use the online language model* (setting `Intent.LlmEnabled`) and your agreement | only when the built-in grammar does not understand a request, the sentence you typed, to the address in `Intent.LlmEndpoint` (by default `api.anthropic.com`), with your own key, which stays on your computer |
| The city providers | *Allow the provider to use the network* (setting `City.OnlineConsent`) | a provider that downloads data only runs when this is on |

Everything else, including all of part 5, is meant to work offline. Online answers are saved on your computer (part 8), so a second report for the same place can work offline.

## 10. Settings in five lines

1. There are hundreds of settings. You do not need them to start: the wizard's quick screen has the three choices that matter.
2. The **Level** list (Beginner, Standard, Expert) and the **search box** (Alt+F) in the wizard find any setting in English or French, with or without accents.
3. **Reset to recommended**, on step 3 of the wizard, puts changed settings back.
4. `TerrainSettings` opens the list of every setting with a search box; its button *Presets, log, text size and language...* leads to the presets, the defaults, the log, the text size and the language (typed with a dash, `-TerrainSettings`, it shows those options directly, for scripts). `TerrainSet` changes one by its name (for example `Surface.MaxError`). `TerrainStylePreset` saves and loads a style.
5. A setting's technical name is in its tooltip: hold the mouse over it.

## 11. When something does not work

- **`TerrainAbout` is an unknown command.** The plug-in did not load. Part 4.5, then CO-20 to CO-23. Check in `_PackageManager` that it is installed and enabled for Rhino 8.
- **The panel is missing.** Type `TerrainPanel`.
- **Rhino says "ID already in use".** Rhino already holds the plug-in from another copy. Close Rhino, delete the older unzipped folders, reopen Rhino and install once (step CO-1).
- **A window is cut off or too small.** This is a bug. Use `TerrainSettings`, its button *Presets, log, text size and language...*, then *TextSize*, and set it to 100 %, then report with a screenshot and your screen size (step CO-26).
- **The *Build* button is grey.** A reason is written under it. The usual ones: no data yet, no area chosen, or the estimate is too large.
- **Rhino shows "not responding".** The plug-in is meant to do slow work in the background. Report it, with what you were doing and for how long.
- **A message with a code.** Look it up in part 7.
- **The data has no coordinate system.** Message E201. Name the system, for example an EPSG code such as `EPSG:32631`, in `Place.Crs`.
- **A site-report part says "could not be loaded".** Message E1050 or E1051: see part 9.
- **The sun is in the wrong place.** Check the Earth anchor point and the north angle (steps CO-14 and SU-8).
- **A step in the test file does not match what you see.** That is the most useful thing you can tell us: send the step number, what you expected and what you saw.

## 12. How to report a problem

Please send, in one e-mail or one note:

1. **The step number** if you were following `docs/RHINO_VERIFICATION.md`, or what you were doing if not.
2. **What you expected, and what happened.** A screenshot helps.
3. **The text of `TerrainAbout`**: version, Rhino version, runtime.
4. **The message code and its text**, copied from Rhino's command history.
5. **The log**, from `TerrainSettings`, its button *Presets, log, text size and language...*, then *Log* (look through it first, see part 8).
6. If the plug-in did not load: **the report of `TerrainDiagnose`** (or `startup-report.txt`) and what Event Viewer says (CO-20 to CO-22).
7. If you can share it: the `.terrajob` file of the model. Never send a model or data you are not allowed to share.

## 13. For testers: what to run and what to send back

You are testing the Rhino layer, which nobody has run before (part 1). You do not need to test everything. A first round takes about 40 minutes and is called the **smoke test**.

### 13.1 The data you need

- **For the smoke test:** a small piece of elevation data of **any place you like**, in any country and any coordinate system: a **LiDAR point-cloud tile** (LAS, LAZ or COPC), or an elevation raster (for example a GeoTIFF). A tile of about 1 km by 1 km is plenty. If you have no data of your own, `TerrainTutorial` and the sample it ships with are enough for CO-5, CO-8 and CO-9; steps that need a point cloud (the city, steps CY-3 to CY-17) need a LAS, LAZ or COPC file. **The package writes you some:** open a terminal in the folder of the package and type `terra sample terra-samples` (on Windows `terra.exe sample terra-samples`). It writes, in a few seconds, INVENTED city LiDAR files for five places on four continents (they are not real places; each is named only as a test case), the invented tiles for the special cases of the steps (a gap, a seam, two coordinate systems, feet, a height system, buildings), and an old job file: all of it is invented, none of it is a real place. A `README.txt` in the folder says which step uses which file. You can also supply a file of your own (or one that `TerrainProviders` finds for your place); the steps say where a sample is enough.
- **Where to get a tile, free of charge:** type your place in the *Where?* box (or `TerrainLocate`), then run `TerrainProviders`: it lists the providers its registry knows for that place, with their licence and credit, and works offline. Turning on *Online data* lets *Find* and *Download* fetch the files. If you would rather download by hand, these providers are named in the plug-in's own registry (we did not check that each one has data for every place, and the licences say "read the terms on the provider page"):
  - USGS 3DEP LiDAR point clouds (EPT on AWS), United States: https://registry.opendata.aws/usgs-lidar/
  - OpenTopography point clouds (research LiDAR surveys), many places: https://portal.opentopography.org/dataCatalog
  - swisstopo swissSURFACE3D point cloud, Switzerland: https://www.swisstopo.admin.ch/en/landscape-model-swisssurface3d
  - AHN point clouds (AHN4/AHN5), Netherlands: https://www.ahn.nl/ahn-viewer
  - IGN LiDAR HD point clouds, France: https://geoservices.ign.fr/lidarhd
  - Australia ELVIS (Geoscience Australia elevation: LiDAR, DEM): https://elevation.fsdf.org.au/
  - Shizuoka prefecture LiDAR point clouds, Japan: https://www.geospatial.jp/ckan/dataset/shizuoka-point-cloud
  - For a place in the United States, the official GIS portal of the state or territory the place is in (all 50 states, the District of Columbia and the five territories; for Massachusetts, the MassGIS LiDAR Terrain Data page): `TerrainProviders` lists it first, then the federal programs (USGS 3DEP and The National Map, NOAA Digital Coast, NAIP, FEMA flood maps ...), then the world-wide sources, and says for each whether the plug-in finds its tiles itself or only opens its web page.
  - For a place with no LiDAR, the registry has a world-wide surface model, *Copernicus DEM GLO-30 (30 m, world)*, which `TerrainProviders` can find and download.
- **Check its coordinate system.** If your file does not state one, you will get message E201 and be asked to name it (for example an EPSG code). That is the correct behaviour; step AP-5 checks it.

### 13.2 What to run

Open `docs/RHINO_VERIFICATION.md` (the same list in French is `docs/RHINO_VERIFICATION.fr.md`, with the same step numbers). It is the master list and this guide does not repeat it. Do in this order:

1. **The smoke test** (about 40 minutes): CO-1, CO-5, CO-7, CO-9, CO-10, AP-2, FL-4, MA-2, SU-3 and RN-3, in that order. Each step says exactly what to click, what you should see, and what to send back.
2. **On Windows with App Control**, CO-20 to CO-23, even if nothing seemed wrong.
3. **Then the sections you care about**, in any order: the city (CY), trees (FL), materials (MA), the sun (SU), people (FG), words (IN), plants (PL), the site report (EV), pictures (RN), and the rest of the core (CO-2 to CO-4, CO-11 to CO-19, CO-24 to CO-30).
4. **Try the small screen** once (the file explains how, at the top) and **French** once (Rhino in French, restart): AP-4, CO-17 and the "French" step of each section.

### 13.3 What to send back

- **The results sheet** at the top of `docs/RHINO_VERIFICATION.md`: copy it into an e-mail and write PASS, FAIL or SKIP and one line of notes for every step you did. Say the number: "SU-5 failed: I see 9 h 40".
- **What each step asks under "Send back"**: a screenshot, the text of the command line, or yes/no.
- **`TerrainAbout`** once, so we know the version, the Rhino and the runtime.
- **Your computer**: Windows 11 or macOS, which Rhino 8 version, your screen size and scale.
- **The place and data you used** (the provider and the file name), so that we can tell a plug-in fault from a data fault.
- **Anything that felt wrong even if it passed**: a confusing word, a button you did not find, a wait that felt too long.

If you can do only one thing: do CO-1 and send the result. Whether the plug-in loads at all is the most valuable answer we are missing.

## 14. What it does not do

- It does not make data. The model is not more accurate than the data it reads, and the report says how well the model matches that data.
- It does not guess a country or a coordinate system, and it does not choose an area for you when your data is larger than one small tile.
- It does not give design values. The site report (weather, climate, soil, hazards) is a guide for early thinking, not a survey and not a design basis.
- The plant table is approximate, and the native and invasive lists are broad. Check them locally before you plant.
- It does not run on Rhino 7 or older.
- It has not been run inside Rhino by its builders (part 1).

## 15. Words you will meet

| Word | Meaning |
|---|---|
| Elevation data, DEM | Heights of the ground on a regular grid |
| DSM | Heights of the top of everything: ground, roofs, trees |
| LiDAR, point cloud | A laser survey: millions of measured points (LAS, LAZ, COPC files) |
| Tile | One rectangular piece of a big data set (French: *dalle*) |
| Node | One point of the grid |
| Nodata | A place where the file has no value (French: *valeur absente*) |
| Coordinate system, CRS | The rule that turns positions on Earth into numbers; EPSG is a catalogue of them |
| UTM | A family of map zones, numbered, north and south |
| Earth anchor point | The latitude and longitude Rhino stores for your model's origin |
| Verified | The model was compared with the data and the ten checks passed |
| Provider | An organisation that publishes data; the plug-in lists their licence and credit |
| Provenance | The record of where data came from, with its licence and a checksum |
