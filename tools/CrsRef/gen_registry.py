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
geog/proj "oi"   (optional) the datum's operations in the order PROJ lists them for THIS CRS (PROJ restricts and sorts the operations of a
       CRS by that CRS's own area of use): indices into ops[datum].  The operations not listed follow as a second tier that only applies
       where no listed one covers the point.  Without "oi" the datum's own order is used.  (audit QC-1 N-1: Accra / TM 1 NW, Carthage ...)
unsupported   projected CRS that are valid EPSG definitions but use a projection method Terra has not implemented: code -> [name, EPSG
       method name] (audit QC-1 N-14: reported as "not implemented yet", not as "unknown").
ops    DATUM SHIFTS TO WGS 84, ONE LIST PER DATUM, EACH ENTRY WITH ITS OWN AREA OF USE.   (fixes audit finding F-01/F-02)
       ops[key] = [ [ [tx,ty,tz,rx,ry,rz,ds], accuracy_m, [west,south,east,north], "EPSG operation name", kind, flags ], ... ]
       Entries are in PROJ's own preference order and Terra selects exactly as PROJ's pj_get_suggested_operation does (src/4D_api.cpp):
       walking the list, the first operation whose area contains the point is taken; a later one replaces it only when it is not an
       offshore area (flags & 1) and has a smaller stated accuracy, or an equal accuracy and a smaller area (and the current one is
       not a "priority" operation, flags & 2; flags & 4 = PROJ's `exact` Helmert, the full rotation matrix Rz.Ry.Rx instead of the
       small-angle form: Saba, Sint Eustatius and other operations with rotations of hundreds of arc-seconds).  No operation contains the
       point: ballpark (the geographic coordinates are kept, accuracy unknown).  West > east means the area crosses the antimeridian.  accuracy -1 = the
       EPSG operation has no stated accuracy.  The parameters are the position-vector Helmert (EPSG 9606; translations in
       metres, rotations in arc-seconds, scale in ppm) that Terra applies in the geocentric domain.
       kind: "h"  the exact parameters of one EPSG Helmert / geocentric-translation operation,
             "f"  a concatenated or non-Helmert PROJ operation (e.g. A->B + B->WGS 84) replaced by the best 7-parameter fit over
                  its area of use (the maximum residual is checked against FIT_TOLERANCE_M below and listed in validate_datum.py),
             "e"  WGS 84-equivalent frame (see below): zero shift with a stated accuracy, because PROJ itself only has a
                  ballpark (zero) transformation for it.
       Operations that need a grid file (NADCON, NTv2, OSTN15, RAF, ...) are not included: Terra only ships the French
       grids, and a Helmert in the same area is listed instead whenever EPSG has one.  Operations that PROJ finds only as a
       concatenation through another datum (PD/83 or RD/83 to ETRS89, then ETRS89 to WGS 84; the direct operation needs a grid, so
       the TransformerGroup of the CRS lists nothing) are looked up with a small area of interest and listed as 7-parameter fits or
       exact Helmert (audit QC-1 N-1).  The prime-meridian variants of a datum (Monte Mario (Rome), Bogota 1975 (Bogota), ...) share the
       operations of the Greenwich datum of the same name; their stated accuracy is raised to the difference PROJ itself shows (N-13).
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
from pyproj.aoi import AreaOfInterest

warnings.simplefilter("ignore")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_OUT = os.path.join(ROOT, "src", "Terra.Geodesy", "epsg_registry.json.gz")

SUPPORTED = {"tmerc", "lcc", "utm", "aea", "stere", "cass", "omerc", "laea", "sterea", "merc", "krovak", "somerc", "cea", "eqc", "poly", "eqearth", "col_urban",
             "aeqd", "mod_krovak", "nzmg", "labrd", "ortho", "bonne_south", "stere_c", "lcc_nearconformal", "tunisia_mining", "tmerczoned"}
