# Fix round AB: every state, district and territory of the United States, and the federal programs

Owner request: "if MassGIS is not on the provider list, fix that, and for every state and federal GIS". The owner works on a site in Rutland, Massachusetts and could not find the state's LiDAR / elevation data through *Find data for my place*. Before this round the registry had 128 providers in 47 countries and, for the United States, only 3DEP (EPT point clouds, 1 m and 1/3 arc-second models), NOAA Digital Coast, the Washington, Oregon and North Carolina portals, NAIP and the Microsoft building footprints.

## What was done (rows FFIXAB-01 to FFIXAB-10 of `docs/traceability_expansion.json`)

| Finding | Status | Where |
|---|---|---|
| The registry has no state data portal except three (WA, OR, NC) | FIXED | 56 records `us-<st>-gis` (50 states, DC, PR, VI, GU, AS, MP) and 15 `us-<st>-lidar` pages; MassGIS has four records (LiDAR Terrain Data page, data hub, aerial image index, state portal); FFIXAB-01 |
| A place inside a state did not list the state's providers first | FIXED | `Provider.Region` (ISO 3166-2, "US-MA") tested against the outline of the state (`region_outlines.json.gz`, Natural Earth 1:50m Admin 1, public domain), `ProviderRegistry.For` ranks: region of the place, country, a neighbouring region the area only touches, world; FFIXAB-02 |
| Rutland, Massachusetts: MassGIS, 3DEP, 1 m model, Digital Coast, National Map, NAIP, FEMA with plain labels | FIXED | `PlacePlan.Describe` (panel, `TerrainProviders`, `terra place`, `terra providers --near`) lists every provider one per line with `[Massachusetts, web page]` / `[automatic]`; FFIXAB-03 |
| No federal records beyond 3DEP / NOAA / NAIP | FIXED | 25 records (24 below and the Alaska IFSAR record counted with Alaska); FFIXAB-07 |
| Flood hazard, boundaries, soils ... have no home | FIXED | `Provider.Topics` and the block *More data for this place* (web pages only); the four kinds (LiDAR, elevation, buildings, images) are unchanged because a fifth kind would need a job field, a setting, a wizard row and a panel row for each; FFIXAB-06 |
| Coordinate systems a state uses | FIXED | `params.crsChoices` (state plane zones in metres and US feet, plus UTM where the tile names show it) offered by `NativeCrsChoices`, never imposed; FFIXAB-05 |
| No non-US place may get a state provider | TESTED | FFIXAB-04 |
| An ArcGIS REST tile index (the usual way states publish tile indexes) could not be read | FIXED | new index format `arcgis-features`; used by `us-ma-massgis-ortho` (read for real); FFIXAB-08 |

## Counts (generated from the registry; `docs/PROVIDER_AUTOMATION.md` has the exact tables)

* 226 providers in 52 countries and territories plus the world-wide sources (it was 128 in 47).
* United States states, district and territories: 56 regions, 77 records of their own.
* Federal and world-wide records added: 24 (listed below).

## State records

