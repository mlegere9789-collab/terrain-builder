#!/usr/bin/env python3
"""A small COPC file whose LAS header bounds are zero (what copclib 2.6 writes unless the bounds are set; QC-11 m-8).

    python3 tools/CrsRef/gen_fixs_copc.py <out.copc.laz>        (needs numpy and copclib)

3,000 points of a gentle surface in a 100 x 100 m square around UTM zone 31N (500000, 5700000), 3 octree levels."""
import math, sys
import numpy as np
import copclib as copc

path = sys.argv[1]
rng = np.random.default_rng(5)
n = 3000
X = 500000.0 + rng.uniform(-50, 50, n)
Y = 5700000.0 + rng.uniform(-50, 50, n)
Z = 120.0 + 0.02 * (X - 500000.0) + 0.01 * (Y - 5700000.0)
wkt = 'PROJCS["WGS 84 / UTM zone 31N",GEOGCS["WGS 84",DATUM["WGS_1984",SPHEROID["WGS 84",6378137,298.257223563,AUTHORITY["EPSG","7030"]],AUTHORITY["EPSG","6326"]],PRIMEM["Greenwich",0,AUTHORITY["EPSG","8901"]],UNIT["degree",0.0174532925199433,AUTHORITY["EPSG","9122"]],AUTHORITY["EPSG","4326"]],PROJECTION["Transverse_Mercator"],PARAMETER["latitude_of_origin",0],PARAMETER["central_meridian",3],PARAMETER["scale_factor",0.9996],PARAMETER["false_easting",500000],PARAMETER["false_northing",0],UNIT["metre",1,AUTHORITY["EPSG","9001"]],AXIS["Easting",EAST],AXIS["Northing",NORTH],AUTHORITY["EPSG","32631"]]'
off = copc.Vector3(math.floor(X.min()), math.floor(Y.min()), math.floor(Z.min()))
cfg = copc.CopcConfigWriter(6, copc.Vector3(0.001, 0.001, 0.001), off, wkt)
mn = np.array([X.min(), Y.min(), Z.min()]); mx = np.array([X.max(), Y.max(), Z.max()])
ctr = (mn + mx) / 2.0
half = float((mx - mn).max() / 2.0) * 1.001 + 1e-6
cfg.copc_info.center_x, cfg.copc_info.center_y, cfg.copc_info.center_z = float(ctr[0]), float(ctr[1]), float(ctr[2])
cfg.copc_info.halfsize = half
# the header bounds are deliberately NOT set: they stay zero
w = copc.FileWriter(path, cfg)


def add(key, ids):
    if len(ids) == 0:
        return
    pts = copc.Points(6)
    for i in ids:
        p = pts.CreatePoint()
        p.x = float(X[i]); p.y = float(Y[i]); p.z = float(Z[i]); p.classification = 2; p.return_number = 1; p.number_of_returns = 1
        pts.AddPoint(p)
    w.AddNode(key, pts)


idx = np.arange(n)
rng.shuffle(idx)
n0 = n // 10
add(copc.VoxelKey(0, 0, 0, 0), idx[:n0])
rest = idx[n0:]
ix = np.clip(((X[rest] - (ctr[0] - half)) / (2 * half) * 2).astype(int), 0, 1)
iy = np.clip(((Y[rest] - (ctr[1] - half)) / (2 * half) * 2).astype(int), 0, 1)
iz = np.clip(((Z[rest] - (ctr[2] - half)) / (2 * half) * 2).astype(int), 0, 1)
groups = {}
for k in range(len(rest)):
    groups.setdefault((ix[k], iy[k], iz[k]), []).append(rest[k])
for (a, b, c), ids in groups.items():
    add(copc.VoxelKey(1, int(a), int(b), int(c)), ids)
w.Close()
print("wrote", path)