KEEP = {"proj", "x_0", "y_0", "lat_0", "lon_0", "k", "lat_1", "zone", "lat_2", "south", "k_0", "alpha", "lat_ts", "axis", "gamma",
        "lonc", "no_uoff", "R", "R_A", "h_0", "azi", "guam", "hyperbolic", "width"}
DENY = {"ellps", "units", "to_meter", "datum", "no_defs", "type", "towgs84", "pm", "a", "b", "rf", "es", "f", "nadgrids",
        "geoidgrids", "vunits", "vto_meter", "over", "wktext"}
EQUIV_ACCURACY_M = 2.0       # documented accuracy of a WGS 84-equivalent (null-shift) frame
FIT_TOLERANCE_M = 1.0        # a fitted operation must reproduce PROJ within 1 m everywhere in its area of use; its accuracy is inflated by the residual
LOOSE_FIT_TOLERANCE_M = 15.0 # a datum whose ONLY non-grid operation cannot be fitted within FIT_TOLERANCE_M (the Greek datum: a geographic offset applied on the
                             # Bessel latitude and longitude read on the GRS 80 ellipsoid, then a translation, a pipeline no 7-parameter shift reproduces better
                             # than 9 m) takes the best 7-parameter fit within this bound; its accuracy is inflated by the residual (6 m and 9 m give 10.8 m), so
                             # the stated figure is never below the difference to PROJ.  Anything worse stays without an operation (QC-5 m2)
ARCSEC = math.pi / 180.0 / 3600.0

DB = os.path.join(pyproj.datadir.get_data_dir(), "proj.db")


def r(x, n=12):
    v = round(float(x), n)
    return int(v) if v == int(v) and abs(v) < 1e15 else v


def west_lcc(cr):
    """EPSG "Lambert Conic Conformal (West Orientated)" (method 9826, one standard parallel) has no PROJ string in pyproj: the same conic with the easting
    axis pointing west.  Terra's axis mapping flips the whole easting, so the false easting is stored with the opposite sign
    (Westing = FE - rho sin(theta)  ==  -(-FE + rho sin(theta)))."""
    co = cr.coordinate_operation
    if co is None or co.method_name != "Lambert Conic Conformal (West Orientated)":
        return None
    v = {}
    for p in co.params:
        n = p.name.lower()
        f = p.unit_conversion_factor
        if n.startswith("latitude of natural origin"):
            v["lat_0"] = p.value * (180.0 / math.pi if p.unit_name == "radian" else 1.0) * (0.9 if p.unit_name == "grad" else 1.0)
        elif n.startswith("longitude of natural origin"):
            v["lon_0"] = p.value * (180.0 / math.pi if p.unit_name == "radian" else 1.0) * (0.9 if p.unit_name == "grad" else 1.0)
        elif n.startswith("scale factor"):
            v["k_0"] = p.value
        elif n.startswith("false easting"):
            v["x_0"] = -p.value * f
        elif n.startswith("false northing"):
            v["y_0"] = p.value * f
    if "lat_0" not in v or "lon_0" not in v:
        return None
    v["lat_1"] = v["lat_0"]
    v.setdefault("k_0", 1.0)
    v["proj"] = "lcc"
    return v


# EPSG methods for which PROJ has no projection string: the parameters come from the EPSG conversion itself, under the names Terra's
# Projection.Create reads (degrees for angles, metres for lengths).  Reference for each: tests/Terra.Tests.Unit/FixQ (the EPSG Guidance Note 7-2
# worked examples where they could be had, and PROJ's own implementation of the underlying method).
EPSG_ONLY_METHODS = {
    "Bonne (South Orientated)": ("bonne_south", {"latitude of natural origin": "lat_0", "longitude of natural origin": "lon_0", "false easting": "x_0", "false northing": "y_0"}),
    "Polar Stereographic (variant C)": ("stere_c", {"latitude of standard parallel": "lat_ts", "longitude of origin": "lon_0", "easting at false origin": "x_0", "northing at false origin": "y_0"}),
    "Lambert Conic Near-Conformal": ("lcc_nearconformal", {"latitude of natural origin": "lat_0", "longitude of natural origin": "lon_0", "scale factor at natural origin": "k_0",
                                                           "false easting": "x_0", "false northing": "y_0"}),
    "Tunisia Mining Grid": ("tunisia_mining", {"latitude of false origin": "lat_0", "longitude of false origin": "lon_0", "easting at false origin": "x_0", "northing at false origin": "y_0"}),
    "Transverse Mercator Zoned Grid System": ("tmerczoned", {"latitude of natural origin": "lat_0", "initial longitude": "lon_0", "zone width": "width",
                                                             "scale factor at natural origin": "k_0", "false easting": "x_0", "false northing": "y_0"}),
}


