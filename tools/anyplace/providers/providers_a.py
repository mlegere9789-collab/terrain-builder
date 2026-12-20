# -*- coding: utf-8 -*-
# Provider table part A: world-wide, Europe.
L = []
def P(id, name, cc, kinds, bbox, access, endpoint="", crs="", vd="", res=0, fmt="", lic="", licurl="", credit="", home="", params=None, key=False, note="", notefr="", chk="", namefr="", model="", prio=50):
    d = dict(id=id, name=name, nameFr=namefr or name, countries=cc.split(","), kinds=kinds.split(","), bbox=bbox, access=access,
             endpoint=endpoint, params=params or {}, crs=crs, verticalDatum=vd, resolutionM=res, format=fmt, licence=lic, licenceUrl=licurl,
             credit=credit, homepage=home, keyRequired=key, note=note, noteFr=notefr, checked=chk, model=model, priority=prio)
    L.append(d)

CCBY = ("CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/")
CC0 = ("CC0 1.0", "https://creativecommons.org/publicdomain/zero/1.0/")
ODBL = ("ODbL 1.0", "https://opendatacommons.org/licenses/odbl/1-0/")
OGL = ("Open Government Licence v3.0", "https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/")
ETALAB = ("Licence Ouverte / Open Licence 2.0 (Etalab)", "https://www.etalab.gouv.fr/licence-ouverte-open-licence/")
DLZERO = ("Datenlizenz Deutschland - Zero - Version 2.0", "https://www.govdata.de/dl-de/zero-2-0")
DLBY = ("Datenlizenz Deutschland - Namensnennung - Version 2.0", "https://www.govdata.de/dl-de/by-2-0")
PD = ("Public domain (US Government work)", "https://www.usgs.gov/information-policies-and-instructions/copyrights-and-credits")
SWISS = ("Open Government Data swisstopo (free, credit required)", "https://www.swisstopo.admin.ch/en/terms-of-use-free-geodata-and-geoservices")

# ---------------------------------------------------------------- world-wide
P("xx-copernicus-glo30", "Copernicus DEM GLO-30 (30 m, world)", "XX", "Dem", [-180,-90,180,90], "DegreeGrid",
  "https://copernicus-dem-30m.s3.amazonaws.com/Copernicus_DSM_COG_10_{NS}{lat:00}_00_{EW}{lon:000}_00_DEM/Copernicus_DSM_COG_10_{NS}{lat:00}_00_{EW}{lon:000}_00_DEM.tif",
  crs="EPSG:4326", vd="EGM2008 (EPSG:3855)", res=30, fmt="GeoTIFF (COG)", lic="Copernicus DEM licence (free, credit required)",
  licurl="https://spacedata.copernicus.eu/collections/copernicus-digital-elevation-model",
  credit="Contains modified Copernicus DEM GLO-30 data (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA; all rights reserved.",
  home="https://spacedata.copernicus.eu/collections/copernicus-digital-elevation-model", params={"size":"1","lonEdge":"west"},
  note="Surface model (includes trees and buildings). Ocean-only tiles do not exist. World-wide fallback when no national LiDAR is listed.",
  notefr="Modèle de surface (arbres et bâtiments inclus). Les dalles uniquement océaniques n'existent pas. Solution mondiale de repli quand aucun LiDAR national n'est listé.",
  chk="2026-12-20 tile N47E008 answered (HTTP 200)", model="surface", prio=20)
P("xx-copernicus-glo90", "Copernicus DEM GLO-90 (90 m, world)", "XX", "Dem", [-180,-90,180,90], "DegreeGrid",
  "https://copernicus-dem-90m.s3.amazonaws.com/Copernicus_DSM_COG_30_{NS}{lat:00}_00_{EW}{lon:000}_00_DEM/Copernicus_DSM_COG_30_{NS}{lat:00}_00_{EW}{lon:000}_00_DEM.tif",
  crs="EPSG:4326", vd="EGM2008 (EPSG:3855)", res=90, fmt="GeoTIFF (COG)", lic="Copernicus DEM licence (free, credit required)",
  licurl="https://spacedata.copernicus.eu/collections/copernicus-digital-elevation-model",
  credit="Contains modified Copernicus DEM GLO-90 data (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA; all rights reserved.",
  home="https://spacedata.copernicus.eu/collections/copernicus-digital-elevation-model", params={"size":"1"},
  note="Coarse (90 m); for large regional context.", notefr="Grossier (90 m) ; pour le contexte régional.", model="surface", prio=60)
P("xx-srtm-skadi", "SRTM 1 arc-second (30 m, 60 N to 56 S)", "XX", "Dem", [-180,-56,180,60], "DegreeGrid",
  "https://s3.amazonaws.com/elevation-tiles-prod/skadi/{NS}{lat:00}/{NS}{lat:00}{EW}{lon:000}.hgt.gz",
  crs="EPSG:4326", vd="EGM96", res=30, fmt="HGT (gzip)", lic="Public domain (NASA SRTM, via AWS Terrain Tiles)",
  licurl="https://registry.opendata.aws/terrain-tiles/", credit="NASA Shuttle Radar Topography Mission (SRTM), distributed in the AWS Open Data Terrain Tiles.",
  home="https://registry.opendata.aws/terrain-tiles/", params={"size":"1"},
  note="Surface model from 2000; voids filled by the tile maker.", notefr="Modèle de surface de 2000 ; trous comblés par le producteur.",
  chk="2026-12-20 tile N47E008 answered (HTTP 200)", model="surface", prio=40)
