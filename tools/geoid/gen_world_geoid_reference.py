#!/usr/bin/env python3
"""Independent reference values for the embedded EGM96 grid: PROJ (pyproj) vgridshift on the PROJ-data grid us_nga_egm96_15.tif
(the same NGA data, read and interpolated by PROJ's own code: bilinear).  Usage: gen_world_geoid_reference.py <us_nga_egm96_15.tif> <out.csv>
Columns: label,lon,lat,N_metres  (N = geoid height above the WGS 84 ellipsoid: H = h - N)."""
import sys, random
from pyproj import Transformer
grid, out = sys.argv[1], sys.argv[2]
t = Transformer.from_pipeline('+proj=pipeline +step +proj=vgridshift +grids=%s +multiplier=1' % grid)
def N(lon, lat):
    # forward gives z - N*multiplier in PROJ's convention: z=0 -> -N or +N; the sign is fixed below with a known value
    return t.transform(lon, lat, 0.0, direction='FORWARD')[2]
sign = 1.0 if N(0.0, 0.0) > 0 else -1.0   # EGM96 at (0, 0) is +17.16 m
fixed = [('null island', 0, 0), ('north pole', 0, 90), ('south pole', 0, -90), ('north pole lon 120', 120, 90), ('south pole lon -75', -75, -90),
         ('antimeridian west side', -180, 0), ('antimeridian east side', 180, 0), ('just west of antimeridian', 179.9, -17.0), ('just east of antimeridian', -179.9, -17.0),
         ('last column to wrap', 179.9, 65.0), ('first column', -179.9, 65.0), ('Valparaiso', -71.62, -33.05), ('Utrecht', 5.12, 52.09), ('Nairobi', 36.82, -1.29),
         ('Kyoto', 135.77, 35.01), ('Bern', 7.45, 46.95), ('Austin', -97.74, 30.27), ('Ulaanbaatar', 106.92, 47.92), ('Reykjavik', -21.9, 64.15),
         ('Himalaya (Everest)', 86.93, 27.99), ('Andes', -68.0, -22.0), ('Papua New Guinea', 145.0, -6.0), ('Indian ocean (geoid low)', 78.0, -0.5),
         ('mid-Atlantic', -30.0, 20.0), ('Pacific', -150.0, 0.0), ('Antarctica', 0.0, -80.0), ('Svalbard', 15.6, 78.2), ('Fiji', 178.0, -18.0), ('Aleutians', -179.0, 51.5),
         ('Sydney', 151.2, -33.87), ('Cape Town', 18.42, -33.92), ('Paris', 2.35, 48.85), ('Ajaccio', 8.74, 41.92)]
rnd = random.Random(20240601)
pts = list(fixed)
for i in range(60):
    pts.append(('random %02d' % i, round(rnd.uniform(-180, 180), 4), round(rnd.uniform(-90, 90), 4)))
with open(out, 'w', newline='\n') as f:
    f.write('# Reference values: PROJ %s (pyproj) vgridshift on us_nga_egm96_15.tif (NGA EGM96 15-minute grid, PROJ-data); bilinear. N = geoid height in metres, H = h - N.\n' % __import__('pyproj').proj_version_str)
    f.write('label,lon,lat,N\n')
    for l, lon, lat in pts:
        f.write('%s,%r,%r,%.6f\n' % (l, float(lon), float(lat), sign * N(lon, lat)))
print(len(pts), 'points; sign', sign)
