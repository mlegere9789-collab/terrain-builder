# Release notes

## 1.0.1 (rebuild)

- **Any place on Earth.** A *Where?* box in the panel and the commands `TerrainLocate` and `TerrainProviders`: type a place (`Utrecht, Netherlands`), coordinates (decimal, degrees-minutes-seconds, N S E W or O), UTM, MGRS, a plus code, a map link or `EPSG:code x y`; the plug-in says which country it is, which map zone fits, and which elevation, LiDAR, building and image data is published there (126 providers in 47 countries plus world-wide sources), finds the tiles of your area and downloads them. Names go to the internet only if you switch online place search on; tiles only if you switch Online data on (both off by default). Downloads are https only, spaced out, resumable, checked against the published SHA-256, and each file keeps its provider, credit and licence beside it.
- **No country defaults.** There is no default coordinate system, height system, credit or licence any more: without one, the plug-in stops with error E201 instead of assuming Lambert-93. The credit in reports and exports comes from the provenance of the data (the record beside a downloaded file, the credit you name, or recognised IGN tiles) and says "not recorded" when there is none. Audit warnings, report texts, datum notes, settings tips and the first-run text no longer name one country; a coordinate system other than France's is an information line, not a warning (`W380` is replaced by `I1120`). Geographic rasters (such as Copernicus tiles in degrees) are re-gridded into the place's own UTM zone, with the Norway and Svalbard exceptions and the polar grid.
- **Settings.** Eight new settings under `Place` (position, text, area side, coordinate system, and the chosen LiDAR, elevation, buildings and imagery source).
- **Install.** `terra package build|check|install|uninstall` makes and checks the `.yak` and `.rhi` packages (reproducible byte for byte, checksummed) and installs without Yak into Rhino 8's packages folder.
- **Fixed.** The audit crashed for any tile without a sidecar file (a decompiler artefact in the capture-date check).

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
