#!/usr/bin/env python3
"""Writes tests/Terra.Tests.Unit/Geodesy/Data/world_matrix_cases.csv: one synthetic tile per coordinate system / height system, placed with PROJ (pyproj) at a labelled place.
Columns: name,crs,vertical,lon,lat,x,y,cell,model_crs,expect   (x, y = the tile centre in crs; for a geographic crs the cell is in degrees and model_crs names the metric system of the model)
expect: ok | download:<file> (a national grid of the catalogue is needed) | ready:<file> (the test copies the fixture grid first)"""
import sys
from pyproj import Transformer
C = [
 ("UTM north (Utrecht)", "EPSG:32631", "", 5.12, 52.09, "ok"),
 ("UTM south (Valparaiso)", "EPSG:32719", "", -71.62, -33.05, "ok"),
 ("UTM south (Nairobi)", "EPSG:32737", "", 36.82, -1.29, "ok"),
 ("UTM south, GDA2020 (Sydney)", "EPSG:7856", "EPSG:5711", 151.2, -33.87, "download:au_ga_AUSGeoid2020_20180201.tif"),
 ("State plane in US survey feet (Austin)", "EPSG:2277", "EPSG:6360", -97.74, 30.27, "download:us_noaa_g2018u0.tif"),
 ("State plane in US survey feet (New York)", "EPSG:2263", "EPSG:6360", -73.95, 40.7, "download:us_noaa_g2018u0.tif"),
 ("National grid in metres (RD New, Utrecht)", "EPSG:28992", "EPSG:5709", 5.12, 52.09, "download:nl_nsgi_nlgeo2018.tif"),
 ("Compound CRS (RD New + NAP height)", "EPSG:28992+5709", "", 5.12, 52.09, "download:nl_nsgi_nlgeo2018.tif"),
 ("Geographic CRS in degrees (Kyoto)", "EPSG:4326", "", 135.77, 35.01, "ok"),
 ("Polar stereographic south (Ross Island)", "EPSG:3031", "", 166.67, -77.85, "ok"),
 ("Polar stereographic north (Greenland)", "EPSG:3413", "", -45.0, 70.0, "ok"),
 ("Lambert (Brussels)", "EPSG:31370", "", 4.35, 50.85, "ok"),
 ("Lambert, Statistics Canada (Ottawa)", "EPSG:3347", "EPSG:6647", -75.7, 45.4, "download:ca_nrc_CGG2013n83.tif"),
 ("Transverse Mercator (London)", "EPSG:27700", "EPSG:5701", -0.12, 51.5, "download:uk_os_OSGM15_GB.tif"),
 ("Transverse Mercator (Wellington)", "EPSG:2193", "EPSG:7839", 174.78, -41.29, "download:nz_linz_nzgeoid2016.tif"),
 ("Oblique Mercator (Bern)", "EPSG:2056", "EPSG:5729", 7.45, 46.95, "download:ch_swisstopo_chgeo2004_ETRS89_LHN95.tif"),
 ("LAEA (Madrid)", "EPSG:3035", "", -3.7, 40.42, "ok"),
 ("Hotine/EOV (Budapest)", "EPSG:23700", "EPSG:5705", 19.04, 47.5, "approx:hu_bme_geoid2014.tif"),
 ("Gauss-Kruger (Wuhan)", "EPSG:4547", "", 114.3, 30.6, "ok"),
 ("Plane rectangular (Kyoto)", "EPSG:6674", "EPSG:6695", 135.77, 35.01, "ready:jp_gsi_gsigeo2011.tif"),
 ("UTM SIRGAS (Sao Paulo)", "EPSG:31983", "EPSG:5714", -46.63, -23.55, "approx"),
 ("Polyconic (Brasilia)", "EPSG:5880", "", -47.9, -15.8, "ok"),
 ("Albers (Anchorage)", "EPSG:3338", "EPSG:5703", -149.9, 61.2, "download:us_noaa_geoid06_ak.tif"),
 ("UTM north, NAVD88 (Mexico City)", "EPSG:32614", "EPSG:5703", -99.13, 19.43, "ready:mx_inegi_ggm10.tif"),
 ("UTM south, SA LLD (Cape Town)", "EPSG:32734", "EPSG:9279", 18.42, -33.92, "ready:za_cdngi_sageoid2010.tif"),
 ("EGM96 stated (Nairobi)", "EPSG:32737", "EPSG:5773", 36.82, -1.29, "ok"),
 # BORDER places (QC10-03): the land of a neighbour of the country whose national model comes with Terra, a few kilometres from it. The place decides: the world geoid, never the national model of the neighbour
 ("Border: Geneva (Switzerland)", "EPSG:2056", "", 6.14, 46.20, "ok"),
 ("Border: Basel (Switzerland)", "EPSG:2056", "", 7.58, 47.56, "ok"),
 ("Border: Kehl (Germany)", "EPSG:25832", "", 7.82, 48.57, "ok"),
 ("Border: Luxembourg (south-west)", "EPSG:2169", "", 5.90, 49.50, "ok"),
 ("Border: Irun (Spain)", "EPSG:25830", "", -1.79, 43.34, "ok"),
 ("Border: Ventimiglia (Italy)", "EPSG:32632", "", 7.60, 43.79, "ok"),
 ("Border: Monaco", "EPSG:32632", "", 7.42, 43.74, "ok"),
 ("Border: Andorra la Vella", "EPSG:32631", "", 1.52, 42.51, "ok"),
 ("Border: Mouscron (Belgium)", "EPSG:3812", "", 3.22, 50.74, "ok"),
]
rows = ['name,crs,vertical,lon,lat,x,y,cell,model_crs,expect']
for name, crs, vert, lon, lat, exp in C:
    base = crs.split('+')[0]
    x, y = Transformer.from_crs('EPSG:4326', base, always_xy=True).transform(lon, lat)
    geo = base == 'EPSG:4326'
    model = ''
    if geo:
        zone = int((lon + 180) // 6) + 1
        model = 'EPSG:%d' % ((32600 if lat >= 0 else 32700) + zone)
    cell = 2e-5 if geo else 2.0
    rows.append('%s,%s,%s,%s,%s,%.6f,%.6f,%r,%s,%s' % (name.replace(',', ';'), crs, vert, lon, lat, x, y, cell, model, exp))
open(sys.argv[1], 'w', newline='\n').write('\n'.join(rows) + '\n')
print(len(C), 'cases')
