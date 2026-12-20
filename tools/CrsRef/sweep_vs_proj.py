#!/usr/bin/env python3
"""Sweep of every non-deprecated EPSG projected / geographic / compound CRS against PROJ (pyproj), two random points inside each area of use.

    python3 tools/CrsRef/sweep_vs_proj.py run <workdir> [--old cmp_old.json] [--emit reference.json.gz] [--reuse] [--seed N] [--random N] [--corners] [--list]

  run     makes the points (deterministic, seed 12345), runs tools/CrsRef/SweepProbe on them (Terra: WGS 84 -> CRS and back), asks PROJ for the
          same, and prints the counts of CRS that differ from PROJ by more than 5 cm / 1 m / 5 m / 50 m / 100 m / 500 m, the CRS whose
          stated accuracy is smaller than the difference, and the CRS whose round trip is open by more than 5 cm.
          With --old <cmp.json> (the same sweep made on an older tree) it lists the CRS that matched PROJ within 5 cm there and do not now.
          --reuse takes <workdir>/cmp.json of an earlier run instead of running Terra and PROJ again.
          With --emit it writes tests/Terra.Tests.Unit/Geodesy/Data/crs_sweep_reference.json.gz: the points with PROJ's answer (and, with
          --old, whether the old tree matched), which Terra.Tests.Qc1.CrsSweepTests replays.

  --seed N, --random N   the random generator and the number of random points per CRS (defaults 12345 and 2: the reference the tests replay)
  --corners              adds four points per CRS inset 4 % from the corners of its area of use (where an operation's area ends: QC-5 m3 found the CRS that differ there)
  --list                 prints every CRS more than 5 cm from PROJ with its worst difference, its stated accuracy and its round trip

Needs pyproj and a built dotnet SDK; PROJ runs without grids (the same as the registry generator).
"""
import gzip, json, math, os, random, sqlite3, subprocess, sys, warnings

warnings.simplefilter("ignore")
import pyproj
from pyproj import Transformer

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def make_points(path, seed=12345, n_random=2, corners=False):
    db = sqlite3.connect(os.path.join(pyproj.datadir.get_data_dir(), "proj.db"))
    codes = []
    for tbl in ("projected_crs", "geodetic_crs", "compound_crs"):
        q = "select code from %s where auth_name='EPSG' and deprecated=0" % tbl
        if tbl == "geodetic_crs":
            q += " and type in ('geographic 2D','geographic 3D')"
        codes += [int(c) for (c,) in db.execute(q)]
    codes = sorted(set(codes))
    rnd = random.Random(seed)
    n = 0
    with open(path, "w") as out:
        for c in codes:
            try:
                a = pyproj.CRS.from_epsg(c).area_of_use
            except Exception:
                continue
            if a is None:
                continue
            w, s, e, nn = a.west, a.south, a.east, a.north
            if w > e:
                e += 360
            for _ in range(n_random):
                lon = ((rnd.uniform(w, e) + 180) % 360) - 180
                out.write("%d %.9f %.9f\n" % (c, lon, rnd.uniform(s, nn)))
                n += 1
            if corners:
                dx, dy = 0.04 * (e - w), 0.04 * (nn - s)
                for (cx, cy) in ((w + dx, s + dy), (e - dx, s + dy), (w + dx, nn - dy), (e - dx, nn - dy)):
                    out.write("%d %.9f %.9f\n" % (c, ((cx + 180) % 360) - 180, cy))
                    n += 1
    return n


def geo_m(dlon, dlat, lat):
    return math.hypot(dlon * 111320 * math.cos(math.radians(lat)), dlat * 110574)


def compare(points, result):
    out, cache = {}, {}
    for p, r in zip(points, result):
        code, lon, lat = int(p[0]), float(p[1]), float(p[2])
        if r[1] != "OK":
            out.setdefault(code, []).append({"err": " ".join(r[2:])})
            continue
        x, y, lo2, la2, acc = float(r[2]), float(r[3]), float(r[4]), float(r[5]), r[6]
        try:
            if code not in cache:
                cr = pyproj.CRS.from_epsg(code)
                cache[code] = (Transformer.from_crs(4326, cr, always_xy=True), cr)
            t, cr = cache[code]
            px, py = t.transform(lon, lat)[:2]
        except Exception as e:
            out.setdefault(code, []).append({"perr": str(e)})
            continue
        geo = cr.is_geographic or (cr.is_compound and cr.sub_crs_list[0].is_geographic)
        d = geo_m(x - px, y - py, lat) if geo else math.hypot(x - px, y - py)
        out.setdefault(code, []).append({"lon": lon, "lat": lat, "px": px, "py": py, "d": d, "rt": geo_m(lo2 - lon, la2 - lat, lat), "acc": acc})
    return out


