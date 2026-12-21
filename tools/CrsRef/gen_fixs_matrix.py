#!/usr/bin/env python3
"""The sites of the any-place matrix of fix round S (tests/Terra.Tests.Unit/FixS/FixSAnyPlaceMatrixTests): synthetic ground in 36 places on every continent, in the plan and height systems of the place.

    <venv with pyproj numpy laspy lazrs tifffile copclib>/bin/python tools/CrsRef/gen_fixs_matrix.py <PROJ-data folder with us_nga_egm96_15.tif> <out folder>

Writes <out>/sites.json (everything a test needs and everything PROJ 9.8.1 says: the centre of the site in its CRS, the WKT of the CRS in the dialect of the file, the EGM96 separation N of PROJ at the
centre, the CRS->WGS 84 round trip) and the small data files of the encodings that the test cannot write itself (LAZ, COPC, GeoTIFF). The LAS 1.2 (GeoKeys) and LAS 1.4 (WKT) files are written by the test.
Every cloud is the same surface in local metres (z = H0 + 0.04 dx + 0.025 dy + 1.5 sin(dx/12) cos(dy/17), 2 cm of noise, 4,000 points in a 100 x 100 m square): the only differences between the sites are the place,
the coordinate system and the encoding."""
import json, math, os, struct, sys, warnings
warnings.simplefilter("ignore")
import numpy as np
import pyproj
from pyproj import CRS, Transformer

pyproj.datadir.append_data_dir(sys.argv[1])
OUT = sys.argv[2]
os.makedirs(OUT, exist_ok=True)
HALF = 50.0

