#!/usr/bin/env python3
"""Reference values for Terra.Geodesy.GeodesicSolver from Karney's algorithm (GeographicLib as built into PROJ, pyproj.Geod).

    python3 tools/CrsRef/gen_geodesic_reference.py <out.csv>

kind "inv": ellipsoid, lat1, lon1, lat2, lon2 -> s12 (m), azi1, azi2 (degrees clockwise from north)
kind "dir": ellipsoid, lat1, lon1, azi1, s12 -> lat2, lon2, azi2
Ellipsoids: WGS84, Clarke 1866 (Guam) and International 1924 (Equi7 and the Laborde and NZ grids use these); cases: random world pairs, short lines, meridians, the
equator, lines through the poles, and pairs close to antipodal (the hard case of Vincenty's iteration)."""
import random, sys, warnings
warnings.simplefilter("ignore")
import pyproj

ELL = {"WGS84": (6378137.0, 298.257223563), "Clarke1866": (6378206.4, 294.9786982138982), "Intl1924": (6378388.0, 297.0)}
rnd = random.Random(20261221)
rows = []


def lon_wrap(x):
    return ((x + 180.0) % 360.0) - 180.0


for name, (a, rf) in ELL.items():
    g = pyproj.Geod(a=a, rf=rf)
    pairs = []
    for _ in range(120):
        pairs.append((rnd.uniform(-90, 90), rnd.uniform(-180, 180), rnd.uniform(-90, 90), rnd.uniform(-180, 180)))
    for _ in range(40):   # short lines
        la, lo = rnd.uniform(-85, 85), rnd.uniform(-180, 180)
        pairs.append((la, lo, la + rnd.uniform(-0.01, 0.01), lon_wrap(lo + rnd.uniform(-0.01, 0.01))))
    for _ in range(25):   # medium lines (the extent of a national grid)
        la, lo = rnd.uniform(-80, 80), rnd.uniform(-180, 180)
        pairs.append((la, lo, max(-89.0, min(89.0, la + rnd.uniform(-8, 8))), lon_wrap(lo + rnd.uniform(-12, 12))))
    for la in (-60.0, -30.0, 0.0, 10.0, 45.0, 80.0):   # meridians and the equator
        pairs.append((la, 10.0, la + 20.0 if la < 60 else 89.0, 10.0))
    for lo in (0.0, 45.0, 120.0, -170.0):
        pairs.append((0.0, lo, 0.0, lon_wrap(lo + 90.0)))
    pairs += [(80.0, 20.0, 80.0, -160.0), (-85.0, 0.0, -85.0, 180.0), (89.9, 10.0, -89.9, 10.0), (90.0, 0.0, 10.0, 33.0), (-90.0, 0.0, -10.0, 33.0), (30.0, 40.0, 30.0, 40.0001)]
    for _ in range(25):   # close to antipodal, 0.05 to 3 degrees off
        la, lo = rnd.uniform(-70, 70), rnd.uniform(-180, 180)
        off = rnd.uniform(0.05, 3.0)
        pairs.append((la, lo, -la + off * rnd.uniform(-1, 1), lon_wrap(lo + 180.0 + off * rnd.uniform(-1, 1))))
    pairs += [(1e-9, 0.0, -1e-9, 90.0), (0.0, 0.0, 1e-3, 90.0), (1e-9, 10.0, -1e-9, 179.0), (0.0, 20.0, 0.0, 199.5), (0.0, 20.0, 0.0, 199.9), (0.0, 0.0, 0.0, 179.9), (0.0, 0.0, 0.0, -90.0), (0.0, 0.0, 0.0, 0.0001)]
    for la1, lo1, la2, lo2 in pairs:
        az1, back, s = g.inv(lo1, la1, lo2, la2)
        az2 = lon_wrap(back + 180.0)   # pyproj returns the back azimuth (the direction from the second point to the first): the arrival azimuth is half a circle from it
        rows.append(("inv", name, la1, lo1, la2, lo2, s, az1, az2))
    for _ in range(150):
        la1, lo1 = rnd.uniform(-89, 89), rnd.uniform(-180, 180)
        az, s = rnd.uniform(-180, 180), rnd.choice((rnd.uniform(1, 1000), rnd.uniform(1e3, 3e5), rnd.uniform(3e5, 1.9e7)))
        lo2, la2, back = g.fwd(lo1, la1, az, s)
        az2 = lon_wrap(back + 180.0)
        rows.append(("dir", name, la1, lo1, az, s, la2, lo2, az2))

with open(sys.argv[1], "w", newline="\n") as f:
    f.write("# fix round Q (tools/CrsRef/gen_geodesic_reference.py): Karney's geodesic algorithm as built into PROJ %s (pyproj %s); inv: lat1,lon1,lat2,lon2 -> s12,azi1,azi2; dir: lat1,lon1,azi1,s12 -> lat2,lon2,azi2\n" % (pyproj.proj_version_str, pyproj.__version__))
    f.write("kind,ellipsoid,a,b,c,d,r1,r2,r3\n")
    for r in rows:
        f.write("%s,%s,%.12f,%.12f,%.12f,%.12f,%.12f,%.12f,%.12f\n" % r)
print(len(rows), "rows")