def worst(v, k):
    return max(e[k] for e in v)


def usable(v):
    return all("d" in e for e in v)


def summary(cmp_, old=None):
    n = errs = 0
    th = {0.05: 0, 1: 0, 5: 0, 50: 0, 100: 0, 500: 0}
    rt, falseacc = [], []
    for c, v in cmp_.items():
        if not usable(v):
            errs += 1
            continue
        n += 1
        d = worst(v, "d")
        for t in th:
            if d > t:
                th[t] += 1
        if worst(v, "rt") > 0.05:
            rt.append(c)
        for e in v:
            if e["acc"] != "nan" and e["d"] > 5 and e["d"] > 1.5 * float(e["acc"]):
                falseacc.append(c)
                break
    print("CRS compared %d, CRS Terra or PROJ cannot do %d" % (n, errs))
    for t, k in th.items():
        print("  more than %g m from PROJ: %d CRS" % (t, k))
    print("  round trip open by more than 5 cm: %d CRS %s" % (len(rt), rt[:40]))
    print("  stated accuracy smaller than the difference to PROJ (>5 m and >1.5x): %d CRS %s" % (len(falseacc), falseacc))
    if old:
        bad = []
        matched = 0
        for c, v in old.items():
            if usable(v) and worst(v, "d") <= 0.05:
                matched += 1
                nv = cmp_.get(c)
                if nv is None or not usable(nv) or worst(nv, "d") > 0.05:
                    bad.append(c)
        print("  matched PROJ within 5 cm in the old tree: %d CRS; worse now: %d %s" % (matched, len(bad), bad))
    return th


def main():
    if len(sys.argv) < 3 or sys.argv[1] != "run":
        print(__doc__)
        return 2
    work = sys.argv[2]
    os.makedirs(work, exist_ok=True)
    old = None
    emit = None
    if "--old" in sys.argv:
        old = {int(k): v for k, v in json.load(open(sys.argv[sys.argv.index("--old") + 1])).items()}
    if "--emit" in sys.argv:
        emit = sys.argv[sys.argv.index("--emit") + 1]
    pts = os.path.join(work, "points.txt")
    res = os.path.join(work, "terra.txt")
    cmpf = os.path.join(work, "cmp.json")
    if "--reuse" in sys.argv and os.path.exists(cmpf):
        cmp_ = {int(k): v for k, v in json.load(open(cmpf)).items()}
    else:
        seed = int(sys.argv[sys.argv.index("--seed") + 1]) if "--seed" in sys.argv else 12345
        nrand = int(sys.argv[sys.argv.index("--random") + 1]) if "--random" in sys.argv else 2
        print("points:", make_points(pts, seed, nrand, "--corners" in sys.argv))
        subprocess.check_call(["dotnet", "run", "-c", "Release", "--project", os.path.join(ROOT, "tools", "CrsRef", "SweepProbe"), "--", pts, res])
        points = [l.split() for l in open(pts)]
        result = [l.split() for l in open(res)]
        cmp_ = compare(points, result)
        json.dump(cmp_, open(cmpf, "w"))
    summary(cmp_, old)
    if "--list" in sys.argv:
        print("CRS more than 5 cm from PROJ (worst difference m, stated accuracy m, worst round trip m):")
        for c, v in sorted(cmp_.items()):
            if usable(v) and worst(v, "d") > 0.05:
                accs = sorted(set(e["acc"] for e in v))
                print("  EPSG:%d  %.3f  %s  %.3f" % (c, worst(v, "d"), "/".join(accs), worst(v, "rt")))
    if emit:
        rows = []
        for c, v in sorted(cmp_.items()):
            if not usable(v):
                continue
            om = 1 if old and c in old and usable(old[c]) and worst(old[c], "d") <= 0.05 else 0
            for e in v:
                rows.append([c, round(e["lon"], 9), round(e["lat"], 9), round(e["px"], 9), round(e["py"], 9), om])
        doc = {"generated_by": "tools/CrsRef/sweep_vs_proj.py with pyproj %s (PROJ %s), no grids: WGS 84 lon/lat -> EPSG CRS by PROJ; flag 1 = the old registry (dc22388) matched PROJ within 5 cm for this CRS" % (pyproj.__version__, pyproj.proj_version_str),
               "columns": ["epsg", "lon", "lat", "proj_x", "proj_y", "old_match"], "rows": rows}
        with gzip.GzipFile(emit, "wb", mtime=0, compresslevel=9) as gz:
            gz.write(json.dumps(doc, separators=(",", ":")).encode("ascii"))
        print("wrote", emit, len(rows), "rows")
    return 0


if __name__ == "__main__":
    sys.exit(main())