P("xx-aws-terrain-terrarium", "AWS Terrain Tiles (Terrarium PNG, zoom 0-15)", "XX", "Dem", [-180,-85.05,180,85.05], "Xyz",
  "https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png", crs="EPSG:3857", vd="mixed (see sources)", res=5, fmt="PNG (Terrarium encoding)",
  lic="Several, see attribution page", licurl="https://github.com/tilezen/joerd/blob/master/docs/attribution.md",
  credit="Terrain data from Mapzen / AWS Terrain Tiles; sources include SRTM, ETOPO1, GMTED2010, USGS NED and national datasets (see https://github.com/tilezen/joerd/blob/master/docs/attribution.md).",
  home="https://registry.opendata.aws/terrain-tiles/", params={"maxZoom":"15","tileSizePx":"256"},
  note="Quick world coverage; the resolution depends on the place (about 5 m in parts of the US, 30 m elsewhere).",
  notefr="Couverture mondiale rapide ; la résolution dépend du lieu (environ 5 m dans une partie des États-Unis, 30 m ailleurs).",
  chk="2026-12-20 tile 10/536/359 answered (HTTP 200)", prio=70, model="surface")
P("xx-opentopography-globaldem", "OpenTopography Global DEM API (COP30, SRTM, NASADEM, ALOS)", "XX", "Dem", [-180,-90,180,90], "BoxRequest",
  "https://portal.opentopography.org/API/globaldem?demtype={dem}&south={south}&north={north}&west={west}&east={east}&outputFormat=GTiff&API_Key={key}",
  crs="EPSG:4326", res=30, fmt="GeoTIFF", lic="Depends on the dataset (see OpenTopography)", licurl="https://opentopography.org/citations",
  credit="Data from OpenTopography (https://opentopography.org), an NSF-funded facility; cite the dataset DOI shown on the portal.",
  home="https://portal.opentopography.org/apidocs/", params={"dem":"COP30","maxAreaKm2":"450000"}, key=True,
  note="Needs a free API key. One request returns the whole box.", notefr="Demande une clé API gratuite. Une requête renvoie toute la zone.")
P("xx-opentopography-lidar", "OpenTopography point clouds (research LiDAR surveys)", "XX", "Lidar", [-180,-90,180,90], "Portal",
  crs="", res=1, fmt="LAZ", lic="Depends on the survey", licurl="https://opentopography.org/citations", credit="Point cloud from OpenTopography (https://opentopography.org); cite the survey DOI.",
  home="https://portal.opentopography.org/dataCatalog", note="Search the catalogue by place, download the LAZ and add it with Add files.", notefr="Cherchez dans le catalogue, téléchargez le LAZ et ajoutez-le avec Ajouter des fichiers.")
P("xx-nasadem", "NASADEM (30 m, 60 N to 56 S)", "XX", "Dem", [-180,-56,180,60], "Portal", crs="EPSG:4326", vd="EGM96", res=30, fmt="HGT/GeoTIFF",
  lic="Public domain (NASA)", licurl="https://lpdaac.usgs.gov/data/data-citation-and-policies/", credit="NASADEM, NASA JPL / LP DAAC.", home="https://lpdaac.usgs.gov/products/nasadem_hgtv001/", key=True,
  note="Free NASA Earthdata login. Improved SRTM.", notefr="Compte NASA Earthdata gratuit. SRTM amélioré.", model="surface")
P("xx-alos-aw3d30", "ALOS World 3D 30 m (JAXA)", "XX", "Dem", [-180,-90,180,90], "Portal", crs="EPSG:4326", vd="EGM96", res=30, fmt="GeoTIFF", lic="JAXA terms (free, credit required)",
  licurl="https://earth.jaxa.jp/en/data/policy/", credit="ALOS World 3D - 30m (AW3D30), (c) JAXA.", home="https://www.eorc.jaxa.jp/ALOS/en/dataset/aw3d30/aw3d30_e.htm", key=True,
  note="Free registration. Surface model.", notefr="Inscription gratuite. Modèle de surface.", model="surface")
P("xx-fabdem", "FABDEM (bare-earth 30 m, University of Bristol)", "XX", "Dem", [-180,-60,180,80], "Portal", crs="EPSG:4326", vd="EGM2008", res=30, fmt="GeoTIFF",
  lic="CC BY-NC-SA 4.0 (non-commercial)", licurl="https://creativecommons.org/licenses/by-nc-sa/4.0/", credit="FABDEM V1-2, Hawker et al. 2022, University of Bristol (CC BY-NC-SA 4.0).",
  home="https://data.bris.ac.uk/data/dataset/s5hqmjcdj8yo2ibzi9b4ew3sn", note="Trees and buildings removed from Copernicus GLO-30. NON-COMMERCIAL licence: check before client work.",
  notefr="Arbres et bâtiments retirés de Copernicus GLO-30. Licence NON COMMERCIALE : vérifiez avant un travail pour un client.", model="terrain")
P("xx-aster-gdem", "ASTER GDEM v3 (30 m)", "XX", "Dem", [-180,-83,180,83], "Portal", crs="EPSG:4326", vd="EGM96", res=30, fmt="GeoTIFF", lic="NASA/METI terms (free)",
  licurl="https://lpdaac.usgs.gov/data/data-citation-and-policies/", credit="ASTER GDEM is a product of METI and NASA.", home="https://lpdaac.usgs.gov/products/astgtmv003/", key=True,
  note="Noisy in places; prefer Copernicus where possible.", notefr="Bruité par endroits ; préférez Copernicus si possible.", model="surface")
