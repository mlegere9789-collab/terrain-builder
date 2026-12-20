#!/usr/bin/env python3
"""Regenerates src/Terra.Geodesy/epsg_registry.json.gz from the EPSG dataset as shipped in PROJ's proj.db.

    pip install pyproj numpy
    python3 tools/CrsRef/gen_registry.py [out.json.gz]        (default: src/Terra.Geodesy/epsg_registry.json.gz)

The output is deterministic for a given PROJ version (recorded in the file as proj_version).

What is in the registry
-----------------------
proj   every non-deprecated EPSG projected CRS whose projection method Terra implements (tmerc, utm, lcc, aea, stere,
       cass, omerc, laea, sterea, merc, krovak, somerc, cea, eqc), as PROJ-string parameters, axis order, unit, area of use.
geog   every non-deprecated EPSG geographic 2D/3D CRS (datum name, ellipsoid, prime meridian, angular unit, axis order, area
       of use) and "o" = the key into `ops` that gives its datum shifts to WGS 84.
vert   vertical CRS (unit, direction, area of use and "dt" = the EPSG vertical datum code: two CRS with the same "dt" are the
       same datum in different units, so converting between them is a pure unit change, no grid needed).
comp   compound CRS (horizontal, vertical, name).
ops    DATUM SHIFTS TO WGS 84, ONE LIST PER DATUM, EACH ENTRY WITH ITS OWN AREA OF USE.   (fixes audit finding F-01/F-02)
       ops[key] = [ [ [tx,ty,tz,rx,ry,rz,ds], accuracy_m, [west,south,east,north], "EPSG operation name", kind, flags ], ... ]
       Entries are in PROJ's own preference order and Terra selects exactly as PROJ's pj_get_suggested_operation does (src/4D_api.cpp):
       walking the list, the first operation whose area contains the point is taken; a later one replaces it only when it is not an
       offshore area (flags & 1) and has a smaller stated accuracy, or an equal accuracy and a smaller area (and the current one is
       not a "priority" operation, flags & 2).  No operation contains the point: ballpark (zero shift, accuracy unknown).  West > east means the area crosses the antimeridian.  accuracy -1 = the
       EPSG operation has no stated accuracy.  The parameters are the position-vector Helmert (EPSG 9606; translations in
       metres, rotations in arc-seconds, scale in ppm) that Terra applies in the geocentric domain.
       kind: "h"  the exact parameters of one EPSG Helmert / geocentric-translation operation,
             "f"  a concatenated or non-Helmert PROJ operation (e.g. A->B + B->WGS 84) replaced by the best 7-parameter fit over
                  its area of use (the maximum residual is checked against FIT_TOLERANCE_M below and listed in validate_datum.py),
             "e"  WGS 84-equivalent frame (see below): zero shift with a stated accuracy, because PROJ itself only has a
                  ballpark (zero) transformation for it.
       Operations that need a grid file (NADCON, NTv2, OSTN15, RAF, ...) are not included: Terra only ships the French
       grids, and a Helmert in the same area is listed instead whenever EPSG has one.
WGS 84-equivalent frames: a geographic CRS that PROJ transforms to WGS 84 only by a ballpark (zero) offset, whose ellipsoid
       is GRS 1980 / WGS 84 / CGCS2000 (a = 6378137 m, 1/f within 0.001 of 298.2572) and whose prime meridian is Greenwich, is a
       modern geocentric frame (ITRFxx, IGS, ETRS89 realisations, NAD83 realisations, CGCS2000, SIRGAS realisations, the Danish and
       Greenland intermediate frames, ...).  It is given a zero shift and EQUIV_ACCURACY_M, the plate-motion size between the frame
       epoch and the WGS 84 epoch.  Everything else without an operation is left without one (Terra then refuses the
       transformation unless the caller allows a ballpark, and says so).
"""
import gzip, json, math, os, sqlite3, sys, warnings, re
import numpy as np
import pyproj
from pyproj.transformer import TransformerGroup, Transformer

warnings.simplefilter("ignore")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_OUT = os.path.join(ROOT, "src", "Terra.Geodesy", "epsg_registry.json.gz")

SUPPORTED = {"tmerc", "lcc", "utm", "aea", "stere", "cass", "omerc", "laea", "sterea", "merc", "krovak", "somerc", "cea", "eqc"}
KEEP = {"proj", "x_0", "y_0", "lat_0", "lon_0", "k", "lat_1", "zone", "lat_2", "south", "k_0", "alpha", "lat_ts", "axis", "gamma",
        "lonc", "no_uoff", "R", "R_A"}