| Region | Portal (`us-<st>-gis`) | LiDAR / elevation page (`us-<st>-lidar`) | Other records |
|---|---|---|---|
| US-AK | https://gis.data.alaska.gov/ | https://elevation.alaska.gov/ | us-usgs-ak-ifsar5m |
| US-AL | https://data-algeohub.opendata.arcgis.com/ | - | - |
| US-AR | https://gis.arkansas.gov/ | - | - |
| US-AS | https://www.hawaii.edu/climate-data-portal/americansamoaportal/ | - | - |
| US-AZ | https://azgeo-open-data-agic.hub.arcgis.com/ | - | - |
| US-CA | https://gis.data.ca.gov/ | - | - |
| US-CO | https://geodata.colorado.gov/ | - | - |
| US-CT | https://geodata.ct.gov/ | https://cteco.uconn.edu/ | - |
| US-DC | https://opendata.dc.gov/ | - | - |
| US-DE | https://firstmap.delaware.gov/ | https://datamil.delaware.gov/ | - |
| US-FL | https://www.fgdl.org/ | - | - |
| US-GA | https://data-hub.gio.georgia.gov/ | - | - |
| US-GU | https://bsp.guam.gov/gis/ | - | - |
| US-HI | https://geoportal.hawaii.gov/ | - | - |
| US-IA | https://geodata.iowa.gov/ | - | - |
| US-ID | https://insideidaho.org/ | https://www.idaholidar.org/ | - |
| US-IL | https://clearinghouse.isgs.illinois.edu/ | - | - |
| US-IN | https://www.indianamap.org/ | - | - |
| US-KS | https://www.kansasgis.org/ | https://data.kansasgis.org/ | - |
| US-KY | https://kygeoportal.ky.gov/ | https://kyfromabove.ky.gov/ | - |
| US-LA | https://atlas.ga.lsu.edu/ | - | - |
| US-MA | https://www.mass.gov/info-details/massgis-data-layers | https://www.mass.gov/info-details/massgis-data-lidar-terrain-data | us-ma-massgis-hub, us-ma-massgis-ortho |
| US-MD | https://imap.maryland.gov/ | - | - |
| US-ME | https://www.maine.gov/geolib/ | - | - |
| US-MI | https://www.michigan.gov/dtmb/services/gis | https://www.michigan.gov/dtmb/services/maps | - |
| US-MN | https://gisdata.mn.gov/ | https://www.dnr.state.mn.us/lidar/ | - |
| US-MO | https://msdis.missouri.edu/ | - | - |
| US-MP | https://opd.gov.mp/geospatial-data.html | - | - |
| US-MS | https://maris.mississippi.edu/ | https://maris.mississippi.edu/HTML/DATA/Elevation.html | - |
| US-MT | https://msl.mt.gov/geoinfo/ | - | - |
| US-NC | https://www.nconemap.gov/ | https://sdd.nc.gov/ | - |
| US-ND | https://www.gis.nd.gov/ | - | - |
| US-NE | https://www.nebraskamap.gov/ | https://nitc.nebraska.gov/gis_council/workgroups/elevation/index.html | - |
| US-NH | https://www.granit.unh.edu/ | - | - |
| US-NJ | https://njogis-newjersey.opendata.arcgis.com/ | - | - |
| US-NM | https://rgis.unm.edu/ | - | - |
| US-NV | https://data-nbmg.opendata.arcgis.com/ | - | - |
| US-NY | https://gis.ny.gov/ | https://gis.ny.gov/elevation | - |
| US-OH | https://gis1.oit.ohio.gov/geodatadownload/ | - | - |
| US-OK | https://okmaps.onenet.net/ | - | - |
| US-OR | https://spatialdata.oregonexplorer.info/ | https://www.oregongeology.org/lidar/ | - |
| US-PA | https://www.pasda.psu.edu/ | - | - |
| US-PR | https://www.estadisticas.pr.gov/en-us/productos/mapa-interactivo-de-pr | - | - |
| US-RI | https://www.rigis.org/ | - | - |
| US-SC | https://www.dnr.sc.gov/gis.html | https://www.dnr.sc.gov/GIS/lidar.html | - |
| US-SD | https://www.sdgs.usd.edu/digitaldata/ | https://www.sdgs.usd.edu/digitaldata/lidar.aspx | - |
| US-TN | https://tnmap.tn.gov/ | - | - |
| US-TX | https://data.geographic.texas.gov/ | https://tnris.org/stratmap/elevation-lidar/ | - |
| US-UT | https://gis.utah.gov/ | - | - |
| US-VA | https://vgin.vdem.virginia.gov/ | - | - |
| US-VI | https://bit.vi.gov/ | - | - |
| US-VT | https://geodata.vermont.gov/ | - | - |
| US-WA | https://geo.wa.gov/ | https://lidarportal.dnr.wa.gov/ | - |
| US-WI | https://www.sco.wisc.edu/ | - | - |
| US-WV | https://wvgis.wvu.edu/ | - | - |
| US-WY | https://wygisc.uwyo.edu/ | - | - |

## Federal records added

* `us-blm-geoplatform`: Bureau of Land Management National GeoPlatform (public lands, surveys, minerals) (web page)
* `us-census-tiger`: U.S. Census Bureau TIGER/Line and cartographic boundary files (states, counties, places, roads) (web page)
* `us-epa-geospatial`: U.S. EPA geospatial data (facilities, water, air, environmental justice) (web page)
* `us-fema-msc`: FEMA Flood Map Service Center (flood maps by address) (web page)
* `us-fema-nfhl`: FEMA National Flood Hazard Layer (flood zones, flood insurance rate maps) (web page)
* `us-fema-openfema`: FEMA OpenFEMA (hazard, disaster and mitigation data sets) (web page)
* `us-fsa-aerial-photography`: USDA Farm Service Agency Aerial Photography (NAIP and historical aerial photographs) (web page)
* `us-hifld-open`: HIFLD Open (critical infrastructure: power, pipelines, hospitals, communications) (web page)
* `us-mrlc-nlcd`: National Land Cover Database (NLCD, Multi-Resolution Land Characteristics Consortium) (web page)
* `us-noaa-ngs-coastal-mapping`: NOAA National Geodetic Survey Coastal Mapping Program (shoreline, coastal aerial images and lidar) (web page)
* `us-noaa-ngs-emergency-response`: NOAA National Geodetic Survey Emergency Response Imagery (after storms) (web page)
* `us-nps-open-data`: National Park Service open data (park boundaries, trails, facilities) (web page)
* `us-nrcs-geospatial-gateway`: USDA NRCS Geospatial Data Gateway (soils, elevation, imagery, hydrography) (web page)
* `us-nrcs-soil-data-access`: USDA NRCS Soil Data Access and Web Soil Survey (soil maps and properties) (web page)
* `us-usace-ncmp-topobathy`: USACE National Coastal Mapping Program (JALBTCX topobathymetric lidar, via NOAA Digital Coast) (web page)
* `us-usfs-geodata-clearinghouse`: USDA Forest Service FSGeodata Clearinghouse (national forests, roads, vegetation) (web page)
* `us-usgs-3dhp`: USGS 3D Hydrography Program (rivers, lakes, watersheds) (web page)
* `us-usgs-lidar-explorer`: USGS LidarExplorer (3DEP lidar projects map) (web page)
* `us-usgs-tnm-downloads`: USGS The National Map downloader (LiDAR source data, elevation, imagery, hydrography, boundaries) (web page)
* `us-usgs-tnm-lpc`: USGS National Map: LiDAR point clouds (LPC, LAZ files by project and tile) (automatic)
* `us-usgs-tnm-opr-dem`: USGS National Map: elevation models at the resolution of the survey (OPR DEM, GeoTIFF tiles) (automatic)
* `us-usgs-topoview`: USGS topoView (historical topographic maps 1880 to today) (web page)
* `xx-nasa-earthdata-search`: NASA Earthdata Search (ICESat-2 and GEDI laser altimetry, SRTM, ASTER, world) (web page)
* `xx-usgs-earthexplorer`: USGS EarthExplorer (satellite and aerial imagery, elevation, world) (web page)