# id, country, lon, lat, horizontal CRS, vertical CRS or None, encoding, ground height H0 (m above the vertical datum)
# enc: g12 = LAS 1.2 + GeoKeys; w1 = LAS 1.4 + WKT1 (GDAL); w2 = LAS 1.4 + WKT2; esri = LAS 1.4 + ESRI WKT without identifiers; laz = LAZ 1.4 WKT1; copc = COPC 1.4 WKT1; tif = GeoTIFF DEM; nocrs = LAS with no CRS, named in the job
SITES = [
 ("NL-Utrecht", "Netherlands", 5.1214, 52.0907, "EPSG:28992", "EPSG:5773", "w2", 3.0),
 ("CH-Bern", "Switzerland", 7.4474, 46.9480, "EPSG:2056", None, "esri", 540.0),
 ("PL-Warsaw", "Poland", 21.0122, 52.2297, "EPSG:2180", None, "g12", 100.0),
 ("ES-Madrid", "Spain", -3.7038, 40.4168, "EPSG:25830", "EPSG:5773", "w1", 650.0),
 ("NO-Tromso", "Norway", 18.9553, 69.6492, "EPSG:25834", "EPSG:5773", "w2", 8.0),
 ("SJ-Longyearbyen", "Svalbard", 15.6356, 78.2232, "EPSG:32633", None, "laz", 20.0),
 ("IS-Reykjavik", "Iceland", -21.9426, 64.1466, "EPSG:3057", None, "g12", 12.0),
 ("KE-Nairobi", "Kenya", 36.8219, -1.2921, "EPSG:21037", None, "w1", 1661.0),
 ("ZA-CapeTown", "South Africa", 18.4241, -33.9249, "EPSG:2048", None, "w1", 20.0),
 ("NG-Lagos", "Nigeria", 3.3792, 6.5244, "EPSG:26391", None, "tif", 20.0),
 ("EG-Cairo", "Egypt", 31.2357, 30.0444, "EPSG:22992", None, "w1", 23.0),
 ("JP-Kyoto", "Japan", 135.7681, 35.0116, "EPSG:6674", None, "w1", 52.0),
 ("IN-Delhi", "India", 77.2090, 28.6139, "EPSG:32643", None, "copc", 216.0),
 ("CN-Beijing", "China", 116.4074, 39.9042, "EPSG:4548", None, "w1", 44.0),
 ("KR-Seoul", "South Korea", 126.9780, 37.5665, "EPSG:5186", None, "w1", 38.0),
 ("ID-Jakarta", "Indonesia", 106.8456, -6.2088, "EPSG:32748", None, "laz", 8.0),
 ("IL-DeadSea", "Israel", 35.4800, 31.5600, "EPSG:2039", None, "w1", -430.0),
 ("NP-Kathmandu", "Nepal", 85.3240, 27.7172, "EPSG:32645", None, "w1", 1400.0),
 ("US-Austin", "United States", -97.7431, 30.2672, "EPSG:2277", "EPSG:6360", "w1", 150.0),
 ("US-Denver", "United States", -104.9903, 39.7392, "EPSG:2232", "EPSG:6360", "g12", 1609.0),
 ("US-Eugene", "United States", -123.0868, 44.0521, "EPSG:2992", "EPSG:8228", "w1", 130.0),
 ("CA-Vancouver", "Canada", -123.1207, 49.2827, "EPSG:26910", "EPSG:5773", "w2", 70.0),
 ("MX-Mexico", "Mexico", -99.1332, 19.4326, "EPSG:6372", None, "w1", 2240.0),
 ("US-Albers", "United States", -98.5, 39.5, "EPSG:5070", None, "esri", 600.0),
 ("US-Anchorage", "United States", -149.9003, 61.2181, "EPSG:3338", None, "esri", 40.0),
 ("US-Honolulu", "United States", -157.8583, 21.3069, "EPSG:26904", None, "g12", 5.0),
 ("CL-Valparaiso", "Chile", -71.6127, -33.0472, "EPSG:32719", None, "g12", 35.0),
 ("BR-SaoPaulo", "Brazil", -46.6333, -23.5505, "EPSG:31983", None, "g12", 760.0),
 ("BR-Polyconic", "Brazil", -46.6, -23.5, "EPSG:5880", None, "w1", 760.0),
 ("AR-Ushuaia", "Argentina", -68.3030, -54.8019, "EPSG:5344", None, "w1", 15.0),
 ("EC-Quito", "Ecuador", -78.4678, -0.1807, "EPSG:32717", None, "w1", 2850.0),
 ("AU-Sydney", "Australia", 151.2093, -33.8688, "EPSG:7856", None, "w2", 25.0),
 ("AU-Albers", "Australia", 133.0, -25.0, "EPSG:3577", None, "esri", 400.0),
 ("NZ-Auckland", "New Zealand", 174.7633, -36.8485, "EPSG:2193", None, "w1", 20.0),
 ("NZ-Wellington", "New Zealand", 174.7762, -41.2865, "EPSG:2193", "EPSG:5773", "tif", 30.0),
 ("FJ-Taveuni", "Fiji", -179.9000, -16.8500, "EPSG:32701", None, "w1", 30.0),
 ("FJ-Vanua", "Fiji", 179.9000, -16.5500, "EPSG:32760", None, "w1", 30.0),
 ("AQ-McMurdo", "Antarctica", 166.6686, -77.8419, "EPSG:3031", None, "w1", 24.0),
 ("AQ-SouthPole", "Antarctica", 20.0, -89.95, "EPSG:3031", None, "w1", 2835.0),
 ("AR-NorthPole", "Arctic", 20.0, 89.7, "EPSG:3995", None, "w1", 2.0),
 ("US-Austin-tif", "United States", -97.7431, 30.2672, "EPSG:2277", "EPSG:6360", "tif", 150.0),
 ("CUSTOM-Nairobi", "Kenya", 36.8219, -1.2921, "+proj=tmerc +lat_0=-1.2921 +lon_0=36.8219 +k=1 +x_0=500000 +y_0=10000000 +ellps=GRS80 +units=m +no_defs", None, "nocrs", 1661.0),
 ("CUSTOM-Nairobi-ft", "Kenya", 36.8219, -1.2921, "+proj=tmerc +lat_0=-1.2921 +lon_0=36.8219 +k=1 +x_0=1640419.9475 +y_0=0 +ellps=GRS80 +units=ft +no_defs", None, "nocrs", 1661.0),
]


def ground(dx, dy, h0):
    return h0 + 0.04 * dx + 0.025 * dy + 1.5 * np.sin(dx / 12.0) * np.cos(dy / 17.0)


def unit(crs):
    ai = crs.axis_info
    return ai[0].unit_conversion_factor if ai else 1.0


