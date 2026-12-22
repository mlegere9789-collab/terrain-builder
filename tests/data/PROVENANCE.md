# Test data provenance

| File | Source | Licence | Retrieved | SHA-256 |
|---|---|---|---|---|
| `autzen_trim.las` | PDAL project test data, `test/data/las/autzen_trim.las` (https://github.com/PDAL/PDAL, raw.githubusercontent.com/PDAL/PDAL/master/test/data/las/autzen_trim.las): a 110,000-point trim of the Autzen Stadium survey (Eugene, Oregon, USA), LAS 1.2, ground classified (class 2), the rest unclassified, coordinates in international feet of the Oregon Lambert (NAD83 HARN) system, WKT in the file | BSD 3-clause (PDAL), data of the Oregon Lidar Consortium published for testing | 2026-12-20 | `3d351885f3aa03d5ac92358037ba0b850ea4f56f644ffcc56d57cd5d830aaf75` |

| `e1027/E-1027_MNT_300m.tif` | A 300 m x 300 m crop (601 x 601 nodes of 0.5 m) of the IGN LiDAR HD terrain-model tile LHD_FXX_1059_6306 of a villa on a coast (Roquebrune-Cap-Martin, France); the values are unchanged, only the extent was cut; credit and licence in `e1027/ATTRIBUTION.txt` | Licence Ouverte / Open Licence Etalab 2.0 (credit "IGN - Programme LiDAR HD") | 2026-12-20 | `3ef0c204254a611fd5af091706bad9b2ead73df4df6c6a477faabeadcf410007` |

The E-1027 tile is TEST DATA ONLY: the golden tests, the differential suite against the 1.0.0 binaries and the command-line tests read it as a real measured terrain. It is not embedded in the plug-in, not copied into any package and not mentioned in any guide.

Used by `CityRealDataTests` (feet, WKT without an EPSG code of its own, ground-only classification, density about 1.8 points per square metre). Credit: see `docs/THIRD-PARTY-NOTICES.md` (City section).
