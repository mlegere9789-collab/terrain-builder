# Third-party data and algorithms of the any-place module (A1) and the installer (M1.0.1)

Terra.AnyPlace and Terra.Install have **no NuGet package** of their own. What they bundle or implement, and the data they can fetch on request, is credited here. **Everything in this file is merged into `docs/THIRD-PARTY-NOTICES.md` (the one notices file of the package, parts A and B); this file is kept as the detailed list for this module.** `docs/PROVENANCE.md` carries the hashes.

## Bundled

| What | Origin | Licence |
|---|---|---|
| `country_outlines.json.gz` (country outlines used to find the country of a point) | **Natural Earth**, 1:50m Admin 0 - Countries, https://www.naturalearthdata.com/ (via https://github.com/nvkelso/natural-earth-vector), simplified and quantised to 0.01 degree by `tools/anyplace/make_country_outlines.py` | Public domain (Natural Earth terms of use: no permission needed, credit appreciated). *Made with Natural Earth.* |
| `providers.json` (the list of data providers: addresses, coverage rectangles, licences, credit lines) | Compiled for this plug-in from each provider's own public documentation | Facts about public services; not copyrightable. Every record carries the provider's own licence name, licence address and credit line; the `checked` field says whether the address was called. |
| `countries.txt` (ISO 3166-1 names, English and French) | Compiled from ISO 3166-1 codes and the countries' common names | Facts; not copyrightable |
| `gazetteer.txt` (about 5,200 places, centre of town to about 1 km) | About 360 hand-made rows (cities and landmarks, public geographic knowledge) and about 4,900 rows of **GeoNames** cities15000 (https://www.geonames.org: name, position, population, region), read from the PyPI wheel `geonamescache` 3.0.2 (SHA-256 `b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4`; the wheel's code is MIT, Copyright (C) 2021 Ramiro Gomez), selected and written by `tools/gazetteer/build_gazetteer.py`: the larger towns of the US, Canada, Australia, the UK, Ireland and New Zealand, the larger cities of the rest of the world and every national capital. Changes: selection, rounding of the coordinates, population in thousands, region codes. | GeoNames data: **Creative Commons Attribution 4.0** (https://creativecommons.org/licenses/by/4.0/), credit "GeoNames, https://www.geonames.org"; the hand-made rows are facts, not copyrightable |
| `regions.txt` (the states, provinces and nations the place box understands) | Compiled from ISO 3166-2 codes and the common names and short forms | Facts; not copyrightable |

## Implemented from a public specification

| What | Specification | Licence |
|---|---|---|
| Plus codes (`PlusCode.cs`) | **Open Location Code** specification, https://github.com/google/open-location-code | Apache License 2.0 (the algorithm is re-implemented here, no code copied; the official test values are used in the tests) |
| MGRS (`Mgrs.cs`) and UTM zones with the Norway and Svalbard exceptions (`UtmZones.cs`) | NGA / NATO grid reference system, the UTM zone rules | Public specifications |
| Ordnance Survey grid references (`OsGrid.cs`) | The published National Grid lettering | Public specification |
| Slippy-map tile numbering (`GridSelectors.cs`) | OpenStreetMap tile scheme | Public specification |
| Yak package layout and manifest (`Terra.Install`) | McNeel's Yak documentation (https://developer.rhino3d.com/guides/yak/) | Written from the documentation; no McNeel code |

## Data the plug-in can fetch on request (never bundled, never fetched unless Online data is on)

Each source keeps its own licence and credit; the plug-in writes the credit of the data you actually fetched into the file's `.provenance.json` and into your reports. Sources named in `providers.json` include:

- **Copernicus DEM** (GLO-30, GLO-90): "Contains modified Copernicus DEM data (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA; all rights reserved."
- **swisstopo** (swissALTI3D, swissSURFACE3D, swissBUILDINGS3D, SWISSIMAGE): open government data, "Source: Federal Office of Topography swisstopo".
- **Geobasis NRW** (DGM1, DOM1, laser scan point clouds, LoD2): Datenlizenz Deutschland - Zero 2.0.
- **PDOK / Rijkswaterstaat** (AHN terrain and surface models): CC0 1.0.
- **Scottish Government** remote sensing data (Scottish Public Sector LiDAR Dataset) and other UK sources under the Open Government Licence v3.0.
- **USGS** 3D Elevation Program (point clouds on AWS Open Data, 1 m and 1/3 arc-second models, National Map products): US Government work, public domain.
- **Natural Resources Canada** (HRDEM, CDEM): Open Government Licence - Canada.
- **LINZ** New Zealand elevation, imagery and building outlines: CC BY 4.0, "Sourced from LINZ".
- **OpenStreetMap** (Overpass buildings, Nominatim place search): data (c) OpenStreetMap contributors, ODbL 1.0; the place search shows "Geocoding by Nominatim, data (c) OpenStreetMap contributors, ODbL 1.0".
- **Microsoft** and **Google** building footprints, **Overture Maps**, **Sentinel-2** (Copernicus Sentinel data), **AWS Terrain Tiles / SRTM** (NASA): as named in their records.

The test fixtures `tests/Terra.Tests.Unit/AnyPlace/Fixtures/` are short recorded answers of public services (swisstopo STAC, Natural Resources Canada STAC, the USGS National Map API, the NRW open-data directory, the Scottish bucket listing, the LINZ catalogue, the USGS 3DEP project outlines), kept only to test the parsers; they are used under the licences above.
