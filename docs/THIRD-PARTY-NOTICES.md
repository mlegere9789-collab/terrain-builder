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
| Terra.Plants (plants and gardens) | 1.0.1 | none | no third-party data, mesh, texture or code; the plant, companion and settings tables are authored; the calendar file follows the iCalendar format (RFC 5545), a published specification |
