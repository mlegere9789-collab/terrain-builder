# tools/CrsRef

Reproducible generators for the coordinate-system data of Terra.Geodesy. They read PROJ's `proj.db` through pyproj (`pip install pyproj numpy`); nothing here is shipped with the plug-in.

| Script | Writes | Notes |
|---|---|---|
| `gen_registry.py [out.json.gz]` | `src/Terra.Geodesy/epsg_registry.json.gz` | projected, geographic, vertical and compound CRS and the datum shifts to WGS 84 per datum and per area of use; deterministic for a PROJ version (9.8.1 recorded in the file). See `docs/CRS_DATUMS.md`. |
| `validate_datum.py [--emit file.json]` | `tests/Terra.Tests.Unit/Geodesy/Data/datum_reference_proj.json` | compares the shift Terra selects with PROJ's own result at 2 893 points worldwide; the emitted file (PROJ output, labelled as such) is what `DatumAreaOfUseTests` replays. Exit code 1 when a selected operation differs from PROJ's. |
| `sweep_vs_proj.py run <workdir> [--old cmp.json] [--emit file.json.gz] [--reuse]` | `tests/Terra.Tests.Unit/Geodesy/Data/crs_sweep_reference.json.gz` | the sweep of every EPSG projected, geographic and compound CRS (two random points inside the area of use of each; 6 585 CRS) through `SweepProbe` (Terra, WGS 84 to the CRS and back) and through PROJ; prints the counts at 5 cm, 1 m, 5 m, 50 m, 100 m, 500 m, the CRS whose stated accuracy is below the difference, the open round trips and, with `--old` (the same sweep on an older tree), the CRS that matched PROJ before and do not now. `CrsSweepTests` replays the emitted file. |
| `gen_unsupported.py [out.md]` | `docs/CRS_NOT_IMPLEMENTED.md` | the valid EPSG CRS whose projection method Terra has not implemented, from the registry's `unsupported` table. |
| `gen_west_lcc_reference.py` | `tests/Terra.Tests.Unit/Geodesy/Data/west_lcc_reference_proj.json` | PROJ's numbers for the 15 west-orientated Lambert conic CRS, which PROJ cannot transform to (the conic on the CRS's own ellipsoid, Westing = FE - E'). |
| `gen_height_grids.py [out.md]` | `docs/HEIGHT_GRIDS.md` | which geoid grid each vertical CRS needs, from the same database. |

Regenerate and check:

```
python3 tools/CrsRef/gen_registry.py
python3 tools/CrsRef/validate_datum.py --emit tests/Terra.Tests.Unit/Geodesy/Data/datum_reference_proj.json
python3 tools/CrsRef/gen_height_grids.py
```