DENY = {"ellps", "units", "to_meter", "datum", "no_defs", "type", "towgs84", "pm", "a", "b", "rf", "es", "f", "nadgrids",
        "geoidgrids", "vunits", "vto_meter", "over", "wktext"}
EQUIV_ACCURACY_M = 2.0       # documented accuracy of a WGS 84-equivalent (null-shift) frame
FIT_TOLERANCE_M = 1.0        # a fitted operation must reproduce PROJ within 1 m everywhere in its area of use; its accuracy is inflated by the residual
ARCSEC = math.pi / 180.0 / 3600.0

DB = os.path.join(pyproj.datadir.get_data_dir(), "proj.db")


def r(x, n=12):
    v = round(float(x), n)
    return int(v) if v == int(v) and abs(v) < 1e15 else v


def area(crs):
    a = crs.area_of_use
    return [r(a.west, 6), r(a.south, 6), r(a.east, 6), r(a.north, 6)] if a else None


def axis_code(crs):
    d = {"east": "E", "north": "N", "south": "S", "west": "W"}
    return "".join(d.get(a.direction, "N") for a in crs.axis_info[:2])


def angular_unit_deg(crs):
    return r(crs.axis_info[0].unit_conversion_factor * 180.0 / math.pi, 9)


# ---------------------------------------------------------------- ellipsoids
def ell_table(db, codes):
    uom = {(str(a), str(c)): f for a, c, f in db.execute("select auth_name,code,conv_factor from unit_of_measure")}
    out = {}
    for code, name, a, b, rf, ua, uc in db.execute("select code,name,semi_major_axis,semi_minor_axis,inv_flattening,uom_auth_name,uom_code "
                                                   "from ellipsoid where auth_name='EPSG'"):
        if str(code) not in codes:
            continue
        k = uom[(str(ua), str(uc))]
        a_m = a * k
        if rf is None:
            rf = 0.0 if abs(a - b) < 1e-9 else a / (a - b)
        out[str(code)] = [name, a_m, rf]
    return out


# PROJ's own prime-meridian constants (src/datums.cpp pj_prime_meridians): Terra's earlier registry used these, and they differ from
# EPSG's by up to a few tenths of a millimetre; keeping them keeps NTF/Paris results identical to PROJ and to the IGN grids.
PROJ_PM = {"greenwich": 0.0, "lisbon": -(9 + 7 / 60 + 54.862 / 3600), "paris": 2 + 20 / 60 + 14.025 / 3600, "bogota": -(74 + 4 / 60 + 51.3 / 3600),
           "madrid": -(3 + 41 / 60 + 16.58 / 3600), "rome": 12 + 27 / 60 + 8.4 / 3600, "bern": 7 + 26 / 60 + 22.5 / 3600,
           "jakarta": 106 + 48 / 60 + 27.79 / 3600, "ferro": -(17 + 40 / 60), "brussels": 4 + 22 / 60 + 4.71 / 3600,
           "stockholm": 18 + 3 / 60 + 29.8 / 3600, "athens": 23 + 42 / 60 + 58.815 / 3600, "oslo": 10 + 43 / 60 + 22.5 / 3600,
           "copenhagen": 12 + 34 / 60 + 40.35 / 3600}


def prime_meridian_deg(cr):
    pm = cr.prime_meridian
    try:
        nm = cr.to_dict().get("pm")
    except Exception:
        nm = None
    if isinstance(nm, str) and nm in PROJ_PM:
        return r(PROJ_PM[nm], 12)
    if nm is not None and not isinstance(nm, str):
        return r(float(nm), 12)
    if isinstance(nm, str):
        try:
            return r(float(nm), 12)
        except ValueError:
            pass
    factor = 0.9 if pm.unit_name == "grad" else 1.0
    return r(pm.longitude * factor, 12)


# ---------------------------------------------------------------- operations
def parse_pipeline(defn):
    steps = []
    for s in re.split(r"\s+step\s+", " " + defn.replace("proj=pipeline", "").strip()):
        s = s.strip()
        if s.startswith("step "):
            s = s[5:]
        if not s or s == "step":
            continue
        toks = s.split()
        st = {"inv": False}
        for t in toks:
            if t == "inv":
                st["inv"] = True
            elif "=" in t:
                k, v = t.split("=", 1)
                st[k] = v
            else:
                st[t] = True
        steps.append(st)
    return steps


