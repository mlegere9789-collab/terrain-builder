# Third-party notices

| Component | Version | Licence | Use |
|---|---|---|---|
| IANA Time Zone Database (https://www.iana.org/time-zones), packaged by the Python `tzdata` project | 2026f / tzdata 2026.6 | public domain (database); Apache-2.0 (the PyPI packaging) | compiled zone rules and the table of representative places are embedded in `Terra.Sun` (`Terra.Sun.tzdata.bin`) |
| NREL Solar Position Algorithm: Reda, I. and Andreas, A., "Solar position algorithm for solar radiation applications", Solar Energy 76 (2004) 577-589, NREL/TP-560-34302; periodic terms read from pvlib-python 0.16.2 (BSD-3-Clause, Copyright (c) 2013-2024 pvlib python Development Team) | 2003 / 2007 corrigendum | NREL report (free to use with attribution); BSD-3-Clause for pvlib | the periodic terms are compiled into `Terra.Sun` (`SpaTables.cs`); the implementation is original C# |
| Delta T polynomial expressions, Fred Espenak and Jean Meeus (NASA Eclipse Web Site) | 2006 | public | `DeltaT.cs` |
| Kim, Kim, Kim, Kim, Kim, "Design of advanced color temperature control system for HDTV applications", J. Korean Phys. Soc. 41 (2002) | 2002 | published formula | Planckian locus approximation in `LightModel.cs` |
| Kasten and Young (1989) air mass; Meinel and Meinel (1976) clear-sky direct irradiance | 1989 / 1976 | published formulae | `LightModel.cs` |
| pvlib-python (fixtures only) | 0.16.2 | BSD-3-Clause | reference values in tests; not shipped |
| PDAL test data `autzen_trim.las` (https://github.com/PDAL/PDAL), a trim of the Autzen Stadium LiDAR survey | retrieved 2026-12-20 | BSD-3-Clause (PDAL project) | test fixture of `Terra.City` (real data, feet, WKT); not shipped in the package |
| ezdxf, trimesh, IfcOpenShell, cjio (Python) | 1.4.5 / 5.2.5 / 0.9.0 / 0.9 | MIT / MIT / LGPL-3.0 / MIT | used once by `scripts/validate_city_exports.py` to open the city exports with independent readers; not shipped, not linked |
| WHO Child Growth Standards (2006) and WHO Growth Reference 5-19 years (2007); CDC 2000 growth charts (United States, public domain) | 2006 / 2007 / 2000 | published statistics (no data file is redistributed) | the shape of the rounded height and body-mass-index medians in `Anthropometry.cs` (Terra.Figures); the numbers in the source are authored, rounded and described as an engineering approximation, not clinical data |
| Dempster (1955) and Winter (2009) segment mass fractions; Drillis and Contini (1966) body segment length ratios | 1955 / 1966 / 2009 | published tables | proportions of the figure skeleton and the centre-of-mass check in the tests |
| Open-Meteo.com weather, historical weather and elevation services (https://open-meteo.com) | online, at run time | CC BY 4.0 (data); free API for non-commercial use | forecast, ERA5-based history and 90 m elevation in the site report (`Terra.Env`); credit printed in every report that used them; ERA5: contains modified Copernicus Climate Change Service information; elevation: Copernicus DEM GLO-90 |
| ISRIC SoilGrids 2.0 (https://www.isric.org/explore/soilgrids), Poggio et al. 2021 | online, at run time | CC BY 4.0 | soil figures of the site report (`Terra.Env`); credit printed in the report |
| USGS earthquake catalogue (ComCat, FDSN event service) | online, at run time | public domain (U.S. Government work) | earthquake history in the site report (`Terra.Env`); credit printed in the report |
| OpenStreetMap Nominatim place search | online, at run time | ODbL 1.0 | place names not in the built-in list (through the place module); credit printed in the report |
| USDA plant hardiness zones (10 degrees Fahrenheit bands, 5 degree halves), USDA soil texture triangle and soil reaction classes, NRCS hydrologic soil group by texture | published classes | public (U.S. Government work) | class boundaries in `Terra.Env` (`EnvClimate.cs`, `EnvSoil.cs`) |
| Peel, Finlayson and McMahon (2007), Koppen-Geiger classification | 2007 | published method | climate zone, through `Terra.Flora` |