def epsg_only(cr):
    co = cr.coordinate_operation
    spec = EPSG_ONLY_METHODS.get(co.method_name) if co is not None else None
    if spec is None:
        return None
    proj, names = spec
    v = {"proj": proj}
    for p in co.params:
        key = names.get(p.name.lower())
        if key is None:
            return None
        if p.unit_category == "angular":
            v[key] = r(p.value * p.unit_conversion_factor * 180.0 / math.pi, 12)
        elif p.unit_category == "linear":
            v[key] = r(p.value * p.unit_conversion_factor, 6)
        else:
            v[key] = r(p.value, 12)
    return v if len(v) == len(names) + 1 else None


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
    allowed = ("proj", "inv", "x", "y", "z", "rx", "ry", "rz", "s", "convention", "exact")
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


def rot_exact(rx, ry, rz):
    """PROJ's `exact` rotation (position-vector sign): Rz(rz) . Ry(ry) . Rx(rx); its first-order form is the usual small-angle matrix."""
    cx, sx, cy, sy, cz, sz = math.cos(rx), math.sin(rx), math.cos(ry), math.sin(ry), math.cos(rz), math.sin(rz)
    Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


def apply7(p, X, exact=False):
    tx, ty, tz, rx, ry, rz, ds = p
    rx, ry, rz = rx * ARCSEC, ry * ARCSEC, rz * ARCSEC
    k = 1 + ds * 1e-6
    if exact:
        return np.array([tx, ty, tz]) + k * (X @ rot_exact(rx, ry, rz).T)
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


def residual_of_exact(p, src_ell, bbox, tr, exact=False):
    lo, la = sample_points(bbox, 4)
    h = np.full_like(lo, 150.0)
    X = geocentric(src_ell[0], src_ell[1], lo, la, h)
    olo, ola, oh = three_d(tr).transform(lo, la, h)
    Y = geocentric(6378137.0, 298.257223563, np.array(olo), np.array(ola), np.array(oh))
    return np.linalg.norm(apply7(p, X, exact) - Y, axis=1).max()


def tidy(p):
    return [r(v, 6) for v in p]


AXIS_SUFFIX = " (with axis order normalized for visualization)"


def step_key(tr, projected=False):
    """Stable identity of a PROJ operation inside its datum: the names of its steps (without the axis swaps and, for a projected CRS, the
    projection step), and the name of its area of use.  The same operation has the same key whether it was asked for through the datum's
    geographic CRS or through a projected CRS of that datum."""
    steps = [o.name for o in (tr.operations or [])]
    steps = [n for n in steps if not n.startswith("axis order change")]
    if projected and steps:
        steps = steps[1:]
    ao = tr.area_of_use
    return "+".join(steps) + "|" + (ao.name if ao is not None else "")


