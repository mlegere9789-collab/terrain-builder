#!/usr/bin/env python3
"""Differential check of the Terra command-line tool against an independent numpy reference (plan 10.5 "differential tests ... independent reference", 5.2 Terra.RefPy).

    python3 -I tests/Terra.RefPy/run_reference.py --terra "dotnet src/Terra.Cli/bin/Release/net8.0/terra.dll" [--work DIR] [--keep] [--json FILE] [--inject KIND]
    python3 -I tests/Terra.RefPy/run_reference.py --selftest

What it does. It writes synthetic GeoTIFF fixtures with its OWN writer (analytic surfaces in three labelled frames: WGS 84 / UTM zones 18S, 37S and 54N), runs `terra` on them as a separate
program, and compares what Terra wrote with values that `refpy.reference` computes from the fixtures WITHOUT calling any Terra code:

  M1  mosaic placement        terra crop across tile seams, with a missing area and a block of nodata  == numpy placement of every node, bit for bit   (plan T-01)
  M2  tile-order independence the same tiles named so that they are read in the other order            == the same bytes                                   (plan T-06)
  S1  solid topology          terra build --export obj: every edge in exactly two faces, opposite directions, Euler 2, top vertices ON the source nodes (plan S-01, L-01, Q-02)
  S2  solid volume            volume of the OBJ by the divergence theorem == prism volume of the TIN from the source grid (exact on a plane, between the two diagonal choices elsewhere),
                              and Terra's own printed "independent volume" agrees                         (plan L-10, Q-03)
  C1  contours                total length of every contour level in Terra's native GeoJSON lies between the lowest and the highest length over the two diagonals   (plan DG-01)
  P1  profile / section       height of every point of `terra profile` equals the TIN height of the source grid, and the area of the section above a datum equals the reference's (plan DG-03)
  A1  nodata census           the audit's count of nodata nodes equals the count in the fixture           (plan A-11)

Exit code 0: every check agrees; 1: at least one differs (the report names each difference with the numbers); 2: the tool could not be run. --inject KIND tampers with Terra's output files
before they are compared (obj-height, obj-flip, crop-shift, contour-length, profile-height, or all) and must make the run exit 1: it proves the comparison can fail.
Needs python3 and numpy; nothing else is installed or downloaded.
"""
import argparse
import json
import math
import os
import re
import shlex
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

try:
    import numpy as np
except ImportError:                                           # pragma: no cover - the C# test checks for numpy first
    sys.stderr.write("numpy is not installed: pip install numpy (in a virtual environment)\n")
    sys.exit(2)

from refpy import reference as ref          # noqa: E402
from refpy.tiff import read_geotiff, write_geotiff, Grid   # noqa: E402

NODATA = -9999.0
INJECTIONS = ("obj-height", "obj-flip", "crop-shift", "contour-length", "profile-height")


class Report:
    def __init__(self):
        self.rows = []

    def add(self, fixture, check, ok, detail):
        self.rows.append({"fixture": fixture, "check": check, "ok": bool(ok), "detail": detail})
        print(("PASS  " if ok else "FAIL  ") + "%-22s %-4s %s" % (fixture, check, detail))
        sys.stdout.flush()

    @property
    def failed(self):
        return [r for r in self.rows if not r["ok"]]


