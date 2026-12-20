# Audit of your zip: `export.zip` (from the Google Drive link)

Audited 2026-11-07 with the plug-in's own tools **and** with independent Python code (tifffile, numpy; no shared code).

## The package
- File: `export.zip`, 224,029,089 bytes (matches the size Drive reports), SHA-256 `a865b4c782630792fb59c92a27d32c27f70a2a697348452008445b345f792918`.
- 42 entries: 14 folders and 28 files; stored without compression (method 0); every entry's CRC-32 verified (Python `testzip`: all OK); no unsafe paths; no nested archives.
- Layout: one folder per tile, named like the tile; each holds one extension-less data file (16,000,513 bytes = 2000 x 2000 float32 + a 513-byte header) and one `<name>.json` sidecar (865 to 927 bytes).
- Tiles: columns 1057 to 1061 by rows 6306 to 6308, **tile 1061_6306 absent** (14 of 15 positions), as the plan states.

## What the real files contain (and what the plug-in got wrong until this audit)
1. **Projected CRS is "user defined" (GeoKey 3072 = 32767).** The CRS is carried by the GeoTIFF citation `EPSG:2154` and by the full Lambert conformal conic parameters (parallels 44 and 49, origin 46.5 N 3 E, false easting 700,000, false northing 6,600,000). The first version of the plug-in read only the numeric key and **blocked every tile** (A-02). Fixed: the CRS is now taken from the key, else the citation (cross-checked against the parameters; a contradiction is a BLOCK), else the parameters when they are exactly Lambert-93.
2. **The sidecar has no bbox array.** The tile's bounding box is inside a WMS `url` (`BBOX=1058999.75,6305000.25,1059999.75,6306000.25`, the pixel-edge extent) and the acquisition metadata is a **JSON document stored inside a string** (`metadata`). The first parser skipped all of it, so the three-way placement check (A-05) was silently not using the sidecar, and the capture census saw no dates. Fixed and covered by tests built from the real sidecar text.
3. No vertical CRS key in the files: the vertical system (IGN69) comes from the file name token and the sidecar (`systeme_altimetrique`), as the plan assumed. No conversion is performed.
4. One strip per file (`RowsPerStrip` = 2000), uncompressed, `PixelIsArea`, `GDAL_NODATA` = -9999, first node centre at (X*1000, Y*1000) exactly as the plan states.

