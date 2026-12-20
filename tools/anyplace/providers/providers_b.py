# -*- coding: utf-8 -*-
from providers_a import *

# ---------------------------------------------------------------- UK and Ireland
SRSP = "https://srsp-open-data.s3.eu-west-2.amazonaws.com/"
scot = [-8.7,54.6,-0.7,60.9]
def scot_idx(phase, kind, rx, res, nm, fmt, kinds, chk=""):
    P("gb-scotland-lidar-%s-%s" % (phase, kind), nm, "GB", kinds, scot, "Index", SRSP, model=("terrain" if kind == "dtm" else ""), crs="EPSG:27700", vd="ODN (EPSG:5701)", res=res, fmt=fmt,
      lic=OGL[0], licurl=OGL[1], credit="Contains public sector information licensed under the Open Government Licence v3.0. LiDAR (c) Scottish Government and Fugro (2011) / Scottish Public Sector LiDAR Dataset.",
      home="https://remotesensingdata.gov.scot/",
      params={"indexFormat":"s3-list","prefix":"lidar/%s/%s/27700/gridded/" % (phase, kind if kind != 'laz' else 'laz'),"nameRegex":rx,"tileSizeM":"0","gridRef":"os","tileCrs":"EPSG:27700","urlBase":SRSP},
      chk=chk)
scot_idx("phase-1","dtm","^lidar/phase-1/dtm/27700/gridded/(?<grid>[A-Z]{2}\\d{2})_1M_DTM_PHASE1\\.tif$",1,"Scotland LiDAR phase 1 terrain model (1 m, 10 km tiles)","GeoTIFF","Dem","2026-12-20 bucket listing answered")
scot_idx("phase-2","dtm","^lidar/phase-2/dtm/27700/gridded/(?<grid>[A-Z]{2}\\d{2})_1M_DTM_PHASE2\\.tif$",1,"Scotland LiDAR phase 2 terrain model (1 m, 10 km tiles)","GeoTIFF","Dem","2026-12-20 first keys answered")
scot_idx("phase-3","dtm","^lidar/phase-3/dtm/27700/gridded/(?<grid>[A-Z]{2}\\d{2}(?:NE|NW|SE|SW))_50CM_DTM_PHASE3\\.tif$",0.5,"Scotland LiDAR phase 3 terrain model (0.5 m, 5 km tiles)","GeoTIFF","Dem","2026-12-20 first keys answered")
scot_idx("phase-4","dtm","^lidar/phase-4/dtm/27700/gridded/(?<grid>[A-Z]{2}\\d{2}(?:NE|NW|SE|SW))_50CM_DTM_PHASE4\\.tif$",0.5,"Scotland LiDAR phase 4 terrain model (0.5 m, 5 km tiles)","GeoTIFF","Dem","2026-12-20 first keys answered")
scot_idx("phase-1","laz","^lidar/phase-1/laz/27700/gridded/(?<grid>[A-Z]{2}\\d{4})_2PPM_LAS_PHASE1\\.laz$",0,"Scotland LiDAR phase 1 point clouds (1 km tiles)","LAZ","Lidar","2026-12-20 first keys answered")
P("gb-ea-lidar", "England Environment Agency LiDAR (terrain/surface models and point clouds)", "GB", "Lidar,Dem", [-6.5,49.8,1.9,55.9], "Portal", crs="EPSG:27700", vd="ODN (EPSG:5701)", res=1, fmt="GeoTIFF / LAZ",
  lic=OGL[0], licurl=OGL[1], credit="Contains Environment Agency information (c) Environment Agency and/or database right; Open Government Licence v3.0", home="https://environment.data.gov.uk/survey",
  note="Pick the tiles on the survey map and add the downloaded files.", notefr="Choisissez les dalles sur la carte du relevé et ajoutez les fichiers téléchargés.")
P("gb-wales-lidar", "Wales LiDAR (DataMapWales / Natural Resources Wales)", "GB", "Lidar,Dem", [-5.4,51.35,-2.6,53.5], "Portal", crs="EPSG:27700", vd="ODN (EPSG:5701)", res=1, fmt="GeoTIFF / LAZ",
  lic=OGL[0], licurl=OGL[1], credit="Contains Natural Resources Wales information (c) Natural Resources Wales and database right; Open Government Licence v3.0", home="https://datamap.gov.wales/")
P("gb-os-openmap-local", "Ordnance Survey OpenMap Local (buildings)", "GB", "Buildings", [-8.7,49.8,1.9,60.9], "Portal", crs="EPSG:27700", res=0, fmt="GeoPackage / Shapefile", lic=OGL[0], licurl=OGL[1],
  credit="Contains OS data (c) Crown copyright and database right; Open Government Licence v3.0", home="https://osdatahub.os.uk/downloads/open/OpenMapLocal")
P("gb-ni-lidar", "Northern Ireland LiDAR (OpenDataNI / Land & Property Services)", "GB", "Lidar,Dem", [-8.2,54.0,-5.4,55.4], "Portal", crs="EPSG:29902", res=1, fmt="GeoTIFF", lic=OGL[0], licurl=OGL[1],
  credit="Contains public sector information licensed under the Open Government Licence v3.0 (OpenDataNI)", home="https://www.opendatani.gov.uk/", prio=90)
