# Terrain Builder manual {#manual}

Terrain Builder builds a verified 3D terrain model in Rhino 8 from LiDAR point clouds, elevation rasters and photos of any place on Earth: name a place or give coordinates, and the data keeps its own coordinate system. The IGN LiDAR HD service of France is one optional data provider among others; everything also works offline with files you supply. Every model comes with a report that states, with numbers, what is exact and what is interpolated. Use the search box above to find a topic; press F1 in any wizard page to open the matching section.

## Start here {#start-here}

New to Terrain Builder? The easy guide is the file `START_HERE.md` (French: `START_HERE.fr.md`), at the top of the package folder and at the root of the `.yak` and `.rhi` packages. It is written for someone who has never used the plug-in, and it ends with what testers should send back. In five lines:

1. Install the plug-in (Package Manager, the `.rhi` file, or `_PlugInManager` with `TerrainBuilder.rhp`), restart Rhino, then type `TerrainAbout`. If it prints a version, the plug-in loaded; if not, see `docs/APP_CONTROL.md` and step CO-20 of `docs/RHINO_VERIFICATION.md`.
2. Run `TerrainSelfTest`, then `TerrainTutorial`: both work offline.
3. Run `Terrain` and build a terrain from the data of your own place, anywhere on Earth.
4. Every message has a code (E, W or I and a number); see *Troubleshooting* below.
5. Be aware that the Rhino side of the plug-in was written without running Rhino: testers are the first to run it, and `docs/RHINO_VERIFICATION.md` lists what to check.

## Quick start {#quick-start}

**Where is it?** Terrain Builder adds a dockable panel to Rhino 8: open the **Panels** menu and choose **Terrain Builder** (or right-click any panel tab). The command `TerrainPanel` opens the same panel, and the command `Terrain` opens the guided wizard (a window). See *The Terrain Builder panel* below.

1. Run the command `Terrain`. The wizard opens on the **quick screen** (Alt+0): three cards and one big **Build** button. *1 Your data*: *Add folder...* or *Add files...* (or drop them anywhere); one line says how the check went (*All 24 checks passed*, or *3 notes - review*). *2 Your area*: the map shows your tiles. One tile of at most 4 million nodes (1 km x 1 km at 0.5 m) is selected for you; for anything larger, or several tiles, no area is guessed: the card says *Your data covers 14 square kilometres. Choose your site: select an outline in Rhino, draw on the map, or use one whole tile.*, the map is zoomed to the data and Build is disabled (with that reason) until you choose. *Use the whole data* stays available as an explicit button. *Select your site outline in Rhino* hides the window so you can pick a closed curve, a surface or draw a rectangle; *Draw on the map* lets you drag a shape. *3 What do you want?*: Terrain surface or Solid block for 3D printing, With contour lines, Add photos, and a level of detail (Fast, Balanced, Exact) described in terms of accuracy ("Surface stays within 5 cm of your data. About 31,000 faces, about 2 seconds.").
2. Press **Preview** for a quick coarse mesh in the Rhino viewport, then **Build**. A card tells you the result in words ("Checked: matches your data exactly") and offers the report and *What next?* (contour lines, a section, export for 3D printing, save the settings as a preset).
3. **Customize...** goes to the three steps: **1 Data and area** (Alt+1), **2 Model** (Alt+2), **3 Build** (Alt+3). See *The wizard* below. Nothing has to be typed anywhere: the optional extras are drop-downs and buttons.
4. A BLOCK in the check must be fixed; notes (warnings) are accepted with one question when you build, or one by one in the check list.

To see the whole thing work, run `TerrainTutorial`: it asks which example to build (Enter takes the first) and builds a solid of about 100 m from the data shipped with the plug-in, step by step. Two examples are **synthetic** (an invented terrain with three invented buildings, no real place, in a southern-hemisphere UTM zone and on an Albers conic grid, both in metres) and work wherever you are. If the shipped `tutorial` folder cannot be found (for example when only the `.rhp` was copied), the same data is taken from the copy inside the plug-in.

## The wizard {#wizard-screens}

**Levels.** The *Level* list in the header chooses how much is shown: **Beginner** (the quick screen only, with the *Customize...* link), **Standard** (the quick screen and the three steps) and **Expert** (everything open, with the search box up front). The choice is remembered (plug-in setting `wizardLevel`); a first run starts as Beginner. Every setting stays reachable at every level through the search.

**Search.** The box in the header (Alt+F, or the *Search settings* link in Beginner) finds any of the {{count.settings}} settings in English or French, with or without accents ("ombrage", "hillshade", "contour", "photo", "base", "exag"). Choose a result: the wizard goes to its step, opens its section and the *More options* group around it, scrolls to the control and focuses it. *Show every setting as a list* opens the flat list of all settings with a filter box.

**Step 1, Data and area (Alt+1).** Left: the file list, *Add folder...*, *Add files...*, a plain summary, and the check as ONE line (*All 24 checks passed* or *N notes - review*): *Review* opens the list of checks, where a note can be accepted, fixed (where a fix exists) or read in plain words, and *Accept all and continue* records all notes as accepted. Right: the tile map (drag a shape; drag the corners; mouse wheel zooms, right-drag pans) and the *Area* list: **Whole data** (the default), Whole selected tile, Draw on the map, From a Rhino curve or surface, From a file (shapefile, GeoJSON), A saved area; *Save this area...* asks for a name only when you choose to save. With data and no area, the whole data is selected; an area outside every tile is reported ("This area is outside your data") and the map always fits the data. Below: **Optional extras** (one line when closed: *No extras*, or "1 extra area, 2 detail zones"): additional areas, detail zones, local re-detail regions, sections and break lines, each added by a drop-down (draw on the map or pick a Rhino curve; a section by two clicks on the map) and removed with the *Remove* button of its entry. **Detail zones and re-detail regions** take a detail level instead of a typed error bound: **Fine** = half of the model's error bound e, **Finer** = a fifth, **Finest** = a tenth, never below 5 mm (for e = 0.05 m: 25 mm, 10 mm, 5 mm). **Exact numbers (optional)** holds the typed corner coordinates, the shape, the position lookup, typed section points and the area settings; nothing in it is needed to build. Then *Photos*, *Check and repair* and the file-reading options, collapsed.