P("xx-gebco", "GEBCO global grid (15 arc-second, land and sea)", "XX", "Dem", [-180,-90,180,90], "Portal", crs="EPSG:4326", res=450, fmt="GeoTIFF/NetCDF", lic="GEBCO terms (free, credit required)",
  licurl="https://www.gebco.net/data_and_products/gridded_bathymetry_data/", credit="GEBCO Compilation Group (2023) GEBCO 2023 Grid (doi:10.5285/f98b053b-0cbc-6c23-e053-6c86abc0af7b).",
  home="https://www.gebco.net/data_and_products/gridded_bathymetry_data/", note="Coarse; for coasts and the sea floor.", notefr="Grossier ; pour les côtes et les fonds marins.")
P("xx-sentinel2-aws", "Sentinel-2 L2A imagery (10 m, STAC on AWS)", "XX", "Imagery", [-180,-90,180,90], "Stac",
  "https://earth-search.aws.element84.com/v1/collections/sentinel-2-l2a/items", crs="", res=10, fmt="COG", lic="Copernicus Sentinel data terms (free, credit required)",
  licurl="https://sentinels.copernicus.eu/documents/247904/690755/Sentinel_Data_Legal_Notice", credit="Contains modified Copernicus Sentinel data (year), processed by Element 84 Earth Search.",
  home="https://element84.com/earth-search/", params={"assetFilter":"^visual$","sortProperty":"eo:cloud_cover","limit":"20"},
  note="Satellite colour image, 10 m per pixel.", notefr="Image satellite en couleurs, 10 m par pixel.")
P("xx-osm-overpass", "OpenStreetMap buildings (Overpass API)", "XX", "Buildings", [-180,-90,180,90], "BoxRequest",
  "https://overpass-api.de/api/interpreter?data=%5Bout%3Ageojson%5D%5Btimeout%3A60%5D%3B(way%5B%22building%22%5D({south}%2C{west}%2C{north}%2C{east})%3B)%3Bout%20geom%3B",
  crs="EPSG:4326", res=0, fmt="GeoJSON", lic=ODBL[0], licurl=ODBL[1], credit="(c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright)",
  home="https://wiki.openstreetmap.org/wiki/Overpass_API", params={"maxAreaKm2":"4"},
  note="Footprints and sometimes heights; coverage depends on mappers. Small areas only (fair-use server).",
  notefr="Emprises et parfois hauteurs ; couverture selon les contributeurs. Petites zones seulement (serveur à usage équitable).")
P("xx-overture-buildings", "Overture Maps buildings", "XX", "Buildings", [-180,-90,180,90], "Portal", crs="EPSG:4326", fmt="GeoParquet", lic="ODbL 1.0 / CDLA Permissive 2.0 (by theme source)",
  licurl="https://docs.overturemaps.org/attribution/", credit="Overture Maps Foundation (https://overturemaps.org), buildings theme; see the attribution page for the sources.",
  home="https://docs.overturemaps.org/guides/buildings/", note="Cloud-hosted GeoParquet; export a GeoJSON for your area with the Overture CLI and add it as a footprint file.",
  notefr="GeoParquet hébergé ; exportez un GeoJSON de votre zone avec l'outil Overture et ajoutez-le comme fichier d'emprises.")
P("xx-ms-buildings", "Microsoft Global ML Building Footprints", "XX", "Buildings", [-180,-60,180,80], "Portal", crs="EPSG:4326", fmt="GeoJSONL / CSV", lic=ODBL[0], licurl=ODBL[1],
  credit="Microsoft Building Footprints, ODbL 1.0 (https://github.com/microsoft/GlobalMLBuildingFootprints).", home="https://github.com/microsoft/GlobalMLBuildingFootprints",
  note="Machine-detected footprints, some with heights.", notefr="Emprises détectées automatiquement, certaines avec hauteur.")
P("xx-google-open-buildings", "Google Open Buildings (Africa, South and South-East Asia, Latin America)", "XX", "Buildings", [-120,-56,150,38], "Portal", crs="EPSG:4326", fmt="CSV/GeoParquet",
  lic="CC BY 4.0 or ODbL 1.0", licurl="https://sites.research.google/gr/open-buildings/#open-buildings-download", credit="Google Open Buildings v3, CC BY 4.0 / ODbL 1.0.",
  home="https://sites.research.google/gr/open-buildings/", note="Covers Africa, South Asia, South-East Asia, Latin America and the Caribbean; has confidence scores and a few heights.",
  notefr="Couvre l'Afrique, l'Asie du Sud et du Sud-Est, l'Amérique latine et les Caraïbes ; avec scores de confiance.")

# ---------------------------------------------------------------- France
P("fr-ign-lidarhd", "IGN LiDAR HD point clouds", "FR", "Lidar", [-5.5,41.2,9.8,51.2], "Index", "https://data.geopf.fr/wfs/ows", crs="EPSG:2154", vd="IGN69 (EPSG:5720)", res=10, fmt="COPC / LAZ",
  lic=ETALAB[0], licurl=ETALAB[1], credit="IGN - Programme LiDAR HD", home="https://geoservices.ign.fr/lidarhd",
  params={"indexFormat":"wfs-geojson","layer":"IGNF_LIDAR-HD_METADONNEE:metadata","urlField":"url_npl","nameField":"name","srs":"EPSG:2154","pageSize":"500","upgradeHttpHosts":"data.geopf.fr"},
  note="Classified points, about 10 points per m2. Overseas territories are separate programmes.", notefr="Points classés, environ 10 points par m2. Les outre-mer relèvent d'autres programmes.", chk="")