def entry_from(tr, src_ell, stats, tol=FIT_TOLERANCE_M):
    """One registry operation entry from a PROJ transformer (Helmert, geocentric translation, concatenation = 7-parameter fit), or None."""
    ao = tr.area_of_use
    if ao is None:
        return None
    bbox = [r(ao.west, 6), r(ao.south, 6), r(ao.east, 6), r(ao.north, 6)]
    defn = tr.definition or ""
    if re.search(r"grid|deformation|tinshift", defn):
        stats["skipped"] += 1
        return None
    acc = tr.accuracy
    res = 0.0
    kind = "h"
    exact = False
    if defn.strip().startswith("proj=noop"):
        p = [0.0] * 7
    else:
        p = exact_helmert(defn, src_ell[0], src_ell[1])
        exact = re.search(r"\bexact\b", defn) is not None
        if p is not None:
            res = residual_of_exact(p, src_ell, bbox, tr, exact)
            if res > 0.01:
                p = None
        if p is None:
            try:
                p, res = fit7(src_ell, bbox, tr)
            except Exception:
                stats["skipped"] += 1
                return None
            kind = "f"
            if res > tol:
                stats["skipped"] += 1
                return None
            if acc >= 0:
                acc = math.hypot(acc, res)
    stats["maxres"] = max(stats["maxres"], float(res))
    name = (tr.name or "").replace(AXIS_SUFFIX, "")
    if name == "pipeline" or not name:
        name = tr.description.replace(AXIS_SUFFIX, "")
    if kind == "f" and res >= 0.001:
        name += " [7-parameter fit, residual %.3g m]" % res
    flags = (4 if (kind == "h" and exact) else 0) | (1 if "- offshore" in (ao.name or "") else 0) | (2 if re.search(r"NAD83 to NAD83\(HARN\) \((47|48|49|50)\)|GDA94 to WGS 84 \(1\)|GDA2020 to WGS 84 \(2\)", tr.name or "") else 0)
    stats[kind] += 1
    return [tidy(p), r(acc, 3), bbox, name[:220], kind, flags]


def inner_box(ao):
    """A small area of interest in the middle of an area of use (PROJ then picks the operation that is valid there)."""
    w, s, e, n = ao.west, ao.south, ao.east, ao.north
    if w > e:
        e += 360.0
    cx, cy = (w + e) / 2.0, (s + n) / 2.0
    dx, dy = (e - w) * 0.1, (n - s) * 0.1
    cx = ((cx + 180.0) % 360.0) - 180.0
    return AreaOfInterest(cx - dx, cy - dy, cx + dx, cy + dy)


def build_ops(rep_code, src_ell, equiv_ok):
    """Ordered operation list for one datum, using its Greenwich-based representative CRS (3D, so PROJ's pipelines are true
    geocentric operations that keep the height).  Returns (entries, keys, stats); keys[i] identifies entries[i] (see step_key).

    Operations that PROJ finds only as a concatenation through another datum (PD/83 or RD/83 to ETRS89, then ETRS89 to WGS 84: the
    direct operation needs a grid, so TransformerGroup lists nothing) are looked up with a small area of interest in the middle of
    each unavailable operation's area, which is what Transformer.from_crs does for a point there (audit QC-1 N-1)."""
    out, keys, stats = [], [], {"h": 0, "f": 0, "e": 0, "skipped": 0, "maxres": 0.0}
    try:
        src = pyproj.CRS.from_epsg(int(rep_code)).to_3d()
        grp = TransformerGroup(src, pyproj.CRS.from_epsg(4979), always_xy=True, allow_ballpark=False)
    except Exception:
        grp = None
        src = None
    trs = list(grp.transformers) if grp is not None else []
    if grp is not None:
        seen = set()
        for u in grp.unavailable_operations:
            ao = u.area_of_use
            if ao is None:
                continue
            try:
                t = Transformer.from_crs(src, pyproj.CRS.from_epsg(4979), always_xy=True, area_of_interest=inner_box(ao))
            except Exception:
                continue
            d = t.definition or ""
            if t.area_of_use is None or d.strip().startswith("proj=noop") or re.search(r"grid|deformation|tinshift", d):
                continue
            k = step_key(t)
            if k in seen:
                continue
            seen.add(k)
            trs.append(t)
    for tr in trs:
        e = entry_from(tr, src_ell, stats)
        if e is None:
            continue
        k = step_key(tr)
        if k in keys:
            continue
        out.append(e)
        keys.append(k)
    if not out:
        # no operation fitted within FIT_TOLERANCE_M: the best fit within LOOSE_FIT_TOLERANCE_M, with its accuracy inflated by the residual, is a stated, honest operation; without it a ballpark of an unstated size remains
        st2 = {"h": 0, "f": 0, "e": 0, "skipped": 0, "maxres": 0.0}
        for tr in trs:
            e = entry_from(tr, src_ell, st2, LOOSE_FIT_TOLERANCE_M)
            if e is None:
                continue
            k = step_key(tr)
            if k in keys:
                continue
            out.append(e)
            keys.append(k)
        # the first pass already counted what it skipped; this one adds what it accepted
        stats["h"] += st2["h"]
        stats["f"] += st2["f"]
        stats["skipped"] -= min(stats["skipped"], st2["h"] + st2["f"])
        stats["maxres"] = max(stats["maxres"], st2["maxres"])
    if not out and equiv_ok:
        out.append([[0, 0, 0, 0, 0, 0, 0], EQUIV_ACCURACY_M, [-180, -90, 180, 90],
                    "WGS 84-equivalent frame (PROJ: ballpark): zero shift, accuracy about %g m" % EQUIV_ACCURACY_M, "e", 0])
        keys.append("equiv")
        stats["e"] += 1
    return out, keys, stats


