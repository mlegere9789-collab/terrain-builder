#!/usr/bin/env python3
"""Reference numbers for the "Lambert Conic Conformal (West Orientated)" CRS (EPSG method 9826; 15 CRS: Greenland zones, Iceland, Faroe Islands), written to
tests/Terra.Tests.Unit/Geodesy/Data/west_lcc_reference_proj.json for CrsSweepTests.TheWestOrientatedLambertCrsMatchProj.

PROJ 9.8 cannot build a transformation to these CRS (pyproj: "Input is not a transformation"), so the sweep (sweep_vs_proj.py) leaves them out. Here PROJ computes the
same conic with the usual east orientation on the CRS's own ellipsoid (+proj=lcc, one standard parallel, scale factor, false northing, false easting 0), and the
west-orientated coordinates follow from the definition of the method:   Westing = FE - E',  Northing = N'.   Both sides start from the CRS's own geographic CRS, so no datum
shift is involved.   python3 tools/CrsRef/gen_west_lcc_reference.py
"""
import importlib.util, json, math, os, random, sqlite3, sys, warnings

warnings.simplefilter("ignore")
import pyproj
from pyproj import Transformer

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
spec = importlib.util.spec_from_file_location("gen_registry", os.path.join(ROOT, "tools", "CrsRef", "gen_registry.py"))
gr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gr)

db = sqlite3.connect(pyproj.datadir.get_data_dir() + "/proj.db")
cases = []
rnd = random.Random(777)
for (code,) in db.execute("select code from projected_crs where auth_name='EPSG' and deprecated=0 order by cast(code as integer)"):
    cr = pyproj.CRS.from_epsg(int(code))
    co = cr.coordinate_operation
    if co is None or co.method_name != "Lambert Conic Conformal (West Orientated)":
        continue
    v = gr.west_lcc(cr)
    base = cr.geodetic_crs
    ell = base.ellipsoid
    fe = -v["x_0"]
    src = "+proj=longlat +a=%.12f +rf=%.12f +no_defs" % (ell.semi_major_metre, ell.inverse_flattening)
    dst = "+proj=lcc +lat_1=%.12f +lat_0=%.12f +lon_0=%.12f +k_0=%.12f +x_0=0 +y_0=%.6f +a=%.12f +rf=%.12f +no_defs" % (v["lat_1"], v["lat_0"], v["lon_0"], v["k_0"], v["y_0"], ell.semi_major_metre, ell.inverse_flattening)
    t = Transformer.from_crs(src, dst, always_xy=True)
    a = cr.area_of_use
    pts = [((a.west + a.east) / 2, (a.south + a.north) / 2)]
    for _ in range(2):
        pts.append((rnd.uniform(a.west, a.east), rnd.uniform(a.south, a.north)))
    for lon, lat in pts:
        e, n = t.transform(lon, lat)
        cases.append([int(code), base.to_epsg(), round(lon, 9), round(lat, 9), round(fe - e, 6), round(n, 6)])
out = {"generated_by": "tools/CrsRef/gen_west_lcc_reference.py with pyproj %s (PROJ %s): the conic on the CRS's own ellipsoid, Westing = FE - E', Northing = N'" % (pyproj.__version__, pyproj.proj_version_str),
       "columns": ["epsg", "geographic_epsg", "lon", "lat", "westing", "northing"], "cases": cases}
path = os.path.join(ROOT, "tests", "Terra.Tests.Unit", "Geodesy", "Data", "west_lcc_reference_proj.json")
json.dump(out, open(path, "w"), indent=0)
print("wrote", path, len(cases), "cases for", len({c[0] for c in cases}), "CRS")