## How it was checked (and what could not be)

* The build machine's proxy refuses almost every host. Each address of the new records was asked once (`docs/PROVIDER_REACH_FIXAB.md`): **105 of 106 were refused**; those records keep an empty `checked` field, which every document prints as "never contacted (written from the owner's documentation)". The portal addresses were taken from my knowledge of the state offices and, for the offices I was unsure of (Alabama, Georgia, Nevada, Oklahoma, South Dakota, Mississippi, the five territories, Colorado, Arizona, Michigan, Nebraska, Ohio, South Carolina), confirmed against the search results of a web search (which are not a reach of the page).
* Reached through the proxy and used: `tnmaccess.nationalmap.gov` (The National Map products API: LiDAR point clouds, original resolution elevation, 1 m, Alaska IFSAR, answered for Rutland, Anchorage and Austin), `prd-tnm.s3.amazonaws.com`, `raw.githubusercontent.com` (the 3DEP project outlines: two projects cover Rutland), `s3-us-west-2.amazonaws.com` (`ept.json` of `MA_CentralEastern_1_2021`), `services1.arcgis.com` (the MassGIS ArcGIS organisation: 492 services; the 2025 aerial image index answered for Rutland with 12 tiles), `s3.us-east-1.amazonaws.com` and `s3.dualstack.us-east-1.amazonaws.com` (the MassGIS download area: folders per LiDAR survey listed; an orthophoto tile answered HTTP 200).
* The `checked` field of a record says exactly what answered. Records with a state or federal portal page that was refused are link-only; only `us-ma-massgis-ortho`, `us-usgs-tnm-lpc`, `us-usgs-tnm-opr-dem` and `us-usgs-ak-ifsar5m` are automatic among the new ones, because only their services were reachable and read.
* Licences: the licence text of a state portal was not read; every state record says "Not verified - read the terms on the provider page (see the portal)" and its credit asks to credit the data owner as the portal asks. The federal records say "Public domain (US Government work)" (USGS, NOAA, FEMA, Census, NRCS, USDA, EPA, NASA, USACE, NPS, USFS, BLM, DHS). `docs/PROVIDER-NOTICES.md` was regenerated.

## Not done, with the reason

* No state LiDAR tile index of another state is automatic: the ArcGIS services of those states are on hosts that this build machine cannot reach. The `arcgis-features` format is ready; a state becomes automatic by giving its record `"access": "Index"`, the layer address as `endpoint` and `indexFormat`, `nameField`, `urlField` in `params` (see `us-ma-massgis-ortho`).
* MassGIS LiDAR elevation tiles are not automatic: the 2021 tiles are named by military grid reference (`be_19TBG250656.zip`), which the bucket-listing reader does not parse. Their point clouds are automatic through 3DEP.
* NGA and the USACE Rivergages (optional in the brief) were left out.
* Several states have no separate LiDAR page record because the portal is the program page; no separate state LiDAR page was invented.

## Residual risks

* The 105 refused addresses may have moved or may be wrong; none was invented, but each is the owner's portal as I knew it. Alabama's GeoHub requires a request for access (the search result said so); Georgia's older clearinghouse (`data.georgiaspatial.org`) is reported outdated, the record points at the GIO Data Hub instead.
* The outlines are generalised to about 1 km (the same as the country outlines): a point within a kilometre of a state line can be given the neighbour; the area search lists both when the area touches both.
* Hawaii and the territories have no NAVD88; the records say so.

## What to run in Rhino

Step AP-14 of `docs/RHINO_VERIFICATION.md` (and `.fr.md`).