def calibrate_variant(entries, sib_rep, members):
    """A prime-meridian variant of a datum (Monte Mario (Rome), Bogota 1975 (Bogota), Segara (Jakarta) ...) shares the operations of the
    Greenwich datum of the same name.  PROJ's own result for the variant can differ from that of the Greenwich datum (it may find only
    a different operation in the WGS 84 -> variant direction), so the stated accuracy is raised to the largest difference PROJ shows
    inside each operation's area of use: the figure must not be smaller than what an independent implementation gives (audit QC-1 N-13).
    members = [(geographic CRS code, prime meridian degrees, angular unit in degrees)].  PROJ answers in the CRS's own angular unit (grads for the Paris variants of
    NTF, Tananarive and Carthage): the answer is converted to degrees first (fix round Q: before, the grad figures were compared with degrees and the stated accuracy of
    those three datums became 620 km)."""
    t_g = Transformer.from_crs(4326, int(sib_rep), always_xy=True)
    t_m = [(Transformer.from_crs(4326, int(c), always_xy=True), pm, un) for c, pm, un in members]
    out = []
    for e in entries:
        e2 = list(e)
        if e[1] >= 0 and e[4] != "e":
            lo, la = sample_points(e[2], 5)
            gx, gy = t_g.transform(lo, la)
            d = 0.0
            for t, pm, un in t_m:
                mx, my = t.transform(lo, la)
                mx, my = np.asarray(mx) * un, np.asarray(my) * un
                dlo = ((np.asarray(mx) + pm - np.asarray(gx) + 180.0) % 360.0) - 180.0
                dist = np.hypot(dlo * 111320.0 * np.cos(np.radians(la)), (np.asarray(my) - np.asarray(gy)) * 110574.0)
                dist = dist[np.isfinite(dist)]
                if dist.size:
                    d = max(d, float(dist.max()))
            if d > e[1]:
                e2[1] = r(math.hypot(e[1], d), 3)
                e2[3] = (e[3] + " [accuracy raised to %.3g m: PROJ's own result for this prime meridian differs by that much]" % d)[:260]
        out.append(e2)
    return out