egm = Transformer.from_pipeline("+proj=vgridshift +grids=us_nga_egm96_15.tif +multiplier=1")
rows = []
for sid, country, lon, lat, h, v, enc, h0 in SITES:
    hc = CRS.from_user_input(h)
    tr = Transformer.from_crs("EPSG:4326", hc, always_xy=True)
    cx, cy = tr.transform(lon, lat)
    hf = unit(hc)
    vc = CRS.from_user_input(v) if v else None
    vf = unit(vc) if vc is not None else hf
    wkt = ""
    if enc in ("w1", "laz", "copc"):
        wkt = (CRS.from_user_input(h + "+" + v) if v else hc).to_wkt(version="WKT1_GDAL")
    elif enc == "w2":
        wkt = (CRS.from_user_input(h + "+" + v) if v else hc).to_wkt(version="WKT2_2019")
    elif enc == "esri":
        wkt = hc.to_wkt(version="WKT1_ESRI")
    n = float(egm.transform(lon, lat, 0.0)[2]) if v == "EPSG:5773" else 0.0   # h = H + N with N from PROJ at the centre
    back = Transformer.from_crs(hc, "EPSG:4326", always_xy=True).transform(cx, cy)
    row = dict(id=sid, country=country, lon=lon, lat=lat, hcrs=h, vcrs=v, enc=enc, h0=h0, cx=cx, cy=cy, hunit=hf, vunit=vf, wkt=wkt, n=n, lon_back=back[0], lat_back=back[1])
    rng = np.random.default_rng(777)
    dx = rng.uniform(-HALF, HALF, 4000)
    dy = rng.uniform(-HALF, HALF, 4000)
    z = ground(dx, dy, h0) + rng.normal(0, 0.02, 4000)
    X = cx + dx / hf
    Y = cy + dy / hf
    Z = z / vf
    if enc in ("laz", "copc"):
        import laspy
        if enc == "laz":
            hd = laspy.LasHeader(version="1.4", point_format=6)
            hd.scales = [0.001, 0.001, 0.001]
            hd.offsets = [math.floor(X.min()), math.floor(Y.min()), math.floor(Z.min())]
            las = laspy.LasData(hd)
            las.x, las.y, las.z = X, Y, Z
            las.classification = np.full(4000, 2, np.uint8)
            las.return_number = np.ones(4000, np.uint8)
            las.number_of_returns = np.ones(4000, np.uint8)
            hd.global_encoding.wkt = True
            las.header.vlrs.append(laspy.vlrs.VLR(user_id="LASF_Projection", record_id=2112, description="OGC WKT", record_data=wkt.encode() + b"\x00"))
            path = os.path.join(OUT, sid + ".laz")
            las.write(path)
        else:
            import copclib as copc
            off = copc.Vector3(float(math.floor(X.min())), float(math.floor(Y.min())), float(math.floor(Z.min())))
            cfg = copc.CopcConfigWriter(6, copc.Vector3(0.001, 0.001, 0.001), off, wkt)
            mn = np.array([X.min(), Y.min(), Z.min()]); mx = np.array([X.max(), Y.max(), Z.max()])
            ctr = (mn + mx) / 2.0
            half = float((mx - mn).max() / 2.0) * 1.001 + 1e-6
            cfg.copc_info.center_x, cfg.copc_info.center_y, cfg.copc_info.center_z = float(ctr[0]), float(ctr[1]), float(ctr[2])
            cfg.copc_info.halfsize = half
            cfg.las_header.min = copc.Vector3(float(mn[0]), float(mn[1]), float(mn[2])); cfg.las_header.max = copc.Vector3(float(mx[0]), float(mx[1]), float(mx[2]))
            path = os.path.join(OUT, sid + ".copc.laz")
            w = copc.FileWriter(path, cfg)
            pts = copc.Points(6)
            for i in range(4000):
                p = pts.CreatePoint()
                p.x = float(X[i]); p.y = float(Y[i]); p.z = float(Z[i]); p.classification = 2; p.return_number = 1; p.number_of_returns = 1
                pts.AddPoint(p)
            w.AddNode(copc.VoxelKey(0, 0, 0, 0), pts)
            w.Close()
        row["file"] = os.path.basename(path)
    if enc == "tif":
        import tifffile
        cell = 1.0
        nn = int(2 * HALF / cell)
        xs = (np.arange(nn) + 0.5) * cell - HALF
        ys = HALF - (np.arange(nn) + 0.5) * cell
        DX, DY = np.meshgrid(xs, ys)
        arr = (ground(DX, DY, h0) / vf).astype(np.float32)
        px = cell / hf
        tags = [(33550, 'd', 3, (px, px, 0.0), True), (33922, 'd', 6, (0.0, 0.0, 0.0, cx - HALF / hf, cy + HALF / hf, 0.0), True)]
        keys = [(1024, 0, 1, 1), (1025, 0, 1, 1), (3072, 0, 1, int(h.split(':')[1]))]
        if v:
            keys.append((4096, 0, 1, int(v.split(':')[1])))
        data = (1, 1, 0, len(keys)) + tuple(x for k in keys for x in k)
        tags.append((34735, 'H', len(data), data, True))
        tags.append((42113, 's', 6, "-9999\0", True))
        path = os.path.join(OUT, sid + ".tif")
        tifffile.imwrite(path, arr, photometric='minisblack', extratags=tags)
        row["file"] = os.path.basename(path)
    rows.append(row)
json.dump(dict(generated_by="pyproj %s / PROJ %s, tools/CrsRef/gen_fixs_matrix.py" % (pyproj.__version__, pyproj.proj_version_str), half=HALF, sites=rows), open(os.path.join(OUT, "sites.json"), "w"), indent=1)
print(len(rows), "sites")
