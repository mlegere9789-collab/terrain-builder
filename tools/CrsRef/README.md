# tools/CrsRef

Reproducible generators for the coordinate-system data of Terra.Geodesy. They read PROJ's `proj.db` through pyproj (`pip install pyproj numpy`); nothing here is shipped with the plug-in.

| Script | Writes | Notes |
|---|---|---|
| `gen_registry.py [out.json.gz]` | `src/Terra.Geodesy/epsg_registry.json.gz` | projected, geographic, vertical and compound CRS and the datum shifts to WGS 84 per datum and per area of use; deterministic for a PROJ version (9.8.1 recorded in the file). See `docs/CRS_DATUMS.md`. |
| `validate_datum.py [--emit file.json]` | `tests/Terra.Tests.Unit/Geodesy/Data/datum_reference_proj.json` | compares the shift Terra selects with PROJ's own result at 2 893 points worldwide; the emitted file (PROJ output, labelled as such) is what `DatumAreaOfUseTests` replays. Exit code 1 when a selected operation differs from PROJ's. |
| `gen_height_grids.py [out.md]` | `docs/HEIGHT_GRIDS.md` | which geoid grid each vertical CRS needs, from the same database. |

Regenerate and check:

```
python3 tools/CrsRef/gen_registry.py
python3 tools/CrsRef/validate_datum.py --emit tests/Terra.Tests.Unit/Geodesy/Data/datum_reference_proj.json
python3 tools/CrsRef/gen_height_grids.py
```