def calibrate_direction(entries, rep_code, src_ell):
    """A datum whose ONLY operation is the one Terra applies in both directions: PROJ's list for WGS 84 -> datum can hold another valid operation of the
    same area (EPSG lists two for ONGD14: 0.1 m and a second one 1.3 m away), so PROJ's result for the opposite direction differs from the inverse of the
    operation Terra applies.  The stated accuracy is raised to the largest difference PROJ shows in the area, never below it (QC-5 m3).  Datums with several
    operations are left as they are: which of them PROJ takes at a point depends on the areas, and that is already the order the registry keeps."""
    if len(entries) != 1 or entries[0][4] == "e" or entries[0][1] < 0:
        return entries
    e = list(entries[0])
    try:
        t_p = Transformer.from_crs(pyproj.CRS.from_epsg(4979), pyproj.CRS.from_epsg(int(rep_code)).to_3d(), always_xy=True)
    except Exception:
        return entries
    lo, la = sample_points(e[2], 7)
    h0 = np.zeros_like(lo)
    # only where PROJ has an operation of its own for the point (an operation with a stated accuracy): the rest of the box of the operation lies outside the area of the datum's CRS, where PROJ itself falls back to a ballpark
    keep = []
    for i in range(len(lo)):
        try:
            tp = Transformer.from_crs(pyproj.CRS.from_epsg(4979), pyproj.CRS.from_epsg(int(rep_code)).to_3d(), always_xy=True,
                                      area_of_interest=AreaOfInterest(float(lo[i]) - 0.01, float(la[i]) - 0.01, float(lo[i]) + 0.01, float(la[i]) + 0.01))
            keep.append(bool(tp.accuracy is not None and tp.accuracy >= 0 and tp.area_of_use is not None))
        except Exception:
            keep.append(False)
    keep = np.array(keep, dtype=bool)
    if not keep.any():
        return entries
    lo, la, h0 = lo[keep], la[keep], h0[keep]
    qx, qy, qh = t_p.transform(lo, la, h0)
    qx, qy, qh = np.asarray(qx, dtype=float), np.asarray(qy, dtype=float), np.asarray(qh, dtype=float)
    ok = np.isfinite(qx) & np.isfinite(qy) & np.isfinite(qh)
    if not ok.any():
        return entries
    lo, la, qx, qy, qh, h0 = lo[ok], la[ok], qx[ok], qy[ok], qh[ok], h0[ok]
    # the 3D result: the height in the datum's own frame is the one the geocentric position needs
    X = geocentric(src_ell[0], src_ell[1], qx, qy, qh)
    Z = apply7(e[0], X, exact=(e[5] & 4) != 0)
    # PROJ's 2D operations keep the height and give back the latitude and longitude: the comparison is horizontal, on WGS 84
    glo, gla, _ = Transformer.from_crs(pyproj.CRS.from_epsg(4978), pyproj.CRS.from_epsg(4979), always_xy=True).transform(Z[:, 0], Z[:, 1], Z[:, 2])
    d = float(np.hypot(((np.asarray(glo) - lo + 180.0) % 360.0 - 180.0) * 111320.0 * np.cos(np.radians(la)), (np.asarray(gla) - la) * 110574.0).max())
    if d > e[1] and d > 0.05:
        e[1] = r(math.hypot(e[1], d), 3)
        e[3] = (e[3] + " [accuracy raised to %.3g m: PROJ's own result for the opposite direction differs by that much]" % d)[:260]
    return [e]


def crs_order(code, keys, projected):
    """PROJ's own list of operations for THIS CRS (restricted and sorted by the CRS's area of use), as indices into the datum's list
    `keys`; None when it is the datum's list as it is, or when PROJ lists nothing available for the CRS."""
    try:
        cr = pyproj.CRS.from_epsg(int(code))
        grp = TransformerGroup(cr, pyproj.CRS.from_epsg(4979), always_xy=True, allow_ballpark=False)
    except Exception:
        return None
    idx = []
    for tr in grp.transformers:
        try:
            k = step_key(tr, projected)
        except Exception:
            continue
        if k in keys:
            i = keys.index(k)
            if i not in idx:
                idx.append(i)
    if not idx or idx == list(range(len(keys))):
        return None
    return idx


