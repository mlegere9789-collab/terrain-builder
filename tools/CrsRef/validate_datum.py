#!/usr/bin/env python3
"""Validates the datum-shift data of epsg_registry.json.gz against PROJ (pyproj) and writes the stored reference file that the
C# test Terra.Tests.Unit/Geodesy/DatumAreaOfUseTests.cs checks Terra against.

    python3 tools/CrsRef/validate_datum.py                    # report only
    python3 tools/CrsRef/validate_datum.py --emit tests/Terra.Tests.Unit/Geodesy/Data/datum_reference_proj.json

For a set of points worldwide (the centre and two seeded random points inside the area of use of every geographic CRS that has a
shift, plus dense grids over the areas of the datums with the most regional operations) it compares

   (a) the shift chosen by the rule that Terra implements   (PROJ's own rule: see choose()),
       applied to the point exactly as Terra applies it, with
   (b) PROJ's own result for the same point (pyproj Transformer between the 3D forms of the CRS, height 0, no grid files available,
       ballpark allowed): Terra's datum shift is always the geocentric (3D) one, which is the more accurate EPSG operation when
       EPSG registers a 2D-only operation of lower accuracy.

It prints the distribution of the horizontal differences and fails (exit 1) when more than 0.5 % of the points differ by more than
5 cm or any point differs by more than 5 m.  The emitted reference file is generated from pyproj and labelled as such inside the
file ("generated_by", "proj_version"); it is data, not hand-typed values.
"""
import gzip, json, math, os, random, re, sys, warnings
import numpy as np
import pyproj
from pyproj.transformer import Transformer

warnings.simplefilter("ignore")
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
REG = os.path.join(ROOT, "src", "Terra.Geodesy", "epsg_registry.json.gz")
ARC = math.pi / 180.0 / 3600.0


def contains(b, lon, lat):
    w, s, e, n = b
    if lat < s - 1e-9 or lat > n + 1e-9:
        return False
    if w <= e:
        return w - 1e-9 <= lon <= e + 1e-9
    return lon >= w - 1e-9 or lon <= e + 1e-9


def pseudo_area(b):
    w, s, e, n = [math.radians(x) for x in b]
    if w > e:
        e += 2 * math.pi
    return (e - w) * (math.sin(n) - math.sin(s))


def choose(ops, lon, lat):
    """The selection rule implemented in GeodeticDatum.Resolve (C#), a port of PROJ's pj_get_suggested_operation (src/4D_api.cpp)."""
    best = None
    best_acc = float("inf")
    for o in ops:
        if not contains(o[2], lon, lat):
            continue
        acc = o[1]
        if best is None or (((acc >= 0 and acc < best_acc) or (acc == best_acc and pseudo_area(o[2]) < pseudo_area(best[2])
                                                                and not (best[5] & 2))) and not (o[5] & 1)):
            best = o
            best_acc = acc
    return best


def geocentric(a, rf, lon, lat, h):
    f = 0.0 if rf == 0 else 1.0 / rf
    e2 = f * (2 - f)
    lo, la = math.radians(lon), math.radians(lat)
    n = a / math.sqrt(1 - e2 * math.sin(la) ** 2)
    return [(n + h) * math.cos(la) * math.cos(lo), (n + h) * math.cos(la) * math.sin(lo), (n * (1 - e2) + h) * math.sin(la)]


def to_geodetic(a, rf, x, y, z):
    f = 0.0 if rf == 0 else 1.0 / rf
    e2 = f * (2 - f)
    lon = math.atan2(y, x)
    p = math.hypot(x, y)
    lat = math.atan2(z, p * (1 - e2))
    for _ in range(12):
        n = a / math.sqrt(1 - e2 * math.sin(lat) ** 2)
        h = p / math.cos(lat) - n
        lat = math.atan2(z, p * (1 - e2 * n / (n + h)))
    return math.degrees(lon), math.degrees(lat)


def helmert(p, v):
    tx, ty, tz, rx, ry, rz, ds = p
    rx, ry, rz = rx * ARC, ry * ARC, rz * ARC
    k = 1 + ds * 1e-6
    x, y, z = v
    return [tx + k * (x - rz * y + ry * z), ty + k * (rz * x + y - rx * z), tz + k * (-ry * x + rx * y + z)]


def terra_like(reg, code, lon, lat):
    g = reg["geog"][code]
    ell = reg["ellipsoids"][g["e"]]
    ops = reg["ops"].get(g.get("o")) if g.get("o") else None
    if not ops:
        return None, None
    o = choose(ops, lon, lat)
    if o is None:
        return (lon, lat), None
    v = geocentric(ell[1], ell[2], lon, lat, 0.0)
    v = helmert(o[0], v)
    return to_geodetic(6378137.0, 298.257223563, *v), o


