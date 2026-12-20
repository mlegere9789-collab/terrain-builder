# Test data provenance

| File | Source | Licence | Retrieved | SHA-256 |
|---|---|---|---|---|
| `autzen_trim.las` | PDAL project test data, `test/data/las/autzen_trim.las` (https://github.com/PDAL/PDAL, raw.githubusercontent.com/PDAL/PDAL/master/test/data/las/autzen_trim.las): a 110,000-point trim of the Autzen Stadium survey (Eugene, Oregon, USA), LAS 1.2, ground classified (class 2), the rest unclassified, coordinates in international feet of the Oregon Lambert (NAD83 HARN) system, WKT in the file | BSD 3-clause (PDAL), data of the Oregon Lidar Consortium published for testing | 2026-12-20 | `3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75` |

Used by `CityRealDataTests` (feet, WKT without an EPSG code of its own, ground-only classification, density about 1.8 points per square metre). Credit: see `docs/THIRD-PARTY-NOTICES.md` (City section).