P("fr-ign-lidarhd-mnt", "IGN LiDAR HD terrain model (MNT 0.5 m)", "FR", "Dem", [-5.5,41.2,9.8,51.2], "Index", "https://data.geopf.fr/wfs/ows", crs="EPSG:2154", vd="IGN69 (EPSG:5720)", res=0.5, fmt="GeoTIFF",
  lic=ETALAB[0], licurl=ETALAB[1], credit="IGN - Programme LiDAR HD", home="https://geoservices.ign.fr/lidarhd",
  params={"indexFormat":"wfs-geojson","layer":"IGNF_LIDAR-HD_METADONNEE:metadata","urlField":"url_mnt","nameField":"name","srs":"EPSG:2154","pageSize":"500","upgradeHttpHosts":"data.geopf.fr"}, model="terrain")
P("fr-ign-rgealti", "IGN RGE ALTI (1 m / 5 m terrain model)", "FR", "Dem", [-5.5,41.2,9.8,51.2], "Wcs", "https://data.geopf.fr/wcs", crs="EPSG:2154", vd="IGN69 (EPSG:5720)", res=1, fmt="GeoTIFF",
  lic=ETALAB[0], licurl=ETALAB[1], credit="IGN - RGE ALTI", home="https://geoservices.ign.fr/rgealti",
  params={"coverage":"ELEVATION.ELEVATIONGRIDCOVERAGE.HIGHRES","version":"2.0.1","format":"image/tiff","pixelM":"1","maxPixels":"4000","axes":"x,y","subsetCrs":"EPSG:2154"},
  note="Older than LiDAR HD but available everywhere in metropolitan France.", notefr="Plus ancien que LiDAR HD mais disponible partout en métropole.", model="terrain")
P("fr-ign-bdtopo", "IGN BD TOPO buildings", "FR", "Buildings", [-5.5,41.2,9.8,51.2], "Index", "https://data.geopf.fr/wfs/ows", crs="EPSG:2154", res=0, fmt="GeoJSON",
  lic=ETALAB[0], licurl=ETALAB[1], credit="IGN - BD TOPO", home="https://geoservices.ign.fr/bdtopo",
  params={"indexFormat":"wfs-features","layer":"BDTOPO_V3:batiment","srs":"EPSG:2154","pageSize":"1000"}, note="Footprints with height and use.", notefr="Emprises avec hauteur et usage.")
P("fr-ign-orthohr", "IGN orthophotos (BD ORTHO 20 cm)", "FR", "Imagery", [-5.5,41.2,9.8,51.2], "Wcs", "https://data.geopf.fr/wms-r", crs="EPSG:2154", res=0.2, fmt="GeoTIFF",
  lic=ETALAB[0], licurl=ETALAB[1], credit="IGN - BD ORTHO", home="https://geoservices.ign.fr/bdortho",
  params={"coverage":"ORTHOIMAGERY.ORTHOPHOTOS","version":"2.0.1","format":"image/tiff","pixelM":"0.2","maxPixels":"4000","axes":"x,y","subsetCrs":"EPSG:2154"})

# ---------------------------------------------------------------- Switzerland (live checked)
swchk = "2026-12-20 STAC items answered for a Bern box"
P("ch-swisstopo-swissalti3d", "swisstopo swissALTI3D (terrain model 0.5 m)", "CH,LI", "Dem", [5.9,45.8,10.5,47.9], "Stac",
  "https://data.geo.admin.ch/api/stac/v0.9/collections/ch.swisstopo.swissalti3d/items", crs="EPSG:2056", vd="LN02 (EPSG:5728)", res=0.5, fmt="GeoTIFF (COG)",
  lic=SWISS[0], licurl=SWISS[1], credit="Source: Federal Office of Topography swisstopo (swissALTI3D)", home="https://www.swisstopo.admin.ch/en/height-model-swissalti3d",
  params={"assetFilter":"_0\\.5_2056_5728\\.tif$","tileKey":"(\\d{4}-\\d{4})$","limit":"100"}, chk=swchk,
  note="Bare-earth model. The tile name is the south-west corner in km (LV95).", notefr="Modèle du terrain nu. Le nom de la dalle est le coin sud-ouest en km (LV95).", namefr="swisstopo swissALTI3D (modèle de terrain 0,5 m)", model="terrain")
P("ch-swisstopo-surface3d-pointcloud", "swisstopo swissSURFACE3D point cloud", "CH,LI", "Lidar", [5.9,45.8,10.5,47.9], "Stac",
  "https://data.geo.admin.ch/api/stac/v0.9/collections/ch.swisstopo.swisssurface3d/items", crs="EPSG:2056", vd="LN02 (EPSG:5728)", res=3, fmt="LAZ (zipped LAS)",
  lic=SWISS[0], licurl=SWISS[1], credit="Source: Federal Office of Topography swisstopo (swissSURFACE3D)", home="https://www.swisstopo.admin.ch/en/landscape-model-swisssurface3d",
  params={"assetFilter":"\\.las\\.zip$","tileKey":"(\\d{4}-\\d{4})$","limit":"100"}, chk=swchk, note="Classified LiDAR points (ground, vegetation, buildings...).", notefr="Points LiDAR classés (sol, végétation, bâtiments...).")