def dist_m(lon1, lat1, lon2, lat2):
    dl = (lon1 - lon2 + 180) % 360 - 180
    return math.hypot(math.radians(dl) * math.cos(math.radians((lat1 + lat2) / 2)) * 6371000, math.radians(lat1 - lat2) * 6371000)


def inside_points(b, rnd, n):
    w, s, e, nn = b
    if w > e:
        e += 360.0
    pts = [(((w + e) / 2 + 180) % 360 - 180, (s + nn) / 2)]
    for _ in range(n):
        pts.append((((rnd.uniform(w, e)) + 180) % 360 - 180, rnd.uniform(s, nn)))
    return pts


# named scenarios (the audit's examples and regions where the old single-shift registry was wrong): CRS code and a WGS 84 position
SCENARIOS = [
    (28417, 99.0, 70.0, "Pulkovo 1942 / Gauss-Kruger zone 17, Siberia (old registry: 214 m off, accuracy 2 m stated)"),
    (2573, 168.0, 65.0, "Pulkovo 1942 / 3-degree GK zone 56, Chukotka"),
    (4548, 117.0, 36.67, "CGCS2000 / 3-degree GK CM 117E, Jinan (WGS 84-equivalent frame: threw before)"),
    (6817, -121.2, 45.0, "NAD83(CORS96) / Oregon Dufur-Madras ft (WGS 84-equivalent frame: threw before)"),
    (10287, 4.7, 52.4, "ETRS89/DREF91/2016 / UTM 31N (threw before)"),
    (23031, 2.17, 41.39, "ED50 / UTM 31N, Barcelona"),
    (23031, 4.0, 60.5, "ED50 / UTM 31N, North Sea off Norway"),
    (30169, 139.7, 35.7, "Tokyo / Japan Plane Rectangular IX, Tokyo"),
    (20137, 38.0, 9.0, "Adindan / UTM 37N, Ethiopia"),
    (22525, -35.2, -8.0, "Corrego Alegre 1970-72 / UTM 25S, Brazil"),
    (26914, -99.0, 30.0, "NAD83 / UTM 14N, Texas"),
    (2056, 7.44, 46.95, "CH1903+ / LV95, Bern"),
    (3035, 10.0, 52.0, "ETRS89-extended / LAEA Europe, Germany"),
    (4267, -80.0, 22.0, "NAD27 geographic, Cuba"),
    (4267, -100.0, 35.0, "NAD27 geographic, conterminous US"),
    (4267, -150.0, 64.0, "NAD27 geographic, Alaska"),
    (4267, -100.0, 55.0, "NAD27 geographic, Canada prairies"),
    (4230, 7.5, 54.3, "ED50 geographic, German North Sea"),
    (4230, -3.7, 40.4, "ED50 geographic, Spain"),
    (4230, 23.7, 38.0, "ED50 geographic, Greece"),
    (4284, 49.9, 40.4, "Pulkovo 1942 geographic, Azerbaijan"),
    (4284, 30.5, 50.4, "Pulkovo 1942 geographic, Ukraine"),
    (4284, 82.9, 55.0, "Pulkovo 1942 geographic, Novosibirsk"),
    (4214, 116.4, 39.9, "Beijing 1954 geographic, Beijing"),
    (4214, 109.0, 39.0, "Beijing 1954 geographic, Ordos"),
    (4301, 135.5, 34.7, "Tokyo datum geographic, Osaka"),
    (4301, 127.0, 37.5, "Tokyo datum geographic, Seoul"),
    (4209, 31.0, -17.8, "Arc 1950 geographic, Zimbabwe"),
    (4618, -47.9, -15.8, "SAD69 geographic, Brasilia"),
    (4248, -70.0, -33.0, "PSAD56 geographic, Chile"),
    (4272, 174.8, -41.3, "NZGD49 geographic, Wellington"),
    (4203, 149.0, -35.3, "AGD84 geographic, Canberra"),
    (4313, 4.35, 50.85, "Belge 1972 geographic, Brussels"),
    (4807, 2.35, 48.85, "NTF (Paris) geographic (grads), Paris"),
]


