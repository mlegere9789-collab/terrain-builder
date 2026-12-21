#!/usr/bin/env python3
"""The names ArcGIS and other ESRI-dialect writers give to the coordinate systems of the Terra registry (fix round S, QC-11 M-4 / m-4).

    python3 tools/CrsRef/gen_fixs_esri_names.py <src/Terra.Geodesy/epsg_registry.json.gz> <src/Terra.Geodesy/esri_names.json.gz>

An ESRI WKT carries no identifier ("NZGD_2000_New_Zealand_Transverse_Mercator", GCS "GCS_NZGD_2000", datum "D_NZGD_2000"): the name is the only thing that says which EPSG system it is, and the datum
name is the only thing that gives its datum shift. PROJ keeps the ESRI aliases of the EPSG objects (its alias table, MIT licence); this script reads them through pyproj and writes, for the systems
of the registry only,   {"p": {key: [epsg code ...]}, "g": {key: [...]}, "d": {key: [datum code ...]}}   where key = the name in lower case without anything but letters and digits."""
import gzip, json, re, sys, warnings
warnings.simplefilter("ignore")
import pyproj
from pyproj import CRS

reg = json.load(gzip.open(sys.argv[1]))


def key(s):
    return re.sub(r"[^a-z0-9]", "", s.lower())


out = {"generated_by": "pyproj " + pyproj.__version__ + " / PROJ " + pyproj.proj_version_str + ", tools/CrsRef/gen_fixs_esri_names.py", "p": {}, "g": {}, "d": {}}


def add(table, k, code):
    lst = table.setdefault(k, [])
    if code not in lst:
        lst.append(code)


for code, e in reg["geog"].items():
    try:
        w = CRS.from_epsg(int(code)).to_wkt(version="WKT1_ESRI")
    except Exception:
        continue
    m = re.match(r'GEOGCS\["([^"]+)"', w)
    if m:
        add(out["g"], key(m.group(1)), code)
    d = re.search(r'DATUM\["([^"]+)"', w)
    dc = e.get("dc")
    if d and dc:
        add(out["d"], key(d.group(1)), dc)
for code, e in reg["proj"].items():
    try:
        w = CRS.from_epsg(int(code)).to_wkt(version="WKT1_ESRI")
    except Exception:
        continue
    m = re.match(r'PROJCS\["([^"]+)"', w)
    if m:
        add(out["p"], key(m.group(1)), code)
for t in ("p", "g", "d"):
    out[t] = {k: sorted(v, key=int) for k, v in sorted(out[t].items())}
with gzip.open(sys.argv[2], "wt", compresslevel=9) as f:
    json.dump(out, f, separators=(",", ":"))
print({t: len(out[t]) for t in ("p", "g", "d")})