P("ch-swisstopo-surface3d-raster", "swisstopo swissSURFACE3D Raster (surface model 0.5 m)", "CH,LI", "Dem", [5.9,45.8,10.5,47.9], "Stac",
  "https://data.geo.admin.ch/api/stac/v0.9/collections/ch.swisstopo.swisssurface3d-raster/items", crs="EPSG:2056", vd="LN02 (EPSG:5728)", res=0.5, fmt="GeoTIFF (COG)",
  lic=SWISS[0], licurl=SWISS[1], credit="Source: Federal Office of Topography swisstopo (swissSURFACE3D Raster)", home="https://www.swisstopo.admin.ch/en/surface-model-swisssurface3d-raster",
  params={"assetFilter":"_0\\.5_2056_5728\\.tif$","tileKey":"(\\d{4}-\\d{4})$","limit":"100"}, chk=swchk, model="surface")
P("ch-swisstopo-swissbuildings3d", "swisstopo swissBUILDINGS3D 3.0", "CH,LI", "Buildings", [5.9,45.8,10.5,47.9], "Stac",
  "https://data.geo.admin.ch/api/stac/v0.9/collections/ch.swisstopo.swissbuildings3d_3_0/items", crs="EPSG:2056", vd="LN02 (EPSG:5728)", res=0, fmt="DWG / File GDB (zipped)",
  lic=SWISS[0], licurl=SWISS[1], credit="Source: Federal Office of Topography swisstopo (swissBUILDINGS3D 3.0)", home="https://www.swisstopo.admin.ch/en/landscape-model-swissbuildings3d-3-0",
  params={"assetFilter":"\\.gdb\\.zip$","tileKey":"(\\d+-\\d+)$","limit":"50"}, chk=swchk, note="3D building models with roofs, large tiles.", notefr="Modèles 3D de bâtiments avec toits, grandes dalles.")
P("ch-swisstopo-swissimage", "swisstopo SWISSIMAGE 10 cm orthophoto", "CH,LI", "Imagery", [5.9,45.8,10.5,47.9], "Stac",
  "https://data.geo.admin.ch/api/stac/v0.9/collections/ch.swisstopo.swissimage-dop10/items", crs="EPSG:2056", res=0.1, fmt="GeoTIFF (COG)",
  lic=SWISS[0], licurl=SWISS[1], credit="Source: Federal Office of Topography swisstopo (SWISSIMAGE)", home="https://www.swisstopo.admin.ch/en/orthoimage-swissimage-10",
  params={"assetFilter":"_0\\.1_2056\\.tif$","tileKey":"(\\d{4}-\\d{4})$","limit":"100"}, chk=swchk)

# ---------------------------------------------------------------- Netherlands, Belgium, Luxembourg
P("nl-pdok-ahn-dtm", "AHN terrain model 0.5 m (PDOK web coverage)", "NL", "Dem", [3.2,50.7,7.3,53.6], "Wcs", "https://service.pdok.nl/rws/ahn/wcs/v1_0", crs="EPSG:28992", vd="NAP (EPSG:5709)", res=0.5, fmt="GeoTIFF",
  lic=CC0[0], licurl=CC0[1], credit="Actueel Hoogtebestand Nederland (AHN), Rijkswaterstaat, via PDOK", home="https://www.ahn.nl/",
  params={"coverage":"dtm_05m","version":"2.0.1","format":"image/tiff","pixelM":"0.5","maxPixels":"4000","axes":"x,y","subsetCrs":"http://www.opengis.net/def/crs/EPSG/0/28992"},
  chk="2026-12-20 capabilities answered; coverage ids dsm_05m and dtm_05m present", note="Bare earth. About 2 km square per request at 0.5 m.", notefr="Terrain nu. Environ 2 km de côté par requête à 0,5 m.", model="terrain")
P("nl-pdok-ahn-dsm", "AHN surface model 0.5 m (PDOK web coverage)", "NL", "Dem", [3.2,50.7,7.3,53.6], "Wcs", "https://service.pdok.nl/rws/ahn/wcs/v1_0", crs="EPSG:28992", vd="NAP (EPSG:5709)", res=0.5, fmt="GeoTIFF",
  lic=CC0[0], licurl=CC0[1], credit="Actueel Hoogtebestand Nederland (AHN), Rijkswaterstaat, via PDOK", home="https://www.ahn.nl/",
  params={"coverage":"dsm_05m","version":"2.0.1","format":"image/tiff","pixelM":"0.5","maxPixels":"4000","axes":"x,y","subsetCrs":"http://www.opengis.net/def/crs/EPSG/0/28992"},
  chk="2026-12-20 capabilities answered; coverage ids dsm_05m and dtm_05m present", model="surface")
P("nl-ahn-pointcloud", "AHN point clouds (AHN4/AHN5)", "NL", "Lidar", [3.2,50.7,7.3,53.6], "Portal", crs="EPSG:28992", vd="NAP (EPSG:5709)", res=10, fmt="LAZ",
  lic=CC0[0], licurl=CC0[1], credit="Actueel Hoogtebestand Nederland (AHN), Rijkswaterstaat", home="https://www.ahn.nl/ahn-viewer",
  note="Download the sheets (kaartbladen) of your area from the AHN viewer and add them with Add files.", notefr="Téléchargez les dalles (kaartbladen) de votre zone dans le visualiseur AHN et ajoutez-les avec Ajouter des fichiers.")
P("nl-3dbag", "3DBAG buildings (LoD 1.3 / 2.2)", "NL", "Buildings", [3.2,50.7,7.3,53.6], "BoxRequest",
  "https://api.3dbag.nl/collections/pand/items?bbox={west},{south},{east},{north}&limit=100", crs="EPSG:7415", res=0, fmt="CityJSON features", lic=CCBY[0], licurl=CCBY[1],
  credit="3DBAG by tudelft3d and 3DGI, derived from BAG and AHN (CC BY 4.0)", home="https://3dbag.nl/", params={"maxAreaKm2":"1"})