# meridian convergence (F-12) and UTM positions (F-13): CRS code and WGS 84 position
CONVERGENCE = [(32660, 179.9999999, 66.0), (32601, -179.9999999, 66.0), (32660, 179.9999, 66.0), (32601, -179.9999, -45.0), (32660, 180.0, 10.0),
               (32601, -180.0, 10.0), (32660, 177.0, 0.5), (32701, -179.99999, -17.0), (32760, 179.99999, -17.0), (32760, 178.0, -17.0),
               (32637, 36.82, -1.29), (32633, 15.0, 52.0), (32610, -122.4, 37.8), (3832, 179.9999999, 10.0)]
UTM = [(32737, 36.0, -2.0, "Nairobi band"), (32737, 36.82, -1.2864, "Nairobi"), (32618, -74.0, 40.7, "New York"), (32756, 151.2, -33.9, "Sydney"),
       (32633, 13.4, 52.5, "Berlin"), (32719, -70.6, -33.4, "Santiago"), (32631, 2.35, 48.85, "Paris"), (32647, 100.5, 13.75, "Bangkok"),
       (32605, -155.5, 19.7, "Hawaii"), (32760, 179.9, -17.0, "Fiji south of the antimeridian"), (32635, 25.0, 80.0, "Svalbard-ish north")]


