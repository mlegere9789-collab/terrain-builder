#!/usr/bin/env python3
"""Reference points for the 26 EPSG coordinate systems that fix round Q implemented (tests/Terra.Tests.Unit/FixQ replay the file).

    python3 tools/CrsRef/gen_fixq_reference.py <out.csv>

Columns: code, mode, lon, lat, x, y.
  mode "wgs84"  lon/lat are WGS 84, x/y are PROJ's answer for EPSG:4326 -> the CRS (PROJ 9.8.1 without grids, as the sweep of sweep_vs_proj.py): the 20 CRS that PROJ can transform to
                (Azimuthal Equidistant 27701-27707, Guam 3993, Modified Azimuthal Equidistant 3295, Krovak Modified 5224 5225 5515 5516, Laborde 8441 29701, New Zealand
                Map Grid 27200, Hyperbolic Cassini-Soldner 3139, Local Orthographic 10622). Points: 3 random inside the area of use and the four corners inset 4 %
                (random.Random(4242 + code)), plus points near the origin and far from it.
  mode "own"    lon/lat are in the CRS's own geographic CRS (no datum shift), x/y are PROJ's answer for the same method built from a PROJ string, because PROJ has no
                string for the EPSG method itself:
                  Bonne (South Orientated) 2963 5017      PROJ `bonne` with +axis=swu (southing, westing = minus northing, minus easting)
                  Polar Stereographic variant C 2985 2986 PROJ `stere` (variant B, the false origin at the pole) with the northing counted from the standard parallel
                                                          (rhoF is PROJ's own northing of the point (standard parallel, longitude of origin))
                  Transverse Mercator Zoned Grid 32600 32700   PROJ's UTM zone of the point, the zone number times 1 000 000 added to the easting (the EPSG definition of the method)
No PROJ reference exists for Lambert Conic Near-Conformal (22700) and Tunisia Mining Grid (22300): their tests use the worked example of EPSG Guidance Note 7-2 (22700)
and the formulas (22300), see FixQProjectionTests."""
import math, random, sys, warnings
warnings.simplefilter("ignore")
import pyproj
from pyproj import CRS, Transformer

OUT = sys.argv[1]
PROJ_CODES = [27701, 27702, 27703, 27704, 27705, 27706, 27707, 3993, 3295, 5224, 5225, 5515, 5516, 8441, 29701, 27200, 3139, 10622]


def box(code):
    a = CRS.from_epsg(code).area_of_use
    w, s, e, n = a.west, a.south, a.east, a.north
    if w > e:
        e += 360
    return w, s, e, n


def norm(lon):
    return ((lon + 180) % 360) - 180


def points(code, extra=()):
    w, s, e, n = box(code)
    rnd = random.Random(4242 + code)
    pts = []
    for _ in range(3):
        pts.append((norm(rnd.uniform(w, e)), rnd.uniform(s, n)))
    dx, dy = 0.04 * (e - w), 0.04 * (n - s)
    for cx, cy in ((w + dx, s + dy), (e - dx, s + dy), (w + dx, n - dy), (e - dx, n - dy)):
        pts.append((norm(cx), cy))
    pts += list(extra)
    return pts


rows = []
for code in PROJ_CODES:
    cr = CRS.from_epsg(code)
    t = Transformer.from_crs(4326, cr, always_xy=True)
    w, s, e, n = box(code)
    cx, cy = norm((w + e) / 2.0), (s + n) / 2.0
    extra = [(cx, cy), (norm(cx + 0.01), cy + 0.01), (norm(cx - 0.05), cy - 0.04)]
    if code in range(27701, 27708):
        # far from the centre of the zone: the geodesic is long there (the closed form of a series would not do)
        extra += [(norm(cx + 0.45 * (e - w)), cy), (norm(cx - 0.45 * (e - w)), cy), (cx, max(-89.9, min(89.9, cy + 0.4 * (n - s)))), (cx, max(-89.9, min(89.9, cy - 0.4 * (n - s))))]
    for lon, lat in points(code, extra):
        x, y = t.transform(lon, lat)[:2]
        if math.isfinite(x) and math.isfinite(y):
            rows.append((code, "wgs84", lon, lat, x, y))

# Bonne (South Orientated): PROJ bonne with swu axes on Bessel
bonne = Transformer.from_crs("+proj=longlat +ellps=bessel +no_defs", "+proj=bonne +lat_1=39.666666666667 +lon_0=-8.131906111111 +ellps=bessel +axis=swu +no_defs", always_xy=True)
for lon, lat in points(5017, [(-8.131906111111, 39.666666666667), (-9.142685, 38.736946), (-7.0, 41.5)]):
    x, y = bonne.transform(lon, lat)[:2]
    rows.append((5017, "own", lon, lat, x, y))
    rows.append((2963, "own", lon + 9.131906111111, lat, x, y))   # the same point in the Lisbon-meridian geographic CRS (EPSG:4904)

# Polar Stereographic variant C: PROJ stere variant B, northing counted from the standard parallel
for code, pa in ((2985, "+ellps=intl"), (2986, "+ellps=intl")):
    stereB = Transformer.from_crs("+proj=longlat " + pa + " +no_defs", "+proj=stere +lat_0=-90 +lat_ts=-67 +lon_0=140 +x_0=300000 +y_0=200000 " + pa + " +no_defs", always_xy=True)
    nf = stereB.transform(140.0, -67.0)[1]          # PROJ's northing of the intersection of the standard parallel and the longitude of origin
    for lon, lat in points(code, [(140.07140001, -66.605227791), (140.0, -67.0), (141.0, -66.3), (137.0, -66.0)]):
        x, y = stereB.transform(lon, lat)[:2]
        rows.append((code, "own", lon, lat, x, y - (nf - 200000.0)))

# Transverse Mercator Zoned Grid System: UTM with the zone number in the easting
for code, south in ((32600, False), (32700, True)):
    extra = [(-180.0, 10.0 if not south else -10.0), (-174.0, 10.0 if not south else -10.0), (179.999, 30.0 if not south else -30.0), (3.0, 45.0 if not south else -45.0), (0.0, 0.5 if not south else -0.5), (-0.0001, 20.0 if not south else -20.0), (12.0, 56.0 if not south else -44.0)]
    for lon, lat in points(code, extra):
        zone = int(math.floor((lon + 180.0) / 6.0 + 1e-12)) + 1
        zone = min(60, max(1, zone))
        u = Transformer.from_crs(4326, 32600 + zone if not south else 32700 + zone, always_xy=True)
        x, y = u.transform(lon, lat)[:2]
        rows.append((code, "own", lon, lat, x + zone * 1000000.0, y))

with open(OUT, "w", newline="\n") as f:
    f.write("# fix round Q (tools/CrsRef/gen_fixq_reference.py): PROJ %s reference points for the 26 EPSG CRS that were not implemented before; see the docstring of the tool for what each mode is\n" % pyproj.proj_version_str)
    f.write("code,mode,lon,lat,x,y\n")
    for code, mode, lon, lat, x, y in rows:
        f.write("%d,%s,%.9f,%.9f,%.5f,%.5f\n" % (code, mode, lon, lat, x, y))
print(len(rows), "points")
