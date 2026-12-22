#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Adds the United States records to src/Terra.AnyPlace/Data/providers.json (idempotent: records whose id it owns are replaced, nothing else is touched).

usage: python3 providers_us.py ../../../src/Terra.AnyPlace/Data/providers.json boxes.json
  boxes.json: output of tools/anyplace/make_region_outlines.py (bounding box of each state outline).

What it writes (FixAB): one record per state / district / territory for the official GIS portal (`us-<st>-gis`), one for the state's LiDAR or elevation program page where one exists (`us-<st>-lidar`),
the MassGIS aerial image index (an automatic one: an ArcGIS feature layer read for the tiles that touch the area), the federal records (USGS National Map, EarthExplorer, NOAA, USACE, NASA, FEMA, Census, NRCS,
USFS, BLM, NPS, EPA, HIFLD, FSA ...) and the region of the existing Washington, Oregon and North Carolina records. A record is only marked `checked` for what answered from the build machine.
"""
import json, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from us_data import ZONES, NAMES, GIS, LIDAR

NOT_VERIFIED = "Not verified - read the terms on the provider page (see the portal)"
PD = ("Public domain (US Government work)", "https://www.usgs.gov/information-policies-and-instructions/copyrights-and-credits")
TERR = ["PR", "VI", "GU", "AS", "MP"]
FED_C = ["US"] + TERR
FED_BOX = [144.5, -15.0, -64.4, 71.5]         # west > east: crosses the date line (Alaska's Aleutians, Guam and the Northern Marianas to the Virgin Islands); the country decides where it applies
TERR_BOX = {"PR": [-67.95, 17.85, -65.2, 18.6], "VI": [-65.1, 17.65, -64.5, 18.45], "GU": [144.55, 13.2, 145.0, 13.7], "AS": [-171.2, -14.6, -168.1, -14.1], "MP": [144.85, 14.05, 146.1, 20.6]}
VDATUM = {"HI": "local tidal datums (NAVD88 is not used in Hawaii)", "PR": "PRVD02", "VI": "VIVD09", "GU": "GUVD04", "AS": "ASVD02", "MP": "NMVD03", "AK": "NAVD88 (some projects use local datums)"}
OUT = []


def rec(id, name, nameFr, countries, kinds, bbox, access, endpoint="", params=None, crs="", vd="", res=0, fmt="", lic="", licurl="", credit="", home="", key=False, note="", noteFr="", chk="", model="", prio=50, topics=None, region=""):
    d = {"id": id, "name": name, "nameFr": nameFr, "countries": countries, "kinds": kinds}
    d["topics"] = topics or []
    d["region"] = region
    d.update({"bbox": bbox, "access": access, "endpoint": endpoint, "params": params or {}, "crs": crs, "verticalDatum": vd, "resolutionM": res, "format": fmt, "licence": lic, "licenceUrl": licurl,
              "credit": credit, "homepage": home, "keyRequired": key, "note": note, "noteFr": noteFr, "checked": chk, "model": model, "priority": prio})
    OUT.append(d)


def zones(code):
    return [z for z in ZONES.get(code, "").split(";") if z]


def crs_fields(code, extra=()):
    z = ["EPSG:" + c for c in zones(code)] + list(extra)
    params = {"crsChoices": ";".join(z)} if z else {}
    return ("EPSG:" + zones(code)[0] if len(zones(code)) == 1 and not extra else ""), params


def main():
    path, boxes_path = sys.argv[1], sys.argv[2]
    boxes = json.load(open(boxes_path))
    for code, (name, nameFr) in NAMES.items():
        terr = code in TERR
        region = "US-" + code
        cc = [code] if terr else ["US"]
        bbox = TERR_BOX[code] if terr else boxes[region]
        vd = VDATUM.get(code, "NAVD88")
        pname, purl, agency = GIS[code]
        crs, cparams = crs_fields(code)
        where = name if not terr else name
        # ---- the state's GIS portal / clearinghouse
        rec("us-%s-gis" % code.lower(), "%s - %s" % (name, pname), "%s - %s" % (nameFr, pname), cc, ["Lidar", "Dem", "Imagery", "Buildings"], bbox, "Portal", "", dict(cparams), crs, vd, 0,
            "as published (LAZ, GeoTIFF, JPEG 2000, GeoPackage, shapefile ...)", NOT_VERIFIED, purl, "%s; credit the data owner as the portal asks (see the portal)" % agency, purl,
            note=("Official GIS data portal of %s. Search it for LiDAR, elevation models, aerial images and building outlines; which of them it holds, the file formats and the terms of use are the ones the portal states. "
                  "Terra opens the page: download the files and add them with Add files. Coordinate systems are usually the state plane zones listed (or UTM); the file's own metadata decides. "
                  "The federal LiDAR and elevation programs that cover the place are listed after it and are found automatically." % name),
            noteFr=("Portail officiel de données SIG de %s. Cherchez-y le LiDAR, les modèles d'altitude, les images aériennes et les emprises de bâtiments ; ce qu'il contient, les formats et les conditions d'utilisation sont ceux que le portail indique. "
                    "Terra ouvre la page : téléchargez les fichiers et ajoutez-les avec Ajouter des fichiers. Les systèmes de coordonnées sont en général les zones planes de l'État listées (ou l'UTM) ; les métadonnées du fichier font foi. "
                    "Les programmes fédéraux de LiDAR et d'altitude qui couvrent le lieu sont listés ensuite et trouvés automatiquement." % nameFr),
            prio=20, region=region)
        OUT[-1]["params"] = dict(cparams)
        # ---- the state's LiDAR / elevation program page
        if code in LIDAR:
            lname, lurl = LIDAR[code]
            rec("us-%s-lidar" % code.lower(), "%s - %s" % (name, lname), "%s - %s" % (nameFr, lname), cc, ["Lidar", "Dem"], bbox, "Portal", "", dict(cparams), crs, vd, 1, "LAZ / GeoTIFF / raster tiles as published",
                NOT_VERIFIED, lurl, "%s; credit the data owner as the page asks (see the portal)" % agency, lurl,
                note=("The state's own LiDAR and elevation page for %s: surveys, tile indexes and downloads. The file formats and the terms are the ones the page states. "
                      "Terra opens the page: pick the tiles of your area, download them and add them with Add files." % name),
                noteFr=("La page propre à l'État pour le LiDAR et l'altitude (%s) : relevés, index de dalles et téléchargements. Les formats et les conditions sont ceux de la page. "
                        "Terra ouvre la page : choisissez les dalles de votre zone, téléchargez-les et ajoutez-les avec Ajouter des fichiers." % nameFr),
                model="", prio=10, region=region)
    # ---- Massachusetts: the MassGIS records the owner asked for
    ma = {r["id"]: r for r in OUT}
    L = ma["us-ma-lidar"]
    L["name"] = "Massachusetts - MassGIS Data: LiDAR Terrain Data (elevation by survey year, tile downloads)"
    L["nameFr"] = "Massachusetts - MassGIS : données de terrain LiDAR (altitudes par année de relevé, téléchargement par dalles)"
    L["credit"] = "MassGIS (Bureau of Geographic Information), Commonwealth of Massachusetts; LiDAR collected for the USGS 3D Elevation Program, FEMA and NOAA (credit as the MassGIS page asks)"
    L["format"] = "elevation tiles (IMG / GeoTIFF) and zipped rasters; point clouds (LAZ) come from USGS 3DEP and NOAA"
    L["note"] = ("The state's LiDAR page: the elevation data of the statewide surveys (2010 to 2021 and later) and their tile indexes. The files are in MassGIS's public download area on Amazon S3 (folder lidar/, one folder per survey: "
                 "elevation tiles and, for the 2021 survey, zipped bare-earth rasters named by grid square and tile numbers, for example be_19TBG250656.zip, in UTM zone 19 or 18). "
                 "Terra opens the MassGIS page: pick the tiles of your area, download them and add them with Add files. The point clouds of the same surveys (for the Rutland area: project MA_CentralEastern_1_2021) "
                 "are found automatically through the USGS 3DEP records listed after it.")
    L["noteFr"] = ("La page LiDAR de l'État : les données d'altitude des relevés couvrant tout l'État (2010 à 2021 et après) et leurs index de dalles. Les fichiers sont dans l'espace de téléchargement public de MassGIS sur Amazon S3 (dossier lidar/, un dossier par relevé : "
                   "dalles d'altitude et, pour le relevé de 2021, des rasters de terrain nu zippés nommés par carré de grille et numéros de dalle, par exemple be_19TBG250656.zip, en UTM zone 19 ou 18). "
                   "Terra ouvre la page MassGIS : choisissez les dalles de votre zone, téléchargez-les et ajoutez-les avec Ajouter des fichiers. Les nuages de points des mêmes relevés (pour la région de Rutland : projet "
                   "MA_CentralEastern_1_2021) sont trouvés automatiquement par les fiches USGS 3DEP listées ensuite.")
    L["params"] = {"crsChoices": "EPSG:26986;EPSG:2249;EPSG:26919;EPSG:26918"}
    L["crs"] = ""
    L["checked"] = "2026-12-22 the MassGIS download area (Amazon S3, folder lidar/) answered with its folders and files; the mass.gov page itself could not be reached from the build machine"
    ma["us-ma-gis"]["params"]["crsChoices"] = "EPSG:26986;EPSG:2249;EPSG:26919;EPSG:26918"
    rec("us-ma-massgis-hub", "Massachusetts - MassGIS data hub (gis.data.mass.gov)", "Massachusetts - portail de données MassGIS (gis.data.mass.gov)", ["US"], ["Dem", "Imagery", "Buildings"], boxes["US-MA"], "Portal", "",
        {"crsChoices": "EPSG:26986;EPSG:2249"}, "", "NAVD88", 0, "as published (GeoPackage, shapefile, GeoJSON, file geodatabase)", NOT_VERIFIED, "https://gis.data.mass.gov/",
        "MassGIS (Bureau of Geographic Information), Commonwealth of Massachusetts; credit as the data hub asks (see the portal)", "https://gis.data.mass.gov/",
        note="MassGIS's searchable data hub: layers, services and downloads (parcels, building structures, hydrography, elevation products ...). The ArcGIS organisation behind it answered from the build machine on 2026-12-22 (about 490 services) but the hub page itself was not reachable.",
        noteFr="Le portail de recherche de données de MassGIS : couches, services et téléchargements (parcelles, bâtiments, hydrographie, produits d'altitude ...). L'organisation ArcGIS qui le soutient a répondu depuis la machine de construction le 2026-12-22 (environ 490 services), mais la page du portail elle-même n'était pas joignable.",
        prio=15, region="US-MA", topics=["Catalogue", "Parcels"])
    rec("us-ma-massgis-ortho", "Massachusetts - MassGIS aerial images (color orthophotos 2025, tile index)", "Massachusetts - MassGIS images aériennes (orthophotos couleur 2025, index des dalles)", ["US"], ["Imagery"],
        boxes["US-MA"], "Index", "https://services1.arcgis.com/hGdibHYSPO59RG1h/arcgis/rest/services/Color_2025_Aerial_Imagery_Index/FeatureServer/0",
        {"indexFormat": "arcgis-features", "nameField": "TILE_NAME", "urlField": "URL", "pageSize": "1000", "tileCrs": "EPSG:4326", "assetHosts": "s3.dualstack.us-east-1.amazonaws.com", "crsChoices": "EPSG:26986;EPSG:26919"},
        "", "", 0, "JPEG 2000 (zipped tiles)", NOT_VERIFIED, "https://www.mass.gov/info-details/massgis-data-layers",
        "MassGIS (Bureau of Geographic Information), Commonwealth of Massachusetts, color orthophotos 2025", "https://www.mass.gov/info-details/massgis-data-layers",
        note="The 2025 color orthophoto tiles of the state: the plug-in reads MassGIS's tile index (an ArcGIS feature layer) and lists the zipped JPEG 2000 tiles that touch your area. Older years (1990 to 2019) are in other layers of the same MassGIS index service and on the MassGIS page.",
        noteFr="Les dalles d'orthophotos couleur 2025 de l'État : le plug-in lit l'index des dalles de MassGIS (une couche ArcGIS) et liste les dalles JPEG 2000 zippées qui touchent votre zone. Les années plus anciennes (1990 à 2019) sont dans d'autres couches du même service d'index de MassGIS et sur la page MassGIS.",
        chk="2026-12-22 the tile index answered for a box around Rutland (12 tiles with their names and addresses); a tile file answered HTTP 200", prio=5, region="US-MA")

    # ---------------------------------------------------------------- federal
    kw = dict(res=0, lic=PD[0], licurl=PD[1])
    rec("us-usgs-tnm-lpc", "USGS National Map: LiDAR point clouds (LPC, LAZ files by project and tile)", "USGS National Map : nuages de points LiDAR (LPC, fichiers LAZ par projet et dalle)", FED_C, ["Lidar"], FED_BOX, "Tnm",
        "https://tnmaccess.nationalmap.gov/api/v1/products", {"dataset": "Lidar Point Cloud (LPC)", "format": "LAZ", "max": "100", "assetHosts": "rockyweb.usgs.gov,prd-tnm.s3.amazonaws.com"}, "", "NAVD88", 0, "LAZ",
        credit="U.S. Geological Survey, The National Map: 3D Elevation Program lidar point clouds", home="https://apps.nationalmap.gov/downloader/", lic=PD[0], licurl=PD[1],
        note="One file per tile of each survey project; the same surveys as the 3DEP point-cloud records (the files are the LAZ downloads of The National Map, the others read the AWS copy). Tiles are in the survey's own projection (UTM or state plane).",
        noteFr="Un fichier par dalle de chaque projet de relevé ; les mêmes relevés que les fiches 3DEP de nuages de points (les fichiers sont les téléchargements LAZ de The National Map, les autres lisent la copie AWS). Les dalles sont dans la projection propre du relevé (UTM ou plan d'État).",
        chk="2026-12-22 products answered for a box around Rutland (28 LAZ files) and for a box in Anchorage (66 files)", prio=55)
    rec("us-usgs-tnm-opr-dem", "USGS National Map: elevation models at the resolution of the survey (OPR DEM, GeoTIFF tiles)", "USGS National Map : modèles d'altitude à la résolution du relevé (OPR DEM, dalles GeoTIFF)", FED_C, ["Dem"], FED_BOX, "Tnm",
        "https://tnmaccess.nationalmap.gov/api/v1/products", {"dataset": "Original Product Resolution (OPR) Digital Elevation Model (DEM)", "format": "GeoTIFF", "max": "100", "assetHosts": "prd-tnm.s3.amazonaws.com"}, "", "NAVD88", 1, "GeoTIFF",
        credit="U.S. Geological Survey, The National Map: 3D Elevation Program original product resolution DEM", home="https://apps.nationalmap.gov/downloader/", lic=PD[0], licurl=PD[1], model="terrain", prio=52,
        note="Bare-earth model tiles of each survey project at the resolution the survey was flown for (often 0.5 to 1 m), in the survey's own projection; finer than the seamless 1 m model where a project is newer.",
        noteFr="Dalles de modèle de terrain nu de chaque projet de relevé à la résolution du relevé (souvent 0,5 à 1 m), dans la projection propre du relevé ; plus fines que le modèle de 1 m continu quand un projet est plus récent.",
        chk="2026-12-22 products answered for a box around Rutland (20 GeoTIFF tiles of project MA_CentralEastern_2021_B21)")
    rec("us-usgs-ak-ifsar5m", "USGS Alaska IFSAR 5 m elevation model (National Map)", "USGS Alaska modèle d'altitude IFSAR 5 m (National Map)", ["US"], ["Dem"], boxes["US-AK"], "Tnm",
        "https://tnmaccess.nationalmap.gov/api/v1/products", {"dataset": "Alaska IFSAR 5 meter DEM", "format": "ArcGrid", "max": "100", "assetHosts": "prd-tnm.s3.amazonaws.com"}, "", "NAVD88 (some projects use local datums)", 5, "GeoTIFF",
        credit="U.S. Geological Survey, The National Map: Alaska IFSAR 5 m DEM (Statewide Digital Mapping Initiative)", home="https://apps.nationalmap.gov/downloader/", lic=PD[0], licurl=PD[1], prio=45, region="US-AK",
        note="Alaska has little lidar; this radar-derived 5 m model covers the state. Where lidar exists the 3DEP records come first in their own lists.",
        noteFr="L'Alaska a peu de LiDAR ; ce modèle de 5 m issu du radar couvre l'État. Là où il existe du LiDAR, les fiches 3DEP viennent d'abord dans leurs propres listes.",
        chk="2026-12-22 products answered for a box in Anchorage (2 tiles)")
    rec("us-usgs-tnm-downloads", "USGS The National Map downloader (LiDAR source data, elevation, imagery, hydrography, boundaries)", "USGS The National Map : téléchargeur (données LiDAR, altitudes, imagerie, hydrographie, limites)", FED_C, ["Lidar", "Dem", "Imagery"], FED_BOX, "Portal",
        credit="U.S. Geological Survey, The National Map", home="https://apps.nationalmap.gov/downloader/", note="USGS's own download page: draw your area and get every elevation source product (Elevation Source Data / LPC index), 1 m, 1/3 and 1/9 arc-second models, imagery, hydrography and boundaries.",
        noteFr="La page de téléchargement de l'USGS : dessinez votre zone et obtenez tous les produits source d'altitude (index Elevation Source Data / LPC), les modèles de 1 m, 1/3 et 1/9 de seconde d'arc, l'imagerie, l'hydrographie et les limites.",
        prio=60, lic=PD[0], licurl=PD[1], vd="NAVD88", fmt="LAZ / GeoTIFF / shapefile / GeoPackage")
    rec("us-usgs-lidar-explorer", "USGS LidarExplorer (3DEP lidar projects map)", "USGS LidarExplorer (carte des projets LiDAR 3DEP)", FED_C, ["Lidar", "Dem"], FED_BOX, "Portal",
        credit="U.S. Geological Survey, 3D Elevation Program (LidarExplorer)", home="https://apps.nationalmap.gov/lidar-explorer/", note="A map of the lidar projects of the 3D Elevation Program with their quality level, year and download links.",
        noteFr="Une carte des projets LiDAR du programme 3D Elevation avec leur niveau de qualité, leur année et leurs liens de téléchargement.", prio=62, lic=PD[0], licurl=PD[1], vd="NAVD88", fmt="LAZ / GeoTIFF")
    rec("xx-usgs-earthexplorer", "USGS EarthExplorer (satellite and aerial imagery, elevation, world)", "USGS EarthExplorer (imagerie satellite et aérienne, altitudes, monde)", ["XX"], ["Imagery", "Dem"], [-180, -90, 180, 90], "Portal",
        credit="U.S. Geological Survey, EarthExplorer; cite the dataset as its page asks", home="https://earthexplorer.usgs.gov/", key=True, lic="Depends on the dataset (Landsat and most USGS products are public domain)", licurl="https://www.usgs.gov/information-policies-and-instructions/copyrights-and-credits",
        note="Free account needed to download. Landsat, Sentinel-2, aerial photographs, SRTM and more.", noteFr="Compte gratuit nécessaire pour télécharger. Landsat, Sentinel-2, photographies aériennes, SRTM et plus.", prio=85, fmt="GeoTIFF / JPEG")
    rec("xx-nasa-earthdata-search", "NASA Earthdata Search (ICESat-2 and GEDI laser altimetry, SRTM, ASTER, world)", "NASA Earthdata Search (altimétrie laser ICESat-2 et GEDI, SRTM, ASTER, monde)", ["XX"], ["Dem", "Lidar"], [-180, -90, 180, 90], "Portal",
        credit="NASA Earthdata (EOSDIS); cite the dataset as its page asks", home="https://search.earthdata.nasa.gov/", key=True, lic="Public domain (NASA), free Earthdata login", licurl="https://www.earthdata.nasa.gov/engage/open-data-services-and-software/data-and-information-policy",
        note="ICESat-2 and GEDI are laser tracks from space (sparse height samples, not a point cloud of an area): useful to check heights of a model. Free Earthdata login to download.",
        noteFr="ICESat-2 et GEDI sont des traces laser depuis l'espace (échantillons de hauteur épars, pas un nuage de points d'une zone) : utiles pour vérifier les hauteurs d'un modèle. Compte Earthdata gratuit pour télécharger.", prio=88, fmt="HDF5 / GeoTIFF")
    rec("us-noaa-ngs-coastal-mapping", "NOAA National Geodetic Survey Coastal Mapping Program (shoreline, coastal aerial images and lidar)", "NOAA National Geodetic Survey Coastal Mapping Program (trait de côte, images aériennes côtières et LiDAR)", FED_C, ["Imagery", "Lidar"], [-180, -15.0, 180, 71.5], "Portal",
        credit="NOAA National Geodetic Survey, Remote Sensing Division, Coastal Mapping Program", home="https://shoreline.noaa.gov/", lic=PD[0], licurl=PD[1], note="Shoreline, orthomosaics and lidar of the coasts; the images and lidar can also be found through NOAA's Digital Coast viewer.",
        noteFr="Trait de côte, orthomosaïques et LiDAR des côtes ; les images et le LiDAR se trouvent aussi dans le visualiseur Digital Coast de NOAA.", prio=75, vd="NAVD88", fmt="GeoTIFF / LAZ")
    rec("us-noaa-ngs-emergency-response", "NOAA National Geodetic Survey Emergency Response Imagery (after storms)", "NOAA National Geodetic Survey images d'intervention d'urgence (après les tempêtes)", FED_C, ["Imagery"], [-180, -15.0, 180, 71.5], "Portal",
        credit="NOAA National Geodetic Survey, Emergency Response Imagery", home="https://storms.ngs.noaa.gov/", lic=PD[0], licurl=PD[1], note="Aerial photographs flown after hurricanes and other disasters, for the affected coasts.",
        noteFr="Photographies aériennes prises après les ouragans et autres catastrophes, pour les côtes touchées.", prio=80, fmt="JPEG / GeoTIFF")
    rec("us-usace-ncmp-topobathy", "USACE National Coastal Mapping Program (JALBTCX topobathymetric lidar, via NOAA Digital Coast)", "USACE National Coastal Mapping Program (LiDAR topo-bathymétrique JALBTCX, via NOAA Digital Coast)", FED_C, ["Lidar", "Dem"], [-180, -15.0, 180, 71.5], "Portal",
        credit="U.S. Army Corps of Engineers, Joint Airborne Lidar Bathymetry Technical Center of Expertise (JALBTCX), National Coastal Mapping Program; distributed by NOAA Digital Coast", home="https://www.coast.noaa.gov/digitalcoast/data/jalbtcx.html",
        lic=PD[0], licurl=PD[1], note="Land and shallow-water lidar of the coasts and the Great Lakes, with 1 m terrain models. Download through the Digital Coast data access viewer.", noteFr="LiDAR des côtes et des Grands Lacs (terre et eaux peu profondes) avec des modèles de terrain de 1 m. À télécharger par le visualiseur d'accès aux données de Digital Coast.",
        prio=70, vd="NAVD88", res=1, fmt="LAZ / GeoTIFF")
    rec("us-fsa-aerial-photography", "USDA Farm Service Agency Aerial Photography (NAIP and historical aerial photographs)", "USDA Farm Service Agency photographies aériennes (NAIP et photographies historiques)", FED_C, ["Imagery"], [-180, -15.0, 180, 71.5], "Portal",
        credit="USDA Farm Service Agency, Aerial Photography Field Office", home="https://www.fsa.usda.gov/programs-and-services/aerial-photography/", lic="Public domain (USDA)", licurl="https://www.fsa.usda.gov/programs-and-services/aerial-photography/imagery-programs/naip-imagery/",
        note="The agency page for NAIP and the archive of historical aerial photographs (the NAIP images themselves are listed as a separate automatic record).", noteFr="La page de l'agence pour le NAIP et les archives de photographies aériennes historiques (les images NAIP sont listées dans une fiche automatique séparée).", prio=85, fmt="JPEG 2000 / GeoTIFF")
    # topics only
    def topic(id, name, nameFr, countries, topics, home, credit, note, noteFr, lic=PD[0], licurl=PD[1], prio=60, fmt=""):
        rec(id, name, nameFr, countries, [], FED_BOX if "US" in countries and len(countries) > 1 else [-179.2, 18.8, -66.9, 71.5], "Portal", credit=credit, home=home, lic=lic, licurl=licurl, note=note, noteFr=noteFr, prio=prio, topics=topics, fmt=fmt)
    topic("us-fema-nfhl", "FEMA National Flood Hazard Layer (flood zones, flood insurance rate maps)", "FEMA National Flood Hazard Layer (zones inondables, cartes d'assurance inondation)", FED_C, ["Hazards"], "https://www.fema.gov/flood-maps/national-flood-hazard-layer",
          "Federal Emergency Management Agency (FEMA), National Flood Hazard Layer", "The official flood zones of the United States as map layers and downloads by county; open its page, look up the address or draw the area, and download the layer.",
          "Les zones inondables officielles des États-Unis en couches cartographiques et en téléchargements par comté ; ouvrez la page, cherchez l'adresse ou dessinez la zone et téléchargez la couche.", fmt="shapefile / file geodatabase / web service")
    topic("us-fema-msc", "FEMA Flood Map Service Center (flood maps by address)", "FEMA Flood Map Service Center (cartes d'inondation par adresse)", FED_C, ["Hazards"], "https://msc.fema.gov/portal/home", "Federal Emergency Management Agency (FEMA), Map Service Center",
          "Flood maps, letters of map change and the NFHL data by address or area.", "Cartes d'inondation, lettres de modification de carte et données NFHL par adresse ou zone.", prio=62)
    topic("us-fema-openfema", "FEMA OpenFEMA (hazard, disaster and mitigation data sets)", "FEMA OpenFEMA (jeux de données sur les risques, catastrophes et mesures de prévention)", FED_C, ["Hazards"], "https://www.fema.gov/about/openfema/data-sets", "Federal Emergency Management Agency (FEMA), OpenFEMA",
          "Tabular and map data on disasters, declarations and flood claims.", "Données tabulaires et cartographiques sur les catastrophes, les déclarations et les sinistres d'inondation.", prio=65)
    topic("us-census-tiger", "U.S. Census Bureau TIGER/Line and cartographic boundary files (states, counties, places, roads)", "U.S. Census Bureau fichiers TIGER/Line et limites cartographiques (États, comtés, localités, routes)", FED_C, ["Boundaries"],
          "https://www.census.gov/geographies/mapping-files/time-series/geo/tiger-line-file.html", "U.S. Census Bureau, TIGER/Line Shapefiles", "Administrative and statistical boundaries, roads and water features, by year and by state or county.",
          "Limites administratives et statistiques, routes et cours d'eau, par année et par État ou comté.", fmt="shapefile / geodatabase")
    topic("us-nrcs-geospatial-gateway", "USDA NRCS Geospatial Data Gateway (soils, elevation, imagery, hydrography)", "USDA NRCS Geospatial Data Gateway (sols, altitudes, imagerie, hydrographie)", FED_C, ["Soils", "Hydrography"], "https://datagateway.nrcs.usda.gov/",
          "USDA Natural Resources Conservation Service (NRCS), Geospatial Data Gateway", "Choose a state and county and order soil survey (SSURGO), elevation, imagery and watershed data.", "Choisissez un État et un comté et commandez les sols (SSURGO), altitudes, imagerie et bassins versants.")
    topic("us-nrcs-soil-data-access", "USDA NRCS Soil Data Access and Web Soil Survey (soil maps and properties)", "USDA NRCS Soil Data Access et Web Soil Survey (cartes et propriétés des sols)", FED_C, ["Soils"], "https://sdmdataaccess.nrcs.usda.gov/",
          "USDA Natural Resources Conservation Service (NRCS), Soil Data Access", "Query soil map units and properties for a point or area (web service); Web Soil Survey (websoilsurvey.nrcs.usda.gov) shows the same data as maps and reports.",
          "Interrogez les unités cartographiques et les propriétés des sols pour un point ou une zone (service web) ; Web Soil Survey (websoilsurvey.nrcs.usda.gov) montre les mêmes données en cartes et rapports.", prio=62)
    topic("us-usfs-geodata-clearinghouse", "USDA Forest Service FSGeodata Clearinghouse (national forests, roads, vegetation)", "USDA Forest Service FSGeodata Clearinghouse (forêts nationales, routes, végétation)", ["US", "PR"], ["PublicLands", "LandCover"], "https://data.fs.usda.gov/geodata/",
          "USDA Forest Service, FSGeodata Clearinghouse", "Boundaries of national forests, roads and trails, vegetation and fire data.", "Limites des forêts nationales, routes et sentiers, végétation et données d'incendie.")
    topic("us-blm-geoplatform", "Bureau of Land Management National GeoPlatform (public lands, surveys, minerals)", "Bureau of Land Management National GeoPlatform (terres publiques, arpentage, minéraux)", ["US"], ["PublicLands"], "https://gbp-blm-egis.hub.arcgis.com/",
          "U.S. Bureau of Land Management, National GeoPlatform", "Public land ownership, the public land survey system and surface management.", "Propriété des terres publiques, système d'arpentage des terres publiques et gestion de surface.")
    topic("us-nps-open-data", "National Park Service open data (park boundaries, trails, facilities)", "National Park Service données ouvertes (limites des parcs, sentiers, équipements)", FED_C, ["PublicLands"], "https://public-nps.opendata.arcgis.com/",
          "U.S. National Park Service, open data", "Boundaries of the national parks, trails, buildings and visitor facilities.", "Limites des parcs nationaux, sentiers, bâtiments et équipements pour les visiteurs.")
    topic("us-epa-geospatial", "U.S. EPA geospatial data (facilities, water, air, environmental justice)", "U.S. EPA données géospatiales (installations, eau, air, justice environnementale)", FED_C, ["Environment", "Hydrography"], "https://www.epa.gov/geospatial",
          "U.S. Environmental Protection Agency (EPA), geospatial data", "Layers and downloads of regulated facilities, watersheds, air and water quality.", "Couches et téléchargements des installations réglementées, bassins versants, qualité de l'air et de l'eau.")
    topic("us-hifld-open", "HIFLD Open (critical infrastructure: power, pipelines, hospitals, communications)", "HIFLD Open (infrastructures critiques : électricité, pipelines, hôpitaux, communications)", FED_C, ["Infrastructure"], "https://hifld-geoplatform.hub.arcgis.com/",
          "Homeland Infrastructure Foundation-Level Data (HIFLD) Open, U.S. Department of Homeland Security", "Public layers of infrastructure; some layers are restricted, the page says which.", "Couches publiques d'infrastructures ; certaines couches sont restreintes, la page indique lesquelles.")
    topic("us-mrlc-nlcd", "National Land Cover Database (NLCD, Multi-Resolution Land Characteristics Consortium)", "National Land Cover Database (NLCD, consortium Multi-Resolution Land Characteristics)", FED_C, ["LandCover"], "https://www.mrlc.gov/",
          "Multi-Resolution Land Characteristics (MRLC) Consortium, National Land Cover Database", "30 m land cover, tree canopy and impervious surface maps of the whole country, by year.", "Cartes de 30 m d'occupation du sol, de couvert arboré et de surfaces imperméables de tout le pays, par année.", fmt="GeoTIFF")
    topic("us-usgs-3dhp", "USGS 3D Hydrography Program (rivers, lakes, watersheds)", "USGS 3D Hydrography Program (cours d'eau, lacs, bassins versants)", FED_C, ["Hydrography"], "https://www.usgs.gov/3d-hydrography-program",
          "U.S. Geological Survey, 3D Hydrography Program (National Hydrography Dataset)", "The national river and lake network and watershed boundaries; download by watershed from The National Map downloader.", "Le réseau national de cours d'eau et de lacs et les limites de bassins versants ; téléchargement par bassin depuis le téléchargeur The National Map.")
    topic("us-usgs-topoview", "USGS topoView (historical topographic maps 1880 to today)", "USGS topoView (cartes topographiques historiques de 1880 à aujourd'hui)", FED_C, ["Maps"], "https://ngmdb.usgs.gov/topoview/",
          "U.S. Geological Survey, National Geologic Map Database, topoView", "Scanned historical topographic map sheets, downloadable as GeoTIFF or GeoPDF.", "Feuilles topographiques historiques numérisées, téléchargeables en GeoTIFF ou GeoPDF.", prio=70, fmt="GeoTIFF / GeoPDF")

    # ---------------------------------------------------------------- write
    d = json.load(open(path, encoding="utf-8"))
    mine = {r["id"] for r in OUT}
    keep = [p for p in d["providers"] if p["id"] not in mine]
    # the three state records that were already there get their region (so their rectangle is tested against the state outline)
    regs = {"us-wa-dnr-lidar": "US-WA", "us-or-dogami-lidar": "US-OR", "us-nc-lidar": "US-NC"}
    for i, p in enumerate(keep):
        if p["id"] in regs:
            q = {}
            for k, v in p.items():
                q[k] = v
                if k == "kinds" and "region" not in p:
                    q["region"] = regs[p["id"]]
            q["priority"] = 10          # the state's LiDAR page comes before its general portal (priority 20)
            keep[i] = q
    chk = {
        "us-usgs-3dep-ept": "2026-12-22 resources.geojson answered (8.8 MB, 2,287 projects; project MA_CentralEastern_1_2021 covers the Rutland area); its ept.json answered HTTP 200",
        "us-usgs-3dep-dem1m": "2026-12-22 products answered for a box around Rutland (15 tiles) and, on 2026-12-20, for an Austin box",
        "us-usgs-3dep-dem13": "2026-12-22 tile n43w072 answered HTTP 200",
    }
    for p in keep:
        if p["id"] in chk:
            p["checked"] = chk[p["id"]]
    d["providers"] = keep + OUT
    ids = [p["id"] for p in d["providers"]]
    assert len(ids) == len(set(ids)), [i for i in ids if ids.count(i) > 1]
    open(path, "w", encoding="utf-8", newline="").write(json.dumps(d, ensure_ascii=False, indent=1))
    print(len(OUT), "records written;", len(d["providers"]), "providers")


main()