# ------------------------------------------------------------------ fixtures
class Fixture:
    """Four tiles (2 x 2) of one analytic surface; the north-east tile may carry a block of nodata, the south-west tile may be absent (a hole in the mosaic)."""

    def __init__(self, name, epsg, kind, n, dx, x0, y0, params, nodata_block=None, missing=None):
        self.name, self.epsg, self.kind, self.n, self.dx, self.x0, self.y0 = name, epsg, kind, n, dx, x0, y0
        self.params, self.nodata_block, self.missing = params, nodata_block, missing

    def surface(self, x, y):
        # heights are a function of the position inside the fixture (metres from its north-west corner), so that they stay realistic whatever the map coordinates
        u, v = x - self.x0, y - self.y0
        if self.kind == "plane":
            return ref.plane(u, v, *self.params)
        return ref.paraboloid(u, v, *self.params)

    def tile(self, i, j):
        cols = np.arange(self.n)
        rows = np.arange(self.n)
        tx0 = self.x0 + j * self.n * self.dx
        ty0 = self.y0 - i * self.n * self.dx
        xs = tx0 + cols[None, :] * self.dx
        ys = ty0 - rows[:, None] * self.dx
        v = self.surface(xs, ys).astype(np.float32).astype(np.float64)       # the file holds float32: the reference reads the same numbers back
        if self.nodata_block and (i, j) == self.nodata_block[0]:
            r0, r1, c0, c1 = self.nodata_block[1]
            v[r0:r1, c0:c1] = NODATA
        return Grid(v, tx0, ty0, self.dx, NODATA, self.epsg)

    def write(self, folder, order="forward"):
        os.makedirs(folder, exist_ok=True)
        names = {}
        k = 0
        for i in range(2):
            for j in range(2):
                if self.missing == (i, j):
                    continue
                # "forward": the sorted file names follow the tile rows; "reverse": they follow them backwards, so the tiles are read in the opposite order
                idx = k if order == "forward" else 9 - k
                nm = "tile_%d_%s.tif" % (idx, "ab"[j])
                names[(i, j)] = nm
                g = self.tile(i, j)
                write_geotiff(os.path.join(folder, nm), g.values, g.x0, g.y0, g.dx, self.epsg, NODATA)
                k += 1
        return names

    def tiles(self):
        return [self.tile(i, j) for i in range(2) for j in range(2) if self.missing != (i, j)]

    @property
    def xmax(self):
        return self.x0 + (2 * self.n - 1) * self.dx

    @property
    def ymin(self):
        return self.y0 - (2 * self.n - 1) * self.dx


def fixtures():
    # three labelled frames on three continents; the surfaces are analytic, so every expected number is known without running Terra
    return [
        Fixture("plane UTM18S", 32718, "plane", 48, 0.5, 300000.0, 6200000.0, (100.015625, 0.125, 0.0625)),
        Fixture("paraboloid UTM37S", 32737, "paraboloid", 40, 1.0, 250000.0, 9850000.0, (50.015625, 0.00390625, 20.0, -20.0), nodata_block=((0, 1), (4, 12, 5, 15)), missing=(1, 0)),
        Fixture("plane UTM54N", 32654, "plane", 32, 0.25, 480000.0, 3900000.0, (200.0078125, -0.125, 0.1875)),
    ]


# ------------------------------------------------------------------ running terra
class Terra:
    def __init__(self, command):
        # the tool runs with another working folder: a relative path to its program is made absolute now
        self.cmd = [os.path.abspath(t) if os.path.exists(t) and not os.path.isdir(t) else t for t in shlex.split(command)]

    def run(self, args, cwd):
        env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", TZ="UTC")
        p = subprocess.run(self.cmd + args, cwd=cwd, capture_output=True, text=True, env=env, timeout=600)
        return p.returncode, p.stdout, p.stderr


def write_job(path, source, rect, surface="ExactGrid", solid=True, interval=0):
    job = {"Schema": 1, "Sources": [{"Path": source}],
           "Aoi": {"Shape": "Rectangle", "XMin": rect[0], "YMin": rect[1], "XMax": rect[2], "YMax": rect[3]},
           "Surface": {"Mode": surface}, "Solid": {"Enabled": solid}, "AcknowledgeAllWarnings": True, "Style": {"ContourInterval": interval}}
    with open(path, "w") as f:
        json.dump(job, f)


def close(a, b, rel=1e-9, ab=0.0):
    return abs(a - b) <= max(ab, rel * max(abs(a), abs(b)))