P("be-flanders-dhmv", "Flanders Digital Height Model (DHMV II, 1 m) and point cloud", "BE", "Lidar,Dem", [2.5,50.65,5.95,51.55], "Portal", crs="EPSG:31370", vd="TAW (EPSG:5710)", res=1, fmt="GeoTIFF / LAZ",
  lic="Modellicentie Gratis Hergebruik v1.2", licurl="https://www.vlaanderen.be/digitaal-vlaanderen/onze-diensten/algemene-voorwaarden/modellicentie-gratis-hergebruik", credit="(c) Digitaal Vlaanderen, Flanders DHMV II",
  home="https://www.vlaanderen.be/uitgebreid-zoeken-op-geoportaal", note="Download tiles from the Geopunt portal.", notefr="Téléchargez les dalles sur le portail Geopunt.")
P("be-wallonia-lidar", "Wallonia LiDAR (DTM/DSM and point cloud)", "BE", "Lidar,Dem", [2.8,49.45,6.5,50.85], "Portal", crs="EPSG:31370", vd="DNG (EPSG:5710)", res=1, fmt="GeoTIFF / LAZ",
  lic="Walloon open data licence (CC BY 4.0 compatible)", licurl="https://geoportail.wallonie.be/files/documents/ConditionsSPW.pdf", credit="(c) Service public de Wallonie (SPW)", home="https://geoportail.wallonie.be/", note="Download from the Walloon geoportal.")
P("be-brussels-urbis", "Brussels UrbIS buildings and DTM", "BE", "Buildings,Dem", [4.2,50.75,4.6,50.93], "Portal", crs="EPSG:31370", res=1, fmt="GeoPackage / GeoTIFF", lic="Open data (Brussels Region)",
  licurl="https://opendata.bosa.be/", credit="(c) Paradigm / Brussels Regional Informatics Centre (UrbIS)", home="https://datastore.brussels/")
P("lu-act-lidar", "Luxembourg LiDAR (ACT)", "LU", "Lidar,Dem", [5.7,49.4,6.55,50.2], "Portal", crs="EPSG:2169", res=0.5, fmt="LAZ / GeoTIFF", lic=CC0[0], licurl=CC0[1],
  credit="Administration du cadastre et de la topographie (ACT), Luxembourg", home="https://data.public.lu/en/datasets/lidar-2019-releve-3d-du-territoire-luxembourgeois/")

# ---------------------------------------------------------------- Germany
nrw = [5.8,50.3,9.5,52.6]
P("de-nrw-dgm1", "North Rhine-Westphalia DGM1 (terrain model 1 m)", "DE", "Dem", nrw, "Index", "https://www.opengeodata.nrw.de/produkte/geobasis/hm/dgm1_tiff/dgm1_tiff/", crs="EPSG:25832", vd="DHHN2016 (EPSG:7837)", res=1, fmt="GeoTIFF",
  lic=DLZERO[0], licurl=DLZERO[1], credit="Geobasis NRW (dl-de/zero-2-0)", home="https://www.opengeodata.nrw.de/produkte/geobasis/hm/",
  params={"indexFormat":"opengeodata-xml","nameRegex":"^dgm1_32_(?<x>\\d+)_(?<y>\\d+)_1_nw(?:_(?<year>\\d{4}))?\\.tif$","tileSizeM":"1000","anchor":"sw","unit":"km","tileCrs":"EPSG:25832"},
  chk="2026-12-20 directory index answered (35,860 tiles)", note="Tiles are 1 km squares in UTM 32; the name gives the south-west corner in km.", notefr="Dalles de 1 km en UTM 32 ; le nom donne le coin sud-ouest en km.", model="terrain")
P("de-nrw-dom1", "North Rhine-Westphalia DOM1 (surface model 1 m)", "DE", "Dem", nrw, "Index", "https://www.opengeodata.nrw.de/produkte/geobasis/hm/dom1_tiff/dom1_tiff/", crs="EPSG:25832", vd="DHHN2016 (EPSG:7837)", res=1, fmt="GeoTIFF",
  lic=DLZERO[0], licurl=DLZERO[1], credit="Geobasis NRW (dl-de/zero-2-0)", home="https://www.opengeodata.nrw.de/produkte/geobasis/hm/",
  params={"indexFormat":"opengeodata-xml","nameRegex":"^dom1_32_(?<x>\\d+)_(?<y>\\d+)_1_nw(?:_(?<year>\\d{4}))?\\.tif$","tileSizeM":"1000","anchor":"sw","unit":"km","tileCrs":"EPSG:25832"},
  chk="2026-12-20 directory index answered", model="surface")
P("de-nrw-lidar", "North Rhine-Westphalia laser scan point clouds (3D-Messdaten)", "DE", "Lidar", nrw, "Index", "https://www.opengeodata.nrw.de/produkte/geobasis/hm/3dm_l_las/3dm_l_las/", crs="EPSG:25832", vd="DHHN2016 (EPSG:7837)", res=4, fmt="LAZ",
  lic=DLZERO[0], licurl=DLZERO[1], credit="Geobasis NRW (dl-de/zero-2-0)", home="https://www.opengeodata.nrw.de/produkte/geobasis/hm/",
  params={"indexFormat":"opengeodata-xml","nameRegex":"^3dm_32_(?<x>\\d+)_(?<y>\\d+)_1_nw(?:_(?<year>\\d{4}))?\\.laz$","tileSizeM":"1000","anchor":"sw","unit":"km","tileCrs":"EPSG:25832"},
  chk="2026-12-20 directory index answered", note="About 100 MB per 1 km tile.", notefr="Environ 100 Mo par dalle de 1 km.")
