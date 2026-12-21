#!/usr/bin/env python3
"""Writes a CSV of PROJ (pyproj) reference points for CRS that Terra implemented after the first sweep: for each CRS three or more points inside its area of use, longitude/latitude (WGS 84) and the x, y that PROJ gives.
Usage: gen_projection_reference.py <out.csv> <epsg code> [<epsg code> ...]   (the tests of tests/Terra.Tests.Unit/Geodesy replay it; tolerance 5 cm)"""
import sys, warnings
warnings.simplefilter('ignore')
from pyproj import CRS, Transformer
out = sys.argv[1]
lines = ['# PROJ %s: EPSG:4326 (lon, lat) -> the CRS (x, y); the points are the centre of the area of use and offsets of 0.02 / 0.05 degrees' % __import__('pyproj').proj_version_str, 'code,lon,lat,x,y']
for code in sys.argv[2:]:
    c = CRS.from_epsg(int(code))
    w, s, e, n = c.area_of_use.bounds
    cx, cy = (w + e) / 2.0, (s + n) / 2.0
    t = Transformer.from_crs('EPSG:4326', c, always_xy=True)
    for dx, dy in ((0, 0), (0.02, 0.0), (-0.02, 0.03), (0.05, -0.05), (-0.04, -0.02)):
        lon, lat = cx + dx, cy + dy
        x, y = t.transform(lon, lat)
        lines.append('%s,%.8f,%.8f,%.4f,%.4f' % (code, lon, lat, x, y))
open(out, 'w', newline='\n').write('\n'.join(lines) + '\n')
print(len(lines) - 2, 'points')