# ------------------------------------------------------------------ the checks
def check_mosaic(terra, fx, work, rep, inject):
    folder = os.path.join(work, fx.name.replace(" ", "_"), "tiles")
    fx.write(folder)
    # a window across the seams that reaches 3 nodes outside the data on the north and east (no tile there) and into the missing tile and the nodata block
    xmin, xmax = fx.x0 + 3 * fx.dx, fx.xmax + 3 * fx.dx
    ymax, ymin = fx.y0 + 3 * fx.dx, fx.ymin + 2 * fx.dx
    out = os.path.join(work, fx.name.replace(" ", "_"), "crop.tif")
    rc, so, se = terra.run(["crop", "--in", folder, "--bbox", "%r,%r,%r,%r" % (xmin, ymin, xmax, ymax), "--out", out], work)
    if rc != 0 or not os.path.exists(out):
        rep.add(fx.name, "M1", False, "terra crop failed (exit %d): %s" % (rc, (se or so).strip()[:200]))
        return None
    if "crop-shift" in inject:
        g = read_geotiff(out)
        write_geotiff(out, np.roll(g.values, 1, axis=1), g.x0, g.y0, g.dx, g.epsg, NODATA)     # a half-pixel-class fault: one node to the east
    got = read_geotiff(out)
    exp = ref.place_mosaic(fx.tiles(), xmin, ymin, xmax, ymax, fx.dx, NODATA)
    same_frame = close(got.x0, xmin, 1e-12, 1e-9) and close(got.y0, ymax, 1e-12, 1e-9) and close(got.dx, fx.dx, 1e-12) and got.values.shape == exp.shape
    if not same_frame:
        rep.add(fx.name, "M1", False, "frame differs: Terra x0 %r y0 %r dx %r shape %s, reference x0 %r y0 %r dx %r shape %s" % (got.x0, got.y0, got.dx, got.values.shape, xmin, ymax, fx.dx, exp.shape))
        return None
    bad = np.argwhere(got.values != exp)
    nod = int((exp == NODATA).sum())
    rep.add(fx.name, "M1", len(bad) == 0, "%d x %d nodes, %d of them nodata (missing tile, nodata block, outside the data): %s" % (exp.shape[1], exp.shape[0], nod, "every node equals the numpy placement" if len(bad) == 0 else "%d nodes differ, first at row %d col %d: Terra %r, reference %r" % (len(bad), bad[0][0], bad[0][1], got.values[tuple(bad[0])], exp[tuple(bad[0])])))
    # M2: the same tiles read in the other order
    folder2 = os.path.join(work, fx.name.replace(" ", "_"), "tiles_reversed")
    fx.write(folder2, order="reverse")
    out2 = os.path.join(work, fx.name.replace(" ", "_"), "crop_reversed.tif")
    rc, so, se = terra.run(["crop", "--in", folder2, "--bbox", "%r,%r,%r,%r" % (xmin, ymin, xmax, ymax), "--out", out2], work)
    if rc != 0 or not os.path.exists(out2):
        rep.add(fx.name, "M2", False, "terra crop of the reversed folder failed (exit %d)" % rc)
        return got
    with open(os.path.join(work, fx.name.replace(" ", "_"), "crop.tif"), "rb") as f1, open(out2, "rb") as f2:
        a, b = f1.read(), f2.read()
    if "crop-shift" in inject:
        a = b"tampered" + a
    rep.add(fx.name, "M2", a == b, "the two read orders give %s (%d bytes)" % ("the same file" if a == b else "DIFFERENT files", len(a)))
    return got


def build_job(terra, fx, work, rep, rect_nodes):
    """Writes the job and returns (job path, rectangle in map coordinates, source folder)."""
    base = os.path.join(work, fx.name.replace(" ", "_"))
    folder = os.path.join(base, "tiles")
    c0, c1, r0, r1 = rect_nodes
    rect = (fx.x0 + c0 * fx.dx, fx.y0 - r1 * fx.dx, fx.x0 + c1 * fx.dx, fx.y0 - r0 * fx.dx)
    job = os.path.join(base, "job.terrajob")
    write_job(job, folder, rect)
    return job, rect, folder


