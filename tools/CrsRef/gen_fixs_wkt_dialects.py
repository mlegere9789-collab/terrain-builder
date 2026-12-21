#!/usr/bin/env python3
"""WKT texts of every coordinate system of the Terra registry in the dialects that LAS files, GeoTIFFs and sidecar files carry (fix round S, QC-11 M-4).

    python3 tools/CrsRef/gen_fixs_wkt_dialects.py <src/Terra.Geodesy/epsg_registry.json.gz> <out.json.gz>

For every projected, geographic and compound CRS of the registry that pyproj (PROJ 9.8.1) knows: WKT1_GDAL ("gdal"), WKT1_ESRI ("esri", the form ArcGIS writes: ESRI names, no identifiers
except where PROJ keeps them), WKT2_2019 ("wkt2"), and the GDAL and WKT2 texts with the identifiers removed ("gdal_noid", "wkt2_noid": what QGIS / liblas writers without an authority
database produce). Also two reference points inside the area of use (lon, lat) and PROJ's own x, y for the CRS (EPSG:4326 -> CRS, no grids) so that a test can compare the definition that
was read back with the registry entry by position, not only by name. Writes {"generated_by", "rows": [[code, kind, gdal, esri, wkt2, gdal_noid, wkt2_noid, [lon,lat,x,y]...]]}."""
import gzip, json, re, sys, warnings
warnings.simplefilter("ignore")
import pyproj
from pyproj import CRS, Transformer

reg = json.load(gzip.open(sys.argv[1]))
codes = [("proj", int(k)) for k in reg["proj"]] + [("geog", int(k)) for k in reg["geog"]] + [("comp", int(k)) for k in reg["comp"]]


def strip_ids(w):
    w = re.sub(r',\s*AUTHORITY\["[^"]*","[^"]*"\]', "", w)
    w = re.sub(r',\s*ID\["[^"]*",[^\[\]]*(?:\[[^\[\]]*\])?[^\[\]]*\]', "", w)
    return w


rows = []
for kind, code in codes:
    try:
        c = CRS.from_epsg(code)
    except Exception:
        continue
    try:
        gdal = c.to_wkt(version="WKT1_GDAL")
    except Exception:
        gdal = ""
    try:
        esri = c.to_wkt(version="WKT1_ESRI")
    except Exception:
        esri = ""
    wkt2 = c.to_wkt(version="WKT2_2019")
    pts = []
    if kind == "proj":
        a = c.area_of_use
        if a is not None:
            w, s, e, n = a.west, a.south, a.east, a.north
            if w > e:
                e += 360.0
            try:
                t = Transformer.from_crs("EPSG:4326", c, always_xy=True)
                for fx, fy in ((0.5, 0.5), (0.2, 0.3), (0.8, 0.7)):
                    lon = w + (e - w) * fx
                    lat = s + (n - s) * fy
                    lon = ((lon + 180.0) % 360.0) - 180.0
                    x, y = t.transform(lon, lat)
                    if x == float("inf") or y == float("inf"):
                        continue
                    pts.append([round(lon, 6), round(lat, 6), x, y])
            except Exception:
                pts = []
    rows.append([code, kind, gdal, esri, wkt2, strip_ids(gdal) if gdal else "", strip_ids(wkt2), pts])
out = {"generated_by": "pyproj " + pyproj.__version__ + " / PROJ " + pyproj.proj_version_str + ", tools/CrsRef/gen_fixs_wkt_dialects.py", "rows": rows}
with gzip.open(sys.argv[2], "wt", compresslevel=9) as f:
    json.dump(out, f, separators=(",", ":"))
print(len(rows), "crs")