P("ie-gsi-lidar", "Ireland Geological Survey LiDAR and Dublin LiDAR", "IE", "Lidar,Dem", [-10.7,51.3,-5.9,55.5], "Portal", crs="EPSG:2157", res=1, fmt="GeoTIFF / LAZ", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Geological Survey Ireland / Dublin City Council, CC BY 4.0", home="https://data.gov.ie/", note="Partial coverage (coasts, Dublin, selected surveys).", prio=90)

# ---------------------------------------------------------------- Nordics and Baltics
P("dk-dataforsyningen-dhm", "Denmark terrain and surface model 0.4 m (DHM)", "DK", "Dem,Lidar", [8.0,54.5,15.3,57.8], "Portal", crs="EPSG:25832", vd="DVR90 (EPSG:5799)", res=0.4, fmt="GeoTIFF / LAZ",
  lic="Danish open data (free, credit required)", licurl="https://dataforsyningen.dk/Vilkaar", credit="Contains data from the Danish Agency for Data Supply and Infrastructure (Dataforsyningen), DHM",
  home="https://dataforsyningen.dk/data/930", key=True, note="Free token from Dataforsyningen; download 1 km tiles.", notefr="Jeton gratuit de Dataforsyningen ; dalles de 1 km.")
P("dk-bbr-buildings", "Denmark building register (BBR) and 3D buildings", "DK", "Buildings", [8.0,54.5,15.3,57.8], "Portal", crs="EPSG:25832", res=0, fmt="GeoJSON / GML", lic="Danish open data", licurl="https://dataforsyningen.dk/Vilkaar",
  credit="Contains data from the Danish Agency for Data Supply and Infrastructure", home="https://dataforsyningen.dk/", key=True)
P("no-hoydedata", "Norway terrain model 1 m and LiDAR (hoydedata.no)", "NO", "Dem,Lidar", [4.4,57.9,31.5,71.3], "Portal", crs="EPSG:25833", vd="NN2000 (EPSG:5941)", res=1, fmt="GeoTIFF / LAZ", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Kartverket (Norwegian Mapping Authority), CC BY 4.0", home="https://hoydedata.no/", note="Pick an area in the web map and receive a download link by e-mail.",
  notefr="Choisissez une zone sur la carte ; le lien de téléchargement arrive par e-mail.")
P("no-svalbard-npolar", "Svalbard terrain models (Norwegian Polar Institute)", "SJ,NO", "Dem", [9.0,74.0,36.0,81.0], "Portal", crs="EPSG:25833", res=5, fmt="GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Norwegian Polar Institute, CC BY 4.0", home="https://data.npolar.no/", note="UTM zones 33X, 35X and 31X are used on Svalbard; the plug-in picks the right one.")
P("no-fkb-bygg", "Norway FKB buildings", "NO", "Buildings", [4.4,57.9,31.5,71.3], "Portal", crs="EPSG:25833", res=0, fmt="GML / GeoJSON", lic=CCBY[0], licurl=CCBY[1], credit="(c) Kartverket and municipalities, CC BY 4.0", home="https://www.geonorge.no/")
P("se-lantmateriet-hojd", "Sweden terrain model 1 m and laser data (Lantmäteriet)", "SE", "Dem,Lidar", [10.9,55.3,24.2,69.1], "Portal", crs="EPSG:3006", vd="RH 2000 (EPSG:5613)", res=1, fmt="GeoTIFF / LAZ", lic=CC0[0], licurl=CC0[1],
  credit="(c) Lantmäteriet (Geodata open data)", home="https://www.lantmateriet.se/en/geodata/geodata-products/", key=True, note="Free account at Lantmäteriet's geodata download service.", notefr="Compte gratuit sur le service de téléchargement de Lantmäteriet.")
P("fi-nls-laser", "Finland National Land Survey laser scanning and 2 m terrain model", "FI", "Dem,Lidar", [19.0,59.7,31.7,70.2], "Portal", crs="EPSG:3067", vd="N2000 (EPSG:3900)", res=2, fmt="GeoTIFF / LAZ", lic=CCBY[0], licurl=CCBY[1],
  credit="Contains data from the National Land Survey of Finland Topographic Database, CC BY 4.0", home="https://www.maanmittauslaitos.fi/en/maps-and-spatial-data/expert-users/product-descriptions/laser-scanning-data-5-p", key=True)
P("ee-maaamet", "Estonia Land Board LiDAR and terrain model", "EE", "Dem,Lidar", [21.7,57.5,28.3,59.8], "Portal", crs="EPSG:3301", vd="EH2000 (EPSG:7839)", res=1, fmt="LAZ / GeoTIFF", lic="Estonian open data licence (CC BY 4.0 compatible)", licurl="https://geoportaal.maaamet.ee/eng/Terms-of-Use-p14.html",
  credit="Maa-amet (Estonian Land Board)", home="https://geoportaal.maaamet.ee/eng/Spatial-Data/Elevation-Data-p308.html")
P("lv-lgia", "Latvia LiDAR (LGIA / LVGMC)", "LV", "Lidar,Dem", [20.9,55.6,28.3,58.1], "Portal", crs="EPSG:3059", res=1, fmt="LAZ / GeoTIFF", lic="Latvian open data (CC BY 4.0 compatible)", licurl="https://www.lgia.gov.lv/",
  credit="(c) Latvian Geospatial Information Agency", home="https://www.lgia.gov.lv/en")
P("lt-nzt", "Lithuania LiDAR (National Land Service)", "LT", "Lidar,Dem", [20.9,53.9,26.9,56.5], "Portal", crs="EPSG:3346", res=1, fmt="LAZ / GeoTIFF", lic="Lithuanian open data", licurl="https://www.geoportal.lt/",
  credit="(c) National Land Service under the Ministry of Agriculture (Lithuania)", home="https://www.geoportal.lt/")
P("is-lmi", "Iceland ÍslandsDEM (2 m, National Land Survey)", "IS", "Dem", [-25.0,63.2,-12.9,66.7], "Portal", crs="EPSG:3057", res=2, fmt="GeoTIFF", lic=CCBY[0], licurl=CCBY[1], credit="(c) National Land Survey of Iceland, CC BY 4.0", home="https://www.lmi.is/en/")

# ---------------------------------------------------------------- Central and Eastern Europe
P("pl-gugik-nmt", "Poland terrain model (GUGiK NMT, web coverage)", "PL", "Dem", [14.1,49.0,24.2,54.9], "Wcs", "https://mapy.geoportal.gov.pl/wss/service/PZGIK/NMT/GRID1/WCS/DigitalTerrainModelFormatTIFF", crs="EPSG:2180", vd="PL-KRON86-NH (EPSG:2468)", res=1, fmt="GeoTIFF",
  lic="Polish open data (free)", licurl="https://www.gov.pl/web/gugik/prawo-do-danych", credit="(c) Główny Urząd Geodezji i Kartografii (GUGiK)", home="https://www.geoportal.gov.pl/",
  params={"coverage":"DTM_PL-KRON86-NH_TIFF","version":"2.0.1","format":"image/tiff","pixelM":"1","maxPixels":"2000","axes":"x,y","subsetCrs":"http://www.opengis.net/def/crs/EPSG/0/2180"},
  chk="2026-12-20 capabilities answered (coverage id not verified)", note="Coverage name to be confirmed with the service's capabilities.", notefr="Nom de la couverture à confirmer avec les capacités du service.")
P("pl-gugik-lidar", "Poland LiDAR point clouds (GUGiK)", "PL", "Lidar", [14.1,49.0,24.2,54.9], "Portal", crs="EPSG:2180", res=10, fmt="LAZ", lic="Polish open data (free)", licurl="https://www.gov.pl/web/gugik/prawo-do-danych",
  credit="(c) Główny Urząd Geodezji i Kartografii (GUGiK)", home="https://www.geoportal.gov.pl/", note="Order or download by sheet from Geoportal.")
P("cz-cuzk-dmr5g", "Czechia DMR 5G terrain and DMP 1G surface model (ČÚZK)", "CZ", "Dem,Lidar", [12.0,48.5,18.9,51.1], "Portal", crs="EPSG:5514", vd="Bpv (EPSG:8357)", res=2, fmt="XYZ / GeoTIFF / LAZ", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Czech Office for Surveying, Mapping and Cadastre (ČÚZK), CC BY 4.0", home="https://geoportal.cuzk.cz/")
P("sk-zbgis", "Slovakia DMR 3.5 terrain model and LiDAR (ZBGIS)", "SK", "Dem,Lidar", [16.8,47.7,22.6,49.7], "Portal", crs="EPSG:8353", res=1, fmt="GeoTIFF / LAZ", lic="Slovak open data licence", licurl="https://www.geoportal.sk/", credit="(c) ÚGKK SR / Geodetic and Cartographic Institute Bratislava", home="https://zbgis.skgeodesy.sk/")
P("si-arso-lidar", "Slovenia LiDAR (ARSO)", "SI", "Lidar,Dem", [13.3,45.4,16.7,46.9], "Portal", crs="EPSG:3794", res=1, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1], credit="(c) Slovenian Environment Agency (ARSO), CC BY 4.0", home="https://gis.arso.gov.si/evode/")
P("hu-fomi", "Hungary terrain model (FÖMI / Lechner)", "HU", "Dem", [16.0,45.7,22.9,48.6], "Portal", crs="EPSG:23700", res=5, fmt="GeoTIFF", lic="Hungarian open data (partly restricted)", licurl="https://www.fomi.hu/", credit="(c) Lechner Tudásközpont", home="https://www.fomi.hu/", note="Check the licence of each product before use.")
P("hr-dgu", "Croatia DGU terrain and LiDAR (State Geodetic Administration)", "HR", "Dem,Lidar", [13.4,42.3,19.5,46.6], "Portal", crs="EPSG:3765", res=1, fmt="LAZ / GeoTIFF", lic="Croatian open data (selected products)", licurl="https://dgu.gov.hr/", credit="(c) Državna geodetska uprava (DGU)", home="https://geoportal.dgu.hr/", note="Some products are charged.")

# ---------------------------------------------------------------- North America
P("us-usgs-3dep-ept", "USGS 3DEP LiDAR point clouds (EPT on AWS)", "US", "Lidar", [-179.2,18.8,-66.9,71.5], "Index", "https://raw.githubusercontent.com/hobuinc/usgs-lidar/master/boundaries/resources.geojson", crs="EPSG:3857", vd="NAVD88", res=1, fmt="EPT (Entwine Point Tiles) / COPC",
  lic=PD[0], licurl=PD[1], credit="LiDAR data from the USGS 3D Elevation Program (3DEP), distributed on AWS Open Data (usgs-lidar-public)", home="https://registry.opendata.aws/usgs-lidar/",
  params={"indexFormat":"geojson-polygons","nameField":"name","urlField":"url","tileCrs":"EPSG:4326"}, chk="2026-12-20 resources.geojson answered (8.8 MB)",
  note="One entry per survey project: the plug-in reads the project outline file and lists the projects that touch your area; read points through the project's ept.json.",
  notefr="Une entrée par projet de relevé : le plug-in lit le fichier des contours et liste les projets qui touchent votre zone ; les points se lisent via l'ept.json du projet.")
P("us-usgs-3dep-dem1m", "USGS 3DEP 1 m terrain model (National Map API)", "US", "Dem", [-179.2,18.8,-66.9,71.5], "Tnm", "https://tnmaccess.nationalmap.gov/api/v1/products", crs="", vd="NAVD88", res=1, fmt="GeoTIFF",
  lic=PD[0], licurl=PD[1], credit="U.S. Geological Survey 3D Elevation Program (3DEP) 1-meter DEM", home="https://www.usgs.gov/3d-elevation-program",
  params={"dataset":"Digital Elevation Model (DEM) 1 meter","format":"GeoTIFF","max":"100"}, chk="2026-12-20 products answered for an Austin box",
  note="Tiles are 10 km squares in the UTM zone of the project.", notefr="Dalles de 10 km en UTM (zone du projet).", model="terrain")
P("us-usgs-3dep-dem13", "USGS 3DEP 1/3 arc-second terrain model (about 10 m)", "US", "Dem", [-170.0,17.9,-64.0,72.0], "DegreeGrid",
  "https://prd-tnm.s3.amazonaws.com/StagedProducts/Elevation/13/TIFF/current/{ns}{lat:00}{ew}{lon:000}/USGS_13_{ns}{lat:00}{ew}{lon:000}.tif", crs="EPSG:4269", vd="NAVD88", res=10, fmt="GeoTIFF",
  lic=PD[0], licurl=PD[1], credit="U.S. Geological Survey 3D Elevation Program (3DEP) 1/3 arc-second DEM", home="https://www.usgs.gov/3d-elevation-program",
  params={"size":"1","tileCorner":"nw"}, note="Tiles are named by their north-west corner (n31w098 covers 30-31 N, 98-97 W).", notefr="Dalles nommées par leur coin nord-ouest (n31w098 couvre 30-31 N, 98-97 O).", model="terrain")
P("us-naip", "USDA NAIP aerial imagery (0.6 m, STAC)", "US", "Imagery", [-125.0,24.0,-66.0,50.0], "Stac", "https://planetarycomputer.microsoft.com/api/stac/v1/collections/naip/items", crs="", res=0.6, fmt="COG",
  lic="Public domain (USDA)", licurl="https://www.fsa.usda.gov/programs-and-services/aerial-photography/imagery-programs/naip-imagery/", credit="USDA Farm Service Agency, National Agriculture Imagery Program (NAIP)",
  home="https://planetarycomputer.microsoft.com/dataset/naip", params={"assetFilter":"^image$","limit":"20","signUrls":"planetarycomputer"}, note="Asset links need the free Planetary Computer signing step.")
P("us-ms-buildings", "Microsoft US Building Footprints", "US", "Buildings", [-179.2,18.8,-66.9,71.5], "Portal", crs="EPSG:4326", fmt="GeoJSON", lic=ODBL[0], licurl=ODBL[1], credit="Microsoft US Building Footprints, ODbL 1.0", home="https://github.com/microsoft/USBuildingFootprints")
P("us-noaa-coastal-lidar", "NOAA Digital Coast coastal LiDAR", "US", "Lidar,Dem", [-170.0,17.0,-64.0,49.5], "Portal", crs="", vd="NAVD88", res=1, fmt="LAZ / GeoTIFF", lic=PD[0], licurl=PD[1],
  credit="NOAA Office for Coastal Management, Digital Coast", home="https://coast.noaa.gov/dataviewer/", prio=90)
P("us-wa-dnr-lidar", "Washington State LiDAR Portal", "US", "Lidar,Dem", [-124.9,45.5,-116.9,49.1], "Portal", crs="EPSG:2927", vd="NAVD88", res=1, fmt="LAZ / GeoTIFF", lic="Public (WA DNR)", licurl="https://lidarportal.dnr.wa.gov/",
  credit="Washington State Department of Natural Resources (DNR) LiDAR Portal", home="https://lidarportal.dnr.wa.gov/")
P("us-or-dogami-lidar", "Oregon LiDAR (DOGAMI)", "US", "Lidar,Dem", [-124.7,41.9,-116.4,46.3], "Portal", crs="EPSG:2992", vd="NAVD88", res=1, fmt="LAZ / GeoTIFF", lic="Public (DOGAMI)", licurl="https://www.oregongeology.org/lidar/",
  credit="Oregon Department of Geology and Mineral Industries (DOGAMI) Lidar Viewer", home="https://www.oregongeology.org/lidar/")
P("us-nc-lidar", "North Carolina LiDAR (NC Spatial Data Download)", "US", "Lidar,Dem", [-84.4,33.8,-75.4,36.6], "Portal", crs="EPSG:2264", vd="NAVD88", res=1, fmt="LAZ / GeoTIFF", lic="Public (NC OneMap)", licurl="https://sdd.nc.gov/",
  credit="NC Spatial Data Download / NC Emergency Management", home="https://sdd.nc.gov/")
P("ca-nrcan-hrdem", "Canada HRDEM (high-resolution terrain and surface model, STAC)", "CA", "Dem", [-141.0,41.6,-52.0,83.2], "Stac", "https://datacube.services.geo.ca/stac/api/collections/hrdem-lidar/items", crs="", vd="CGVD2013 (EPSG:6647)", res=1, fmt="COG",
  lic="Open Government Licence - Canada", licurl="https://open.canada.ca/en/open-government-licence-canada", credit="Contains information licensed under the Open Government Licence - Canada; HRDEM, Natural Resources Canada",
  home="https://open.canada.ca/data/en/dataset/957782bf-847c-4644-a757-e383c0057995", params={"assetFilter":"^dtm$","assetFilterAlt":"^dsm$","limit":"50","paging":"next"},
  chk="2026-12-20 items answered (Ottawa box)", note="One item is a whole survey (large); the plug-in reads the COG window of your area.", notefr="Un élément = un relevé entier (grand) ; le plug-in lit la fenêtre COG de votre zone.", model="terrain")
P("ca-nrcan-cdem", "Canada CDEM (20 m, Canada-wide)", "CA", "Dem", [-141.0,41.6,-52.0,83.2], "Portal", crs="EPSG:4617", vd="CGVD28", res=20, fmt="GeoTIFF", lic="Open Government Licence - Canada", licurl="https://open.canada.ca/en/open-government-licence-canada",
  credit="Contains information licensed under the Open Government Licence - Canada; CDEM, Natural Resources Canada", home="https://open.canada.ca/data/en/dataset/7f245e4d-76c2-4caa-951a-45d1d2051333", model="terrain")
P("ca-bc-lidarbc", "British Columbia LidarBC", "CA", "Lidar,Dem", [-139.1,48.2,-114.0,60.0], "Portal", crs="EPSG:3157", vd="CGVD2013", res=1, fmt="LAZ / GeoTIFF", lic="Open Government Licence - British Columbia", licurl="https://www2.gov.bc.ca/gov/content/data/policy-standards/data-policies/open-data/open-government-licence-bc",
  credit="Contains information licensed under the Open Government Licence - British Columbia; LidarBC", home="https://www2.gov.bc.ca/gov/content/data/geographic-data-services/lidarbc")
P("ca-on-geohub-lidar", "Ontario LiDAR-derived terrain and point clouds (GeoHub)", "CA", "Lidar,Dem", [-95.2,41.6,-74.3,56.9], "Portal", crs="EPSG:3161", res=1, fmt="LAZ / GeoTIFF", lic="Open Government Licence - Ontario", licurl="https://www.ontario.ca/page/open-government-licence-ontario",
  credit="(c) King's Printer for Ontario; contains information licensed under the Open Government Licence - Ontario", home="https://geohub.lio.gov.on.ca/")
P("ca-qc-lidar", "Québec LiDAR (Forêt ouverte)", "CA", "Lidar,Dem", [-79.8,44.9,-57.1,62.6], "Portal", crs="EPSG:2950", res=1, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1], credit="(c) Gouvernement du Québec, Forêt ouverte, CC BY 4.0", home="https://www.foretouverte.gouv.qc.ca/")
P("ca-ms-buildings", "Microsoft Canada Building Footprints", "CA", "Buildings", [-141.0,41.6,-52.0,83.2], "Portal", crs="EPSG:4326", fmt="GeoJSON", lic=ODBL[0], licurl=ODBL[1], credit="Microsoft Canadian Building Footprints, ODbL 1.0", home="https://github.com/microsoft/CanadianBuildingFootprints")
P("mx-inegi-cem", "Mexico Continuo de Elevaciones Mexicano (INEGI, 15 m)", "MX", "Dem", [-118.5,14.5,-86.7,32.8], "Portal", crs="EPSG:6372", res=15, fmt="GeoTIFF / BIL", lic="INEGI free-use terms (credit required)", licurl="https://www.inegi.org.mx/inegi/terminos.html",
  credit="Fuente: INEGI, Continuo de Elevaciones Mexicano (CEM)", home="https://www.inegi.org.mx/app/geo2/elevacionesmex/")