def check_solid(terra, fx, work, rep, inject):
    """Build a verified solid over an area that crosses the tile seams, read the OBJ back, and compare with the source grid."""
    base = os.path.join(work, fx.name.replace(" ", "_"))
    # the fixture heights are dyadic numbers (exact in float32), so both diagonals give the same volume on a plane and the comparison below is tight
    # the area: whole nodes, inside the data, across the vertical seam, clear of the missing tile and of the nodata block
    n = fx.n
    rect_nodes = (n - 14, n + 3, 16, 30)
    job, rect, folder = build_job(terra, fx, work, rep, rect_nodes)
    out = os.path.join(base, "build")
    rc, so, se = terra.run(["build", job, "--out", out, "--export", "obj"], base)
    obj = os.path.join(out, "Terrain.obj")
    if not os.path.exists(obj):
        rep.add(fx.name, "S1", False, "terra build wrote no OBJ (exit %d): %s" % (rc, (se or so).strip()[:300]))
        return
    v, f = ref.parse_obj(obj)
    if "obj-height" in inject:
        i = int(np.argmax(v[:, 2]))
        v[i, 2] += 0.001                                                      # one top vertex 1 mm too high
    if "obj-flip" in inject:
        f[0] = f[0][::-1]                                                     # one face turned over
    topo = ref.mesh_topology(v, f)
    ok_topo = topo["closed"] and topo["oriented"] and topo["euler"] == 2
    rep.add(fx.name, "S1a", ok_topo, "OBJ: %d vertices, %d edges, %d faces, Euler %d, every edge in two faces %s, opposite directions %s" % (topo["vertices"], topo["edges"], topo["faces"], topo["euler"], "yes" if topo["closed"] else "NO", "yes" if topo["oriented"] else "NO"))
    # the source nodes of the area, from the fixture itself
    mos = ref.place_mosaic(fx.tiles(), rect[0], rect[1], rect[2], rect[3], fx.dx, NODATA)
    rows, cols = mos.shape
    if (mos == NODATA).any():
        rep.add(fx.name, "S1", False, "fixture error: the area holds nodata")
        return
    # Terra's model origin is a translation: find it from the lowest-x, highest-y vertex, then check that every top node of the area is a vertex at its exact position and height
    tx = rect[0] - v[:, 0].min()
    ty = rect[3] - v[:, 1].max()
    vx, vy, vz = v[:, 0] + tx, v[:, 1] + ty, v[:, 2]
    base_z = float(vz.min())
    top = vz > base_z + 1e-9
    key = {}
    for k in np.nonzero(top)[0]:
        key[(round((vx[k] - rect[0]) / fx.dx), round((rect[3] - vy[k]) / fx.dx))] = key.get((round((vx[k] - rect[0]) / fx.dx), round((rect[3] - vy[k]) / fx.dx)), []) + [vz[k]]
    missing_nodes, wrong_pos, wrong_z = 0, 0, 0
    worst = 0.0
    for r in range(rows):
        for c in range(cols):
            got = key.get((c, r))
            if got is None:
                missing_nodes += 1
                continue
            d = abs(got[0] - mos[r, c])
            worst = max(worst, d)
            if d > 0.0:
                wrong_z += 1
    on_grid = bool(np.all(np.abs((vx[top] - rect[0]) / fx.dx - np.rint((vx[top] - rect[0]) / fx.dx)) < 1e-9))
    ok_nodes = missing_nodes == 0 and wrong_z == 0 and on_grid and len(key) == rows * cols
    rep.add(fx.name, "S1b", ok_nodes, "%d x %d source nodes: %d have no vertex, %d vertices at the wrong height (worst %.3g m), vertex positions on the grid: %s" % (cols, rows, missing_nodes, wrong_z, worst, "yes" if on_grid else "NO"))
    # volume: divergence theorem on the OBJ against the prism volume of the TIN above the base plane found in the OBJ
    vol_obj = abs(ref.mesh_volume(np.column_stack([vx, vy, vz]), f))
    lo, hi = ref.tin_volume_bounds(mos, fx.dx, base_z)
    slack = 1e-9 * max(vol_obj, 1.0)
    ok_vol = lo - slack <= vol_obj <= hi + slack
    m = re.search(r"independent volume ([0-9.eE+-]+)", so)
    printed = float(m.group(1)) if m else float("nan")
    ok_print = close(printed, vol_obj, 1e-9)
    rep.add(fx.name, "S2", ok_vol and ok_print, "volume of the OBJ %.9f m3 (divergence theorem); prism volume of the source TIN %.9f .. %.9f m3 over the two diagonals; Terra's printed independent volume %.9f m3" % (vol_obj, lo, hi, printed))
    if not m:
        rep.add(fx.name, "S2b", False, "terra build did not print an independent volume")