P("de-nrw-lod2", "North Rhine-Westphalia LoD2 buildings", "DE", "Buildings", nrw, "Index", "https://www.opengeodata.nrw.de/produkte/geobasis/3dg/lod2_gml/lod2_gml/", crs="EPSG:25832", res=0, fmt="CityGML",
  lic=DLZERO[0], licurl=DLZERO[1], credit="Geobasis NRW (dl-de/zero-2-0)", home="https://www.opengeodata.nrw.de/produkte/geobasis/3dg/",
  params={"indexFormat":"opengeodata-xml","nameRegex":"^LoD2_32_(?<x>\\d+)_(?<y>\\d+)_1_NW\\.gml$","tileSizeM":"1000","anchor":"sw","unit":"km","tileCrs":"EPSG:25832"},
  chk="2026-12-20 directory index answered")
for (pid, nm, st, bb, hm, lic, extra) in [
  ("de-bb-geobasis", "Brandenburg Geobasis (DGM, point clouds, LoD2)", "Brandenburg", [11.2,51.3,14.8,53.6], "https://geobasis-bb.de/", DLBY, "Landesvermessung und Geobasisinformation Brandenburg (LGB)"),
  ("de-be-fisbroker", "Berlin FIS-Broker (DGM1, point clouds, 3D buildings)", "Berlin", [13.08,52.33,13.76,52.68], "https://fbinter.stadt-berlin.de/fb/", DLZERO, "Geoportal Berlin / Senatsverwaltung"),
  ("de-by-opengeodata", "Bavaria Open Data (DGM1, LiDAR, LoD2)", "Bayern", [8.9,47.2,13.9,50.6], "https://geodaten.bayern.de/opengeodata/", ("CC BY 4.0", CCBY[1]), "Bayerische Vermessungsverwaltung - www.geodaten.bayern.de"),
  ("de-sn-geosn", "Saxony GeoSN (DGM1, point clouds)", "Sachsen", [11.8,50.1,15.1,51.7], "https://www.geodaten.sachsen.de/", DLBY, "GeoSN / Staatsbetrieb Geobasisinformation und Vermessung Sachsen"),
  ("de-th-tlbg", "Thuringia TLBG (DGM1, LiDAR)", "Thüringen", [9.8,50.2,12.7,51.7], "https://www.geoportal-th.de/", DLBY, "Thüringer Landesamt für Bodenmanagement und Geoinformation"),
  ("de-hh-geoportal", "Hamburg Transparenzportal (DGM1, LoD2, LiDAR)", "Hamburg", [9.7,53.35,10.35,53.75], "https://transparenz.hamburg.de/", DLBY, "Freie und Hansestadt Hamburg, Landesbetrieb Geoinformation und Vermessung"),
  ("de-he-hvbg", "Hesse HVBG (DGM1, LiDAR)", "Hessen", [7.7,49.35,10.3,51.7], "https://gdz.hessen.de/", ("Open Data Hessen (dl-de/by-2-0 compatible)", DLBY[1]), "Hessische Verwaltung für Bodenmanagement und Geoinformation"),
  ("de-bw-lgl", "Baden-Württemberg LGL (DGM1, LiDAR, LoD2)", "Baden-Württemberg", [7.5,47.5,10.5,49.8], "https://opengeodata.lgl-bw.de/", DLBY, "Landesamt für Geoinformation und Landentwicklung Baden-Württemberg"),
  ("de-ni-lgln", "Lower Saxony LGLN (DGM1, LiDAR, LoD2)", "Niedersachsen", [6.6,51.3,11.6,54.0], "https://ni-lgln-opengeodata.hub.arcgis.com/", DLBY, "Landesamt für Geoinformation und Landesvermessung Niedersachsen"),
  ("de-sh-dala", "Schleswig-Holstein DigitalerAtlasNord (DGM1, LiDAR)", "Schleswig-Holstein", [7.8,53.3,11.4,55.1], "https://opendata.schleswig-holstein.de/", DLBY, "Landesamt für Vermessung und Geoinformation Schleswig-Holstein"),
  ("de-rp-lvermgeo", "Rhineland-Palatinate LVermGeo (DGM1, LiDAR)", "Rheinland-Pfalz", [6.1,48.9,8.55,50.95], "https://www.lvermgeo.rlp.de/", DLBY, "Landesamt für Vermessung und Geobasisinformation Rheinland-Pfalz"),
  ("de-st-lvermgeo", "Saxony-Anhalt LVermGeo (DGM1, LiDAR)", "Sachsen-Anhalt", [10.5,50.9,13.2,53.1], "https://www.lvermgeo.sachsen-anhalt.de/", DLBY, "Landesamt für Vermessung und Geoinformation Sachsen-Anhalt"),
  ("de-mv-laiv", "Mecklenburg-Vorpommern LAiV (DGM2, LiDAR)", "Mecklenburg-Vorpommern", [10.5,53.1,14.5,54.7], "https://www.laiv-mv.de/Geoinformation/", ("Open data MV (dl-de/by-2-0 compatible)", DLBY[1]), "Landesamt für innere Verwaltung Mecklenburg-Vorpommern"),
  ("de-sl-lvgl", "Saarland LVGL (DGM1, LiDAR)", "Saarland", [6.35,49.1,7.4,49.65], "https://geoportal.saarland.de/", DLBY, "Landesamt für Vermessung, Geoinformation und Landentwicklung Saarland"),
  ]:
    P(pid, nm, "DE", "Dem,Lidar", bb, "Portal", crs="EPSG:25832", res=1, fmt="GeoTIFF / XYZ / LAZ", lic=lic[0], licurl=lic[1], credit=extra, home=hm,
      note="State open-data portal: download the tiles of your area and add them with Add files. Names and formats differ by state.", notefr="Portail de données ouvertes du Land : téléchargez les dalles de votre zone et ajoutez-les avec Ajouter des fichiers.")