def main():
    outp = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
    db = sqlite3.connect(DB)
    reg = {"about": "EPSG registry generated from the EPSG dataset (IOGP) via PROJ proj.db by tools/CrsRef/gen_registry.py; "
                    "datum shifts are per datum and per area of use (see 'ops')",
           "proj_version": pyproj.proj_version_str}

    # ---- projected
    proj = {}
    unsupported = {}
    for (code,) in db.execute("select code from projected_crs where auth_name='EPSG' and deprecated=0 order by cast(code as integer)"):
        code = str(code)
        cr = pyproj.CRS.from_epsg(int(code))
        try:
            pd = cr.to_dict()
        except Exception:
            pd = west_lcc(cr) or epsg_only(cr) or {}
        q = {k: v for k, v in pd.items() if k not in DENY}
        if pd.get("proj") not in SUPPORTED or any(k not in KEEP for k in q):
            # a valid EPSG projected CRS whose projection method Terra has not implemented: remembered so that the message can say so
            co = cr.coordinate_operation
            unsupported[code] = [cr.name, (co.method_name if co is not None else "") or pd.get("proj", "")]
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
    keys_of = {}
    rep_of = {}
    for dcode, members in sorted(datum_members.items(), key=lambda kv: int(kv[0])):
        cand = [m for m in members if geog[m]["pm"] == 0 and geog[m]["dim"] == 2] or [m for m in members if geog[m]["pm"] == 0]
        if not cand:
            pending.append(dcode)         # only exists with a non-Greenwich meridian (Paris, Lisbon, Ferro ...): sibling below
            continue
        rep = cand[0]
        ee = reg["ellipsoids"][geog[rep]["e"]]
        equiv = (abs(ee[1] - 6378137.0) < 0.01 and abs(ee[2] - 298.2572) < 0.001)
        lst, lkeys, st = build_ops(rep, (ee[1], ee[2]), equiv)
        lst = calibrate_direction(lst, rep, (ee[1], ee[2]))
        for k in ("h", "f", "e", "skipped"):
            stats_all[k] += st[k]
        stats_all["maxres"] = max(stats_all["maxres"], st["maxres"])
        stats_all["datums"] += 1
        if lst:
            ops[dcode] = lst
            keys_of[dcode] = lkeys
            rep_of[dcode] = rep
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
        else:
            mem = [(m, geog[m]["pm"], geog[m]["u"]) for m in datum_members[dcode] if geog[m]["dim"] == 2]
            ops[dcode] = calibrate_variant(ops[sib], rep_of[sib], mem)
            keys_of[dcode] = keys_of[sib]
            key = dcode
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
    # per-CRS order: PROJ restricts and sorts the operations of a CRS by that CRS's own area of use (a projected CRS differs from its
    # geographic CRS), and pj_get_suggested_operation walks that list; "oi" = the datum's operations in the CRS's order (audit QC-1 N-1)
    n_oi = 0
    for code, e in geog.items():
        keys = keys_of.get(e.get("o"))
        if keys and len(keys) > 1:
            oi = crs_order(code, keys, False)
            if oi:
                e["oi"] = oi
                n_oi += 1
    for code, e in proj.items():
        o = geog[e["g"]].get("o")
        keys = keys_of.get(o)
        if keys and len(keys) > 1:
            oi = crs_order(code, keys, True)
            if oi:
                e["oi"] = oi
                n_oi += 1
    print("per-CRS operation orders: %d" % n_oi)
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
    reg["unsupported"] = unsupported
    reg = {k: reg[k] for k in ("about", "proj_version", "comp", "ellipsoids", "ellps", "geog", "ops", "proj", "unsupported", "vert")}
    raw = json.dumps(reg, sort_keys=False, separators=(",", ":"), ensure_ascii=True).encode("ascii")
    with open(outp, "wb") as fh:
        with gzip.GzipFile(fileobj=fh, mode="wb", mtime=0, compresslevel=9) as gz:
            gz.write(raw)
    print("proj=%d geog=%d vert=%d comp=%d datums-with-ops=%d datums-without=%d ops(h/f/e)=%d/%d/%d skipped=%d max-fit-residual=%.4f m  json=%d bytes gz=%d bytes"
          % (len(proj), len(geog), len(vert), len(comp), len(ops), stats_all["no_ops"], stats_all["h"], stats_all["f"], stats_all["e"],
             stats_all["skipped"], stats_all["maxres"], len(raw), os.path.getsize(outp)))


if __name__ == "__main__":
    main()