## Audit result (plug-in, after the fixes)
```
A-00   PASS   Archive export.zip: 28 files in 14 folders, 224.0 MB compressed, 224.0 MB expanded; unsafe entries 0, corrupt entries 0, nested archives 0; SHA-256 a865b4c782630792...
A-00   INFO   Package contents: elevation grids 14, photos 0, JSON sidecars 14, world files 0, point clouds 0, unrecognised 0
A-00   PASS   Layout: 14 folders hold elevation data; 14 follow the usual IGN layout (exactly one data file and one JSON sidecar per folder)
A-01   PASS   File integrity: 14 files: headers valid, strip/tile tables inside file length, dimensions plausible
A-02   PASS   Embedded CRS present and recognized: EPSG:2154 on all 14 tiles; basis: GeoTIFF citation 'EPSG:2154' (the numeric projected-CS key is user-defined, 32767); confirmed by the stored Lambert-93 projection parameters
A-03   PASS   Vertical datum identified: EPSG:5720 on all tiles (no conversion applied; conversion to ellipsoidal heights is not implemented, open item R-01)
A-04   PASS   Grid step equal across tiles: 0.500 m on all tiles
A-05   PASS   Placement agreement: embedded tags vs file name vs sidecar bounding box agree within 0.000000 m (limit 0.0010 m)
A-06   PASS   Raster type: PixelIsArea handled explicitly
A-07   PASS   Grid alignment: all tiles on integer steps of one grid (max residual 0.0E+000 steps)
A-08   WARN   Missing tile 1061_6306: 14 of 15 grid positions present
A-09   PASS   Overlap or duplicate nodes: no tile shares a node position
A-10   PASS   Seam continuity: seam spacing = grid step exactly; mean |dz| across seams vs interior: E-W 0.1485 vs 0.1466 m, N-S 0.1513 vs 0.1486 m (20 seams)
A-11   WARN   Nodata census: LHD_FXX_1061_6307_MNT_O_0M50_LAMB93_IGN69: 136,525 nodes (3.41%), bounding box cols 1754-1999, rows 880-1999
A-12   PASS   Value sanity: min -1.25 m, max 800.04 m, mean 197.53 m; no NaN or infinity
A-13   WARN   Spike and pit detection: 3 isolated nodes differ from all 8 neighbours by more than 2.0 m (reported, never removed)
A-14   INFO   Water-surface check: 238000 m2 of flat ground near 0 m: probable water or sea (not changed)
A-15   INFO   Capture-date census: acquired 2021-05-13 to 2021-08-10; mission 21LHD8SP; edition 2025-06-20; 508,148,130 points in the sidecars; sensors RIEGL VQ-780 II-S:H2223888, RIEGL VQ-780 II-S:H2225035, RIEGL VQ-780 II-S:H2227189
A-16   INFO   Licence and attribution: IGN origin: credit "IGN - Programme LiDAR HD" (Licence Ouverte / Etalab 2.0) will be written into every report and export
A-17   INFO   Memory and face estimates: choose an area and surface settings to see estimates
A-18   INFO   Rhino environment: not running inside Rhino
A-19   INFO   Document tolerance check: not running inside Rhino
A-20   INFO   Extent versus origin: not running inside Rhino
A-21   PASS   Zone and territory: zone FXX
A-06b  PASS   Product type: MNT (bare earth) or unnamed
A-22   INFO   Point-cloud class census: no point-cloud input (LAZ/COPC reading is not implemented in this build)
A-23   PASS   Hash stability: 14 files re-hashed (SHA-256), unchanged
A-24   INFO   Audit report export: HTML audit sheet available (PDF is not implemented in this build)
```
Warnings are real facts about the data, not defects: the missing tile (W301), the 136,525 nodata nodes (W302), 3 isolated spikes, probable sea (238,000 m2 flat near 0 m).

## Independent cross-check
```
nodata nodes inside present tiles: 136,525; cells lost to nodata: 5,119
checked: 14 tiles, 20 seams, mosaic 10000 x 6000, valid nodes 55,863,475, triangles 111,694,952
ZERO DIFFERENCES between the .NET core and the independent Python reference
```

## The plan's measured claims against these files
```
per-tile and sidecar facts checked: 196 agree, 0 differ
E-W interior (one step inside the tile, seam rows): 0.1466 m; N-S interior: 0.1486 m   (the plan quotes 0.1475 and 0.1537 for its own interior reference sample)
  MISMATCH E-1027 ground height (m): plan 12.3 vs data 12.4
E-1027 (1059291.96, 6305807.22): node col 583.92 row 385.57, bilinear height 12.364 m
TOTAL: 216 claims agree with the real data, 1 differ
```
- The single difference: the plan says E-1027 is "about 12.3 m" above sea level; bilinear interpolation of your tile at the site coordinates gives 12.36 m.
- My earlier doubt about the plan's triangle count (111,694,952) was wrong: it is exactly what the data gives.

## The model
`docs/preview_E1027_real_data.png` is the plug-in's solid for the plan's 100 x 100 m E-1027 area built from this zip: 40,401 vertices, 82,398 faces (Clean walls Off, the plan's 5.7 solid; the default Clean walls On gives 80,806 faces and the same volume), Euler characteristic 2, volume 199,151.53137 m3 by two independent methods, all ten accuracy guarantees verified, and re-imported without difference from PLY, OBJ, DXF, binary and ASCII STL, GeoTIFF and GeoJSON.