P("mx-inegi-lidar", "Mexico INEGI LiDAR terrain (selected areas, 5 m)", "MX", "Lidar,Dem", [-118.5,14.5,-86.7,32.8], "Portal", crs="EPSG:6372", res=5, fmt="LAZ / GeoTIFF", lic="INEGI free-use terms (credit required)", licurl="https://www.inegi.org.mx/inegi/terminos.html",
  credit="Fuente: INEGI", home="https://www.inegi.org.mx/temas/relieve/continental/", prio=90)

# ---------------------------------------------------------------- South America
P("br-inpe-topodata", "Brazil TOPODATA (30 m, INPE)", "BR", "Dem", [-74.0,-35.0,-34.0,6.0], "Portal", crs="EPSG:4326", res=30, fmt="GeoTIFF", lic="INPE free use (credit required)", licurl="http://www.dsr.inpe.br/topodata/",
  credit="Fonte: INPE - Projeto TOPODATA", home="http://www.dsr.inpe.br/topodata/")
P("ar-ign-mdear", "Argentina MDE-Ar (30 m, IGN)", "AR", "Dem", [-73.6,-55.1,-53.6,-21.8], "Portal", crs="EPSG:4326", res=30, fmt="GeoTIFF", lic=CCBY[0], licurl=CCBY[1], credit="Instituto Geográfico Nacional (IGN) de la República Argentina, MDE-Ar, CC BY 4.0", home="https://www.ign.gob.ar/NuestrasActividades/Geodesia/ModeloDigitalElevaciones")
P("cl-ciren-lidar", "Chile LiDAR surveys (CIREN / IDE Chile)", "CL", "Lidar,Dem", [-75.7,-56.0,-66.4,-17.5], "Portal", crs="EPSG:32719", res=1, fmt="LAZ / GeoTIFF", lic="IDE Chile open data (selected surveys)", licurl="https://www.ide.cl/",
  credit="Fuente: CIREN / IDE Chile", home="https://www.ide.cl/", note="Coverage is limited to selected regions; Copernicus GLO-30 is the national fallback.", notefr="Couverture limitée à certaines régions ; Copernicus GLO-30 sert de repli national.", prio=90)
