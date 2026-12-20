# Release notes

## 1.0.1 rebuild: materials and sky

- `TerrainMaterial`: one click puts a realistic material on the selected surfaces (a wall becomes brick). 82 physically based materials (ground, water, masonry, roofs, wood, metals, glass, paving, finishes) drawn by the program as seamless textures with colour, roughness and relief, embedded in the Rhino document; the pattern keeps its real size in millimetres, metres or feet and follows the orientation of the surface; tint, size, rotation, shine and relief can be changed; Undo works, also after reopening the file; a window with search and preview, and requests in plain English or French ("make the selected wall red brick, twice as big").
- `TerrainSky`: 14 skies (clear noon, golden hour, overcast, stormy, moonlit night ...) generated as HDR images with a physically scaled sun, used as background and lighting.
- 16 new settings under Colours and shading > Materials and sky; panel group "Materials and sky"; message codes 1300-1314.
## Trees and lawns

New commands `TerrainTree`, `TerrainLawn` and `TerrainFloraEdit` (manual chapter "Trees and lawns"):

- 91 tree species from every inhabited continent, grown by parametric L-systems (conifers, columnar trees, palms) and space colonisation (broadleaves) with pipe-model branch thickness; seasons, blossom, fruit and autumn colours that follow the hemisphere; four levels of detail; shared block definitions so a grove of a thousand trees stays small.
- Lawns from any outline with holes: 14 grasses (cool and warm season), seed mixtures, mowing stripes, draped on the terrain; a yearly water, mowing and seed plan from the climate zone (FAO-56 and Hargreaves formulas).
- Everything is editable afterwards with `TerrainFloraEdit`; only what changed is rebuilt. Works in any document unit and anywhere on Earth; English and French.
## Sun and shadow (`TerrainSun`, `TerrainSunStudy`, `TerrainSunSeries`)

- Sun position for any place on Earth and any date from the year 1 to 6000 (NREL SPA, checked against pvlib to 1e-8 degree), sunrise, sunset, twilight, blue and golden hour, polar day and night, solstices and equinoxes named for the hemisphere.
- World time zones and daylight saving from the bundled IANA database (no internet, same on every computer); the zone is taken from the place or named.
- North from the Rhino Earth anchor or from the Terrain Builder model (rotation plus grid convergence), so shadows have their true direction.
- Shadows on the ground and on terrain (outlines and a shaded patch), hours of direct sun on facades, roofs or any faces over a day, a season or a year, with colours, legend and a daily table; sun path diagram flat or as a dome, with an SVG picture; the Rhino sun moved to the studied moment (and restorable).
- A series of pictures in natural light ("Picture 3 of 9" / "Image 3 sur 9"): the story of a day, equal steps, clock times, four seasons, twelve months; sun colour, strength and a suggested exposure for each picture, manifest and contact sheet.
- 30 new settings `Sun.*` with English and French tips; messages 1100 to 1109.

## 1.0.0

First release. All 174 feature IDs of the plan are implemented in code; the parts that need Rhino 8 (41 IDs) are compiled but have not been run inside Rhino; see docs/RHINO_VERIFICATION.md.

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
- City (M1): `TerrainCity` builds buildings, sheds, towers, walls, fences and bridges from a LiDAR point cloud of any place (LAS, LAZ, COPC or point clouds in the model; metres, feet or US survey feet); real roofs (flat, shed, gable, hip, mansard) or blocks; classes of the file or self-classification; `TerrainCityEdit`, `TerrainCityUpdate` (only changed buildings are remade), `TerrainCityExport` (CityJSON 1.1, IFC4, OBJ, glTF, GLB, DXF), `TerrainCityReport`; memory model, advisor and tiling for large areas; English and French.
