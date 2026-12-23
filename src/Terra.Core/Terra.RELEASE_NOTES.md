# Release notes

## 1.0.2: The nearest place, more villages, more postal codes (round AD)

- **The nearest populated place.** A position that you type (coordinates, UTM, MGRS, a plus code, a map link) is named by the populated place nearest to it, offline: `Nearest place: 2.1 km SW of Rutland, Massachusetts` in the *Where?* box (and for the centre of the area), in `TerrainLocate` and with `terra place --near "42.37, -71.95"`. The nearest by distance, never by size.
- **About 2 million more villages.** The GeoNames villages below 500 inhabitants (from the records of Who's On First, CC BY 4.0) are in the list for every country but the United States, Canada, Australia and the United Kingdom, where OpenStreetMap is thin: the list holds about 7.4 million places. `docs/PLACES_COVERAGE.md` gives the numbers of each country, the hosts reached and refused, and says plainly that the list is not complete.
- **Postal codes of six more countries**: Israel, Saudi Arabia, Egypt, Nigeria, Kuwait and Malta (from the places of Overture Maps, good to a district): 128 countries in all.
- **Tests.** Fifty more small towns of twenty-five countries are checked against GeoNames rows; the differential check no longer leaves files open between calls and each run has its own folder (the one fuzz difference of the pure tag was the check, not the product).

## 1.0.2: JPEG 2000 elevation rasters

- **JPEG 2000 (JP2, J2K) elevation rasters work.** Agencies deliver elevation as JPEG 2000 (for example a statewide LiDAR raster of several gigabytes with its `.aux.xml`, `.xml`, `.vat.dbf` and layer files). A decoder written for the standard (ISO/IEC 15444-1) now runs inside the plug-in, with no extra program and no native code: only the part of the file that your area needs is read, so a raster of billions of cells works with an area of a few hundred metres, and with no area it is read as a low-detail overview and the audit says so.
- **Nothing is guessed.** The coordinate system and the placement come from the file or from the files beside it; the no-data value, the unit of the heights and a scale come only from what those files state, and the audit says when one is not stated. A raster of classes is refused ("This raster looks like classes, not heights"); whole-number heights give the warning that the terrain will have steps of one unit.
- **The files that come with a raster are listed as its sidecars**, with what each is used for, and are no longer counted among the files that cannot be used.
- **Very large JPEG 2000 rasters written without precinct sizes now open.** Such a file has one packet per resolution that lists every code-block of the image, tens of millions of them; the reader keeps a little more than three bytes per code-block (about 0.6 GB for 160 million) instead of an object each, and refuses with a sentence only when even that would not fit. The first reading shows "Reading the JPEG 2000 index: N %" in the wizard and on the command line in three parts that never go back, **Esc** or *Cancel* stops it within about a second, and a window inside an area that was already read, or the same area read again by the estimate, the preview or the build, does not walk the file a second time. Nothing changes for the files that already worked.
## 1.0.2: The Where? box understands what you type, postal codes, synthetic examples only

- **The Where? box.** Type a city with its state, province, nation or country in any case and spacing: `boston, ma`, `Boston MA`, `Portland, OR` against `Portland, ME`, `austin tx`, `toronto, on`, `sydney nsw`, `perth, wa`, `london, uk`, `cambridge, ma` against `cambridge, england`. US states and DC, Canadian provinces and territories, Australian states and territories and the UK nations are understood by name and by code. A name that several places share (`Portland`, `Cambridge`, `Paris`) is never guessed: a short list (at most eight, the most populous first) asks which one, and one click uses it. The list of places grew from about 360 to about 7 million named places of every country, whatever their size (villages, hamlets, neighbourhoods, counties as well as cities), so that a small town such as `Rutland, MA` is found (Overture Maps and OpenStreetMap contributors, ODbL 1.0; GeoNames, CC BY 4.0; USGS GNIS; `docs/PLACES_COVERAGE.md` lists the sources and the number of places of each country).
- **Postal codes.** Type a postal code with or without its country (`02139 US`, `us 02139`, `Cambridge, MA 02139`, `SW1A 1AA`, `M5V 3L9`, `1012 AB`, `D02 X285`, `100-0001`, `110001 India`): 128 countries are understood offline (GeoNames, CC BY 4.0; `docs/POSTAL_COVERAGE.md` says which countries and how precise). A number that several countries use is shown with the countries it fits, to choose from. The status line names the place, the postal code, the country and the map zone.
- **Shorter answers.** What the box cannot find is one short line that says what to try, and, with the online place search off, that ticking it lets the program ask the place service (only the name you typed is sent). The panel has clear blocks (Where, Current terrain, Actions, What do you want to do, More tools, Quick settings) and short texts.
- **Examples.** The tutorial offers the two invented (synthetic) examples only, and `terra sample` writes invented data only; nothing real is shipped as an example any more. The face counts that the guides state are those of the synthetic examples.

## 1.0.1: Any place on Earth, no country defaults, install

- **Any place on Earth.** A *Where?* box in the panel and the commands `TerrainLocate` and `TerrainProviders`: type a place (`Utrecht, Netherlands`), coordinates (decimal, degrees-minutes-seconds, N S E W or O), UTM, MGRS, a plus code, a map link or `EPSG:code x y`; the plug-in says which country it is, which map zone fits, and which elevation, LiDAR, building and image data is published there (226 providers in 52 countries plus world-wide sources, among them the official GIS portals of the 50 states, the District of Columbia and five territories of the United States, which are listed first for a place inside them), finds the tiles of your area and downloads them. Names go to the internet only if you switch online place search on; tiles only if you switch Online data on (both off by default). Downloads are https only, spaced out, resumable, checked against the published SHA-256, and each file keeps its provider, credit and licence beside it.
- **No country defaults.** There is no default coordinate system, height system, credit or licence any more: without one, the plug-in stops with error E201 instead of assuming Lambert-93. The credit in reports and exports comes from the provenance of the data (the record beside a downloaded file, the credit you name, or recognised IGN tiles) and says "not recorded" when there is none. Audit warnings, report texts, datum notes, settings tips and the first-run text no longer name one country; a coordinate system other than France's is an information line, not a warning (`W380` is replaced by `I1120`). Geographic rasters (such as Copernicus tiles in degrees) are re-gridded into the place's own UTM zone, with the Norway and Svalbard exceptions and the polar grid.
- **Settings.** Eight new settings under `Place` (position, text, area side, coordinate system, and the chosen LiDAR, elevation, buildings and imagery source).
- **Install.** `terra package build|check|install|uninstall` makes and checks the `.yak` and `.rhi` packages (reproducible byte for byte, checksummed) and installs without Yak into Rhino 8's packages folder.
- **Fixed.** The audit crashed for any tile without a sidecar file (a decompiler artefact in the capture-date check).

## 1.0.1: Materials and sky

- `TerrainMaterial`: one click puts a realistic material on the selected surfaces (a wall becomes brick). 82 physically based materials (ground, water, masonry, roofs, wood, metals, glass, paving, finishes) drawn by the program as seamless textures with colour, roughness and relief, embedded in the Rhino document; the pattern keeps its real size in millimetres, metres or feet and follows the orientation of the surface; tint, size, rotation, shine and relief can be changed; Undo works, also after reopening the file; a window with search and preview, and requests in plain English or French ("make the selected wall red brick, twice as big").
- `TerrainSky`: 14 skies (clear noon, golden hour, overcast, stormy, moonlit night ...) generated as HDR images with a physically scaled sun, used as background and lighting.
- 16 new settings under Colours and shading > Materials and sky; panel group "Materials and sky"; message codes 1300-1314.

## 1.0.1: Trees and lawns

New commands `TerrainTree`, `TerrainLawn` and `TerrainFloraEdit` (manual chapter "Trees and lawns"):

- 91 tree species from every inhabited continent, grown by parametric L-systems (conifers, columnar trees, palms) and space colonisation (broadleaves) with pipe-model branch thickness; seasons, blossom, fruit and autumn colours that follow the hemisphere; four levels of detail; shared block definitions so a grove of a thousand trees stays small.
- Lawns from any outline with holes: 14 grasses (cool and warm season), seed mixtures, mowing stripes, draped on the terrain; a yearly water, mowing and seed plan from the climate zone (FAO-56 and Hargreaves formulas).
- Everything is editable afterwards with `TerrainFloraEdit`; only what changed is rebuilt. Works in any document unit and anywhere on Earth; English and French.

## 1.0.1: Sun and shadow (`TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`)

- Sun position for any place on Earth and any date from the year 1 to 6000 (NREL SPA, checked against pvlib to 1e-8 degree), sunrise, sunset, twilight, blue and golden hour, polar day and night, solstices and equinoxes named for the hemisphere.
- World time zones and daylight saving from the bundled IANA database (no internet, same on every computer); the zone is taken from the place or named.
- North from the Rhino Earth anchor or from the Terrain Builder model (rotation plus grid convergence), so shadows have their true direction.
- Shadows on the ground and on terrain (outlines and a shaded patch), hours of direct sun on facades, roofs or any faces over a day, a season or a year, with colours, legend and a daily table; sun path diagram flat or as a dome, with an SVG picture; the Rhino sun moved to the studied moment (and restorable).
- A series of pictures in natural light ("Picture 3 of 9" / "Image 3 sur 9"): the story of a day, equal steps, clock times, four seasons, twelve months; sun colour, strength and a suggested exposure for each picture, manifest and contact sheet.
- 31 new settings `Sun.*` with English and French tips; messages 1100 to 1109.

## 1.0.1: City (M1)

- City (M1): `TerrainCity` builds buildings, sheds, towers, walls, fences and bridges from a LiDAR point cloud of any place (LAS, LAZ, COPC or point clouds in the model; metres, feet or US survey feet); real roofs (flat, shed, gable, hip, mansard) or blocks; classes of the file or self-classification; `TerrainCityEdit`, `TerrainCityUpdate` (only changed buildings are remade), `TerrainCityExport` (CityJSON 1.1, IFC4, OBJ, glTF, GLB, DXF), `TerrainCityReport`; memory model, advisor and tiling for large areas; English and French.

## 1.0.1: Say what you want (`TerrainDo`)

- Natural-language commands in English and French over every module that exists (materials and sky, people, animals and crowds, trees and lawns, sun and shadows, the city, places, geometry), with requests for the site report, weather, soil, hazards, plants and rendering opening the matching window or command, and a registration interface (`IIntentModule`) so that modules can add their operations.
- Every request becomes a plan that is shown first and applied only after you confirm; one Undo takes the whole plan back. Unclear or risky requests become questions with buttons; refusals ("don't add a dog") are never carried out as if they were requests.
- Understands thousands separators and decimal commas, feet and inches, percentages, relative changes ("2 years older", "20 percent taller"), times ("5.30 pm", "17h30") and dates, and the right solstice for the hemisphere.
- `rotate the selected part to line up with the other parts of the fence`: turns a part about its own centre by the smallest angle to the direction of its neighbours (straight or curved fences).
- Optional online language model, off by default, with a consent that shows exactly what is sent; no key is bundled.
- 8 new settings `Intent.*` with English and French tips; messages 1110 to 1119.

## 1.0.1: Plants and gardens

New commands `TerrainGarden` and `TerrainGardenSchedule` (manual chapter "Plants and gardens"):

- A table of about 3,500 plants (trees, shrubs, perennials, annuals, bulbs, grasses, ferns, climbers, succulents, bamboos, water plants and crops) with hardiness zones, climate classes, light and water needs, bloom seasons, native and invasive regions, pollinator and wildlife value and a confidence mark on every row. It is a curated approximation written from general knowledge, to be checked by a horticulturist; it is not authoritative.
- `TerrainGarden` chooses plants that suit the site (climate, hardiness, light, soil, water, native only, no invasive or toxic plants, goals such as bees and wildlife), lays them out in a bed on the terrain in four styles, shows the garden as planted, after some years or fully grown, in the right season for the hemisphere, and warns about problems. Plants are shared blocks.
- A planting and care calendar (sowing, planting, pruning, feeding, mulching, watering, dividing, protecting, harvesting) from the frost dates and the monthly climate of the site, saved as a spreadsheet and a calendar file; `TerrainGardenSchedule` makes it again from the beds in the document.
- Works for any place on Earth: no default country, seasons right in both hemispheres, climate from the position of the model. English and French throughout. 45 new settings (Garden planner), message codes 1060-1079.

## 1.0.1: Site data and report (M3 Env)

- `TerrainReport` now makes the **site report** for any place on Earth: place and time zone, sun (day length, polar day and night), weather now and a forecast, climate from past years (monthly table, Koppen zone, hardiness zone, degree days, wind rose, extremes), soil (texture, acidity, organic carbon) and hazards (earthquakes, heat, cold, heavy rain, wind, dry spells, low site), as a web page with charts, text, JSON and CSV, in English or French, metric or imperial. The verification report of the last build is one click (or the option `BuildReport`) away. `TerrainEnvCache` shows or deletes the saved answers; `terra env` and `terra report --site` do the same without Rhino.
- **Nothing goes on the network without your permission** (setting `Env.OnlineConsent`, off by default); offline mode works from saved copies and says clearly what is missing (messages 1050-1059); only rounded coordinates leave the computer; the services, their licences and the exact addresses sent are listed in the window and in every report.
- 32 new settings `Env.*`; the summary of the site (place, time zone, climate zone) can be kept in the Rhino file for the other tools.

## 1.0.1: Render (M6)

- Render (M6): `TerrainRenderImage` makes a realistic picture of the model for any place, day and hour (Hosek-Wilkie sky, sun from the sun module, PBR materials with relief, glass, cloth sheen, leaves, people, snow and seasons) with a CPU path tracer that is deterministic for a seed; Draft, Good and Best qualities with an estimated time before the start, progress and Esc to cancel; `TerrainRenderAnimation` (turntable, a year of seasons, a day of moving shadows; numbered pictures and an animated PNG); `TerrainExportScene` (GLB, glTF, USDZ, USDA with materials, sun, camera and optional animation, levels of detail, every file checked before it is kept); `TerrainLook` (sun, sky and Rendered or Raytraced view) and `TerrainLodView`; `terra render image|export|animate|modes`; English and French.

## 1.0.0

First release. All 174 feature IDs of the specification are implemented in code; the parts that need Rhino 8 (41 IDs) are compiled but have not been run inside Rhino; see docs/RHINO_VERIFICATION.md.

- Data: GeoTIFF/BigTIFF (all common sample types and compressions including ZSTD, LERC and JPEG; multi-band and rotated GeoTIFF), Esri ASCII, XYZ, Esri BIL/FLT and ENVI, Surfer grids, SRTM HGT, Erdas IMG; point clouds as LAS/LAZ/COPC, PLY, PCD, E57 and text; ZIP and folders, photos; IGN download assistant (optional; queries the live Geoplateforme tile index).
- Audit: 24 checks, point-cloud class census, HTML and PDF audit sheet.
- Surface: exact grid, adaptive TIN (by e, percentage of relief or face count; break lines; detail zones; local re-detail of a region (`TerrainRedetail`, `terra redetail`); level-of-detail sets), point-cloud TIN, NURBS patches, quad mesh, control-point surface, smoothing (labelled).
- Solid: flat, shell, plinth, stepped base; clean walls; split into blocks; printer/CNC readiness; cut and fill; engraved labels.
- Style: ramps with a gradient editor, hillshade, slope, curvature, water, photo draping (world files, rotated images, camera photos, optional IGN orthophotographs), colour-vision checks, presets.
- Drawing: contours with labels, sections and live profile probe, spot heights, grid ticks, footprint reference, annotations.
- Verification: AC-1 to AC-10 with numbers, round-trip check for every export format, rebuild-and-compare.
- Interface: seven-page wizard plus an All settings tab, English and French, keyboard operation, scalable text, F1 help, built-in tutorial and searchable manual; every setting is also a command option, a `.terrajob` field and a command-line `--set` argument.
- Headless: `terra` command-line tool, batch runner and local HTTP service.

Updates arrive through Rhino's package manager (Yak). Jobs saved by earlier builds open and are upgraded automatically.

## 1.0.1: Fix round O: heights anywhere, site data, live picture

- **Heights work for any place on Earth.** The world geoid EGM96 (NGA, 15 arc-minute grid, public domain, accuracy about 0.5 to 1 m) comes with the plug-in, so ellipsoidal and orthometric heights convert out of the box everywhere; a national grid is chosen by the place where one ships or is offered from the catalogue of 163 national grids of 31 countries, downloaded only with your consent from cdn.proj.org and checked against its SHA-256. `terra grids`, `terra height --list` and the *Method* option of `TerrainHeights` show only what applies to the place, with the accuracy the source states.
- **Site data after a build.** *Fetch site data automatically*: off until you agree once; then the site report is written after each build. The offline climate zone is read from a bundled world map, never guessed from the latitude.
- **A live picture.** `TerrainRenderLive` and `TerrainRealistic` (progressive rendering on the processor; not a real-time engine), and the sun series can use the Terra renderer.
- **Any country.** `terra download` and `terra imagery` read the box in the coordinate system you name and let the place choose the provider; the self-test builds in a UTM zone; INSPIRE download feeds (ATOM) find sheets automatically (one national provider first).

## 1.0.1: Fix round Q: every coordinate system, no climate from the latitude, French derived-geometry commands, audit gaps

- **No valid EPSG coordinate system is left "not implemented".** The 26 that were (listed in `docs/CRS_NOT_IMPLEMENTED.md`: azimuthal equidistant zones, modified Krovak, a national map grid, Laborde, Guam, hyperbolic Cassini-Soldner, local orthographic, Bonne, polar stereographic variant C, conic near-conformal, a mining grid and the zoned UTM grids) now convert, and each was compared with PROJ or, where PROJ has no method, with the worked example of the EPSG Guidance Note. The azimuthal equidistant is computed from the geodesic (checked against Karney's algorithm to one micrometre).
- **A climate is never guessed from the latitude.** Trees, lawns, gardens and the demonstration scene read the class of the place from the bundled world map (latitude and longitude of the model); with no place and no named class they say "The climate of the site is not known" (E1211) and ask for a zone. Two places at the same latitude now get their own climates.
- **French everywhere in the derived-geometry commands.** `terra contours`, `spot`, `profile`, `section`, `curvature`, `grid`, `rampcheck` and the footprint report print French words and French numbers with `--lang fr`; a usage error of `terra materials`, `aoi`, `recent` and `render` is exit code 2 like every other verb.
- **The audit says more.** A gap of one or more nodes between two data tiles is named (A-08, W1212); a jump at a seam is flagged whatever the number of sample pairs (A-10); tiles of different coordinate systems are refused with their own text (E1210) instead of the text of a file with no system.
- `terra help do` lists the 53 operations with a one-line help and an example in English and in French; the stated accuracy of three datums with a prime meridian other than Greenwich no longer reads 600 km (a unit mix-up of the registry generator).

## 1.0.1: Fix round T: the national height model stays in its country, hostile files, live picture colours, one command for the differential list

- **A neighbour of France is not French.** The national height model that comes with the plug-in (RAF20, labelled IGN69) is now chosen only inside the outline of France; the 5 km allowance is for coasts only, so Geneva, Basel, Kehl, Luxembourg, Irun, Monaco, Andorra la Vella and Mouscron get the world geoid EGM96 (or the grid of their own country). A grid given by bare name no longer takes the French height system: it is the one the grid states, or "unknown vertical system" (warning W1260); RAF20, RAC23 and EGM96 are never replaced by a file of the same name in a data folder.
- **A small hostile file cannot exhaust the memory.** FBX, GeoTIFF, TIFF, PNG, 3MF, LAZ and PCD point blocks, texture sets, stored cities and package archives take the size they inflate to from a budget (at most 64 times the file plus a flat allowance, never more than 512 MB); a 0.5 MB FBX that asked for 2 GB is now refused with a message.
- **The live picture has the right colours and orientation** (the bitmap order of the platform is read, not assumed), does not stop silently on an error, and rebuilds its scene in the background after the document has been quiet; a download of a height grid shows its progress, Esc cancels it and a timeout says so.
- **Smaller:** hiding the current layer says which layer was not hidden; `terra height` and `terra grids list` speak French with French numbers; the SBOM says what it covers; the release workflow gives each secret only to the step that needs it and pins its actions; `scripts/regen_differential.sh` is the one command for the differential suite's list.