P("co-igac-mdt", "Colombia IGAC terrain models", "CO", "Dem", [-79.1,-4.3,-66.8,13.5], "Portal", crs="EPSG:9377", res=12, fmt="GeoTIFF", lic="IGAC open data (credit required)", licurl="https://www.igac.gov.co/", credit="Fuente: Instituto Geográfico Agustín Codazzi (IGAC)", home="https://www.colombiaenmapas.gov.co/")
P("pe-ign-mdt", "Peru terrain models (IGN / MINAM)", "PE", "Dem", [-81.4,-18.4,-68.6,-0.0], "Portal", crs="EPSG:32718", res=30, fmt="GeoTIFF", lic="Peruvian open data", licurl="https://www.geogpsperu.com/", credit="Fuente: Instituto Geográfico Nacional del Perú / MINAM GEOSERVIDOR", home="https://geoservidor.minam.gob.pe/")

# ---------------------------------------------------------------- Asia, Oceania, Africa
P("au-ga-elvis", "Australia ELVIS (Geoscience Australia elevation: LiDAR, DEM)", "AU", "Lidar,Dem", [112.9,-43.8,153.7,-9.0], "Portal", crs="", vd="AHD (EPSG:5711)", res=1, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Commonwealth of Australia (Geoscience Australia) and data custodians, CC BY 4.0", home="https://elevation.fsdf.org.au/", note="Order by drawing the area; files arrive by e-mail link.", notefr="Commandez en dessinant la zone ; les fichiers arrivent par lien e-mail.")
P("au-nsw-spatial", "New South Wales Spatial Services LiDAR and DEM", "AU", "Lidar,Dem", [140.9,-37.6,153.7,-28.1], "Portal", crs="EPSG:28356", vd="AHD (EPSG:5711)", res=1, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1], credit="(c) State of New South Wales (Spatial Services), CC BY 4.0", home="https://portal.spatial.nsw.gov.au/")
P("au-ms-buildings", "Microsoft Australia Building Footprints", "AU", "Buildings", [112.9,-43.8,153.7,-9.0], "Portal", crs="EPSG:4326", fmt="GeoJSON", lic=ODBL[0], licurl=ODBL[1], credit="Microsoft Australian Building Footprints, ODbL 1.0", home="https://github.com/microsoft/AustraliaBuildingFootprints")
P("nz-linz-elevation", "New Zealand LINZ elevation (LiDAR-derived DEM, static STAC)", "NZ", "Dem", [166.0,-47.5,178.9,-34.0], "StaticStac", "https://nz-elevation.s3.ap-southeast-2.amazonaws.com/catalog.json", crs="EPSG:2193", vd="NZVD2016 (EPSG:7839)", res=1, fmt="COG / LAZ", lic=CCBY[0], licurl=CCBY[1],
  credit="Sourced from LINZ. CC BY 4.0", home="https://linz.govt.nz/products-services/data/types-linz-data/elevation-data", params={"assetFilter":"\\.tiff?$","maxItems":"400","maxCollections":"300","collectionFilter":"/dem_[0-9a-z]+m/"},
  chk="2026-12-20 root catalogue, a collection and an item answered", note="A static catalogue: the plug-in reads the collections that overlap your area and then their items.", notefr="Catalogue statique : le plug-in lit les collections qui recouvrent votre zone puis leurs éléments.", model="terrain")