def contour_lengths(path):
    with open(path) as fh:
        data = json.load(fh)
    lengths = {}
    for ft in data["features"]:
        lvl = round(float(ft["properties"]["elevation"]), 6)
        geom = ft["geometry"]
        lines = [geom["coordinates"]] if geom["type"] == "LineString" else geom["coordinates"]
        for line in lines:
            lengths[lvl] = lengths.get(lvl, 0.0) + ref.polyline_length(line)
    return lengths


def check_contours(terra, fx, work, rep, inject):
    base = os.path.join(work, fx.name.replace(" ", "_"))
    n = fx.n
    job, rect, folder = build_job(terra, fx, work, rep, (n - 14, n + 3, 16, 30))
    out = os.path.join(base, "contours")
    interval = 0.5 if fx.kind == "plane" else 1.0
    gj = os.path.join(base, "contours.geojson")
    rc, so, se = terra.run(["contours", job, "--out", out, "--interval", repr(interval), "--geojson-native", gj], base)
    if rc != 0 or not os.path.exists(gj):
        rep.add(fx.name, "C1", False, "terra contours failed (exit %d): %s" % (rc, (se or so).strip()[:300]))
        return
    got = contour_lengths(gj)
    if "contour-length" in inject and got:
        k = sorted(got)[len(got) // 2]
        got[k] *= 1.01
    mos = ref.place_mosaic(fx.tiles(), rect[0], rect[1], rect[2], rect[3], fx.dx, NODATA)
    levels = [round(math.ceil(mos.min() / interval) * interval + i * interval, 6) for i in range(int((mos.max() - mos.min()) / interval) + 1)]
    levels = [l for l in levels if mos.min() < l < mos.max()]
    bad, checked = [], 0
    for lvl in levels:
        lo, hi = ref.contour_length_bounds(mos, fx.dx, lvl)
        have = got.get(round(lvl, 6), 0.0)
        tol = 1e-6 * max(hi, 1.0) + 1e-6
        checked += 1
        if not (lo - tol <= have <= hi + tol):
            bad.append("level %g: Terra %.6f m, reference %.6f .. %.6f m" % (lvl, have, lo, hi))
    extra = [l for l in got if all(abs(l - x) > 1e-6 for x in levels)]
    rep.add(fx.name, "C1", not bad and not extra, "%d contour levels at %g m: every total length is inside the reference bounds%s%s" % (checked, interval, "" if not bad else "; DIFFERENT: " + "; ".join(bad[:3]), "" if not extra else "; Terra has levels the reference does not: %s" % extra[:3]))


def check_profile(terra, fx, work, rep, inject):
    base = os.path.join(work, fx.name.replace(" ", "_"))
    n = fx.n
    job, rect, folder = build_job(terra, fx, work, rep, (n - 14, n + 3, 16, 30))
    # a line across the area, between two points that are not nodes
    fx0, fy0 = rect[0] + 1.3 * fx.dx, rect[1] + 1.7 * fx.dx
    fx1, fy1 = rect[2] - 1.9 * fx.dx, rect[3] - 1.1 * fx.dx
    csv = os.path.join(base, "profile.csv")
    rc, so, se = terra.run(["profile", job, "--from", "%r,%r" % (fx0, fy0), "--to", "%r,%r" % (fx1, fy1), "--csv", csv], base)
    if rc != 0 or not os.path.exists(csv):
        rep.add(fx.name, "P1", False, "terra profile failed (exit %d): %s" % (rc, (se or so).strip()[:300]))
        return
    rows = []
    with open(csv) as fh:
        for line in fh:
            if line.startswith("#") or line.startswith("run,"):
                continue
            p = line.strip().split(",")
            rows.append([float(t) for t in p[1:5]])
    arr = np.array(rows)
    d, x, y, z = arr[:, 0], arr[:, 1], arr[:, 2], arr[:, 3]
    if "profile-height" in inject:
        z = z.copy()
        z[len(z) // 2] += 0.01
    mos = ref.place_mosaic(fx.tiles(), rect[0], rect[1], rect[2], rect[3], fx.dx, NODATA)
    g = Grid(mos, rect[0], rect[3], fx.dx, NODATA, fx.epsg)
    z1, z2 = ref.tin_height_bounds(g, x, y)
    lo, hi = np.minimum(z1, z2), np.maximum(z1, z2)
    tol = 1e-5
    outside = int(np.isnan(lo).sum())
    bad = int(((z < lo - tol) | (z > hi + tol)).sum())
    # the points lie on the requested line
    t = np.hypot(x - fx0, y - fy0)
    length = math.hypot(fx1 - fx0, fy1 - fy0)
    on_line = float(np.max(np.abs((x - fx0) * (fy1 - fy0) - (y - fy0) * (fx1 - fx0)) / length)) if len(x) else 0.0
    ok_pts = bad == 0 and outside == 0 and on_line < 1e-6 and len(x) >= 10
    rep.add(fx.name, "P1a", ok_pts, "%d profile points: %d outside the TIN, %d at a height outside the two-diagonal bounds of the source grid (1e-5 m), farthest from the requested line %.2g m" % (len(x), outside, bad, on_line))
    # the section area above a datum (the lowest height of the section): trapezoid of Terra's own points against the reference's exact polyline of the same line on the TIN
    datum = float(min(z.min(), np.nanmin(lo)))
    area_terra = ref.polyline_area_above(d, z, datum)
    # reference polyline: the line cut at every grid line and both diagonals of the cells, heights from the TIN (diagonal 1 and 2); on a plane they coincide
    ts = _line_breaks(g, fx0, fy0, fx1, fy1)
    px, py = fx0 + ts * (fx1 - fx0), fy0 + ts * (fy1 - fy0)
    dd = ts * math.hypot(fx1 - fx0, fy1 - fy0)
    za, zb = ref.tin_height_bounds(g, px, py)
    a_lo = ref.polyline_area_above(dd, np.minimum(za, zb), datum)
    a_hi = ref.polyline_area_above(dd, np.maximum(za, zb), datum)
    tol_a = 1e-6 * max(a_hi, 1.0)
    rep.add(fx.name, "P1b", a_lo - tol_a <= area_terra <= a_hi + tol_a, "section area above %.4f m: Terra %.9f m2, reference %.9f .. %.9f m2" % (datum, area_terra, a_lo, a_hi))


def _line_breaks(g, x0, y0, x1, y1):
    """Parameters t in [0,1] where the segment crosses a grid line, a cell diagonal, or ends."""
    ts = {0.0, 1.0}
    dx_, dy_ = x1 - x0, y1 - y0
    for c in range(g.cols):
        if abs(dx_) > 1e-15:
            ts.add((g.x(c) - x0) / dx_)
    for r in range(g.rows):
        if abs(dy_) > 1e-15:
            ts.add((g.y(r) - y0) / dy_)
    # diagonals: the lines u - v = k (diagonal 1) and u + v = k (diagonal 2) in cell units
    u0, v0 = (x0 - g.x0) / g.dx, (g.y0 - y0) / g.dx
    du, dv = dx_ / g.dx, -dy_ / g.dx
    for k in range(-g.rows, g.cols + g.rows):
        if abs(du - dv) > 1e-15:
            ts.add((k - (u0 - v0)) / (du - dv))
        if abs(du + dv) > 1e-15:
            ts.add((k - (u0 + v0)) / (du + dv))
    return np.array(sorted(t for t in ts if 0.0 <= t <= 1.0))


def check_audit(terra, fx, work, rep):
    folder = os.path.join(work, fx.name.replace(" ", "_"), "tiles")
    rc, so, se = terra.run(["audit", folder], work)
    expected = sum(int((t.values == NODATA).sum()) for t in fx.tiles())
    m = re.search(r"A-11\s+\w+\s+Nodata census:\s*([^\n]*)", so)
    if not m:
        rep.add(fx.name, "A1", False, "the audit printed no A-11 line")
        return
    text = m.group(1)
    nums = [int(s.replace(",", "")) for s in re.findall(r"\d[\d,]*", text)]
    ok = (expected == 0 and "no nodata" in text.lower()) or (expected in nums)
    rep.add(fx.name, "A1", ok, "nodata nodes in the fixture: %d; the audit says: %s" % (expected, text.strip()[:140]))


# ------------------------------------------------------------------ self-test of the reference
def selftest():
    rep = Report()
    # mesh volume and topology of a unit cube
    v = np.array([[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]], dtype=float)
    f = np.array([[0, 2, 1], [0, 3, 2], [4, 5, 6], [4, 6, 7], [0, 1, 5], [0, 5, 4], [1, 2, 6], [1, 6, 5], [2, 3, 7], [2, 7, 6], [3, 0, 4], [3, 4, 7]])
    rep.add("cube", "vol", close(ref.mesh_volume(v, f), 1.0, 1e-12), "volume %.12f" % ref.mesh_volume(v, f))
    t = ref.mesh_topology(v, f)
    rep.add("cube", "topo", t["closed"] and t["oriented"] and t["euler"] == 2, str(t))
    f2 = f.copy()
    f2[0] = f2[0][::-1]
    rep.add("cube", "flip", not ref.mesh_topology(v, f2)["oriented"], "a flipped face is detected")
    rep.add("cube", "hole", not ref.mesh_topology(v, f[:-1])["closed"], "a missing face is detected")
    # TIN volume of a plane: exact, both diagonals equal
    n, dx = 9, 0.5
    xs, ys = np.meshgrid(np.arange(n) * dx, -np.arange(n) * dx)
    z = 10 + 0.3 * xs + 0.2 * ys
    lo, hi = ref.tin_volume_bounds(z, dx, 5.0)
    exact = ((n - 1) * dx) ** 2 * ((10 + 0.3 * (n - 1) * dx / 2 + 0.2 * (-(n - 1) * dx / 2)) - 5.0)     # area times the height of the centre
    rep.add("plane", "vol", close(lo, exact, 1e-12) and close(hi, exact, 1e-12), "TIN volume %.12f = analytic %.12f" % (lo, exact))
    # contour of a plane z = x: the level x = 1.25 is a straight line as long as the grid is high
    z = xs.copy()
    lo, hi = ref.contour_length_bounds(z, dx, 1.25)
    rep.add("plane", "contour", close(lo, 4.0, 1e-12) and close(hi, 4.0, 1e-12), "contour length %.12f = 4" % lo)
    # contour of a cone z = r: a circle (a polygon inscribed in it) of radius 1.9, length close to 2 pi r from below
    xs2, ys2 = np.meshgrid(np.arange(-40, 41) * 0.1, np.arange(-40, 41) * 0.1)
    lo, hi = ref.contour_length_bounds(np.hypot(xs2, ys2), 0.1, 1.9)
    rep.add("cone", "contour", 0.99 * 2 * math.pi * 1.9 < lo <= hi < 1.01 * 2 * math.pi * 1.9, "contour length %.4f .. %.4f against the circle %.4f" % (lo, hi, 2 * math.pi * 1.9))
    # area above a datum: a triangle section 4 wide and 3 high has area 6; a V section split at the datum
    rep.add("section", "area", close(ref.polyline_area_above([0, 4], [0, 3], 0.0), 6.0, 1e-12) and close(ref.polyline_area_above([0, 2, 4], [1, -1, 1], 0.0), 1.0, 1e-12), "areas 6 and 1")
    # mosaic placement: two tiles side by side, one node apart in each direction of a 3 x 3 window
    a = Grid(np.arange(9, dtype=float).reshape(3, 3), 0.0, 2.0, 1.0)
    b = Grid(10 + np.arange(9, dtype=float).reshape(3, 3), 3.0, 2.0, 1.0)
    m = ref.place_mosaic([a, b], 2.0, 0.0, 4.0, 2.0, 1.0)
    rep.add("mosaic", "place", m[0, 0] == 2.0 and m[0, 1] == 10.0 and m[2, 2] == 17.0, "node positions %s" % m.tolist())
    # tiff round trip
    d = tempfile.mkdtemp()
    try:
        vals = np.random.RandomState(1).rand(20, 30).astype(np.float32)
        write_geotiff(os.path.join(d, "r.tif"), vals, 10.0, 20.0, 0.25, 32633, -1.0)
        g = read_geotiff(os.path.join(d, "r.tif"))
        rep.add("tiff", "roundtrip", np.array_equal(g.values.astype(np.float32), vals) and g.x0 == 10.0 and g.y0 == 20.0 and g.epsg == 32633, "values, frame and EPSG code survive")
    finally:
        shutil.rmtree(d, ignore_errors=True)
    print("self-test: %d checks, %d failed" % (len(rep.rows), len(rep.failed)))
    return 1 if rep.failed else 0


# ------------------------------------------------------------------ main
def main(argv):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--terra", help='the command that starts terra, for example "dotnet src/Terra.Cli/bin/Release/net8.0/terra.dll"')
    ap.add_argument("--work", help="a folder for the fixtures and Terra's outputs (default: a temporary folder, deleted at the end)")
    ap.add_argument("--keep", action="store_true", help="keep the work folder")
    ap.add_argument("--json", help="write the report as JSON")
    ap.add_argument("--inject", help="tamper with Terra's output files before comparing, one kind or several separated by commas or 'all' (%s): the run must then exit 1 and name the check that caught each" % ", ".join(INJECTIONS))
    ap.add_argument("--only", help="comma separated fixture names (a prefix of the name is enough)")
    ap.add_argument("--selftest", action="store_true", help="check the reference itself against hand-computed values (no Terra needed)")
    a = ap.parse_args(argv)
    if a.selftest:
        return selftest()
    if not a.terra:
        ap.error("--terra is required (or --selftest)")
    work = a.work or tempfile.mkdtemp(prefix="terra-refpy-")
    os.makedirs(work, exist_ok=True)
    terra = Terra(a.terra)
    rep = Report()
    try:
        rc, so, se = terra.run(["help"], work)
        if rc != 0 or "Terrain Builder" not in so:
            sys.stderr.write("could not run terra with: %s\n%s\n" % (a.terra, (se or so)[:300]))
            return 2
        want = [w.strip().lower() for w in a.only.split(",")] if a.only else None
        for fx in fixtures():
            if want and not any(fx.name.lower().startswith(w) for w in want):
                continue
            inj = set(INJECTIONS) if a.inject == "all" else set(x.strip() for x in (a.inject or "").split(",") if x.strip())
            unknown = inj - set(INJECTIONS)
            if unknown:
                sys.stderr.write("unknown injection: %s\n" % ", ".join(sorted(unknown)))
                return 2
            check_mosaic(terra, fx, work, rep, inj)
            check_audit(terra, fx, work, rep)
            check_solid(terra, fx, work, rep, inj)
            check_contours(terra, fx, work, rep, inj)
            check_profile(terra, fx, work, rep, inj)
    finally:
        if a.json:
            with open(a.json, "w") as f:
                json.dump({"checks": rep.rows, "failed": len(rep.failed)}, f, indent=1)
        if not a.keep and not a.work:
            shutil.rmtree(work, ignore_errors=True)
    print("reference check: %d checks, %d differ" % (len(rep.rows), len(rep.failed)))
    for r in rep.failed:
        print("  DIFFERS: %s %s: %s" % (r["fixture"], r["check"], r["detail"]))
    return 1 if rep.failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