**Step 2, Model (Alt+2).** Three sections: *Surface (level of detail)*, *Solid (base, shell, tiles)* and *Style (colours, contours)*. Each shows its common settings first and a *More options* expander with the rest, split into groups (Style's {{count.style}} settings are grouped as Colours and shading, Water, Photos on the model, Contour lines, Spot heights and so on). Labels are plain language; the technical name is in the tooltip. *Edit gradient...* (colour ramp), the printer profile, split tiles, labels and the derived products are all here.

**Step 3, Build (Alt+3).** The settings that differ from the recommended ones in plain words (*3 settings differ from the recommended ones*, with *Reset to recommended*), the estimate, the verification and report options, *Build* and *Preview*, then the export and speed sections.

**The quick screen in detail.** *Detail level*: **Fast** (the adaptive mesh with e four times the balanced one, at most 2 m), **Balanced** (e is a tenth of the node step, grown for tall relief, 2 cm to 50 cm), **Exact** (every data point is a corner of the surface). The sentence under it gives the accuracy, then the faces, time and memory of the build. If the estimate is too big (amber above 2 million faces or 2 minutes; red above 10 million faces, 10 minutes or the memory budget) a line says so ("This would make about 9,000,000 faces and take about 4 minutes") with two buttons: *Choose a smaller area* (the area is shrunk around its centre to about a million faces) and *Lower the detail*. The guard also looks at the size of the area: amber above 16 million nodes, red above 25 million (the whole 14 km² mosaic of a real export folder is 60 million). **A red guard disables Build** (an amber one only warns), and the sentence says what the estimate is for (*This estimate is for your whole data: 5 km x 3 km (15 km²).*). **Places with no data** (holes in tiles, missing tiles) are counted inside your area before you build: with none, nothing changes; with small gaps (under 5 % of the nodes and no single hole over 2 % of the area) the gaps are filled by interpolation (`Surface.Nodata=Idw`, with the maximum fill distance raised to reach the deepest hole), the filled nodes are flagged and shown on their own layer *Filled (not data)*, and the screen and the result card say so (*1.3% of your area had no data. It was filled by interpolation and is shown on its own layer.*); with large holes (a missing tile) no terrain is invented: Build is disabled and the card offers *Choose a smaller area* (the largest rectangle of the data without any hole) and *Keep the holes (exact grid)* (the detail becomes Exact and the holes stay holes; a solid cannot be closed over holes). *Preview* shows a coarse mesh of the chosen area in the viewport. Under the Build button a reason is written whenever it is disabled ("Add your data first"). *New here?* On a first run without data a card offers the example site (`TerrainTutorial`).

**After a build** the result card shows a badge in words and colour (*Checked: matches your data exactly* / *Checked: within 5 cm of your data*, *Built, but N checks need attention*, *Not verified*), one line (faces, area, time), *Open the report*, *What next?* and the ten checks under *Show the ten checks*.

**Never frozen.** Reading and checking the tiles, the estimates and the quick plan run in the background: a bar says what is happening ("Reading 14 tiles... 6 of 14"), *Cancel* stops it at the next file at once, and the buttons that need the result (Build, Preview) are greyed with the reason ("Your data is being checked...") until it is ready. A result that arrives after you changed the files or the choices is ignored.

**Keyboard.** Alt+0 quick screen, Alt+1 to Alt+3 the steps, Alt+F search, Alt+Left / Alt+Right back and next, F1 help for the current screen, Esc or *Exit* closes (asking before discarding changes). Enter never builds.

## The Terrain Builder panel {#panel}

The panel is the compact "expert" view for repeat work; the wizard (`Terrain`) is the guided one for a first build. Open it in any of three ways: the **Panels** menu, then **Terrain Builder**; the command `TerrainPanel`; or the command `Terrain` (the wizard, which also tells you where the panel is the first time). It docks, floats and resizes like any Rhino panel, follows Rhino's light or dark theme and the text size of `TerrainSettings` (TextSize), and every button has a tool tip and an Alt+letter mnemonic (Tab moves between the buttons).

- **Current terrain** (top): the verification badge in words and colour (VERIFIED, UNVERIFIED, FAILED VERIFICATION), the name, mode, maximum error, exaggeration, the first 12 characters of the geometry hash, the number of faces and the plan area of the terrain of the active document. It shows the terrain you selected, otherwise the latest build, and updates after a build, a selection, an undo or any command. It only reads the text stored on the objects; nothing is measured.
- **One front door**: seven big buttons (*Terrain wizard*, *Update*, *Verify*, *Site report*, *Export*, *Say it in words* (`TerrainDo`), *Help*); every other command is under the collapsed *More tools* section.
- **What do you want to do?** Under the buttons two drop-down lists do the choosing for you: *Kind of work* (Guided, Build, Inspect, City (buildings), Materials and sky, Trees, lawns and garden, People and animals, Sun and shadows, Site data and report, Pictures and 3D scenes, Output, In words, Data, Tools), then *Tool* in plain words. A sentence under the lists says what the tool does; **Start** runs it. Nothing in the model changes before you confirm in the tool's own window. The same two lists appear at the end of the wizard (*Add to your terrain*), so after a build you can add buildings, trees, people, the sun, a report or a picture without leaving the guide.
- **Buttons**: *Terrain wizard...* (`Terrain`); Build (`TerrainBuild`, `TerrainUpdate`, `TerrainVerify`, `TerrainRedetail`); Inspect (`TerrainContours`, `TerrainSection`, `TerrainProbe`); City (`TerrainCity`, `TerrainCityUpdate`, `TerrainCityEdit`, `TerrainCityExport`, `TerrainCityReport`); Materials and sky (`TerrainMaterial`, `TerrainSky`); Trees, lawns and garden (`TerrainTree`, `TerrainLawn`, `TerrainGarden`, `TerrainFloraEdit`, `TerrainGardenSchedule`); People and animals (`TerrainFigure`, `TerrainCrowd`, `TerrainFigureEdit`); Sun and shadows (`TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`); Site data (`TerrainReport`, `TerrainEnvCache`); Pictures and 3D scenes (`TerrainRenderImage`, `TerrainRenderAnimation`, `TerrainExportScene`, `TerrainLook`, `TerrainLodView`); Output (`TerrainExport`); In words (`TerrainDo`); Data (`TerrainDownload`, `TerrainLocate`, `TerrainProviders`); Tools (`TerrainSettings`, `TerrainSelfTest`). Each runs the command exactly as if you had typed it.
- **Back and Exit everywhere.** Every window of Terrain Builder, including the single-page ones (the material window, the settings list, the place search, the colour-ramp editor and the result card), has a **Back** button (close this window, go back to where you came from, nothing is lost) and an **Exit** button (leave the whole tool). Long windows scroll and can be resized.
- **Quick settings**: maximum error, solid on or off, solid base, exaggeration, contour interval and output type, the same editors as the wizard's *Show every setting as a list* window. *Apply* saves them as the defaults of the next build, exactly like `TerrainSet`.
- **A toolbar button** (optional): in Rhino, Tools > Toolbar Layout, create a button and give it the macro `! _TerrainPanel` (or `! _Terrain` for the wizard).

## Any place on Earth {#any-place}

Terrain Builder works for any place that has elevation or LiDAR data: nothing in it is tied to one country. You say **where**, the plug-in tells you which data is published there, you fetch it (or load your own files), and every report carries the credit and licence of the data you actually used.

**Say where.** In the panel, the *Where?* box at the top (or the command `TerrainLocate`) understands, without internet:

| You type | Example |
|---|---|
| A city and its state or province (any case, any spacing) | `Boston, MA` - `boston ma` - `Austin, Texas` - `Portland, OR` - `Toronto, ON` - `Sydney NSW` - `Perth, WA` - `Cambridge, England` |
| A place and its country | `Utrecht, Netherlands` - `Valparaíso, Chile` - `Nairobi, Kenya` - `Kyoto, Japan` - `Bern, Switzerland` - `London, UK` |
| A postal code (any country of the list in `docs/POSTAL_COVERAGE.md`) | `02139 US` - `us 02139` - `Cambridge, MA 02139` - `SW1A 1AA` - `M5V 3L9` - `1012 AB` - `D02 X285` - `100-0001` - `110001 India` |
| Latitude and longitude, decimal or with N S E W (or O for west) | `52.0907, 5.1214` - `33.0472 S 71.6127 W` - `N35.0116 E135.7681` |
| Degrees, minutes, seconds | `35°0'41.76"N 135°46'5.16"E` |
| UTM | `31U 500000 5770000` - `UTM 19 south 263000 6370000` |
| MGRS | `18S UJ 23387 07396` |
| A plus code (Open Location Code) | `8FVC9G8F+6X` - or short, with a place: `9G8F+6X Zürich` |
| A map link or `EPSG:code x y` | `https://www.openstreetmap.org/#map=16/-1.2921/36.8219` - `EPSG:28992 155000 463000` |

A bare pair of numbers is always read as latitude and longitude; big projected numbers are never guessed to belong to a country (the wizard's *Go* box and `TerrainProbe` read a pair of metres in the coordinate system of the model, and say which one). **UTM letters:** after the zone number, `N` is the northern hemisphere; `S` is the southern hemisphere when the word UTM is written (`UTM 53S`), but it is also the name of a latitude band (32 to 40 degrees north), so without the word the plug-in checks which reading gives a possible northing and, when both do, asks you to write the word (`UTM 53 south ...`, `UTM 53 north ...`). Any other letter (`31U`, `19H`) is a latitude band and is checked against the position. The built-in list holds about 7 million named places of every country (position good to about 100 m), whatever their size: cities, towns, villages, hamlets, neighbourhoods, local administrative areas, counties, regions and countries, with the state, province or nation of the United States, Canada, Australia and the United Kingdom (a small town such as `Rutland, MA` is found, and so is a hamlet). `docs/PLACES_COVERAGE.md` gives the sources, their licences and the number of places of each country; a village that no source holds is found by its postal code or by the online place search. A name that several places share (`Portland`, `Cambridge`, `Paris`) is never guessed and never taken by size: the box shows *Which one?* with a short list (at most eight, the most populous first; one click, a double click or Enter uses a line), and `TerrainLocate` and `terra place` print the same list (`terra place Portland --pick 2` takes the second); add the state or country (`Portland, ME`) or a postal code to name exactly one. **Postal codes** are understood offline for 128 countries (the table is the GeoNames postal-code data; the countries and the precision of each are in `docs/POSTAL_COVERAGE.md`): a code whose shape tells the country (UK, Canada, the Netherlands with letters, Ireland, Japan, Poland, Portugal, Brazil) needs no country word; a number that several countries use (`02139` is a ZIP code and a code of other countries) is shown with the countries it fits, to choose from, or typed with the country (`02139 US`, `us 02139`, `02139, USA`). The status line then names the place, the postal code, the country and the map zone. **Nearest place.** A position that you type (coordinates, UTM, MGRS, a plus code, a map link) also gets the populated place nearest to it, offline, from the places list: `Nearest place: 2.1 km SW of Rutland, Massachusetts` (the direction is that of your point seen from the place; the nearest by distance, never by size or by kind; a point farther than 500 km from every populated place, at sea for example, gets `none within 500 km`); the *Where?* box, `TerrainLocate` and `terra place --near "42.37, -71.95" [--within 500]` say it, and the box says it again for the centre of the area when you use the position. Postal codes of Israel, Saudi Arabia, Egypt, Nigeria, Kuwait and Malta are read from the places of Overture Maps and are good to a district; the villages below 500 inhabitants that GeoNames holds come from the records of Who's On First (`docs/PLACES_COVERAGE.md` gives the numbers of each country, the sources, the licences, the hosts that were reached and refused, and says that the list is not complete). A name or code the lists do not know gets one short line that says what to try, and the online place search, if you tick it, sends only the name you typed. A name that is not in the list can be searched online (OpenStreetMap Nominatim) only if you tick *Online place search*; the text you typed is the only thing sent. The result says what was understood and how exact it is.

**What you see.** The country, the map zone, and for each kind of data (LiDAR point clouds, elevation, buildings, images) the providers listed for the place: for a place in the United States the official portal of its state or territory first, then the national ones, then world-wide ones such as Copernicus GLO-30; each line says whether the plug-in finds the tiles itself (*automatic*) or only opens a web page. A block *More data for this place* lists web pages for flood hazard, boundaries, soils and similar data. A provider marked *web page* has no automatic interface: open its page, download the files of your area and add them with *Add files*. One marked *key* needs a free account or key. The list is built into the plug-in (`TerrainProviders` shows it) and the places it was tested on are listed in `ANYPLACE_COVERAGE.md`, in the `docs` folder of the package.

**Find and download.** `TerrainProviders` (button *Find data...*) asks the chosen provider which tiles cover your area (*Find*), shows how many and how large, and downloads them after you confirm (*Download*). This step uses the internet and works only when *Online data* is on (off by default); the complete list of everything that can use the internet is in the Troubleshooting chapter and in `TerrainAbout`. Downloads are https only, spaced out, resumable, checked against the published checksum when there is one (a file that fails is deleted), and each file gets a `.provenance.json` beside it with its provider, credit, licence, address and SHA-256. The credit written into your reports is read from these files; it is never filled in with another country's provider. If the credit is not recorded, the reports say so and audit item A-16 warns.

**Coordinate systems.** There is no default country and no default projection. The model's coordinate system is, in this order: the one you name (`Place.Crs`), the one stated by your data, or, only if you tick it, the *automatic map zone* of the place: the UTM zone of the centre of the area (with the Norway and Svalbard zone exceptions, and the polar grid beyond 84 N and 80 S). Without any of these the plug-in stops with error **E201** and says so. An area that crosses the 180 degree meridian or is wider than its zone gets a warning. Geographic rasters (such as Copernicus tiles in degrees) are re-gridded into the place's own UTM zone.

**Limits, honestly.** The addresses of the providers come from their own documentation; the `checked` field of each record says whether the address was actually called when the list was made, and the first search shows the service's real answer. A service can change or disappear, a provider's coverage box is a rectangle, and some data need an account. Portal pages and the national portals of many countries cannot be driven automatically.

**Installing and updating.** Terrain Builder is a Rhino package. With Rhino 8 open: run `_PackageManager`, search *Terrain Builder* and install; or from a command prompt `yak install terrain-builder`; or double-click the `.rhi` file; or `terra package install terrain-builder-<version>-rh8_0-any.yak`, which unpacks it into your own packages folder and removes older versions (`terra package uninstall` removes it). Restart Rhino afterwards. The package carries the .NET Framework and .NET builds, so it works on either Rhino 8 runtime.

## Data {#data}

Files are recognised by their content, never by their extension (some deliveries have none, such as the IGN LiDAR HD tiles of France). Supported inputs:

- **GeoTIFF and BigTIFF** elevation rasters (Float16/32/64, Int8/16/32, UInt8/16/32; strips or tiles; uncompressed, deflate, LZW, PackBits, with or without predictors; scale and offset; COG), Esri ASCII grids, XYZ lattices, Esri BIL/FLT and ENVI rasters (with their .hdr), Surfer grids, SRTM HGT tiles and Erdas IMG rasters (see Input formats).
- **Point clouds**: LAS 1.0 to 1.4 (point formats 0 to 10), LAZ, COPC.LAZ, PLY, PCD, E57 and delimited text (XYZ, CSV, TXT, PTS), read by area and by class (ground 2, virtual 66 and water 9 by default).
- **ZIP archives** and folders, scanned recursively. Archives are extracted safely (no path escapes, size-ratio limit, checksum check).

**Every file you add has a line.** After *Add files* or *Add folder* the data list shows one line per file with a plain status: *OK: LAZ 1.4 point cloud, 200,000 points, CRS WGS 84 / UTM zone 31N*, *Needs a coordinate system*, *Cannot be read: the reason in one sentence* (with what to do for each file just below), or *Skipped: not elevation data* for the files that sit beside the data in a delivery folder: the outline map of the LiDAR tiles (DXF, shapefile, GeoJSON or KML polygons: it shows which tiles cover which area, so use it to find the tile names you need, or press *Find data for my place...*), the other parts of a shapefile, a README, metadata, a report, a table. The sentence above the list is counted from the lines. A folder that holds only map layers says "No elevation or LiDAR data in these N files. They are map layers." and offers *Find data for my place...*. *Details of the check* lists the same files, one line each, before the full audit has run.

**A point cloud or raster without a coordinate system** is not a dead end: select its line and press *Set the coordinate system...* (or *Use the same for all files*). Search by name, EPSG code, country, state or zone ("UTM 19N", "EPSG:32631", a country and a zone); the unit of every system is written beside it. *Suggest from the data* looks at where the numbers of the files lie and at the place of the *Where?* box, and lists the five systems in which they land inside the system's own area of use and within about 100 km of the place, nearest first: it is only a suggestion, applied when you press *Use this system* and never before. Then say what the heights are counted in: the unit of the horizontal system (the default, stated in the list), metres, US survey feet, international feet, or ellipsoidal metres. No height is converted without it being said in the audit (row A-03 "Height unit named by you") and the report. The choice is written into the job and read the same way by `terra audit` and `terra build --crs EPSG:2249 --vertical-unit usft`; `terra crs suggest <files> --place "lat, lon"` prints the suggestions. A file that states its own coordinate system always keeps it. Files in several different systems in one folder are told apart ("Same CRS on every point-cloud file"); *Keep only the files of this system* builds each system as its own model. A file whose header states no extent, or a wrong one, is measured from its points.
- **Photos and orthophotos**: JPEG, PNG, BMP, GIF, TIFF, JPEG 2000, with their world file or GeoTIFF tags, a typed rectangle, three or four ground control points, or the option "this photo covers exactly the chosen area".

The georeference is read from inside each file. The file name and the .json sidecar are only cross-checks; if they disagree with the file the build is blocked (E203).

**No data yet? Anywhere on Earth.** The data cards of the wizard (the quick screen and the Data step) have a button *Find data for my place...*: type a town, a country or coordinates, press *Go* and *Centre the area here*, then *Show the data for this place* to list the elevation, LiDAR, building and image data published for it (the command `TerrainProviders`); the Online data check box beside it lets the search and the downloads work and says what is sent (only the rectangle of your area, rounded, to the host of the provider you choose; never your files or your model). The IGN France button is shown only when your area is inside metropolitan France.

The *IGN download assistant* (France only, optional, never automatic) lists the tiles that cover your area from the IGN tile index, downloads them (verifying a published checksum when the service gives one; the live IGN service publishes none, so the SHA-256 is recorded and W606 is shown), resumes interrupted downloads and limits its request rate. Everything works offline without it.

**IGN imagery** (optional, off by default): tick *IGN imagery* on the Photos part of the Data page (or set `Texture.IgnImagery`, or `terra build job.terrajob --ign-imagery`) and the build asks the IGN Geoplateforme orthophotograph service (`data.geopf.fr`, WMS layer `ORTHOIMAGERY.ORTHOPHOTOS`, Lambert-93) for your area at `Texture.ImageryResolution` metres per pixel (0.05 to 10, default 0.5; the source images are 0.2 m). Large areas are split into several requests, spaced by one second as the service requires; every answer is kept in a cache folder (`Texture.ImageryCacheDir`) with its SHA-256, so the next build, and any build with `Texture.ImageryOffline`, needs no network. The pictures are draped exactly like a photo of your own, with a world file. Only https addresses are used, Escape cancels, and the credit "IGN - BD ORTHO (Geoplateforme)" with the Licence Ouverte / Etalab 2.0 appears in the report, in export headers and in the sidecar next to each picture. `TerrainDownload` (choice Imagery) and `terra imagery --bbox xmin,ymin,xmax,ymax --out folder` (also `terra download --product imagery`) fetch the pictures without building. The layer can be changed with `Texture.ImageryLayer` (for example `ORTHOIMAGERY.ORTHOPHOTOS.IRC`).

Recent sources and favourites are listed at the top of the Data page.

**Loading a delivery folder (the example of the IGN LiDAR HD export, France).** The IGN delivery is one folder per tile, each holding the tile (a GeoTIFF with NO file extension, named like `LHD_FXX_1057_6307_MNT_O_0M50_LAMB93_IGN69`) and a `.json` file of the same name plus `.json`. Press *Add folder...* (the first, bold button) and choose the top folder: it is scanned with all its sub-folders, however deep, and every file is recognised by its content. In *Add files...* the first file type is *All files*, so extension-less tiles are listed; the other types (*LiDAR / DEM (known types)*, *Photos*, *Archives (.zip)*) only help to narrow the list. Dropping files, folders or ZIP archives on the page works too.

**What the page tells you.** It describes what you loaded in plain sentences, never as raw JSON: for example "14 elevation tiles (IGN MNT, 0.5 m grid, Lambert-93), 55.9 million points, all fine", and for the tile you select "Tile 1057-6307 | IGN MNT | 0.5 m | acquired 2021-06-27 to 2021-08-10 | sensor RIEGL VQ-780 II-S | edition 2025-06-20 | 46,313,875 points", with the mission, the coordinate and height systems and how the classification was made. The metadata file is read for you (its `metadata` field holds a second JSON document; missing entries are simply left out). A file that cannot be used gets its own row: its name, a plain reason and what to do next (copy it again, leave it out, export it as GeoTIFF...). The technical inventory is in the collapsed section *Technical details of what was found*.

Each file in the list carries a status that comes from opening it and measuring it (georeference, grid step, nodata, value range), not from its name: PASS (OK), WARN (CHECK, with the reason), BLOCK (BLOCKED) or INFO. While a large ZIP is hashed and extracted the page shows a progress bar and a *Cancel* button; what was already read stays in the list.

## Input formats {#input-formats}

Every format is recognised by its content. The surface comes from a raster (exact grid or adaptive TIN) or straight from the points (point-cloud TIN); contours, sections, labels and exports follow either one.

| Kind | Formats | Notes |
|---|---|---|
| Elevation rasters | GeoTIFF, BigTIFF, COG; Esri ASCII; XYZ lattice; Esri BIL/FLT and ENVI (data file plus `.hdr`); Surfer DSAA, DSBB, DSRB; Erdas IMG; JPEG 2000 (JP2, J2K); SRTM HGT | The data file of a BIL/FLT/ENVI raster has no signature: it is recognised by the header beside it. A raster in degrees (HGT) or with rectangular cells is re-gridded to square metric cells (W804); `Input.RegridStep` and `Input.RegridCrs` set the cell and system. |
| Point clouds | LAS 1.0-1.4 formats 0-10, LAZ, COPC.LAZ, PLY (ascii, binary little or big endian), PCD (ascii, binary, binary_compressed), E57, text (XYZ, CSV, TXT, PTS) | Class filter: ground 2, virtual 66, water 9 by default (`Points.Classes`). A file with no classification gets class `Input.ClasslessAs` (2) and a warning (W801). |

JPEG 2000 rasters (JP2, J2K, J2C): a raster in JPEG 2000 is read by a decoder written for the standard (ISO/IEC 15444-1) that runs inside the plug-in, with no extra program: reversible and irreversible wavelets, tiles, quality layers, any progression order, signed and unsigned samples of 1 to 28 bits. Only the part of the file that the area needs is decoded, so a raster of billions of cells works with an area of a few hundred metres; with no area chosen it is read as an overview at a lower detail and the audit says so. The position and the coordinate system come from the file (GeoJP2 or GMLJP2 box) or from the files beside it (world file, `.prj`, `.aux.xml`, the `.xml` metadata); the no-data value, the unit of the heights and a scale and offset come only from what those files state, and the audit says when one is not stated. A raster whose values are classes (a palette, a table of a few classes) is refused with "This raster looks like classes, not heights". Whole-number heights give a warning that the terrain will have steps of one unit.

GeoTIFF layouts: compression none, deflate, LZW, PackBits, ZSTD, LERC (versions 1 to 6, lossless float included, with or without a deflate or zstd wrapper) and JPEG (8 and 12 bit, lossless, old-style); predictors 2 and 3; any number of bands. A multi-band file gives the elevation band named by its description (elevation, height, DTM, DEM, MNT...) or else band 1; `Input.Band` chooses another (0 = automatic), and each band keeps its own scale and offset. A GeoTIFF whose transform is rotated or sheared is turned north-up onto the node lattice: exact for quarter turns and flips, otherwise by bilinear interpolation whose error is at most M x step^2 / 4 for a surface whose second derivatives are at most M (zero for a plane); the audit says so (W804). Erdas IMG layers stored in a spill file (`.ige`) are read when the `.ige` sits beside the `.img`. Lossy JPEG (and LERC written with a maximum error) changes elevations by that loss: use a lossless compression for survey work.

Coordinate system: read from the file (GeoTIFF keys, LAS keys or WKT, `.prj`, ENVI map info, Erdas map information, E57 coordinateMetadata, a PLY comment). A file that states none uses the coordinate system you name for the model (`Place.Crs`); with none named the build stops with E201 and nothing is assumed. Text clouds are read with `Input.TextDelimiter`, `Input.TextColumns` (for example `x,y,z,intensity,class`), `Input.TextHeader` and `Input.TextSkipLines`; by default the delimiter, a header line and the usual column orders are detected. Several files of different formats can be mixed in one job; tiles of one terrain must share one product (MNT, MNS or MNH, T-04) and a source can be declared as MNS or MNH in the job.

## Audit {#audit}

The audit checks every tile before anything is built: format, coordinate system, raster type, nodata, tile grid, overlaps, seams, vertical datum, acquisition dates, point-cloud class census, memory and face estimates. Results are OK, INFO, WARN or BLOCK, each with evidence and a suggested fix. The audit sheet can be exported as HTML and PDF for the project record.

**Reading the page.** Each of the 24 checks (A-01 to A-24) is one row with a plain sentence (the check A-06 has a second row, A-06b, for the type of product, so that a list of rows can show 25 lines; the number of checks is 24) about what it found ("Heights match across the joins between tiles."); click a row to see what the check looks at and its technical evidence (numbers, file names). If nothing is a warning or a problem, a single line says "All 24 checks passed" above the table, which stays available. Warnings have a tick box (*Acknowledged*): the box above the column, *Select all / Deselect all*, ticks every warning, clears every warning, and shows a mixed state when only some are ticked.

**Fix.** A row whose check has a one-click fix (A-04 resampling, A-09 overlaps, A-11 gaps, A-13 spikes, A-14 water) has an enabled *Fix* button; the others show a disabled button with the tooltip "nothing to fix, just so you know". Pressing *Fix* changes the setting, runs the audit again and the row then reads "Handled by: <what the fix does>": the data still have the problem, so the finding stays on the page, and the report lists it as handled. **Accept all and continue** acknowledges every warning (the acknowledgements are recorded in the report as always) and goes to the Build page; it is refused while a BLOCK is open.

## Area {#area}

The area of interest (AOI) is always snapped to the node grid, so no partial cells exist. Choose a rectangle, a circle, a polygon, a closed planar Rhino curve or the outline of a Rhino surface (`TerrainPickArea`), a shapefile or GeoJSON boundary, a whole tile or the whole mosaic, or a latitude/longitude position. You can add a buffer, keep several named areas in one job, and define detail zones with their own error bound. The Area page shows minimum, maximum, mean, area, node count and estimated faces for the current choice.

## Surface {#surface}

- **Exact grid**: one vertex per source node; every node is reproduced exactly (AC-1). Diagonal rules: best fit (default), fixed NE, fixed NW, alternating, shortest.
- **Adaptive TIN**: the fewest triangles that keep every source node within your error bound e (AC-5). e can be given in metres, as a percentage of relief, or as a target face count. Break lines keep roads, walls and ridges as edges; detail zones give a region its own e; a level-of-detail set builds coarse, medium and fine versions. Local re-detail (`TerrainRedetail`, `terra redetail`, `--redetail`) rebuilds only a chosen region at a finer e after the base mesh is built: the region is snapped to whole triangles, its seam to the neighbours keeps the existing vertices, nothing outside it changes, and it is stored in the job (`Tin.Redetails`), so every update and every `terra build` reproduces it. Where regions overlap, the finer e wins.
- **Point-cloud TIN**: a Delaunay surface straight from the ground points.
- **NURBS patches**: smooth patches through the nodes, labelled as between-node deviation. `Surface.NurbsBlock` sets the patch size and `Surface.NurbsOverlap` (1 to 8 nodes) the nodes neighbouring patches share: with the default of 1 they share one edge row and column and are joined into one polysurface in Rhino; with a larger overlap they lie over each other and stay separate patches. The same layout is used by the Rhino patches and by STEP and IGES.
- **Optional**: quad-dominant mesh, control-point surface, smoothing (the model is then labelled SMOOTHED and AC-1 is reported as intentionally broken).

Nodata can be left as a void, filled with a constant, or interpolated (linear TIN, inverse distance, minimum curvature, or another source); every filled node is listed and shown on its own layer (the setting `Style.Masks.Layer`: On by default; Off, not recommended, leaves that layer and the mask exports out, and the report still counts the filled nodes).

## Solid {#solid}

A closed, oriented, manifold solid: flat base, constant-thickness shell, plinth, or stepped/contoured base. The shell is the parallel offset of the surface (constant thickness measured normal to it, in the model you hold, so vertical exaggeration is accounted for; `Solid.ShellOffset = Vertical` moves the surface straight down instead); its thickness is 5 m by default, 0.1 to 500 m, or a printed thickness in millimetres at the print scale (`Solid.ShellThicknessPrintedMm`: 2 mm at 1:500 is 1 m of terrain). Where the exact surface normals would make a thick shell fold, the offset directions are smoothed and the report says so. Clean walls (on by default) merge the coplanar wall faces of each straight side, which changes the face count but not the shape (the first tutorial example, 100 x 100 cells: 20,004 faces instead of 20,788 with one wall quad per boundary edge); switch it off in the Solid page, with `--no-clean-walls` or with `Solid.CleanWalls=no` to keep every wall quad. Splitting divides the solid into printable blocks with shared exact edges and alignment keys. Printer and CNC readiness checks wall thickness, overhang and size for your machine profile. Cut-and-fill measures the volume between the terrain and a plane or design surface. The terrain-only guarantee means no building geometry is ever added; an MNS-derived context layer is separate and off by default.

## Style {#style}

Colours are applied to vertices: hypsometric ramps (soft, classic atlas, gray, high-contrast, colour-blind-safe, or your own gradient with stops at exact elevations), hillshade, slope classes, curvature, bands, water styling, photo draping. Colour-vision and grayscale previews show how a ramp reads under common deficiencies. Style presets can be saved and shared as small files. `TerrainRecolor` changes colours without rebuilding geometry.

## Build {#build}

After a successful build the Rhino views zoom to the new terrain (setting *{{label:Document.ZoomAfterBuild}}*, `Document.ZoomAfterBuild`, on by default; not done from a script), and the result card, sized to its content and placed where it does not cover the middle of the Rhino window, also gives the size in the units of the document (*Size on the ground: about 1,000 m x 1,000 m.*).

*Build* runs the pipeline off the Rhino document and then adds the result in one undo step. The model is grouped and can be locked. Nothing is marked VERIFIED unless the verification passes. `Escape` cancels within a second and leaves the document unchanged, also while the finished model is converted to Rhino objects (meshes, Breps, NURBS patches): that step shows what it is doing and how long it has taken, warns when it takes more than ten seconds, and stops at the next step before anything in the document is touched. The native work runs on a worker thread on copies of the geometry, so the Rhino window stays alive; one single native call (for example one `Brep.CreateFromMesh` of a very large model) cannot be interrupted, so after `Escape` the command returns within a second and that call finishes in the background (a warning says so, nothing is added to the document and its result is thrown away). The same holds for the NURBS patches, for the meshing of a picked Brep (`TerrainSectionProbe`, `TerrainPrinterCheck`, `TerrainCutFill`, `TerrainVerify`) and for the check of a file written by Rhino (`TerrainExport` 3dm, dwg, dxf). In Grasshopper the Build and Verify components never block the canvas: they show `working`, compute on a worker thread and set their outputs when it ends; `Escape`, switching `Run` off, changing an input or deleting the component cancels the work. Nothing was lowered silently: with `Solid.Output = Auto` a Brep is still made for models of up to `Solid.AutoBrepMaxFaces` faces (default 20,000), and a warning with the time to expect appears before a Brep of 50,000 faces or more; use `Output = Mesh` to skip the Brep. Budgets for memory, faces and time produce plain-language warnings before heavy work starts.

Every setting is also a command option, so macros work: `-_TerrainBuild MaxError 0.02 Enter` (a top-level option), or `-_TerrainSet Surface.MaxError=0.02` (the `Group.Setting=value` form). Areas saved by name in the job (the same library as the wizard's Area page) are the option `SavedAreas` of `TerrainBuild`: List, Save, Recall, Delete. `TerrainSet` changes defaults, and `terra build job.terrajob --set Surface.MaxError=0.02` runs the same job from the command line.

## Verify {#verify}

The report prints pass or fail with numbers for the ten guarantees:

| Id | Guarantee |
|---|---|
| AC-1 | Every model vertex on a source node has that node's exact position and height |
| AC-2 | Tiles are placed from their embedded georeference; name and sidecar must agree |
| AC-3 | Adjacent tiles join with no duplicated or missing node rows |
| AC-4 | Nodata is never silently turned into elevation |
| AC-5 | The surface between nodes is defined by the chosen mode; adaptive modes keep every node within e |
| AC-6 | A solid is closed, oriented and manifold, and its volume equals an independent calculation |
| AC-7 | Vertical exaggeration is 1.000 or stamped on every object name, layer and report |
| AC-8 | The same inputs produce identical geometry (hash comparison; measured on every build of an area up to 1,000,000 nodes (the owner's 300 m crop at 0.5 m has 361,201) by a second build with another thread count, `Verify.RebuildCheck`, `Verify.RebuildCheckMaxNodes`; the second build adds about a quarter (exact) to a half (adaptive) of the build time, which the estimate includes) |
| AC-9 | The report never claims better than the source accuracy |
| AC-10 | By default the terrain is ground only |

`TerrainVerify` re-checks selected objects against the original data. `Rebuild and compare` re-runs the stored job and compares the geometry hash. *Re-verify after export* re-imports each exported file and measures the round-trip error.

## Update {#update}

`TerrainUpdate` rebuilds the model from the job stored in the document. Objects you edited are kept if you choose KeepEdited. Jobs from older versions of the plug-in are upgraded automatically. Updates of the plug-in itself arrive through Rhino's package manager (Yak); the release notes are available with `TerrainReleaseNotes`.

## Contours {#contours}

Contours (interval, index interval, start elevation) are extracted from the exact-grid surface so that they match it, whatever the model's surface mode: for every raster type (GeoTIFF, Esri ASCII, XYZ, BIL/FLT, ENVI, Surfer, HGT, Erdas) the contours of an adaptive or NURBS build are traced on an exact grid of the same window, so they are line for line the same as those of an exact-grid build; only a model built directly from the ground points of a point cloud (LAS, LAZ, COPC, PLY, PCD, E57, text) with no raster at all keeps its TIN. `TerrainContours` works on whatever the job was built from. Optional labels follow the downhill direction; smoothing is off by default and stamped when on. Contours can be exported as DXF and Shapefile in the coordinate system of the data, and as GeoJSON following RFC 7946: longitude and latitude in WGS 84, no `crs` member, the system of the model named in the member `sourceCrs`. `--geojson-native` writes, only on request and under the name `contours.native.geojson`, the coordinates of the model with the old `crs` member; the file says that it is not RFC 7946 (spot heights and under-building areas follow the same two options). From the command line: `terra contours job.terrajob --interval 1 --index 5 --shp --geojson --dxf`.

## Sections and profiles {#sections}

`TerrainSection` cuts the terrain by a plane or curve; `TerrainSectionProbe` shows a live profile while you drag a line, with length, ascent, descent and steepest slope. Profiles can be exported as 2D drawings. `TerrainSection` takes any number of sections in one run: pick two points (a vertical plane) or choose `Curve` and select a curve, and switch the option `Multiple` to Yes to keep picking sections one after the other (Enter finishes). With `SaveInJob` (the default when the terrain has a stored job) every section is added to the job's section list (`Derived.Sections`): `TerrainUpdate` and `terra build` cut them again on every build, the wizard lists them on the Area page, and the Grasshopper Surface component takes them as curves (input `Sections`). Each section is written as CSV, DXF and SVG with the source credit inside the file and a provenance JSON and HTML report beside it.

## Probe {#probe}

`TerrainProbe` reports, for a picked point, its coordinates in the coordinate system of the model, its latitude and longitude and its altitude in the height system of the data.

## Export {#export}

OBJ (with MTL and UV when a photo is draped), STL binary and ASCII, PLY, 3MF, FBX, DXF (3D faces, and ACIS solids for small models), DWG and 3DM through Rhino, STEP, IGES, GeoTIFF and GeoJSON; contours also as Shapefile. Units and scale are stamped in the file. The source credit (attribution and licence) is written inside every file the plug-in writes; for DWG, 3DM and DXF written by Rhino's own exporter it is added just before the export as a text object on the layer `Terrain::Credit` (so it appears in every format), as the document notes and as the document text `Terra.Credit`, and removed from your document right after, and it is repeated in the provenance JSON and HTML report beside the file. Each export is re-imported and compared with the model; the per-format error is shown.

**Names in the model.** The layers, objects, blocks and files that Terrain Builder creates have English names in every language (for example the layer `Terrain::Trees` or an object named *Terrain section*), so that scripts, Grasshopper and a model shared between a French and an English Rhino find the same names. Everything the plug-in says in its own windows and on the command line, and the names it stores in a job (*Area 2*, *Zone 3*), follow the language of Rhino or the one chosen with `TerrainSettings`.

## Coordinates and heights {#coordinates}

**Data counted in feet, and files that carry no EPSG number.** A coordinate system is recognised by what it is, not by a number or a place name: a LAS or LAZ file whose WKT has no identifier (the ESRI style is the usual case), or a GeoTIFF whose projection is written as user-defined GeoKeys, is matched to the registry entry that has the same projection, parameters, ellipsoid and unit (`terra points`, `terra audit` and `terra build` give the same answer for the same file); a definition that no entry has is kept and used as it is. A system whose unit is the foot (state plane systems, for example) is accepted: the unit comes from the coordinate system itself (the international foot, 0.3048 m, and the US survey foot, 0.3048006096 m, are different), grids and points are converted to metres when read, the heights are converted with the unit of the vertical system when the data state one and otherwise with the unit of the plan coordinates, and the model's own coordinate system is the same projection counted in metres (shown as, for example, `EPSG:2994@m`). The area, the origin and the control points of a job are written in the unit of the data's coordinate system (feet for a foot system); the pipeline converts them once and marks the job (`CoordinatesInMetres`), so the numbers you see in the reports are metres. A coordinate system in degrees is still refused (error E207): re-project it first.

Any EPSG code, WKT or PROJ text can be used; the coordinate system comes from your data, from the one you name, or from the automatic map zone you ask for (see *Any place on Earth*), never from a country default. Choose the project origin: the area's south-west corner rounded to 1, 10, 100 or 1000 m, its centre, a picked point, custom values, or the raw map coordinates (with a precision warning). Heights are used as supplied, in the vertical system the data state; you can add a constant offset, and for French IGN69 data convert ellipsoidal heights with the IGN quasi-geoid grid that comes with Terra (RAF20, France only); for any other place give your own geoid grid file in the setting *Height conversion grid* (a conversion whose grid does not cover the area stops with E342 and says so).

**Altitudes versus ellipsoidal heights (the French example).** IGN69 altitudes are measured from the French levelling network (roughly mean sea level). GPS heights are measured from the GRS80 ellipsoid. The two differ by the geoid height, about 48 to 53 metres in France. Mixing them shifts a model vertically by that amount.

## Trees and lawns {#flora}

Terrain Builder can plant trees and make lawns on the terrain it built (or on any surface or mesh you select). Nothing is downloaded: the species and grass tables are bundled, the lists work for **any place on Earth**, and the seasons follow the model's own position, so a model in Valparaiso is in autumn while one in Utrecht is in spring. Three commands do all the work: `TerrainTree`, `TerrainLawn` and `TerrainFloraEdit`.

### Plant trees: `TerrainTree`

1. **Choose the tree.** A window opens. Type part of a name in the search box (for example *oak*, *cerisier*, *jacaranda* or a Latin name) and pick the species. Trees that suit the climate of your model come first, and a line under the list says whether the chosen tree "suits the climate here". There are 91 species from every inhabited continent: for Utrecht an English oak or a lime, for Kyoto a Japanese cherry or a camphor tree, for Valparaiso a Chilean wine palm or a quillay, for Nairobi a fever tree or a silky oak, for Austin a live oak or a cedar elm.
2. **Set the size and the season.** The height slider is exact: the tree is drawn exactly that tall, and the line below it gives the usual range of the species and its approximate age. *Season* is **Automatic** (today's date at the place of the model) or Spring, Summer, Autumn or Winter. Deciduous trees are bare in winter, cherries and apples flower, maples turn red, evergreens keep their leaves, palms never lose their fronds; in the southern hemisphere the seasons are reversed automatically; within 10 degrees of the equator a tree that loses its leaves in a cold winter keeps them all year (the program says so), and a dry season only comes from monthly rainfall that is given. The latitude is never assumed: without it the program asks.
3. **Choose the detail.** *High* shows every branch and leaf for close-up pictures, *Medium* suits most models, *Low* and *Simplified* keep big groves light. A forest of 1,000 trees stays small because trees share block definitions (see below).
4. **Press Next and show where.** On the command line, pick one point per tree (press Enter when done), or select a closed curve for a wooded area, or a curve for a row of trees, depending on the *Planting pattern* (*Random, natural*, *Row along a curve*, *Grid (orchard)*). You can then select closed curves that must stay free of trees (a pond, a building). **Back** returns to the window and **Exit** stops. If the terrain was not made by Terrain Builder, you are asked to select the surface or mesh to stand on.

The trees are placed on the terrain height and grouped on the layer `Terrain::Trees`. They are **instances of shared blocks**: for each species, shape and size class there is one block definition in the document, so a grove of a thousand trees adds only a few dozen definitions and the file stays small. Editing a block (Rhino's Block Manager) changes every tree that uses it. *Size sharing tolerance* (default 5 percent) decides how much a tree may be scaled from its block; *Shapes per species* (default 4) decides how many different branch shapes are made so that a grove does not look copied.

How the trees are made: trees such as pines, spruces, cypresses, poplars and palms are grown by a **parametric L-system** (a rewriting grammar for the trunk, whorls of branches and fronds); broadleaf trees such as oaks, maples and cherries grow by **space colonisation** (branches grow towards random points inside the typical crown shape of the species). Branch thickness follows the **pipe model** (the thickness above a fork adds up to the thickness below it), the trunk has the diameter typical for its height, and the crown has the width typical for the species. The same seed always gives the same tree.

**Messages.** Terrain Builder warns you when a species is not usually grown in the climate of the place (for example a coconut palm in a cold climate), when a height is far outside the usual range, when crowns overlap, and tells you how many blocks were shared.

### Make a lawn: `TerrainLawn`

1. Select the **closed curve** that outlines the lawn, then (optionally) closed curves for **holes** such as flower beds or ponds. Press Enter to skip the holes.
2. In the window choose the **grass mixture** (for example *ryegrass 60, red fescue 40*; press *Suggest a mixture for this climate* to get grasses that suit your place, cool-season grasses for temperate climates, warm-season grasses such as bermudagrass, zoysia or kikuyu for hot ones), the **cutting height**, the **watering** (none, hose, sprinklers, drip, smart controller) and the visibility of the **mowing stripes**.
3. The **yearly plan** on the same page updates as you change settings: for each month the rain, the water the grass still needs, the water you would give, how green the lawn is and how often you mow, with the litres per square metre, the cubic metres for the whole lawn and the **seed to buy** for each grass. The plan uses the Hargreaves-Samani evapotranspiration, the FAO-56 solar radiation formula and the one-third mowing rule; the climate figures are typical for the climate zone (Koppen-Geiger, found from the latitude unless you type the zone in *More settings*) and are only a guide.
4. **Make lawn** builds a mesh that follows the terrain, coloured from the grasses, the season and the stripes, on the layer `Terrain::Lawns`. Optional *Individual grass tufts* add many small shared tufts for close-up pictures.

The window warns when the cutting height is outside what the grasses tolerate, when the lawn would be dry for months without watering, when a warm-season grass would stay dormant for months in your climate, and when a large part of the lawn is steeper than 30 degrees (mowing is unsafe there).

### Change what you made: `TerrainFloraEdit`

Select trees or lawns (all trees, or all lawns; not both at once) and run `TerrainFloraEdit`. The window shows the settings of the first selected object; only the settings you change are applied, to every selected object, so you can change the season of a whole grove or the mowing height of several lawns at once. Only what changed is rebuilt: moving a tree or changing its height within the size tolerance only moves or scales the instance; a new species, season or detail swaps the block; a lawn whose outline or detail changed is meshed again, and one whose watering or cutting height changed only has its plan updated. Everything can be undone with Rhino's Undo. Unused tree blocks are removed.

### The settings

Every setting has a plain label and a tip in both languages. The common ones are shown (species, height, season, detail, count; grass mixture, cutting height, watering, stripes, lawn detail); everything else is under **More settings**, with a **search box** that finds a setting by any word in English or French (try *tonte*, *stripes*, *koppen*, *tolerance*). *Reset to recommended* restores the defaults. The settings you used are remembered for the next time.

### Limits you should know

- The trees are good-looking, botanically plausible models, not scans: the shape of a particular real tree is not reproduced. Leaf cards use a leaf-shaped transparency map; if your Rhino shows square leaves, see the verification notes.
- The climate figures used for the lawn plan and the climate warnings are typical values for a climate zone, not measurements of your site.
- The model must have a length unit (Document Properties, Units) and the plug-in must know where it is on Earth: from the terrain, from the document's earth anchor point, or the latitude you type.

## Commands {#commands}

| Command | Purpose |
|---|---|
| `Terrain` | Open the wizard |
| `TerrainPanel` | Open the dockable Terrain Builder panel (also in the Panels menu) |
| `TerrainReport` | Make the site report (place, time zone, sun, weather, climate, soil, hazards); a button or the option BuildReport opens the verification report of the last terrain build instead |
| `TerrainEnvCache` | Show, open or delete the saved answers of the online services of the site report |
| `TerrainBuild` | Build with command-line options |
| `TerrainAudit` | Audit files without building |
| `TerrainUpdate` | Rebuild from the stored job |
| `TerrainVerify` | Verify selected objects against the data |
| `TerrainPickArea` | Set the area from a Rhino curve or surface |
| `TerrainContours` | Add contours |
| `TerrainSection` | Section by plane or curve |
| `TerrainSectionProbe` | Live profile along a dragged line |
| `TerrainProbe` | Coordinates and altitude of a point |
| `TerrainCompare` | Ghost overlay and difference map of exact versus adaptive |
| `TerrainDeviation` | Per-node difference heat map |
| `TerrainRecolor` | Change colours without rebuilding |
| `TerrainRedetail` | Rebuild a region at finer detail (stored in the job; only the changed part is replaced; options List, Remove, Clear) |
| `TerrainAnnotate` | Legend, scale bar, north arrow, title block |
| `TerrainLock` and `TerrainUnlock` | Group and lock the result |
| `TerrainExport` | Export with re-verification |
| `TerrainSet` | Change any setting by name |
| `TerrainSettings` | List of every setting with a search box; presets, defaults, log, text size, language (`-TerrainSettings` shows these options directly) |
| `TerrainTutorial` | Guided build of an example (two synthetic ones) |
| `TerrainHelp` | This manual |
| `TerrainManual` | The same as `TerrainHelp` (the word many people look for first) |
| `TerrainReleaseNotes` | What changed in this version |
| `TerrainBreakLines` | Keep chosen curves as TIN edges |
| `TerrainZones` | Detail zones with their own error bound |
| `TerrainFootprint` | Ground elevations and slope under a footprint curve |
| `TerrainEstimate` | Faces, memory and time for the current settings |
| `TerrainPrinterCheck` | Printer and CNC readiness of a solid |
| `TerrainCutFill` | Cut and fill against a plane or design surface |
| `TerrainRampEditor` | Custom colour gradient editor |
| `TerrainRampCheck` | Colour-vision and grayscale check of the ramp |
| `TerrainColourVision` | Preview a terrain's colours under a colour-vision deficiency or in grayscale (the model is not changed) |
| `TerrainStylePreset` | Save, import and export style presets |
| `TerrainLocate` | Say where: a place name or a position anywhere on Earth (decimal, DMS, UTM, MGRS, plus code); centres the area on it |
| `TerrainProviders` | List the data published for the place, find the tiles of your area and download them (online only when Online data is on) |
| `TerrainOrigin` | Project origin choices |
| `TerrainHeights` | Height handling (height system, offset, ellipsoidal heights) |
| `TerrainDownload` | Optional IGN tile download assistant (France; MNT, MNS, MNH, point cloud, or the Imagery orthophotographs) |
| `TerrainRecent` | Recent sources and favourites |
| `TerrainAuditSheet` | Audit sheet as HTML and PDF |
| `TerrainTree` | Plant trees (one species, one point or a whole area, row or orchard) as shared blocks |
| `TerrainLawn` | Make a lawn from an outline: grass mixture, mowing stripes, yearly water and mowing plan |
| `TerrainFloraEdit` | Change selected trees or lawns; only what changed is rebuilt |
| `TerrainGarden` | Choose plants for a site, lay a garden bed out on the terrain and make its planting calendar (shared plant blocks, native and invasive checks, schedule) |
| `TerrainGardenSchedule` | Planting and care calendar of gardens made with TerrainGarden, saved as a spreadsheet or calendar file |
| `TerrainAbout` | Version and credits |
| `TerrainDiagnose` | Start-up report: are the plug-in files signed, and what to do when a security policy (App Control for Business) refuses them |
| `TerrainMaterial` | Put a realistic material (brick, grass, slate ...) on selected surfaces, with undo |
| `TerrainSky` | Choose the sky that lights the scene: clear, overcast, sunset, night |
| `TerrainCity` | Build buildings, sheds, towers, walls, fences and bridges from a LiDAR point cloud |
| `TerrainCityEdit` | Change selected city objects (height, roof, class); only what changed is rebuilt |
| `TerrainCityUpdate` | Rebuild only the changed buildings from a new point cloud |
| `TerrainCityExport` | Export the city as CityJSON, IFC, OBJ, glTF, GLB or DXF |
| `TerrainCityReport` | Report of the city: counts, heights, areas, what was uncertain |
| `TerrainFigure` | Place one person or animal where you click |
| `TerrainFigureEdit` | Change a figure you placed |
| `TerrainCrowd` | Fill a closed curve with a crowd of different people |
| `TerrainSun` | Sun position, Rhino sun and sun path diagram for any place and moment (dialog: place and time, what to do, details) |
| `TerrainSunStudy` | Shadows and hours of direct sun on faces over a day or a period |
| `TerrainSunSeries` | A series of pictures in natural light through a day, the seasons or the year ("Picture n of m") |
| `TerrainRenderImage` | A realistic picture (PNG) of the model for a place, a day and an hour |
| `TerrainRenderAnimation` | A turntable, a year of seasons or a day of moving shadows |
| `TerrainExportScene` | The model as a GLB, glTF, USDZ or USDA file |
| `TerrainLook` | The sun and sky of a moment in the Rhino file, shown Rendered or Raytraced |
| `TerrainLodView` | Colour every object by the level of detail the render would give it |
| `TerrainRenderLive` | A picture of the active Rhino view that gets sharper while you look (progressive rendering on the processor) |
| `TerrainRealistic` | One click: the sun for the place and the date, a clean sky, automatic exposure, then the live picture |
| `TerrainDo` | Say what you want in plain English or French; a plan is shown first and applied only after you confirm |

### Checks and developer tools {#commands-tools}

These are for checking the installation or measuring speed. You never need them to build a terrain.

| Command | Purpose |
|---|---|
| `TerrainSelfTest` and `TerrainSpike` | Checks that run inside Rhino |
| `TerrainKnownAnswer` | Analytic surfaces with exact answers |
| `TerrainBenchmark` | Measure speed for time estimates |
| `TerrainRebuildCompare` | Rebuild the stored job and compare the geometry hash |

## Materials and sky {#materials}

TerrainMaterial puts a realistic material on the surfaces you select, in one click: a selected wall becomes brick, a roof becomes slate or tiles, a lawn becomes grass, a lake becomes water. TerrainSky sets the sky that lights the scene and shows as the background. Both work anywhere on Earth, in any model unit, and need no download: the textures and the skies are drawn by Terrain Builder itself and are free to use (CC0).

### Quick start {#materials-quick}

1. Select a wall, a roof, a surface or a mesh. Example: a wall of a house in Utrecht.
2. Run `TerrainMaterial` (or press Materials in the Terrain Builder panel). Press Enter to open the material window.
3. Type "brick" in the search box, pick **Red brick**, then press **Apply to the selection**.
4. The wall now shows real-size bricks, running along the wall with the courses level. Rhino's Undo, or the **Undo the last material** button, brings the old material back.

You can also answer in words with the option **Ask**: for example "make the selected wall red brick, twice as big", "toit en ardoise", "20 percent smaller", "rotate 45 degrees", "make it shinier", "overcast sky" or "undo". Unclear requests are never carried out; Terrain Builder asks which one you mean.

### The material window {#materials-window}

- **Search and categories.** Type words in English or French (for example "brique rouge", "slate roof", "lawn"). The best matches come first. Choose a category to narrow the list: Ground and nature, Water, Masonry and plaster, Roofs, Wood, Metals, Glass, Roads and paving, Finishes and other.
- **Preview.** Two by two tiles, lit, so you can see the relief and check that the pattern joins without a visible seam.
- **Pattern size.** 100 % is the real size (a brick is 21.5 cm long). The size follows the model units, so a model in millimetres, metres or feet gets the same real bricks.
- **Rotation, shine, relief.** Turn the pattern (for example 90 degrees for boards that run the other way), make the material shinier or duller, and make bumps and joints stronger or flatter.
- **Colour tint.** Choose a colour (a blue brick, a green roof). The tint keeps the lightness of the material.
- **Texture quality.** 256 to 2048 pixels per side. 1024 is a good balance; larger textures make the Rhino file bigger.
- **More settings.** Start the pattern at a different place on each object (on by default), choose the material from the kind of surface, split off a picked face, and the pattern seed.
- **Buttons.** Apply to the selection, Pick surfaces, Undo the last material, Save as image files (the colour, normal, roughness and height maps plus a small description in glTF form, for other programs), Close. The window scrolls on small screens.

### How the pattern is placed {#materials-uv}

Terrain Builder looks at the selected surface in model units: how much of it is level, vertical or sloped, and which way it faces. A **wall** gets a pattern that runs along the wall with up as up. A **roof slope** gets rows along the eaves and courses that climb the slope. **Level ground and water** get the pattern laid on the horizontal plane, anchored on the model origin so neighbouring pieces of ground line up. A surface with **several orientations** (a whole building) gets box mapping aligned with its walls. One tile of the texture always covers the real size of the material times your size setting, whatever the model unit is. If the document has no length unit, metres are assumed and a warning says so.

With the option **Choose the material from the kind of surface**, each object gets a fitting material by its orientation and by the name of its layer or object (roof, toit, murs, water ...).

### Undo {#materials-undo}

Every application is one step in Rhino's Undo list. In addition, the option **Undo** of TerrainMaterial restores the material each object had before, even after you saved and reopened the file, because Terrain Builder stores that on the object (user text keys starting with `Terra.Material`). The materials with their textures are stored inside the Rhino document, so the file can be sent to someone else without extra image files.

### The sky {#materials-sky}

`TerrainSky` lists the sky set: clear noon, clear morning and afternoon, golden hour, sunrise, sunset, blue hour, overcast, partly cloudy, hazy summer, low winter sun, tropical high sun, stormy and a moonlit night. Each sky is drawn as a high dynamic range image (Radiance .hdr) with a physically scaled sun, so it gives believable light and shadows. You choose its width (512 to 4096 pixels) and brightness, and whether it also lights the document. The image is saved in the Terrain Builder settings folder and set as the environment of the Rhino document (background, reflections and sky light).

### Command line {#materials-commands}

Without Rhino, `terra materials list [--lang fr] [--category Roof] [--search brick]`, `terra materials bake brick-red folder --size 1024 [--tint #2E5E9E]` (writes the colour, normal, roughness and height images and a glTF description), `terra materials ask "make the wall red brick"` (shows how a request is understood), `terra materials skies` and `terra materials sky golden-hour sky.hdr --width 2048 --preview sky.png`.

`TerrainMaterial` options: Material (an id or a few words), Window, Ask, Undo, Sky, Scale, Rotation, Tint, Shine, Relief, Quality, Vary, Auto, Split, Seed, Export. The same settings are in the wizard and in the list of `TerrainSettings` under Colours and shading, Materials and sky, and can be changed with `TerrainSet` (for example `Materials.PatternScale=1.5`, or `Materials.PatternScale` alone and then the value when asked).

### Examples from around the world {#materials-examples}

| Place | Request |
|---|---|
| Utrecht | the selected wall in `brick-yellow` |
| Valparaíso | all the roofs in `roof-metal-seam`, tinted blue |
| Nairobi | the ground in `soil-clay`, a `grass-dry` lawn |
| Kyoto | the floor in `wood-oak-planks`, the roof in `roof-clay-plain` |
| Bern | the facade in `stone-ashlar`, the sky `overcast` |
| Austin | the roads in `asphalt-new`, the sky `clear-noon` |

### The material library {#materials-library}

**Ground and nature**

| Id | Name | Tile (m) |
|---|---|---|
| `grass-lawn` | Lawn grass | 1 × 1 |
| `grass-meadow` | Meadow grass | 1.5 × 1.5 |
| `grass-dry` | Dry grass | 1 × 1 |
| `soil-dark` | Dark soil | 1.5 × 1.5 |
| `soil-clay` | Clay soil | 1.5 × 1.5 |
| `mud` | Mud | 1.5 × 1.5 |
| `sand-beach` | Beach sand | 2 × 2 |
| `sand-desert` | Desert sand | 3 × 3 |
| `gravel` | Gravel | 1 × 1 |
| `pebbles` | Pebbles | 1 × 1 |
| `snow` | Snow | 2 × 2 |
| `forest-floor` | Forest floor | 1.5 × 1.5 |
| `rock-granite` | Granite rock | 2 × 2 |
| `rock-limestone` | Limestone rock | 3 × 3 |
| `moss` | Moss | 0.8 × 0.8 |
| `ice` | Ice | 3 × 3 |

**Water**

| Id | Name | Tile (m) |
|---|---|---|
| `water-calm` | Calm water | 6 × 6 |
| `water-ripple` | Rippled water | 5 × 5 |
| `water-sea` | Sea water | 20 × 20 |
| `water-pool` | Pool water | 3 × 3 |

**Masonry and plaster**

| Id | Name | Tile (m) |
|---|---|---|
| `brick-red` | Red brick | 1.8 × 1.2 |
| `brick-yellow` | Yellow brick | 1.8 × 1.2 |
| `brick-brown` | Dark brown brick | 1.8 × 1.2 |
| `brick-white` | White painted brick | 1.8 × 1.2 |
| `brick-grey` | Grey brick | 1.8 × 1.2 |
| `concrete-smooth` | Smooth concrete | 2 × 2 |
| `concrete-rough` | Rough concrete | 2 × 2 |
| `concrete-block` | Concrete blocks | 1.6 × 1.6 |
| `stone-ashlar` | Ashlar stone | 2.4 × 2.4 |
| `stone-rubble` | Rubble stone wall | 2 × 1.4 |
| `stone-sandstone` | Sandstone | 2.4 × 2.4 |
| `marble-white` | White marble | 2 × 2 |
| `granite-polished` | Polished granite | 1 × 1 |
| `plaster-white` | White plaster | 2 × 2 |
| `plaster-ochre` | Ochre plaster | 2 × 2 |
| `plaster-grey` | Grey render | 2 × 2 |
| `tile-terracotta` | Terracotta tiles | 1.2 × 1.2 |
| `tile-ceramic` | White ceramic tiles | 2 × 2 |

**Roofs**

| Id | Name | Tile (m) |
|---|---|---|
| `roof-clay-tiles` | Clay roof tiles | 1.5 × 2.24 |
| `roof-clay-plain` | Plain clay tiles | 1.8 × 2 |
| `roof-slate` | Slate roof | 1.2 × 2 |
| `roof-shingle` | Asphalt shingles | 1.6 × 1.7 |
| `roof-metal-seam` | Standing seam metal roof | 2.7 × 2.7 |
| `roof-concrete-tiles` | Concrete roof tiles | 1.8 × 2.24 |
| `roof-green` | Green roof (sedum) | 1.5 × 1.5 |
| `roof-gravel` | Gravel flat roof | 1 × 1 |
| `roof-membrane` | Roofing membrane | 2 × 2 |
| `roof-thatch` | Thatch | 2 × 2 |

**Wood**

| Id | Name | Tile (m) |
|---|---|---|
| `wood-oak-planks` | Oak floorboards | 2.4 × 1.4 |
| `wood-pine` | Pine boards | 2.4 × 1.2 |
| `wood-walnut` | Walnut | 2.4 × 1.2 |
| `wood-cladding` | Vertical wood cladding | 1.4 × 2.4 |
| `wood-weathered` | Weathered grey wood | 2.4 × 1.2 |
| `wood-decking` | Timber decking | 2.4 × 1.2 |

**Metals**

| Id | Name | Tile (m) |
|---|---|---|
| `steel-brushed` | Brushed steel | 1 × 1 |
| `aluminium` | Aluminium | 1 × 1 |
| `copper-new` | New copper | 1 × 1 |
| `copper-patina` | Copper patina | 1.5 × 1.5 |
| `steel-corrugated` | Corrugated steel | 1.8 × 1.8 |
| `iron-rusted` | Rusted iron | 1.5 × 1.5 |
| `zinc` | Zinc | 2 × 2 |
| `brass` | Brass | 1 × 1 |
| `steel-painted` | Dark painted steel | 2 × 2 |

**Glass**

| Id | Name | Tile (m) |
|---|---|---|
| `glass-clear` | Clear glass | 2 × 2 |
| `glass-blue` | Blue-tinted glass | 2 × 2 |
| `glass-green` | Green-tinted glass | 2 × 2 |
| `glass-frosted` | Frosted glass | 2 × 2 |
| `glass-mirror` | Mirror glass | 2 × 2 |

**Roads and paving**

| Id | Name | Tile (m) |
|---|---|---|
| `asphalt-new` | New asphalt | 2 × 2 |
| `asphalt-worn` | Worn asphalt | 2 × 2 |
| `concrete-paving` | Concrete paving slabs | 2 × 2 |
| `pavers-brick` | Brick pavers | 1.2 × 1.2 |
| `pavers-grey` | Grey paving stones | 1.6 × 1.6 |
| `cobblestone` | Cobblestones | 1.5 × 1.5 |
| `flagstone` | Flagstones | 2.5 × 2.5 |
| `track-red` | Running track | 1 × 1 |

**Finishes and other**

| Id | Name | Tile (m) |
|---|---|---|
| `paint-white` | White paint | 2 × 2 |
| `plastic-white` | White plastic | 1 × 1 |
| `rubber-black` | Black rubber | 1 × 1 |
| `carpet-grey` | Grey carpet | 1 × 1 |
| `fabric-linen` | Linen fabric | 0.5 × 0.5 |
| `artificial-turf` | Artificial turf | 0.5 × 0.5 |

### The sky set {#materials-skies}

| Id | Name | Sun height |
|---|---|---|
| `clear-noon` | Clear noon | 62° |
| `clear-morning` | Clear morning | 30° |
| `clear-afternoon` | Clear afternoon | 40° |
| `golden-hour` | Golden hour | 6° |
| `sunrise` | Sunrise | 2° |
| `sunset` | Sunset | 1° |
| `blue-hour` | Blue hour | -5° |
| `overcast` | Overcast | 55° |
| `partly-cloudy` | Partly cloudy | 50° |
| `hazy-summer` | Hazy summer day | 45° |
| `winter-low-sun` | Low winter sun | 15° |
| `tropical-zenith` | Tropical high sun | 86° |
| `stormy` | Stormy | 35° |
| `moonlit-night` | Moonlit night | 40° |

### Limits {#materials-limits}

- The materials are drawn by the program, so they show typical patterns, not photographs of a particular building.
- Rhino's material editor shows the colour, roughness and bump textures; the normal map is saved with "Save as image files" and used by other renderers.
- Rhino cannot keep a different material for each face of one polysurface. When you pick a face, Terrain Builder splits it off (option Split); otherwise the whole object gets the material.
- The direction of the sun in a sky follows the compass of the image; check once against your model's north (see the verification steps).

## Sun and shadow {#sun}

Terrain Builder knows where the sun is for any place on Earth and any date from the year 1 to the year 6000. It uses the NREL Solar Position Algorithm (Reda and Andreas 2004; accurate to 0.0003 degrees) and the IANA world time zone database (bundled, no internet needed), so it works the same in Utrecht, Valparaiso, Nairobi, Kyoto, Bern or Austin, in the northern and the southern hemisphere, at the poles and on either side of the date line. Nothing is specific to one country.

**Start with `TerrainSun`.** A dialog with three steps and Back, Next and Exit buttons opens; it scrolls and fits small screens.

1. **Place and time.** By default the place and the direction of north come from the Rhino file: the Earth anchor point (Document Properties, Units, Earth anchor point) or, for a model built by Terrain Builder, the position and rotation it stamped into the file. Choose *Manual* to type a latitude and longitude (for example Bern 46.95, 7.45; Valparaiso -33.05, -71.60; Nairobi -1.29, 36.82). The time zone is chosen from the nearest known place; open the list to name another one, for example `Africa/Nairobi` or `Asia/Tokyo`, or type an offset such as `UTC+05:30`. Summer time and its history come from the database, so a date in the past or in 2040 gets the right clock. Pick the date and drag the time slider; the line under the controls shows the azimuth and height of the sun, sunrise, solar noon, sunset and the length of the day at once. A clock time that does not exist because the clock jumps forward is moved to the time after the jump, and the command says so.
2. **What to do.** *Set the sun* moves the sun of the Rhino file to that moment (so shaded and rendered views show its light) and prints the position, twilight and golden-hour times; the previous sun is remembered once, and *Restore* puts it back. *Sun path diagram* draws the paths of the sun over the year (21st of each month, the solstices and equinoxes, and the lines of constant clock hour) on layer `Terrain::Sun::Path`, flat on the ground like a map or as a dome around the model, and writes the same diagram as an SVG picture. *Shadows* draws the outline of the shadows of everything visible at that moment on the ground (on the terrain when the file has a Terrain Builder terrain, else on a plane at the lowest point), as curves on `Terrain::Sun::Shadow` plus a shaded patch, and tells how much of the ground is in shadow; objects you selected first also get a copy, a hair above the original, whose faces are coloured by light, shadow and facing away from the sun. *Sun hours* measures how many hours of direct sun every part of the selected objects receives over a day or a period and colours them with a legend. *Series of pictures* makes a series of renderings in natural light.
3. **Details.** The few settings of the action chosen. Every one is also a setting named `Sun.…` (find them by typing *sun*, *shadow*, *time zone* or *latitude* in the search box of the list that `TerrainSettings` opens).

**Sun hours.** Select the walls, roofs or whole buildings to measure (or select nothing to measure every visible object that is not terrain). *Facades* measures the near-vertical faces, *Upward faces* the roofs and ground, *All faces* every face. The sun counts above the chosen height (0 degrees by default) and inside the daily window (for example 9 to 17 for office hours). Give a first and a last day for a season or a whole year; *use every n-th day* trades time for accuracy. The measuring points and time steps are chosen from the size of the model so that a study finishes in a few minutes; if the request would shoot more than 120 million rays, the step is made coarser and a message says so. Esc cancels; nothing is added to the document until the calculation has finished. The result is a colour map on the faces, a legend, the share of the area for each class of hours on the command line, and a table of the hours of each day next to the Rhino file (folder `TerrainBuilder-sun`).

**Series of pictures.** *The story of a day* makes up to nine pictures: blue hour, sunrise, golden hour, mid-morning, solar noon, mid-afternoon, golden hour, sunset, blue hour; other kinds are equal steps between sunrise and sunset, every so many minutes, chosen clock times, the four seasons (solstices and equinoxes, named for the hemisphere: December is the summer solstice in Valparaiso) or the twelve months. Where the sun does not do what a picture asks (no sunset in the polar day, no blue hour in a bright northern summer night) that picture is left out or replaced by the height of the sun, and the command says so; nothing is invented. For each picture the sun of the file is moved, the picture is rendered with the renderer of the file at the requested size and saved as `picture-03-of-09_2026-06-21_18-45_sunset.png`; the command line shows *Picture 3 of 9*. The folder also holds `series.json`, `series.csv` and `contact-sheet.html` with the sun direction, colour temperature and a suggested exposure of every picture. Esc stops the series after the picture in progress.

**North.** The angle of north is the counter-clockwise angle from the model's +Y axis to true north. For a model built by Terrain Builder it is the rotation of the model plus the grid convergence of the map projection at the site (about +3.2 degrees at Menton in Lambert-93, zero on the central meridian), so shadows keep their true direction even when the projection is not aligned with north. If the file has no Earth anchor and no Terrain Builder model, +Y is taken as north and a warning says so.

**Limits, honestly.** The sun is a point: shadows have sharp edges (no penumbra), and the soft edge of the ground shadow map is only the average of a few test rays. The horizon is flat unless you model the surrounding terrain and buildings. Refraction uses the standard atmosphere at the height of the site. Dates before 1972 use the clock of the time zone database (which for some places before 1900 is the local mean time); the difference between Earth rotation time and clock time is predicted beyond 2025 and moves the sun by less than 0.001 degrees. The automatic time zone is the zone of the nearest representative place of the database, which can be wrong within a few tens of kilometres of a zone border: check it, or name the zone. Colour temperature, intensity and exposure of the series are engineering approximations for choosing render settings, not measurements. Sunrise and sunset use the standard definition (the centre of the sun 0.833 degrees below the horizon); the sun-hours study counts the centre of the sun above 0 degrees.

**Commands.** `TerrainSun` (dialog; the action starts on *Set the sun*), `TerrainSunStudy` (starts on *Sun hours*), `TerrainSunSeries` (starts on *Series of pictures*). Scripted, `-_TerrainSun` takes the action and the settings as command-line options, for example `-_TerrainSun Action Hours Date 2026-03-21 FirstDate 2026-03-21 LastDate 2026-03-21 Enter`.

## Python and scripting {#scripting}

The public .NET API is usable from Rhino's Python: `import clr; clr.AddReference("Terra.Pipeline")`, then `from Terra.Pipeline import TerraApi`. See the `samples` folder. Macros and RhinoScript can call every command with its options.

In Grasshopper the components Source, Audit, Area, Surface, Solid, Style, Build and Verify mirror the wizard pages. Each one has the inputs it needs and, as optional inputs named by their dotted path (`Surface.MaxError`, `Solid.ShellThickness`, `Style.Water.Color` ...), every setting of its group, typed like the setting; an input that is not wired leaves the value of the job. Area takes a rectangle, a circle or a polygon, Surface takes break lines, detail zones and re-detail regions as curves, and Build and Verify output the same verification data, the HTML report and the provenance JSON, so a Grasshopper-built terrain is as auditable as a wizard-built one. `Terrain Settings` sets any setting by name.

## Headless use {#headless}

Type `terra help` for the list of commands with one line each, `terra help <command>` (or `terra <command> --help`) for the options of one command, and `terra --version` for the version. `--lang en|fr` sets the language of any command (`--french` is the same as `--lang fr`). A wrong command line gives a short message and the usage, never a stack trace; add `--debug` to see the technical details. `terra sample terra-samples` writes sample data into a folder (invented tiles for the special cases of the guide, invented city LiDAR, an old job file) with a `README.txt` that says which step uses which file; `--no-city` leaves out the 19 MB of city LiDAR. The `terra` command-line tool runs the same pipeline without Rhino: `terra ingest <files or folders>` (what each file is, by content), `terra audit <files> [--crs EPSG:n] [--set Input.TextColumns=x,y,z,class]`, `terra points <point-cloud files> [--bbox ...] [--classes 2,66,9]`, `terra build job.terrajob --export contour-dxf,shp,geojson`, `terra contours job.terrajob`, `terra export job.terrajob --format obj,stl,step,geotiff` (every file is read back and measured; `geotiff` writes the virtual mosaic as one GeoTIFF for any selection without building a surface: the job's area, `--rect xmin,ymin,xmax,ymax`, `--aoi name`, `--aoi-file f`, `--tiles 1059_6306,...`, `--window col,row,cols,rows`, `--whole-mosaic`, `--mask-aoi`, `--tif path`), `terra section job.terrajob`, `terra batch`, `terra serve` for hosts that call it over HTTP. Every file the tool writes carries the source credit (DXF comment and text, SVG description, CSV comment line, shapefile SOURCE field, GeoTIFF description) and has a provenance JSON and an HTML report beside it; `terra imagery --bbox ... --out folder [--resolution 0.5] [--offline]` fetches the optional IGN orthophotographs. An option that terra does not know is refused with the usage of the command (message E1280) instead of being ignored, and no command makes a file or folder out of a word that begins with two hyphens. `terra audit` writes its sheet to the current folder as `terra-audit-<name of the data>.html`, or where `--out` says (a folder, or a file ending in `.html`).

## Plants and gardens {#plants}

Terrain Builder can choose plants for a site, lay a garden bed out on the terrain, and make the planting and care calendar. It works for **any place on Earth**: nothing is tied to a country, the climate and the hemisphere come from the position of the model (or from what you enter), and the seasons are right on both sides of the equator, so a bed in Valparaiso has its spring in September while one in Utrecht has it in March. Two commands do the work: `TerrainGarden` and `TerrainGardenSchedule`.

**An honest word about the plant table.** The table of about 3,500 plants (trees, shrubs, perennials, annuals, bulbs, grasses, ferns, climbers, succulents, bamboos, water plants and crops) was written for Terrain Builder from general botanical and horticultural knowledge. It gives classes and ranges, never measurements: an adult height class, a hardiness zone range, climate classes, light and water needs, bloom seasons. Every row carries a *confidence* mark (high, medium, low) that says how far it can be trusted; most rows are medium. It is a curated approximation. It is **not authoritative**: have a local horticulturist or your national plant authority check the plants you rely on, especially the lists of native and invasive plants (the regions are broad; local lists differ). French names are given only where a name is known; otherwise the Latin name is shown.

### Plan and plant a bed: `TerrainGarden`

1. **The site.** A window opens with four steps. The first describes the place: its *climate* (a Köppen class, or automatic from the position of the model), the *region of the world* (used to tell native from introduced and invasive plants), the *light* on the bed, the *soil moisture* and *soil reaction* (acid, neutral or chalky), whether the bed is *watered*, and what you want: *native plants only*, *leave out invasive plants* (on by default), *leave out toxic plants*, and goals such as bees and butterflies, wildlife, food plants and little watering. Under *More settings* are the hardiness zone, the latitude and longitude, salt spray and the tallest plant allowed. A line shows what was worked out: climate class, hardiness zone, region, rain, coldest winters and the estimated frost dates. These come from presets of the climate class, so a courtyard or a high valley can differ by a zone or more: change them if you know better.
2. **The plants.** Search by name in English, French or Latin (*lavender*, *érable*, *tomato*, *Quercus*). Plants that suit the site come first; select one to see its height, hardiness, light, water, where it is native, whether it is reported invasive, its value for pollinators and wildlife, good neighbours and the confidence of its row. *Add* puts it in the list, where you set its share of the bed and an exact number if you want one. *Suggest plants* lets the program choose a layered, varied set (shrubs and small trees, perennials and grasses, groundcover and bulbs, one per genus, flowering spread over the year when pollinators are a goal) that suits the site. *Kind of plant* limits the search and the suggestion, and *Plants to suggest* sets how many kinds.
3. **The layout.** Choose the *style of planting* (natural drifts, straight rows, a formal staggered grid, or a natural scatter), whether the bed is *viewed from* one side (tall plants at the back) or all sides (tall in the middle), the *planting density* (1 means plants just touch when fully grown), the *size at planting* (seeds, plugs, pot plants or large plants), *show the garden after (years)* (0 as planted, 5 after five years, -1 fully grown) and the *level of detail*. The date shown (under *More settings*) decides leaf, flower and fruit: a maple is bare in January in Bern and in full leaf in January in Valparaiso.
4. **The calendar.** A month-by-month table of the tasks for the chosen plants at this site, and the choice to save it as a spreadsheet (CSV), a calendar file (ICS) or both after planting.

Press **Draw the bed** and select the closed curve that outlines the bed (then, if you like, curves for islands to leave free). **Back** returns to the window and **Exit** stops. If the terrain was not made by Terrain Builder you are asked to select the surface or mesh to stand on.

The plants stand on the terrain height. They are **instances of shared blocks**, like trees: one block definition for each plant kind, shape variant, size class and seasonal look, so a bed of a thousand plants adds only a few dozen definitions. The bed itself is a ground patch on the layer `Terrain::Garden beds` that stores the whole recipe, so the calendar can be made again later. Plants are on `Terrain::Plants`. Trees that exist in the tree list (`TerrainTree`) are drawn with the same generator and the same growth curve; other trees, conifers and palms use the closest tree shape of that list as a stand-in, and shrubs, flowers, grasses, ferns, succulents, bamboos, groundcover and water plants have their own generators. Everything can be undone with Rhino's Undo.

After planting, warnings name the problems: a plant that is not hardy here, one reported invasive in the region, one that needs watering, toxic plants when you asked to avoid them, plants taller than your limit, pairs that traditional advice keeps apart (this advice is often anecdotal), a bed with little variety, and plants that did not fit the bed. A summary gives the pollinator value, the months with pollinator flowers and the share of native plants.

### The calendar: `TerrainGardenSchedule`

Select beds or plants made with `TerrainGarden` (or press Enter to use every garden in the document). The window shows the calendar of their plants; choose what to save. The calendar lists, from the frost dates and the monthly climate of the site: sowing indoors and outdoors, planting out, planting of trees, shrubs, perennials and bulbs, pruning and cutting back, feeding, mulching, watering month by month (litres per square metre beyond the rain), dividing, removing faded flowers, protecting from frost and harvesting. Everything is expressed in the local seasons, so the dates move half a year south of the equator, and in places without frost the rainy season and the cool months stand in for spring and autumn. The frost dates are estimates from monthly temperatures and can be two to three weeks out. The spreadsheet file uses ISO dates (year-month-day) and the calendar file is a standard iCalendar file of all-day events.

### The settings, one by one

*Climate of the site* and *Region of the world* (automatic or chosen); *Light on the bed*; *Soil moisture*; *Soil reaction*; *The bed is watered*; *Native plants only*; *Leave out invasive plants*; *Leave out toxic plants*; the goals *Good for bees and butterflies*, *Good for wildlife*, *Food plants* and *Little watering*; *Chosen plants*, *Kind of plant* and *Plants to suggest*; *Style of planting*, *Viewed from*, *Planting density*, *Size at planting*, *Show the garden after (years)* and *Level of detail*; *Save the calendar* and *Year of the calendar (0 = this year)*. The advanced settings (hardiness zone, latitude, longitude, salt, tallest plant, other goals, free edge, front edge, shape variants, size tolerance, plant limit, random seed, warnings, watering efficiency, watering in the calendar) are under *More settings*, which has a search box that understands English and French.

Examples that rotate over the world: for Kyoto a Japanese maple under a cherry, for Nairobi a bed of agapanthus and kniphofia, for Austin a drought-tolerant bed of salvia and yucca, for Utrecht a lavender and echinacea border, for Bern a herb bed with thyme and sage, for Valparaiso a bed of Chilean wine palm and Mediterranean shrubs.

### What the program cannot know

The climate is a preset of the class unless you give measured numbers; the table is an approximation; local soil, shade from buildings, wind, frost pockets and disease pressure are not modelled; the native and invasive lists are by broad region. Treat the result as a well-informed starting plan, not as a replacement for local advice.

## Accessibility {#accessibility}

The wizard works from the keyboard: Tab and Shift+Tab move between controls, Alt+0 opens the quick screen, Alt+1 to Alt+3 the steps, Alt+F the settings search, Escape closes, F1 opens help. Text size can be changed with `TerrainSettings`, its button *Presets, log, text size and language...* and *TextSize* (75 % to 200 %). Colours meet WCAG contrast ratios and no information is carried by colour alone.

## Troubleshooting {#troubleshooting}

### The messages you will meet first {#troubleshooting-messages}

Every message has a code (a letter and a number). **E** stops the build, **W** is a note you can accept, **I** is information. Find the code in the first column.

| Code | What it says | What to do |
|---|---|---|
| E101 | The file is not a recognised elevation or point-cloud format | Add a GeoTIFF, ASCII grid, BIL, HGT or IMG raster, or a LAS, LAZ or COPC point cloud |
| E201 | No coordinate system in the file | Type the coordinate system in *{{label:Place.Crs}}* (setting `Place.Crs`), or tick *automatic map zone* in the *Where?* box; the plug-in never guesses a country |
| E203 | The tile's placement, its name and its companion file disagree | Download the tile again, or remove the companion file that belongs to another tile |
| W800 | The file states no coordinate system | Check that the coordinate system you named is the one of the data |
| W801 | The point cloud has no classification | Use a file with a ground class, or make sure the points are bare ground |
| W804 | A raster in degrees was re-gridded | Nothing to do: heights at the new nodes are interpolated, and the report says so |
| E802 / E805 | Text columns, or the position of an elevation tile, are not understood | Name the columns in `Input.TextColumns`; give a tile its usual name such as `N45E006.hgt` |
| E150 | Some places in the area have no data | Press *Fill the gaps (recommended)*, or *Keep them as holes*, or choose a smaller area |
| W302 | Some nodes have no data | Accept it, or choose how the gaps are treated in the Nodata step |
| W120 | Two tiles overlap | Accept it (the rule that was applied is written), or change the overlap rule |
| W305 | The area is far from the Rhino origin | Use a local model origin (Origin, centre of the area) |
| E140 | Too many faces | Use an adaptive detail level, choose a smaller area, or press *Lower the detail* |
| E050 / E051 | Notes must be acknowledged before the build, or are set to block it | Accept them in the check list, or fix their cause; *{{label:Audit.WarnPolicy}}* (setting `Audit.WarnPolicy`) chooses which |
| E402 | Verification failed | Nothing is marked verified; open the report to see which nodes differ |
| E180 | The saved job comes from a newer version | Update the plug-in in Rhino's Package Manager, then open the job again |
| E1040 | The place or position was not understood | Type `Utrecht, Netherlands`, `52.0907, 5.1214`, a UTM position such as `31U 500000 5770000`, or a plus code |
| E1041 | The place is not in the built-in list | Add the country (`Name, Country`), type coordinates, or switch on the online place search |
| W1046 | The area is wide for one map zone | Choose a smaller area, or name a coordinate system that fits the whole area |
| E603 | The tile index answered in an unknown format | The service may have changed: use a saved index file or download the tiles by hand |
| E1050 | A service needs the internet and you have not allowed it | Tick *{{text:env.opt.OnlineConsent}}* in the site report window, or switch on *{{label:Env.OnlineConsent}}* in the settings (setting `Env.OnlineConsent`) |
| E1051 | Offline mode is on and nothing was saved for this place | Switch offline mode off and allow online use once; the answers are then saved on the computer |
| W1087 | The sun is below the horizon at the chosen moment | Choose a time when the sun is up, or accept the night look |
| E1081 | The camera cannot be used | Choose another view, or move the camera away from its target |
| E1082 | A quality, view or file format is not known | Choose one of the names listed in the message |
| E1083 | A written file failed its own check | Nothing was written; try another format and send the scene with your report |
| E1099 | The scene is too large to render | Render a smaller area or choose the Draft quality |

**The plug-in does not appear or does not load.** Restart Rhino once after installing. Run `TerrainAbout`: it prints the version and the Rhino it found. If the command is unknown, open `_PackageManager`, search for *terrain-builder* and check that it is installed and enabled for Rhino 8; Rhino 7 and older cannot load it. If the command exists but the panel does not, run `TerrainPanel`.

**How to report a problem.** Send: the line printed by `TerrainAbout` (version, Rhino, runtime), the message code and its text (select it in the command history and copy), the steps you took, the log file (`TerrainSettings`, its button *Presets, log, text size and language...*, then *Log* opens its folder) and, if you can share it, the `.terrajob` of the model. Never send a model you are not allowed to share.

### More details on specific problems {#troubleshooting-more}

- **E101** not a recognised format: choose a GeoTIFF, ASCII grid, BIL/ENVI, Surfer, HGT, Erdas IMG raster or a LAS/LAZ/COPC/PLY/PCD/E57/text point cloud.
- **W800** the file has no coordinate system: the job's is used; set the source's system if it is another one. **W801** no classification: every point gets `Input.ClasslessAs`. **W804** the raster was re-gridded. **E802** text columns not understood: set `Input.TextColumns`. **E805** HGT tile position unknown: set `Input.HgtWestLon` and `Input.HgtSouthLat`.
- **E203** placement disagrees with the name or sidecar: re-download the tile.
- **The build was stopped** (a small window with buttons instead of a code): **E150**, "Your area has N places with no data (x%)", offers *Fill the gaps (recommended)* (interpolation, flagged and on its own layer), *Keep them as holes* (exact grid) and *Cancel*; the size and time limits (E140, E182 to E185) offer *Choose a smaller area* and *Lower the detail*. The chosen fix is applied and the build runs again at once. The command line says the same in plain words, with where on the map the first problem is. Any other code keeps its own text followed by "The build was stopped. Details are in the report."
- **E140** too many faces: use an adaptive mode, raise e, reduce the area or raise the budget.
- **Verification failed (E402)**: nothing is marked verified; open the report for the offending nodes.

The log is in the folder opened by `TerrainSettings`, its button *Presets, log, text size and language...*, then `Log`. There is no telemetry. Everything that can use the internet is off until you switch it on, and the complete list is generated from the provider lists:

{{network-statement}}

## Credits and licences {#credits}

Elevation data: the credit and licence of the data you load are written into every report and export, as the provider states them. The example tile of the tutorial is IGN, Programme LiDAR HD, Licence Ouverte / Etalab 2.0. Orthophotographs, when you switch the IGN imagery on: IGN, BD ORTHO (Geoplateforme), Licence Ouverte / Etalab 2.0; the credit is written into every report and export. The model reproduces supplied data and is not more accurate than its source. Third-party components are listed in THIRD-PARTY-NOTICES.md.

Materials and skies: the textures of the material library and the skies of the sky set are generated by Terrain Builder itself (procedural patterns, Preetham sky model), so they are free of third-party rights and released under CC0 1.0; nothing is downloaded.

## The city: buildings and other structures from LiDAR {#city}

`TerrainCity` turns a LiDAR point cloud into a city: every building with its outline, height and roof, plus sheds, towers, walls, fences and bridges. It works for any place on Earth that has LiDAR; it never assumes a country, a coordinate system or a language of the data. Four things are needed: a point cloud (LAS, LAZ or COPC files, or point clouds already in the Rhino model), the coordinate system of the points (read from the file; if the file names none you type one, nothing is assumed), the part of the data you want (all of it, inside a curve, or inside a rectangle) and, optionally, a place to write a file.

**Quick start (any place).** Run `TerrainCity`. *1 Data*: choose *Point cloud files*, press *Add files...* and pick the tiles of, for example, Utrecht, Valparaiso, Nairobi, Kyoto, Bern or Austin. The page says which coordinate system the files name (or asks for one). *2 What to build*: choose *Real roofs* or *Blocks*, and tick what else to look for. *3 Check and build*: the page says in plain words what will happen (units converted to metres, classes used or worked out, tiles, memory and time) and builds. The buildings appear as one mesh each on layers under `Terrain Builder::City`, with roofs and walls in different colours; every object carries its id, kind, roof form and height as user text. *Back* goes one page back, *Exit* leaves (asking first if you changed something); every page scrolls and the window fits a small screen at 150 % display scaling.

**Levels of detail.** *Blocks* (LoD1) extrude each outline to a flat roof at the roof height. *Real roofs* (LoD2) fit planes to the roof points and name the form: flat, one slope (shed), two slopes (gable), four slopes (hip) or mansard. Where the points do not support a roof (crossing roofs, domes, too few points) the building is made as a block and the report says how many; nothing is guessed.

**Classes.** With *Automatic*, the classes of the file are used when it has them (ground 2, building 6, bridge deck 17, structures 64); a file that marks only the ground gets its buildings and plants told apart from their shape; a file without classes is classified completely (progressive morphological ground filter, local plane and line analysis, roof regions). *Always use the file's classes* and *Ignore the classes* force one way. Self-classified results are good to about one point spacing at the outline; small objects (a few square metres) need about 8 points per square metre.

**Units.** Feet, US survey feet and metres are all handled: coordinates and heights are converted to metres for the work, and exports go back to the units of the coordinate system (CityJSON and IFC state the unit). A file in degrees is refused with a suggestion of a metric system.

**What is found.** Buildings; sheds (small buildings); towers and chimneys (tall and slender); walls (solid, with a measured thickness); fences (thin and see-through, with a nominal thickness because the points do not show it); bridges (from class 17 or, without it, from flat elongated decks that meet the ground at their ends). Terraced houses with no gap between them and the same roof height are one block.

### `TerrainCity` {#city-build}

Builds the city and puts it in the model. Interactive runs open the dialog; a scripted run asks for the source (Files or Document), the detail (Blocks or Roofs) and the file. The heavy work runs in the background (Esc stops it and nothing is added). The result is undoable with one Undo. The city is also stored in the document so that the other commands find it, together with what it was built from.

### `TerrainCityEdit` {#city-edit}

Select an object, then choose what to change: *Height* (highest point above the base), *Eave* (lowest roof edge), *Base*, *Roof* (flat, shed, gable, hip, mansard, with a slope), *Slope*, *Outline* (pick a closed curve), *Move*, *Kind*, *Lock*, *Delete*, *Reset*, *Undo*, *Redo*. Only that object's mesh is replaced. An edited or locked object keeps its edit when the city is updated.

### `TerrainCityUpdate` {#city-update}

Reads the same sources again and changes only what changed: a building whose points and settings are the same is left untouched (it is not even recomputed); a changed one is made again with its id; a new one is added; a vanished one is removed. Objects you edited or locked are kept (marked *stale* or *orphan*) when *Keep what I edited* is on. The command says how many were unchanged, changed, new and removed.

### `TerrainCityExport` {#city-export}

Writes the city, or the selected objects, as CityJSON 1.1 (solids with roof, wall and ground surfaces, in the units of the coordinate system), IFC4 (building, roof, wall and slab with the map conversion), OBJ with MTL, glTF 2.0 (`.gltf` and binary `.glb`, y up) or DXF (3DFACE on layers per kind and surface). Each file is read back and checked before it is kept; a file that fails its own check is not written.

### `TerrainCityReport` {#city-report}

Prints the report: objects by kind, roof forms, footprint area, enclosed volume and the geometry hash (the same data always gives the same hash).

### `terra city` (command line) {#city-cli}

`terra city FILE.laz [more files] --crs EPSG:25832 --out city.json --export cityjson city.city.json --export ifc city.ifc` builds the city without Rhino and prints the report (add `--french` for French). Options: `--lod 1|2`, `--classes auto|file|self`, `--cell metres`, `--min-height`, `--min-area`, `--no-sheds`, `--no-towers`, `--no-walls`, `--no-fences`, `--no-bridges`, and `--update city.json` to update a saved city (only changed buildings are remade). The coordinate system is read from the files; `--crs` is needed only when they name none (nothing is assumed). Exit code 0 on success, 2 for a bad option, 3 when the run is blocked (the message says why).

### Settings {#city-settings}

All city settings are in the wizard's settings list (search "roof", "fence", "memory", "toit", "clôture", "mémoire") and in `TerrainSet` as `City.*`. The common ones are *Level of detail*, *How the points are classified*, *Lowest building*, *Smallest building* and the *look for* switches. The memory budget decides when a large area is cut into tiles: each tile is built with a margin and a building is kept once, in the tile that holds its centre.

### Limits {#city-limits}

- Roofs come from the points: with fewer than about 4 points per square metre a building becomes a block. The eave overhang is not modelled (the outline is the roof outline).
- Cross roofs (an L-shaped building with two ridges), domes and curved roofs are made as blocks. Several levels of flat roof on one building are made as one block.
- Terraced houses without a gap are one building. Courtyards of at least 8 square metres are kept as holes.
- Without classes, a steep terrain step higher than 5 m next to a narrow plateau can be taken for a building. Small objects from unclassified data have outlines good to about one point spacing.
- Fences and thin walls are only found where the file marks them (class 64) or where the points form a long thin line; their thickness is measured for walls and nominal for fences.
- Heights are of the points: nothing under a building is known, so the ground under it is interpolated from the surroundings.

## Site data and report: weather, climate, soil and hazards {#env}

`TerrainReport` makes the **site report** of the place where your model stands: where it is, its time zone and sun, the weather now and for the next days, the climate worked out from past years, the soil and the hazards. It works for any place on Earth. It never assumes a country: the place comes from your Rhino file (its Earth anchor point, or the position of a Terrain Builder model), from coordinates you type in any usual notation, or from a place name such as Utrecht, Valparaiso, Nairobi, Kyoto, Bern or Austin. The report is a web page with two charts (a climate diagram and a wind rose), a plain text file, a data file (JSON) and the monthly table (CSV), in English or French, in metric or imperial units.

**Your permission comes first.** The weather, elevation, soil and earthquake figures come from public online services, so the report needs the internet. Terrain Builder **never** contacts a service until you tick *Allow Terrain Builder to use the internet for site data* (page 2 of the window, setting `Env.OnlineConsent`). The window shows the exact list of services it would contact, what it sends to each of them, and the licence of their data; the list is generated from the same records that the program uses, so it cannot say one thing and do another. Only the **latitude and longitude of the site, rounded** (2 decimals is about 1.1 km; you can choose 0 to 4) and, when you gave one, the elevation are sent; for a place search, only the name you typed. No file name, no model, no account name, no list of your files is ever sent, and the client name is a generic one. *Work offline* (`Env.OfflineMode`) wins over the permission: nothing at all is sent.

**Saved copies and offline.** Every answer is saved on your computer with its date (folder `TerrainBuilder/envcache` in the local application-data folder of your user profile, or the folder you choose), so the same question is not asked twice and a report you made online can be made again offline with identical numbers. A saved copy is fresh for 1 hour (weather), 1 day (earthquakes), 90 days (climate) or a year (soil, elevation, place search). With no permission, or offline, an old copy is still used and the report says so with its date (message W1056). With no copy at all the report says exactly why that part is missing (E1050 no permission, E1051 offline mode) and still gives everything that needs no internet: the time zone from the nearest known place, sunrise and sunset, the day length through the year (including polar day and night) and a rough climate zone from the latitude, clearly marked as a guess. `TerrainEnvCache` shows, opens or deletes the saved copies.

### `TerrainReport` {#env-report}

Interactive runs open the window. **1 Where is the site?** (from the Rhino file, coordinates I type, or a place name; elevation; time zone, with *Choose for me*), **2 Data and privacy** (what to load, the permission, offline mode, the rounding of the coordinates, units, the consent text) and **3 The report** (which files, open it, keep a summary in the Rhino file, add a note to the model, and *More settings* with a search box). *Back* goes back one page, *Exit* leaves without making anything; every page scrolls and the window fits a small screen. A button on page 1 opens the verification report of the last terrain build instead (what this command did before the site report existed). In a script the command asks *Report* or *BuildReport*, then shows a menu of the same settings; Enter makes the report. The work runs in the background and Esc stops it; nothing is written when you stop.

The report has these sections. **Summary**: place, elevation, time zone, climate zone, hardiness zone, soil, the highest hazard level, and every warning. **Place and time**: coordinates and where they came from, the hemisphere and the season now, the elevation and its source, the time zone with how it was chosen (the zone the weather service names for the coordinates, else the nearest known place, flagged when it may be wrong near a border), local time, sunrise and sunset today, the longest and shortest days with the height of the sun at noon. **Weather now and forecast**: temperature and how it feels, humidity, wind with its direction and gusts, pressure, cloud, and the days ahead. **Climate**: from daily values of the last 3 to 30 complete years (default 10): monthly highs, lows and means, rain and wet days, wind, solar energy on a flat surface, heating and cooling degree days (base 18 degrees Celsius by default), frost days, hot days, growing days, the extremes with their dates, the Koppen-Geiger zone, the USDA hardiness zone, the climate diagram and the wind rose. **Soil**: sand, silt and clay and the USDA texture class, acidity, organic carbon, bulk density, exchange capacity, nitrogen, the drainage and hydrologic soil group that are typical of that texture. **Hazards**: earthquakes within a radius (default 100 km, magnitude 4.5 and above, 30 years), and heat, cold, heavy rain, strong wind, dry spells and a low site, each with a level (none recorded, low, moderate, high) and the figures it is based on; the rules for the levels are printed in the report. **Data sources**, **Network use** (the exact addresses that were sent) and **Limits**. The credits and licences printed at the end are those of the services whose data is in the report, taken from their own terms.

When you keep a summary in the Rhino file (setting `Env.StoreInDocument`, on by default) the place, time zone and climate zone are stored in the file as text (`Terra.Env.Summary`, and `Terra.Site.TimeZone`, which the sun tools read), and `Undo` takes them back. *Add a text note to the model* adds the same facts as text on the layer `Terrain::Site`, sized in metres whatever the units of the file.

### `TerrainEnvCache` {#env-cache}

Choose *Show what is saved*, *Open the folder* or *Delete the saved copies* (it asks before it deletes). Only the answers of the online services are touched. Deleting them does not harm anything: they are fetched again when you allow it.

### `terra env` (command line) {#env-cli}

`terra env --lat -33.04 --lon -71.62 --online --out report` makes the same report without Rhino and writes the files; without `--out` it prints the text report. `terra env --place "Kyoto"` takes a place name (a name of the built-in list needs no internet; any other name needs `--online`). Nothing goes on the network unless you give `--online`; `--offline` uses only saved copies. Other options: `--elevation M`, `--zone ZONE`, `--refresh`, `--cache DIR`, `--topics all|elevation,weather,climate,soil,hazards`, `--years N`, `--forecast-days N`, `--base-temp C`, `--decimals N`, `--units metric|imperial`, `--format html|text|json|all`, `--french`. `terra env providers` lists the services, their licences and the consent text; `terra env cache [--clear]` shows or empties the saved copies; `terra report --site ...` is the same as `terra env ...`. The exit code is 0 when a report was made, 2 for a bad option, 3 when the place was unusable or when something was asked of the online services and none of it could be loaded.

### Settings {#env-settings}

All settings are in the settings list (search "weather", "consent", "offline", "soil", "météo", "sol") and in `TerrainSet` as `Env.*`: the permission and offline mode, the place (mode, latitude, longitude, name, elevation, time zone), what to include, the years of history, the days of forecast, the base temperature of degree days, the earthquake radius, magnitude and years, the rounding of the sent coordinates, units, the files, the saved-copy folder and size, the timeout and the report folder. A shared settings preset never carries your permission or a place.

### Limits {#env-limits}

- The weather, climate and elevation values describe a grid cell of the service (about 9 to 25 km for the history, 90 m for the elevation), not measurements at your site. Hills, valleys, coasts and cities can differ a lot. Giving your own elevation makes the weather values fit that height.
- Climate figures come from a limited number of years; a short record gives rough hardiness zones and misses rare extremes.
- The soil is a modelled map with 250 m cells and the top 30 cm only. It is not a soil survey of your plot and must not be used for foundations or geotechnical design.
- Hazard levels are Terrain Builder's rules of thumb applied to past records. Floods, landslides, wildfire, tsunami, volcanoes and snow loads are not assessed; use the official maps and rules of your country.
- The free Open-Meteo services are for non-commercial use; commercial use needs a subscription from Open-Meteo. SoilGrids allows only a few requests per minute, so a report with soil can take longer on a busy day. The services may change or refuse; the saved copies keep what a report was made from.
- Time zones come from a bundled database or from the weather service; near a border or on open sea they can be wrong and the report says so. Daylight saving rules can change after this version.
- The Rhino window and commands were compiled but not run by their builder; the steps to check them are in `docs/RHINO_VERIFICATION.md`, section "Site data and report".