P("nz-linz-imagery", "New Zealand LINZ aerial imagery (static STAC)", "NZ", "Imagery", [166.0,-47.5,178.9,-34.0], "StaticStac", "https://nz-imagery.s3.ap-southeast-2.amazonaws.com/catalog.json", crs="EPSG:2193", res=0.3, fmt="COG", lic=CCBY[0], licurl=CCBY[1],
  credit="Sourced from LINZ. CC BY 4.0", home="https://linz.govt.nz/products-services/data/types-linz-data/aerial-photographs", params={"assetFilter":"\\.tiff?$","maxItems":"300","maxCollections":"300"})
P("nz-linz-buildings", "New Zealand building outlines (LINZ)", "NZ", "Buildings", [166.0,-47.5,178.9,-34.0], "Portal", crs="EPSG:2193", fmt="GeoPackage / Shapefile", lic=CCBY[0], licurl=CCBY[1], credit="Sourced from LINZ. CC BY 4.0", home="https://data.linz.govt.nz/layer/101290-nz-building-outlines/", key=True, note="Free LINZ account.")
P("jp-gsi-dem", "Japan GSI elevation tiles (DEM5A/DEM10B PNG, zoom to 15)", "JP", "Dem", [122.9,24.0,153.99,45.6], "Xyz", "https://cyberjapandata.gsi.go.jp/xyz/dem_png/{z}/{x}/{y}.png", crs="EPSG:3857", vd="TP (Tokyo Peil)", res=5, fmt="PNG (GSI elevation encoding)",
  lic="GSI terms of use (credit required)", licurl="https://www.gsi.go.jp/ENGLISH/page_e30286.html", credit="Source: Geospatial Information Authority of Japan (GSI) tiles", home="https://maps.gsi.go.jp/development/ichiran.html",
  params={"maxZoom":"14","tileSizePx":"256","encoding":"gsi-dem-png"}, note="Elevation is encoded in the PNG colours (0.01 m steps).", notefr="L'altitude est codée dans les couleurs du PNG (pas de 0,01 m).")