P("de-bkg-dgm", "Germany-wide DGM (BKG, 10 m / 25 m)", "DE", "Dem", [5.8,47.2,15.1,55.1], "Portal", crs="EPSG:25832", res=10, fmt="GeoTIFF / ASCII", lic=DLBY[0], licurl=DLBY[1],
  credit="(c) GeoBasis-DE / BKG", home="https://gdz.bkg.bund.de/", note="Coarse national model for regions without state LiDAR.")
P("de-bkg-lod2", "Germany-wide LoD2 buildings (LoD2-DE, BKG)", "DE", "Buildings", [5.8,47.2,15.1,55.1], "Portal", crs="EPSG:25832", res=0, fmt="CityGML", lic=DLBY[0], licurl=DLBY[1],
  credit="(c) GeoBasis-DE / BKG", home="https://gdz.bkg.bund.de/index.php/default/digitale-geodaten/sonstige-geodaten/3d-gebaudemodelle-lod2-deutschland-lod2-de.html")

# ---------------------------------------------------------------- Austria, Italy, Spain, Portugal
P("at-bev-als", "Austria ALS terrain model 1 m (BEV)", "AT", "Dem,Lidar", [9.5,46.35,17.2,49.05], "Portal", crs="EPSG:31287", vd="Adria (EPSG:5778)", res=1, fmt="GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Bundesamt für Eich- und Vermessungswesen (BEV), CC BY 4.0", home="https://data.bev.gv.at/", note="Free download of the airborne laser scanning terrain model; some provinces also publish point clouds.", model="terrain")
P("at-wien-ogd", "Vienna open data (terrain and surface model, buildings)", "AT", "Dem,Buildings", [16.18,48.11,16.58,48.33], "Portal", crs="EPSG:31256", res=0.5, fmt="GeoTIFF / CityGML", lic=CCBY[0], licurl=CCBY[1],
  credit="Datenquelle: Stadt Wien - data.wien.gv.at", home="https://www.data.gv.at/")
P("it-tinitaly", "TINITALY DEM (10 m, INGV)", "IT,SM,VA", "Dem", [6.6,35.4,18.6,47.1], "Portal", crs="EPSG:32632", res=10, fmt="GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="Tarquini S., Isola I., Favalli M., Battistini A. (2007) TINITALY, a digital elevation model of Italy with a 10 m-cell size (Version 1.0), INGV", home="http://tinitaly.pi.ingv.it/", model="terrain")
P("it-pcn-lidar", "Italy Ministry of Environment LiDAR (PST/PCN)", "IT", "Lidar,Dem", [6.6,35.4,18.6,47.1], "Portal", crs="EPSG:32632", res=1, fmt="GeoTIFF / LAS", lic="Italian open data licence (IODL 2.0)", licurl="https://www.dati.gov.it/iodl/2.0/",
  credit="Ministero dell'Ambiente e della Sicurezza Energetica - Geoportale Nazionale", home="https://gn.mase.gov.it/portale/")
P("es-cnig-mdt", "Spain MDT02 / MDT05 terrain model (CNIG)", "ES,AD", "Dem", [-18.2,27.5,4.4,43.9], "Portal", crs="EPSG:25830", vd="REDNAP / EGM08", res=2, fmt="GeoTIFF / ASC", lic="CC BY 4.0 (Instituto Geográfico Nacional)", licurl="https://www.ign.es/web/ign/portal/licencia-uso",
  credit="MDT - (c) Instituto Geográfico Nacional de España (CC BY 4.0 scne.es)", home="https://centrodedescargas.cnig.es/CentroDescargas/", note="Sheets named by the MTN50 index; download from the CNIG Download Centre.")
P("es-pnoa-lidar", "Spain PNOA-LiDAR point clouds (CNIG)", "ES,AD", "Lidar", [-18.2,27.5,4.4,43.9], "Portal", crs="EPSG:25830", res=5, fmt="LAZ", lic="CC BY 4.0 (Instituto Geográfico Nacional)", licurl="https://www.ign.es/web/ign/portal/licencia-uso",
  credit="PNOA-LiDAR - (c) Instituto Geográfico Nacional de España (CC BY 4.0 scne.es)", home="https://centrodedescargas.cnig.es/CentroDescargas/", note="2 km x 2 km colour-coded LAZ files.")
P("es-icgc-catalonia", "Catalonia ICGC LiDAR and terrain models", "ES", "Lidar,Dem,Buildings", [0.15,40.5,3.35,42.9], "Portal", crs="EPSG:25831", res=2, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Institut Cartogràfic i Geològic de Catalunya (ICGC), CC BY 4.0", home="https://www.icgc.cat/en/Downloads")
P("pt-dgt-lidar", "Portugal DGT LiDAR and terrain model", "PT", "Lidar,Dem", [-9.6,36.9,-6.1,42.2], "Portal", crs="EPSG:3763", res=2, fmt="LAZ / GeoTIFF", lic=CCBY[0], licurl=CCBY[1],
  credit="(c) Direção-Geral do Território (DGT), Portugal", home="https://www.dgterritorio.gov.pt/", note="Mainland coverage is partial; check the DGT catalogue.", prio=90)
