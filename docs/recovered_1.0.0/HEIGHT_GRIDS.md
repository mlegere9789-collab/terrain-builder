# Height handling and the IGN conversion grids (G-03, R-01 closed)

## What is converted

LiDAR HD models are delivered in **IGN69 normal altitudes** (NGF-IGN69, EPSG:5720). By default the plug-in uses them as supplied. Two optional conversions exist (`Job.Height`, `HeightOptions`):

| `HeightMode` | Source files hold | Model Z holds | Formula |
|---|---|---|---|
| `Ign69AsSupplied` (default) | IGN69 altitudes | IGN69 altitudes | none |
| `EllipsoidalToIgn69` | ellipsoidal heights h (RGF93 v2b / GRS 80) | IGN69 altitudes H | H = h - zeta |
| `Ign69ToEllipsoidal` | IGN69 altitudes | ellipsoidal heights | h = H + zeta |

`HeightOptions.Offset` (metres, any mode, default 0) is a constant added last and applied through `ModelTransform.ZOffset`; a custom origin Z (`OriginChoice`) enters ZOffset as `-Z`. The grid conversion itself is **not** a constant: `ConvertedElevationSource` converts every node (zeta changes by about 1 cm per 100 m near the E-1027 site), so the verifier and the exports compare against the converted source exactly (Verification guarantees are unchanged). Provenance (`*.provenance.json`, `georeferencing` block) records the system, the model name and description, the grid SHA-256, the constant offset and the datum notes in English and French.

Corsican tiles (IGN78, EPSG:5721) use RAC23. Nodes outside a grid become nodata and are counted; asking for a height system without a grid is refused with message E342 instead of being guessed.

## The grids

| File | Content | SHA-256 | Size |
|---|---|---|---|
| `Data/fr_ign_RAF20.tif` | RGF93 v2b (EPSG:9781) to NGF-IGN69 height (EPSG:5720), IGN "RAF20" 2021 v2b, converted from `RAF20.tac` (2022-06-09) | `dc0cc2a38f0ea1029fe72cca3b5b7ed6dfe7e1db2a8d8482b7326ce3d6f25605` | 343 kB |
| `Data/fr_ign_RAC23.tif` | RGF93 v2b to NGF-IGN78 height, Corsica (EPSG:5721), "RAC23" | `075c061558c091f0e188256d62523e95b00deb90e2436550581f041b60811bab` | 9 kB |

Both are embedded in `Terra.Geodesy.dll` (so nothing has to be deployed) and can be overridden by a file in `$TERRA_GRID_DIR`, `<app>/Data`, `<app>` or `./Data` (`fr_ign_NAME.tif`, `NAME.tif`, `NAME.gtx`, `NAME.mnt`, `NAME.txt`). Licence: IGN France, **Licence Ouverte / Open Licence Etalab 2.0** (redistribution and reuse allowed with attribution); the attribution is in `THIRD-PARTY-NOTICES.md` and in the grid's own TIFF copyright tag, which the provenance copies. The grid is a 0.0333 x 0.025 degree (2' x 1.5') grid covering lon -5.5..8.5, lat 42..51.5; mainland zeta runs from about 42 m to 56 m.

**Acquisition** (done in this repository, repeatable): `tools/CrsRef/fetch_ign_grids.sh` tries the PROJ CDN (`cdn.proj.org/fr_ign_RAF20.tif`) and falls back to the PROJ-data git repository (`OSGeo/PROJ-data`, folder `fr_ign`), then verifies the checksums above. The original IGN downloads are on https://geodesie.ign.fr/index.php?page=grilles.

## Readers and interpolation

`HeightGrid` reads
* **GeoTIFF** (own reader, `GridTiff`): tiled or striped, none/deflate, predictor 1/2/3, int/float samples, multi-band, PixelIsPoint/PixelIsArea;
* **GTX** (NOAA/VDatum binary, big-endian, nodata -88.8888);
* **IGN text grid** (`HeightGrid.ParseIgnText`): header `lonMin lonMax latMin latMax dLon dLat`, then records `value`, `value code`, `lon lat value` or `lon lat value code` (decimal comma accepted; 9999 / 999.999 = nodata). Records with coordinates may come in any order. *This layout is implemented from the description of IGN's `.mnt` / `.tac` files and exercised on synthetic files only; the IGN originals were not available in this build environment, which is why the shipped grid is the GeoTIFF conversion of the same data.*

Interpolation is **bilinear** between the four surrounding nodes, the method IGN documents for the RAF grids and the one PROJ applies; bicubic (Keys cubic convolution, exact at nodes) is offered as `HeightOptions.Bicubic` and is off by default. Points on the grid edge belong to the grid; points outside it, or in a cell with a nodata corner, are not answered.

## Verification (closes R-01)

* Reader and interpolation against **PROJ's `vgridshift` on the same file**: 5 000 random points over France, largest difference 1.1e-13 m (`pyproj`, `+proj=vgridshift +grids=fr_ign_RAF20.tif +multiplier=-1`); the unit tests keep 200 of these points in `Data/crs_fixture.json.gz`.
* Node values decoded independently with `tifffile` (Python), asserted in `HeightGridTests`.
* Sign and magnitude: Paris (2.35 E, 48.85 N): zeta = 43.7955 m, so h = 100 m is H = 56.2045 m. E-1027 (7.463186 E, 43.759875 N): zeta = 49.0450 m.
* IGN's published reference points for RAF20 were not available offline. PROJ's own conversion through the EPSG pipeline `EPSG:4965 -> EPSG:2154+5720` differs from the direct grid lookup by 7.5 mm at Paris because EPSG inserts the RGF93 v1 to v2b realisation change; this engine treats RGF93 v1 / v2 / v2b as equal (they differ by millimetres) and uses the grid directly.
* IGN warns that a grid that does not match the height-system or GNSS-frame version can shift altitudes by about 10 cm [S17]; RAF20 is the grid for RGF93 v2b / ETRS89 heights and IGN69 altitudes, which is what is used here.

## API

```csharp
var t = CrsTransformer.Create("EPSG:4979", "EPSG:2154+5720");       // lon/lat/h -> Lambert-93 + IGN69 altitude
var (x, y, H) = t.Transform(2.35, 48.85, 100.0);
double H2 = VerticalDatum.Convert("EPSG:4979", "EPSG:5720", 2.35, 48.85, 100.0);
HeightModels.Register(HeightGrid.FromFile("my_geoid.gtx", "EPSG:5703"));   // other vertical systems
var applied = HeightHandling.Apply(job.Height, source);                    // what the pipeline does
```

CLI: `terra height <lon> <lat> <z> [--to-ellipsoidal] [--grid file]`, `terra crs transform EPSG:4979 EPSG:2154+5720 2.35 48.85 100`.