P("jp-plateau", "Japan PLATEAU 3D city models (MLIT)", "JP", "Buildings", [122.9,24.0,153.99,45.6], "Portal", crs="EPSG:6697", res=0, fmt="CityGML / 3D Tiles / GeoJSON", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) MLIT Japan, Project PLATEAU, CC BY 4.0", home="https://www.mlit.go.jp/plateau/open-data/", note="About 200 cities, including Kyoto, Tokyo and Osaka.", notefr="Environ 200 villes, dont Kyoto, Tokyo et Osaka.")
P("jp-shizuoka-pointcloud", "Shizuoka prefecture LiDAR point clouds", "JP", "Lidar", [137.4,34.5,139.2,35.7], "Portal", crs="EPSG:6676", res=10, fmt="LAZ", lic=CCBY[0], licurl=CCBY[1], credit="Shizuoka Prefecture Point Cloud DB, CC BY 4.0", home="https://www.geospatial.jp/ckan/dataset/shizuoka-point-cloud")
P("kr-ngii", "South Korea NGII terrain models", "KR", "Dem", [124.5,33.0,131.9,38.7], "Portal", crs="EPSG:5186", res=5, fmt="GeoTIFF", lic="Korean public data licence (KOGL)", licurl="https://www.kogl.or.kr/", credit="National Geographic Information Institute (NGII), Korea", home="http://map.ngii.go.kr/", key=True)
P("tw-moi-dem", "Taiwan 20 m digital terrain model (MOI)", "TW", "Dem", [118.0,21.8,122.1,25.4], "Portal", crs="EPSG:3826", res=20, fmt="GeoTIFF", lic="Open Government Data License, Taiwan", licurl="https://data.gov.tw/license", credit="Ministry of the Interior, Taiwan (open data)", home="https://data.gov.tw/")
P("hk-landsd-dtm", "Hong Kong Lands Department terrain and 3D data", "HK", "Dem,Buildings", [113.8,22.1,114.5,22.6], "Portal", crs="EPSG:2326", vd="HKPD", res=5, fmt="GeoTIFF / CityGML", lic="DATA.GOV.HK terms of use", licurl="https://data.gov.hk/en/terms-and-conditions",
  credit="(c) The Government of the Hong Kong SAR, Lands Department", home="https://data.gov.hk/en-data/dataset/hk-landsd-openspace-digital-terrain-model")