def strip_push_pop(defn):
    """PROJ 2D operations keep the height with push/pop; the 3D equivalent (what a geocentric Helmert really does) is the same
    pipeline without them."""
    return " ".join(t for t in re.split(r"(?=\bstep\b)", defn) if not re.search(r"proj=(push|pop)\b", t)).strip()


def exact_helmert(defn, src_ell_a, src_ell_rf):
    """Exact parameters when the operation is ONE forward Helmert / geocentric translation / Molodensky-Badekas between the datum's
    own ellipsoid and WGS 84 (the cart ellipsoids are verified numerically by the caller)."""
    st = [s for s in parse_pipeline(defn) if s.get("proj") not in ("unitconvert", "push", "pop", "axisswap", "set", "noop")]
    if len(st) != 3 or [s.get("proj") for s in st] not in (["cart", "helmert", "cart"], ["cart", "molobadekas", "cart"]):
        return None
    c0, h, c1 = st
    if c0["inv"] or h["inv"] or not c1["inv"] or c1.get("ellps") != "WGS84":
        return None
    allowed = ("proj", "inv", "x", "y", "z", "rx", "ry", "rz", "s", "convention")
    if h.get("proj") == "molobadekas":
        allowed += ("px", "py", "pz")
    for k in h:
        if k not in allowed:
            return None            # time dependent / exotic: fitted instead
    p = [float(h.get(k, 0.0)) for k in ("x", "y", "z", "rx", "ry", "rz", "s")]
    conv = h.get("convention")
    if conv == "coordinate_frame":
        p[3], p[4], p[5] = -p[3], -p[4], -p[5]
    elif conv not in (None, "position_vector"):
        return None
    if h.get("proj") == "molobadekas":
        # X' = T + P + (1+s) R (X - P)   ==   [T + P - (1+s) R P] + (1+s) R X
        P = np.array([float(h["px"]), float(h["py"]), float(h["pz"])])
        rx, ry, rz = p[3] * ARCSEC, p[4] * ARCSEC, p[5] * ARCSEC
        R = np.array([[1, -rz, ry], [rz, 1, -rx], [-ry, rx, 1]])
        k = 1 + p[6] * 1e-6
        t = np.array(p[:3]) + P - k * R @ P
        p[:3] = [float(t[0]), float(t[1]), float(t[2])]
    return p


def geocentric(a, rf, lon, lat, h):
    f = 0.0 if rf == 0 else 1.0 / rf
    e2 = f * (2 - f)
    lo, la = np.radians(lon), np.radians(lat)
    n = a / np.sqrt(1 - e2 * np.sin(la) ** 2)
    return np.stack([(n + h) * np.cos(la) * np.cos(lo), (n + h) * np.cos(la) * np.sin(lo), (n * (1 - e2) + h) * np.sin(la)], axis=1)


def sample_points(bbox, n=7):
    w, s, e, nn = bbox
    if w > e:
        e += 360.0
    lons = np.linspace(w + 0.05 * (e - w), e - 0.05 * (e - w), n)
    lats = np.linspace(s + 0.05 * (nn - s), nn - 0.05 * (nn - s), n)
    lo, la = np.meshgrid(lons, lats)
    lo = ((lo.ravel() + 180.0) % 360.0) - 180.0
    return lo, la.ravel()


def apply7(p, X):
    tx, ty, tz, rx, ry, rz, ds = p
    rx, ry, rz = rx * ARCSEC, ry * ARCSEC, rz * ARCSEC
    k = 1 + ds * 1e-6
    x, y, z = X[:, 0], X[:, 1], X[:, 2]
    return np.stack([tx + k * (x - rz * y + ry * z), ty + k * (rz * x + y - rx * z), tz + k * (-ry * x + rx * y + z)], axis=1)