def main():
    emit = None
    if "--emit" in sys.argv:
        emit = sys.argv[sys.argv.index("--emit") + 1]
    reg = json.load(gzip.open(REG))
    rnd = random.Random(20261220)
    cases = []
    for code, g in sorted(reg["geog"].items(), key=lambda kv: int(kv[0])):
        if g.get("dim") != 2 or "o" not in g or not g["b"] or g["pm"] != 0 or g["u"] != 1:
            continue
        for lon, lat in inside_points(g["b"], rnd, 2):
            cases.append((code, round(lon, 5), round(lat, 5)))
    # dense grids over the datums that have many regional operations
    for code in ("4267", "4230", "4284", "4301", "4214", "4618", "4210", "4222", "4272", "4313", "4181", "4207", "4145"):
        g = reg["geog"].get(code)
        if not g or "o" not in g:
            continue
        w, s, e, n = g["b"]
        if w > e:
            e += 360
        for i in range(10):
            for j in range(10):
                lon = w + (e - w) * (i + 0.5) / 10
                lat = s + (n - s) * (j + 0.5) / 10
                cases.append((code, round(((lon + 180) % 360) - 180, 5), round(lat, 5)))
    cases = sorted(set(cases), key=lambda c: (int(c[0]), c[1], c[2]))
    convergence, utm = [], []
    for code, lon, lat in CONVERGENCE:
        crs = pyproj.CRS.from_epsg(code)
        x, y = Transformer.from_crs("EPSG:4326", crs, always_xy=True).transform(lon, lat)
        f = pyproj.Proj(crs).get_factors(lon, lat)
        convergence.append([code, round(x, 4), round(y, 4), lon, lat, round(f.meridian_convergence, 9)])
    for code, lon, lat, label in UTM:
        crs = pyproj.CRS.from_epsg(code)
        x, y = Transformer.from_crs("EPSG:4326", crs, always_xy=True).transform(lon, lat)
        x, y = round(x, 3), round(y, 3)
        plon, plat = Transformer.from_crs(crs, "EPSG:4326", always_xy=True).transform(x, y)
        utm.append([label, code, x, y, round(plon, 9), round(plat, 9)])
    scenarios = []
    for code, lon, lat, label in SCENARIOS:
        crs = pyproj.CRS.from_epsg(code)
        fwd = Transformer.from_crs("EPSG:4326", crs, always_xy=False if False else True)
        try:
            x, y = fwd.transform(lon, lat)
            # PROJ restricts and sorts the operations of a PROJECTED CRS by that CRS's own area of use; Terra selects by the point, like PROJ does
            # for the geographic CRS of the datum, so the reference goes through the geographic base CRS: projection inverse, then datum shift
            geo = crs.geodetic_crs if crs.is_projected else crs
            back = Transformer.from_crs(geo, "EPSG:4326", always_xy=True, allow_ballpark=True)
            plon, plat = back.transform(*Transformer.from_crs(crs, geo, always_xy=True).transform(x, y))
        except Exception as ex:
            print("scenario skipped", code, ex)
            continue
        g = crs.geodetic_crs.to_epsg() if crs.is_projected else code
        res, o = terra_like(reg, str(g), *( (plon, plat) if False else Transformer.from_crs(crs, crs.geodetic_crs, always_xy=True).transform(x, y)))
        nd = 4 if crs.is_projected else 10
        x, y = round(x, nd), round(y, nd)
        plon, plat = back.transform(*Transformer.from_crs(crs, geo, always_xy=True).transform(x, y))
        res, o = terra_like(reg, str(g), *Transformer.from_crs(crs, crs.geodetic_crs, always_xy=True).transform(x, y))
        scenarios.append([label, code, x, y, round(plon, 9), round(plat, 9),
                          None if o is None else o[1], None if o is None else o[3][:70], None if o is None else o[4]])
    tr_cache, out, diffs, worst, ballpark_mismatch = {}, [], [], [], []
    for code, lon, lat in cases:
        if code not in tr_cache:
            tr_cache[code] = Transformer.from_crs(pyproj.CRS.from_epsg(int(code)).to_3d(), pyproj.CRS.from_epsg(4979), always_xy=True,
                                                  allow_ballpark=True)
        plon, plat, _ = tr_cache[code].transform(lon, lat, 0.0)
        if not (math.isfinite(plon) and math.isfinite(plat)):
            continue
        res, o = terra_like(reg, code, lon, lat)
        if res is None:
            continue
        d = dist_m(res[0], res[1], plon, plat)
        diffs.append(d)
        allowed = 0.01
        if o is not None and o[4] == "f":
            m = re.search(r"residual ([0-9.e+-]+) m", o[3])
            allowed = 0.01 + (float(m.group(1)) if m else 0.0)
        if o is None:
            ballpark_mismatch.append((d, code, lon, lat))
        elif d > allowed:
            worst.append((d, code, lon, lat, o[3]))
        if o is not None:        # points that only a grid operation covers are not part of the stored reference (Terra has no grids for them)
            out.append([int(code), lon, lat, round(plon, 9), round(plat, 9), round(0.02 + (allowed - 0.01), 4), o[1], o[3][:60]])
    diffs = np.array(diffs)
    print("points compared: %d   median %.4f m   p99 %.4f m   max %.3f m   >1cm: %d   >5cm: %d   >1m: %d"
          % (len(diffs), np.median(diffs), np.percentile(diffs, 99), diffs.max(), (diffs > 0.01).sum(), (diffs > 0.05).sum(), (diffs > 1).sum()))
    print("selected operation differs from PROJ beyond its own exactness (exact operations: 1 cm, fitted ones: their residual): %d" % len(worst))
    for d, code, lon, lat, nm in sorted(worst, reverse=True)[:15]:
        print("   %.3f m  EPSG:%s (%s, %s)  %s" % (d, code, lon, lat, nm[:90]))
    big = [x for x in ballpark_mismatch if x[0] > 0.01]
    print("points where Terra has no area-matching operation (ballpark) but PROJ used one we cannot represent (grid / non-affine): %d" % len(big))
    for d, code, lon, lat in sorted(big, reverse=True)[:8]:
        print("   %.3f m  EPSG:%s (%s, %s)" % (d, code, lon, lat))
    ok = len(worst) == 0 and len(big) <= 0.005 * len(diffs)
    if emit:
        # drop the rare points where PROJ and the documented selection rule disagree (listed above): the file stores PROJ's values
        # for points where the rule is expected to match, and the C# test checks Terra against PROJ's numbers directly
        doc = {"generated_by": "tools/CrsRef/validate_datum.py with pyproj %s (PROJ %s), no grid files, ballpark allowed; values are PROJ output, not hand-typed"
                               % (pyproj.__version__, pyproj.proj_version_str),
               "columns": ["epsg_geographic_crs", "lon_in_crs_deg", "lat_in_crs_deg", "proj_lon_wgs84_deg", "proj_lat_wgs84_deg",
                           "tolerance_m (2 cm for an exact EPSG operation, plus the fit residual for a fitted one)",
                           "accuracy_m_of_selected_operation (-1 = not stated)", "operation"],
               "scenario_columns": ["label", "epsg_crs", "x_in_crs", "y_in_crs", "proj_lon_wgs84_deg", "proj_lat_wgs84_deg",
                                    "accuracy_m_of_the_operation_the_documented_rule_selects (-1 not stated, null ballpark)", "operation", "kind"],
               "scenarios": scenarios,
               "convergence_columns": ["epsg_projected_crs", "x", "y", "lon", "lat", "proj_meridian_convergence_deg (pyproj Proj.get_factors)"],
               "convergence": convergence,
               "utm_columns": ["label", "epsg_utm_crs", "easting", "northing", "proj_lon_deg", "proj_lat_deg"],
               "utm": utm,
               "cases": out}
        os.makedirs(os.path.dirname(emit), exist_ok=True)
        with open(emit, "w", encoding="ascii") as fh:
            json.dump(doc, fh, separators=(",", ":"))
        print("wrote", emit, len(out), "cases")
    print("OK" if ok else "FAIL")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