P("sg-sla", "Singapore SLA 3D (open data)", "SG", "Buildings,Dem", [103.6,1.2,104.1,1.5], "Portal", crs="EPSG:3414", res=0, fmt="GeoJSON / CityGML", lic="Singapore Open Data Licence", licurl="https://data.gov.sg/open-data-licence", credit="Contains information from Singapore Land Authority, Singapore Open Data Licence", home="https://data.gov.sg/")
P("za-ngi", "South Africa NGI elevation (Chief Directorate: National Geo-spatial Information)", "ZA", "Dem", [16.4,-35.0,33.0,-22.0], "Portal", crs="EPSG:4326", res=25, fmt="GeoTIFF", lic="NGI terms (some products charged)", licurl="http://www.ngi.gov.za/", credit="(c) Chief Directorate: National Geo-spatial Information, South Africa", home="http://www.ngi.gov.za/",
  note="Free products are coarse; use Copernicus GLO-30 for 30 m.", notefr="Les produits gratuits sont grossiers ; utilisez Copernicus GLO-30 pour 30 m.")

NOTE_FR = {
 "be-wallonia-lidar": "Téléchargez sur le géoportail wallon.",
 "de-bkg-dgm": "Modèle national grossier pour les régions sans LiDAR de Land.",
 "at-bev-als": "Téléchargement libre du modèle de terrain issu du scanner laser aéroporté ; certaines provinces publient aussi des nuages de points.",
 "es-cnig-mdt": "Feuilles nommées d'après l'index MTN50 ; téléchargez depuis le Centre de téléchargement du CNIG.",
 "es-pnoa-lidar": "Fichiers LAZ colorisés de 2 km x 2 km.",
 "pt-dgt-lidar": "La couverture du continent est partielle ; consultez le catalogue de la DGT.",
 "ie-gsi-lidar": "Couverture partielle (côtes, Dublin, relevés choisis).",
 "no-svalbard-npolar": "Les fuseaux UTM 33X, 35X et 31X servent au Svalbard ; le module choisit le bon.",
 "pl-gugik-lidar": "Commande ou téléchargement par feuille sur Geoportal.",
 "hu-fomi": "Vérifiez la licence de chaque produit avant de l'utiliser.",
 "hr-dgu": "Certains produits sont payants.",
 "us-naip": "Les liens des fichiers demandent l'étape gratuite de signature de Planetary Computer.",
 "nz-linz-buildings": "Compte LINZ gratuit.",
}
RULES = [
 ("land and sea","terre et mer"),("global grid","grille mondiale"),("arc-second","seconde d'arc"),("STAC on AWS","STAC sur AWS"),("Terrain Tiles","tuiles de terrain"),
 ("point clouds","nuages de points"),("point cloud","nuage de points"),("terrain and surface model","modèle de terrain et de surface"),("terrain models","modèles de terrain"),("terrain model","modèle de terrain"),
 ("surface model","modèle de surface"),("building footprints","emprises de bâtiments"),("Building Footprints","Emprises de bâtiments"),("buildings","bâtiments"),("Buildings","Bâtiments"),("footprints","emprises"),
 ("orthophotographs","orthophotographies"),("orthophotos","orthophotographies"),("orthophoto","orthophotographie"),("aerial imagery","imagerie aérienne"),("imagery","imagerie"),("tiles","dalles"),
 ("(30 m, world)","(30 m, monde)"),("(90 m, world)","(90 m, monde)"),("30 m, 60 N to 56 S","30 m, de 60 N à 56 S"),("Africa, South and South-East Asia, Latin America","Afrique, Asie du Sud et du Sud-Est, Amérique latine"),
 ("Elevation","Altitudes"),("elevation","altitudes"),("LiDAR and","LiDAR et"),(" and "," et "),("research LiDAR surveys","relevés LiDAR de recherche"),("surveys","relevés"),("(Overpass API)","(API Overpass)"),
 ("Global DEM API","API MNT mondial"),("land and sea","terre et mer"),("bare-earth","terrain nu"),("covers","couvre"),("terrain","terrain"),("State","État"),("static STAC","STAC statique"),("web coverage","couverture web"),
 ("(1 m, 10 km tiles)","(1 m, dalles de 10 km)"),("(0.5 m, 5 km tiles)","(0,5 m, dalles de 5 km)"),("(1 km tiles)","(dalles de 1 km)"),("Digital Height Model","Modèle numérique de hauteur"),("surface and terrain","surface et terrain"),
]
def fr_name(n):
    out=n
    for a,b in RULES:
        out=out.replace(a,b)
    return out
for p in L:
    if p["nameFr"]==p["name"]:
        p["nameFr"]=fr_name(p["name"])
    if p["note"] and not p["noteFr"]:
        p["noteFr"]=NOTE_FR.get(p["id"],"")

import json, sys
if __name__ == "__main__":
    ids = [p["id"] for p in L]
    assert len(ids) == len(set(ids)), [i for i in ids if ids.count(i) > 1]
    json.dump({"schema": 1, "providers": L}, open(sys.argv[1], "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(len(L), "providers")
