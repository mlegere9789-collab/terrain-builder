# Test data provenance

| File | Source | Licence | Retrieved | SHA-256 |
|---|---|---|---|---|
| `autzen_trim.las` | PDAL project test data, `test/data/las/autzen_trim.las` (https://github.com/PDAL/PDAL, raw.githubusercontent.com/PDAL/PDAL/master/test/data/las/autzen_trim.las): a 110,000-point trim of the Autzen Stadium survey (Eugene, Oregon, USA), LAS 1.2, ground classified (class 2), the rest unclassified, coordinates in international feet of the Oregon Lambert (NAD83 HARN) system, WKT in the file | BSD 3-clause (PDAL), data of the Oregon Lidar Consortium published for testing | 2026-12-20 | `3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75` |

Used by `CityRealDataTests` (feet, WKT without an EPSG code of its own, ground-only classification, density about 1.8 points per square metre). Credit: see `docs/THIRD-PARTY-NOTICES.md` (City section).

## JPEG 2000 test files (`tests/data/jp2`, fix round AA)

| Files | Source | Licence | Made |
|---|---|---|---|
| `codec/*.j2k`, `codec/*.jp2`, `codec/expected.bin.gz`, `codec/manifest.json`, `perf/tile256.j2k` | Invented smooth surfaces with noise (numpy, fixed seeds) coded by OpenJPEG 2.5.4 with every option of the standard (`tools/jp2fixtures/make_fixtures.py`); the expected samples are what OpenJPEG decodes from them | the files are ours (CC0); OpenJPEG is BSD 2-clause and is not shipped or linked | 2026-12-22 |
| `formats/*`, `massgis_like/Lidar_Elevation_2013to2021.jp2`, `massgis_like/expected_*` | Invented heights, coded by OpenJPEG, with the boxes and side files written by `tools/jp2fixtures/make_geo_fixtures.py` (GeoJP2, GMLJP2, world file, .prj, GDAL .aux.xml, a palette, classes). The raster of `massgis_like` is invented (1,400 x 900 cells of whole metres, no-data 1099); it carries the real side files below | ours (CC0) | 2026-12-22 |
| `massgis_like/Lidar_Elevation_2013to2021.jp2.aux.xml`, `.jp2.xml`, `.jp2.vat.dbf`, `.jp2.vat.dbf.xml`, `.jp2.vat.CPG`, `Elevation from Lidar (2013-2021).lyr`, `.lyrx` | The side files of the MassGIS (Massachusetts, USA) delivery "Lidar Elevation, 2013-2021" (half-metre cells, 592,010 x 369,697, 16-bit whole metres, no-data 1099), as the owner received them and gave them for testing; metadata, a table of values and display styles only: the 3 GB raster itself is not here | published by MassGIS with its open data; used here as test input of a reader | 2026-12-22 |

SHA-256 of the real side files:

| File | SHA-256 |
|---|---|
| `Lidar_Elevation_2013to2021.jp2.aux.xml` | `03a4462aa19ae3be4f3ad6812b3b9d21c279e7cee11df0cabb8fb435f8074e11` |
| `Lidar_Elevation_2013to2021.jp2.xml` | `f91777c591b7013f78d847c2d63224f5bd1c64dfa61dd6bbface9ef2a1f65b73` |
| `Lidar_Elevation_2013to2021.jp2.vat.dbf` | `18b6aa58c6ca424b95350beb2161b73afcda53a2ebfb688ceb687ee450d886d3` |
| `Lidar_Elevation_2013to2021.jp2.vat.dbf.xml` | `101be7d757948e8edc1eebbe5715e945ba3cb0282b6b353c5e07e065937ba174` |
| `Lidar_Elevation_2013to2021.jp2.vat.CPG` | `3ad3031f5503a4404af825262ee8232cc04d4ea6683d42c5dd0a2f2a27ac9824` |
| `Elevation from Lidar (2013-2021).lyr` | `97493d0c2feda95e4bb7747207449c7896ec6a2f68fae433b0d6ba6c143ef3b9` |
| `Elevation from Lidar (2013-2021).lyrx` | `e80dbc010a564f3a5f4ad87b96aff49ec8d1d21ea7dc760b219b24278bb21ffc` |
