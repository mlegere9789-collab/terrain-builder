#!/usr/bin/env python3
"""Reference values of real national geoid grids (PROJ vgridshift on the PROJ-data file) and a small integer-encoded grid with SCALE/OFFSET metadata.
Usage: gen_national_grid_reference.py <folder with the .tif files> (writes national_grids_proj_reference.csv and int_scaled_grid.tif next to them)"""
import sys, os, random, gzip
import numpy as np, tifffile
from pyproj import Transformer
d = sys.argv[1]
cat = {l.split('\t')[0]: l.split('\t') for l in gzip.open(os.path.join(os.path.dirname(__file__), '..', '..', 'src', 'Terra.Geodesy', 'geoid_catalog.tsv.gz'), 'rt') if not l.startswith('#')}
rnd = random.Random(11)
lines = ['# PROJ %s vgridshift on the PROJ-data grids in this folder; N in metres (height above the ellipsoid minus height above the datum)' % __import__('pyproj').proj_version_str, 'file,vertical,lon,lat,N']
for f in sorted(x for x in os.listdir(d) if x.endswith('.tif') and x in cat):
    row = cat[f]
    ring = [tuple(map(float, p.split())) for p in row[11].split(';')[0].split(',')]
    xs = [p[0] for p in ring]; ys = [p[1] for p in ring]
    t = Transformer.from_pipeline('+proj=pipeline +step +proj=vgridshift +grids=%s +multiplier=1' % os.path.abspath(os.path.join(d, f)))
    n = 0
    while n < 30:
        lon = rnd.uniform(min(xs), max(xs)); lat = rnd.uniform(min(ys), max(ys))
        z = t.transform(lon, lat, 0.0)[2]
        if z != z or abs(z) > 1e6:
            continue
        lines.append('%s,EPSG:%s,%.6f,%.6f,%.6f' % (f, row[4], lon, lat, z)); n += 1
open(os.path.join(d, 'national_grids_proj_reference.csv'), 'w', newline='\n').write('\n'.join(lines) + '\n')
# an integer grid in millimetres with SCALE 0.001 and an OFFSET: 6 columns x 5 rows, 1 degree steps, lon 10..15, lat 40 (top) .. 36, pixel-is-point
vals = np.array([[(c * 1000 + r * 37 - 12000) for c in range(6)] for r in range(5)], dtype=np.int32)
meta = '<GDALMetadata>\n  <Item name="OFFSET" sample="0" role="offset">0.5</Item>\n  <Item name="SCALE" sample="0" role="scale">0.001</Item>\n</GDALMetadata>'
tifffile.imwrite(os.path.join(d, 'int_scaled_grid.tif'), vals, tile=(16, 16), compression='deflate', photometric='minisblack', metadata=None,
                 extratags=[(33550, 'd', 3, (1.0, 1.0, 0.0), True), (33922, 'd', 6, (0.0, 0.0, 0.0, 10.0, 40.0, 0.0), True), (34735, 'H', 16, (1, 1, 0, 3, 1024, 0, 1, 2, 1025, 0, 1, 2, 2048, 0, 1, 4326), True), (42112, 's', 0, meta, True)])
print('ok')
