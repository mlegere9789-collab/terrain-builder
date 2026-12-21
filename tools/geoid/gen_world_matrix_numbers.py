#!/usr/bin/env python3
"""Writes tests/Terra.Tests.Unit/Geodesy/Data/world_matrix_proj_numbers.csv: for every place of world_matrix_cases.csv whose height conversion runs on this machine, the geoid height N that
PROJ (pyproj, vgridshift) gives at the place from the model the conversion uses: the world geoid EGM96 (the embedded grid world_nga_EGM96_15.tif, which PROJ reads: its values are identical to
those of the PROJ-data file, see world_geoid_proj_reference.csv) for "ok" and "approx" places, the fixture grid of the folder national_grids for "ready:<file>" places. Places that need a download
have no number here (the test of the matrix checks that they are refused, naming the grid).
Usage: gen_world_matrix_numbers.py <cases.csv> <embedded EGM96 tif> <national_grids folder> <out.csv>      (absolute paths: PROJ does not search relative ones)"""
import sys, os
from pyproj import Transformer
cases, egm, ngdir, out = sys.argv[1:5]
def shifter(path):
    return Transformer.from_pipeline('+proj=pipeline +step +proj=vgridshift +grids=%s +multiplier=1' % os.path.abspath(path))
egm_t = shifter(egm)
cache = {}
rows = ['# N = geoid height in metres from PROJ %s vgridshift (bilinear) at the place of the case; the model is the one the conversion uses there (EGM96 or the fixture grid). h = H + N.' % __import__('pyproj').proj_version_str, 'name,lon,lat,model,N']
for line in open(cases).read().splitlines()[1:]:
    f = line.split(',')
    name, lon, lat, expect = f[0], float(f[3]), float(f[4]), f[9]
    if expect == 'ok' or expect.startswith('approx'):
        model, t = 'EGM96', egm_t
    elif expect.startswith('ready:'):
        model = expect[len('ready:'):]
        t = cache.setdefault(model, shifter(os.path.join(ngdir, model)))
    else:
        continue
    rows.append('%s,%r,%r,%s,%.6f' % (name, lon, lat, model, t.transform(lon, lat, 0.0)[2]))
open(out, 'w', newline='\n').write('\n'.join(rows) + '\n')
print(len(rows) - 2, 'places')