def fit7(src_ell, bbox, tr):
    """Least-squares 7-parameter fit of PROJ operation `tr` (lon/lat degrees, always_xy) over its area of use."""
    lo, la = sample_points(bbox)
    h = np.full_like(lo, 150.0)
    X = geocentric(src_ell[0], src_ell[1], lo, la, h)
    olo, ola, oh = three_d(tr).transform(lo, la, h)
    Y = geocentric(6378137.0, 298.257223563, np.array(olo), np.array(ola), np.array(oh))
    D = Y - X
    rows, rhs = [], []
    for i in range(len(lo)):
        x, y, z = X[i]
        # model (first order): D = T + s*X + [-rz*y+ry*z, rz*x-rx*z, -ry*x+rx*y]   (rotations in rad, s dimensionless)
        rows += [[1, 0, 0, 0, z, -y, x], [0, 1, 0, -z, 0, x, y], [0, 0, 1, y, -x, 0, z]]
        rhs += list(D[i])
    A = np.array(rows)
    sol, *_ = np.linalg.lstsq(A, np.array(rhs), rcond=None)
    p = [sol[0], sol[1], sol[2], sol[3] / ARCSEC, sol[4] / ARCSEC, sol[5] / ARCSEC, sol[6] * 1e6]
    res = np.linalg.norm(apply7(p, X) - Y, axis=1).max()
    # prefer the 3-parameter model when it is as good (EPSG "geocentric translations")
    A3 = np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1]] * len(lo), dtype=float)
    s3, *_ = np.linalg.lstsq(A3, D.ravel(), rcond=None)
    p3 = [s3[0], s3[1], s3[2], 0, 0, 0, 0]
    res3 = np.linalg.norm(apply7(p3, X) - Y, axis=1).max()
    if res3 <= max(res, 0.002):
        return p3, res3
    return p, res


def three_d(tr):
    try:
        return Transformer.from_pipeline(strip_push_pop(tr.definition))
    except Exception:
        return tr


def residual_of_exact(p, src_ell, bbox, tr):
    lo, la = sample_points(bbox, 4)
    h = np.full_like(lo, 150.0)
    X = geocentric(src_ell[0], src_ell[1], lo, la, h)
    olo, ola, oh = three_d(tr).transform(lo, la, h)
    Y = geocentric(6378137.0, 298.257223563, np.array(olo), np.array(ola), np.array(oh))
    return np.linalg.norm(apply7(p, X) - Y, axis=1).max()


def tidy(p):
    return [r(v, 6) for v in p]


def build_ops(rep_code, src_ell, equiv_ok):
    """Ordered operation list for one datum, using its Greenwich-based representative CRS (3D, so PROJ's pipelines are true
    geocentric operations that keep the height)."""
    out, stats = [], {"h": 0, "f": 0, "e": 0, "skipped": 0, "maxres": 0.0}
    try:
        src = pyproj.CRS.from_epsg(int(rep_code)).to_3d()
        grp = TransformerGroup(src, pyproj.CRS.from_epsg(4979), always_xy=True, allow_ballpark=False)
    except Exception:
        grp = None
    if grp is not None:
        for tr in grp.transformers:
            ao = tr.area_of_use
            if ao is None:
                continue
            bbox = [r(ao.west, 6), r(ao.south, 6), r(ao.east, 6), r(ao.north, 6)]
            defn = tr.definition or ""
            if re.search(r"grid|deformation|tinshift", defn):
                stats["skipped"] += 1
                continue
            acc = tr.accuracy
            res = 0.0
            kind = "h"
            if defn.strip().startswith("proj=noop"):
                p = [0.0] * 7
            else:
                p = exact_helmert(defn, src_ell[0], src_ell[1])
                if p is not None:
                    res = residual_of_exact(p, src_ell, bbox, tr)
                    if res > 0.01:
                        p = None
                if p is None:
                    try:
                        p, res = fit7(src_ell, bbox, tr)
                    except Exception:
                        stats["skipped"] += 1
                        continue
                    kind = "f"
                    if res > FIT_TOLERANCE_M:
                        stats["skipped"] += 1
                        continue
                    if acc >= 0:
                        acc = math.hypot(acc, res)
            stats["maxres"] = max(stats["maxres"], float(res))
            name = (tr.name or "").replace(" (with axis order normalized for visualization)", "")
            if name == "pipeline" or not name:
                name = tr.description.replace(" (with axis order normalized for visualization)", "")
            if kind == "f" and res >= 0.001:
                name += " [7-parameter fit, residual %.3g m]" % res
            flags = (1 if "- offshore" in (ao.name or "") else 0) | (2 if re.search(r"NAD83 to NAD83\(HARN\) \((47|48|49|50)\)|GDA94 to WGS 84 \(1\)|GDA2020 to WGS 84 \(2\)", tr.name or "") else 0)
            out.append([tidy(p), r(acc, 3), bbox, name[:220], kind, flags])
            stats[kind] += 1
    if not out and equiv_ok:
        out.append([[0, 0, 0, 0, 0, 0, 0], EQUIV_ACCURACY_M, [-180, -90, 180, 90],
                    "WGS 84-equivalent frame (PROJ: ballpark): zero shift, accuracy about %g m" % EQUIV_ACCURACY_M, "e", 0])
        stats["e"] += 1
    return out, stats


