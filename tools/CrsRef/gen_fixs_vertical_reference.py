#!/usr/bin/env python3
"""PROJ reference for the transformation pipeline sweep of fix round S (QC-11 B-1): every combination of

    horizontal datum shift (legacy datum <-> WGS 84-compatible frame <-> legacy datum)  x  vertical datum (EGM96 height, EPSG:5773)  x  2D / 3D / compound end.

    python3 tools/CrsRef/gen_fixs_vertical_reference.py <PROJ-data directory holding us_nga_egm96_15.tif> <out.csv>

Columns: kind, src, dst, x, y, z, ox, oy, oz   (PROJ 9.8.1, pyproj 3.8.0, always_xy; z in metres).
  kind  4979>cmp      geographic 3D WGS 84 -> compound (horizontal + EGM96 height)
        cmp>4979      the inverse
        4979>2d       geographic 3D -> the 2D projected CRS: PROJ leaves z untouched
        2d>4979       the 2D projected CRS (with a z) -> geographic 3D: z untouched
        cmp>cmp       compound -> compound of another datum (areas of use overlap at the point)
        cmp>2d        compound -> the 2D projected CRS of another datum: z untouched
Every ellipsoidal height is 100 m. The point of a pair is the centre of the intersection of the two areas of use, inset 25 %."""
import sys, warnings
warnings.simplefilter("ignore")
import pyproj
from pyproj import CRS, Transformer

pyproj.datadir.append_data_dir(sys.argv[1])
OUT = sys.argv[2]
H = [28992, 27700, 2056, 31468, 5514, 21037, 22992, 2039, 32633, 3067, 2277, 6677, 31983, 5070, 2193, 7856, 2180, 27200, 3857, 32718, 25832, 31370, 2154, 3006, 26917, 22275, 32760, 4326, 4258, 3395]


def area(code):
    a = CRS.from_epsg(code).area_of_use
    w, s, e, n = a.west, a.south, a.east, a.north
    return w, s, e, n


def centre(boxes):
    w = max(b[0] for b in boxes); s = max(b[1] for b in boxes); e = min(b[2] for b in boxes); n = min(b[3] for b in boxes)
    if w >= e or s >= n:
        return None
    return (w + e) / 2.0, (s + n) / 2.0


def fmt(v):
    return repr(float(v))


rows = []


def tr(a, b):
    return Transformer.from_crs(a, b, always_xy=True)


def emit(kind, a, b, x, y, z):
    ox, oy, oz = tr(a, b).transform(x, y, z)
    rows.append((kind, a, b, x, y, z, ox, oy, oz))


for code in H:
    c = centre([area(code)])
    if c is None:
        continue
    lon, lat = c
    A = "EPSG:%d" % code
    flat = CRS.from_epsg(code).is_geographic
    cmp_ = A + "+5773" if not flat else None
    if cmp_ is None:
        continue
    emit("4979>cmp", "EPSG:4979", cmp_, lon, lat, 100.0)
    x, y, _ = tr("EPSG:4979", A).transform(lon, lat, 100.0)
    emit("cmp>4979", cmp_, "EPSG:4979", x, y, 100.0)
    emit("4979>2d", "EPSG:4979", A, lon, lat, 100.0)
    emit("2d>4979", A, "EPSG:4979", x, y, 100.0)
for a in H:
    for b in H:
        if a == b:
            continue
        ca, cb = CRS.from_epsg(a), CRS.from_epsg(b)
        if ca.is_geographic or cb.is_geographic:
            continue
        c = centre([area(a), area(b)])
        if c is None:
            continue
        # inset: take the centre of the intersection
        lon, lat = c
        A, B = "EPSG:%d" % a, "EPSG:%d" % b
        x, y, _ = tr("EPSG:4979", A).transform(lon, lat, 100.0)
        emit("cmp>cmp", A + "+5773", B + "+5773", x, y, 100.0)
        emit("cmp>2d", A + "+5773", B, x, y, 100.0)
with open(OUT, "w") as f:
    f.write("# PROJ 9.8.1 / pyproj 3.8.0; tools/CrsRef/gen_fixs_vertical_reference.py; z in metres, always_xy\n")
    f.write("kind,src,dst,x,y,z,ox,oy,oz\n")
    for r in rows:
        f.write(",".join([r[0], r[1], r[2]] + [fmt(v) for v in r[3:]]) + "\n")
print(len(rows), "rows")