def main():
    outp = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
    db = sqlite3.connect(DB)
    reg = {"about": "EPSG registry generated from the EPSG dataset (IOGP) via PROJ proj.db by tools/CrsRef/gen_registry.py; "
                    "datum shifts are per datum and per area of use (see 'ops')",
           "proj_version": pyproj.proj_version_str}

    # ---- projected
    proj = {}
    for (code,) in db.execute("select code from projected_crs where auth_name='EPSG' and deprecated=0 order by cast(code as integer)"):
        code = str(code)
        cr = pyproj.CRS.from_epsg(int(code))
        try:
            pd = cr.to_dict()
        except Exception:
            continue
        if pd.get("proj") not in SUPPORTED:
            continue
        q = {k: v for k, v in pd.items() if k not in DENY}
        if any(k not in KEEP for k in q):
            continue
        g = cr.geodetic_crs
        if g is None or g.to_epsg() is None:
            continue
        e = {"ax": axis_code(cr), "b": area(cr), "g": str(g.to_epsg()), "n": cr.name, "p": q}
        u = cr.axis_info[0].unit_conversion_factor
        if abs(u - 1.0) > 1e-12:
            e["u"] = u
        proj[code] = e
    # the spherical Pseudo-Mercator definitions (EPSG:3857 and friends) keep the sphere of the projection
    for code, e in proj.items():
        cr = pyproj.CRS.from_epsg(int(code))
        co = cr.coordinate_operation
        if co is not None and "Popular Visualisation" in (co.method_name or ""):
            e["sphere"] = 6378137

    # ---- geographic
    geog_rows = db.execute("""select g.code,g.name,g.type,d.code,d.name,d.ellipsoid_code,pm.longitude,pm.uom_code
        from geodetic_crs g join geodetic_datum d on d.auth_name=g.datum_auth_name and d.code=g.datum_code
        join prime_meridian pm on pm.auth_name=d.prime_meridian_auth_name and pm.code=d.prime_meridian_code
        where g.auth_name='EPSG' and g.deprecated=0 and g.type in ('geographic 2D','geographic 3D')
        order by cast(g.code as integer)""").fetchall()
    geog = {}
    datum_members = {}
    for code, name, typ, dcode, dname, ecode, pmlon, pmuom in geog_rows:
        code = str(code)
        cr = pyproj.CRS.from_epsg(int(code))
        pmdeg = prime_meridian_deg(cr)
        geog[code] = {"ax": axis_code(cr), "b": area(cr), "d": cr.datum.name if cr.datum else dname, "dim": 3 if typ == "geographic 3D" else 2,
                      "e": str(ecode), "n": cr.name, "pm": pmdeg, "u": angular_unit_deg(cr), "_dc": str(dcode)}
        datum_members.setdefault(str(dcode), []).append(code)
    # projected CRS must have a geographic base in the registry
    proj = {k: v for k, v in proj.items() if v["g"] in geog}

    ell_codes = {v["e"] for v in geog.values()}
    reg["ellipsoids"] = ell_table(db, ell_codes)
    reg["ellps"] = {k: [v["a"], v["rf"] if "rf" in v else (0.0 if v["a"] == v["b"] else v["a"] / (v["a"] - v["b"])), v["description"]]
                    for k, v in sorted(pyproj.get_ellps_map().items())}

    # ---- operations per datum
    ops = {}
    stats_all = {"h": 0, "f": 0, "e": 0, "skipped": 0, "maxres": 0.0, "datums": 0, "no_ops": 0}
    dname_of = {str(r_[3]): r_[4] for r_ in geog_rows}
    greenwich = {}                                    # datum name -> datum code, Greenwich-based datums
    for dcode, members in datum_members.items():
        if any(geog[m]["pm"] == 0 for m in members):
            greenwich.setdefault(dname_of[dcode], dcode)
    pending = []
    for dcode, members in sorted(datum_members.items(), key=lambda kv: int(kv[0])):
        cand = [m for m in members if geog[m]["pm"] == 0 and geog[m]["dim"] == 2] or [m for m in members if geog[m]["pm"] == 0]
        if not cand:
            pending.append(dcode)         # only exists with a non-Greenwich meridian (Paris, Lisbon, Ferro ...): sibling below
            continue
        rep = cand[0]
        ee = reg["ellipsoids"][geog[rep]["e"]]
        equiv = (abs(ee[1] - 6378137.0) < 0.01 and abs(ee[2] - 298.2572) < 0.001)
        lst, st = build_ops(rep, (ee[1], ee[2]), equiv)
        for k in ("h", "f", "e", "skipped"):
            stats_all[k] += st[k]
        stats_all["maxres"] = max(stats_all["maxres"], st["maxres"])
        stats_all["datums"] += 1
        if lst:
            ops[dcode] = lst
        else:
            stats_all["no_ops"] += 1
        for m in members:
            geog[m]["o"] = dcode if lst else None
    # EPSG makes "NTF (Paris)" a datum of its own; its shift is that of the Greenwich datum of the same name (the prime meridian is
    # applied separately by Terra), so it shares the ops list.
    for dcode in pending:
        base = re.sub(r"\s*\([^()]*\)$", "", dname_of[dcode])
        sib = greenwich.get(base)
        key = sib if sib in ops else None
        if key is None:
            stats_all["no_ops"] += 1
        for m in datum_members[dcode]:
            geog[m]["o"] = key
    for dcode, members in datum_members.items():
        # a non-Greenwich member of a datum that also has Greenwich CRS (3D/2D variants) shares that datum's list; datums that are
        # Paris/Lisbon/... variants of a Greenwich datum of the same name were handled above only if they have no Greenwich CRS.
        pass
    # WGS 84 itself and the WGS 84 ensemble: identity
    for code, e in geog.items():
        e["dc"] = e.pop("_dc")
    for code in ("4326", "4979", "4978"):
        if code in geog:
            dc = geog[code]["dc"]
            ops[dc] = [[[0, 0, 0, 0, 0, 0, 0], 0, [-180, -90, 180, 90], "WGS 84 (identity)", "e", 0]]
            geog[code]["o"] = dc
    for e in geog.values():
        if e["o"] is None:
            del e["o"]
    # sort ops dict by numeric key for determinism
    reg["ops"] = {k: ops[k] for k in sorted(ops, key=int)}
    reg["geog"] = geog
    reg["proj"] = proj

    # ---- vertical
    vert = {}
    for (code,) in db.execute("select code from vertical_crs where auth_name='EPSG' and deprecated=0 order by cast(code as integer)"):
        cr = pyproj.CRS.from_epsg(int(code))
        ax = cr.axis_info[0]
        e = {"ax": "down" if ax.direction == "down" else "up", "b": area(cr), "n": cr.name, "u": ax.unit_conversion_factor}
        d = cr.datum
        if d is not None:
            did = d.to_json_dict().get("id") if hasattr(d, "to_json_dict") else None
            if did:
                e["dt"] = str(did["code"])
            else:
                e["dt"] = "n:" + d.name
        vert[str(code)] = e
    reg["vert"] = vert

    # ---- compound
    comp = {}
    for code, name, hcode, vcode in db.execute("select code,name,horiz_crs_code,vertical_crs_code from compound_crs where auth_name='EPSG' and deprecated=0 "
                                               "order by cast(code as integer)"):
        h, v = str(hcode), str(vcode)
        if (h in proj or (h in geog and geog[h]["dim"] == 2)) and v in vert:
            comp[str(code)] = [h, v, name]
    reg["comp"] = comp

    # ---- write (sorted keys, compact): deterministic
    reg = {k: reg[k] for k in ("about", "proj_version", "comp", "ellipsoids", "ellps", "geog", "ops", "proj", "vert")}
    raw = json.dumps(reg, sort_keys=False, separators=(",", ":"), ensure_ascii=True).encode("ascii")
    with open(outp, "wb") as fh:
        with gzip.GzipFile(fileobj=fh, mode="wb", mtime=0, compresslevel=9) as gz:
            gz.write(raw)
    print("proj=%d geog=%d vert=%d comp=%d datums-with-ops=%d datums-without=%d ops(h/f/e)=%d/%d/%d skipped=%d max-fit-residual=%.4f m  json=%d bytes gz=%d bytes"
          % (len(proj), len(geog), len(vert), len(comp), len(ops), stats_all["no_ops"], stats_all["h"], stats_all["f"], stats_all["e"],
             stats_all["skipped"], stats_all["maxres"], len(raw), os.path.getsize(outp)))


if __name__ == "__main__":
    main()
