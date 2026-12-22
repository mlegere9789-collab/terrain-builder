"""Builds the small LiDAR delivery fixtures of tests/data/lidar_delivery (synthetic points, no real data).
Usage: python make_fixtures.py OUTDIR   (needs numpy, laspy, lazrs, pyproj)."""
import os, struct, sys, json
import numpy as np
import laspy
from pyproj import CRS, Transformer

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(20260101)

def cloud(epsg, lon, lat, n=240, half=60.0, z0=12.0, vertical_scale=1.0):
    """n points in a square of 2*half metres around (lon,lat), in the coordinates of EPSG epsg (the unit of the system), heights z0 +- few m (in the given vertical unit)."""
    t = Transformer.from_crs(4326, epsg, always_xy=True)
    cx, cy = t.transform(lon, lat)
    crs = CRS.from_epsg(epsg)
    unit = crs.axis_info[0].unit_conversion_factor
    h = half / unit
    xs = cx + rng.uniform(-h, h, n)
    ys = cy + rng.uniform(-h, h, n)
    zs = (z0 + 3.0 * np.sin(xs / 40.0) + rng.uniform(-0.3, 0.3, n)) / vertical_scale
    return xs, ys, zs

def write(name, xs, ys, zs, version="1.2", fmt=1, crs_wkt=None, geokeys=None, classes=None, scale=0.01, header_fix=None, vlr_wkt_bytes=None, compressed=None):
    hdr = laspy.LasHeader(point_format=fmt, version=version)
    hdr.scales = np.array([scale, scale, scale])
    hdr.offsets = np.array([np.floor(xs.min()), np.floor(ys.min()), np.floor(zs.min())])
    las = laspy.LasData(hdr)
    las.x = xs; las.y = ys; las.z = zs
    if classes is None:
        classes = np.where(zs > np.median(zs), 5, 2)
    if fmt not in (0,) or True:
        las.classification = classes.astype(np.uint8)
    if crs_wkt is not None:
        hdr.add_crs(crs_wkt) if hasattr(hdr, "add_crs") else None
    if geokeys is not None:
        keys = [(1024, 0, 1, 1), (1025, 0, 1, 1)] + [(k, 0, 1, v) for k, v in geokeys]
        data = struct.pack("<HHHH", 1, 1, 0, len(keys)) + b"".join(struct.pack("<HHHH", *k) for k in keys)
        las.header.vlrs.append(laspy.VLR(user_id="LASF_Projection", record_id=34735, description="GeoKeyDirectoryTag", record_data=data))
    path = os.path.join(out, name)
    las.write(path)
    if header_fix:
        header_fix(path)
    return path

def wkt1(epsg):
    return CRS.from_epsg(epsg).to_wkt(version="WKT1_GDAL")

# Cambridge, Massachusetts (labelled test case): EPSG:2249 NAD83 / Massachusetts Mainland (ftUS)
CAM = (-71.1106, 42.3736)
x, y, z = cloud(2249, *CAM, z0=12.0, vertical_scale=0.3048006096012192)
# 1 no CRS at all (LAS 1.2, format 1) - the commonest delivery quirk
write("nocrs_las12_fmt1.laz", x, y, z, "1.2", 1)
# 2 GeoKeys only: EPSG:2249 horizontal (ftUS) + NAVD88 height (5703, metres)... vertical unit in feet below
write("geokeys_2249_las12_fmt1.las", x, y, z, "1.2", 1, geokeys=[(3072, 2249), (3076, 9003), (4096, 5703), (4099, 9003)])
# 3 WKT1 in a LAS 1.4 format 6
h1 = write("wkt1_2249_las14_fmt6.laz", x, y, z, "1.4", 6, crs_wkt=CRS.from_epsg(2249))
# 4 WKT2 / OGC (projected) in LAS 1.4 format 7 : metres state plane 26986
xm, ym, zm = cloud(26986, *CAM, z0=12.0)
write("wkt2_26986_las14_fmt7.laz", xm, ym, zm, "1.4", 7, crs_wkt=CRS.from_epsg(26986))
# 5 compound CRS NAD83(2011) / MA Mainland ftUS + NAVD88 height (ftUS) EPSG:6491 + 6360
xc, yc, zc = cloud(6491, *CAM, z0=12.0, vertical_scale=0.3048006096012192)
comp = CRS.from_user_input("EPSG:6491+6360")
write("compound_6491_6360_las14_fmt6.laz", xc, yc, zc, "1.4", 6, crs_wkt=comp)
# 6 UTM 19N with no CRS in the file (second CRS family for the 'several systems in one folder' case)
xu, yu, zu = cloud(26919, *CAM, z0=12.0)
write("utm19n_las12_fmt0.las", xu, yu, zu, "1.2", 0, geokeys=[(3072, 26919), (3076, 9001)])
# 7 empty classification (all 0), LAS 1.4 format 8 (RGB+NIR), WKT
write("emptyclass_las14_fmt8.laz", x, y, z, "1.4", 8, crs_wkt=CRS.from_epsg(2249), classes=np.zeros(len(x)))
# 8 all point formats 0..10 without CRS (except where invalid for the version)
for f in range(0, 11):
    ver = "1.2" if f <= 3 else "1.3" if f in (4, 5) else "1.4"
    write("fmt%d_las%s_nocrs.laz" % (f, ver.replace(".", "")), x, y, z, ver, f)
# 9 header bounds that are wrong (zeros) - patch min/max in the header
def zero_bounds(path):
    with open(path, "r+b") as fh:
        fh.seek(179)
        fh.write(struct.pack("<6d", 0, 0, 0, 0, 0, 0))
write("wrongbounds_2249_las12.las", x, y, z, "1.2", 1, geokeys=[(3072, 2249), (3076, 9003)], header_fix=zero_bounds)
# 10 LAS 1.0 and 1.1 (patch the minor version byte: the 1.0 header has the same size as 1.1)
def to10(path):
    with open(path, "r+b") as fh:
        fh.seek(25); fh.write(bytes([0]))
write("las10_nocrs.las", x, y, z, "1.2", 0, header_fix=to10)
def to11(path):
    with open(path, "r+b") as fh:
        fh.seek(25); fh.write(bytes([1]))
write("las11_nocrs.las", x, y, z, "1.2", 1, header_fix=to11)
# 11 USGS 3DEP style name, NAD83(2011) UTM 19N (EPSG:6348) + NAVD88 (5703 metres) in the GeoKeys
xk, yk, zk = cloud(6348, *CAM, z0=12.0)
write("USGS_LPC_MA_CentralEastern_2021_B21_19TCH123456.laz", xk, yk, zk, "1.4", 6, crs_wkt=CRS.from_epsg(6348))
# 12 other places (any-place neutrality) without a CRS: Utrecht RD New, Valparaiso UTM 19S, Nairobi UTM 37S, Kyoto JGD2011 zone VI
for nm, epsg, lon, lat in [("utrecht_rd", 28992, 5.1214, 52.0907), ("valparaiso_utm19s", 32719, -71.6127, -33.0472), ("nairobi_utm37s", 32737, 36.8219, -1.2921), ("kyoto_jgd2011_vi", 6674, 135.7681, 35.0116)]:
    xx, yy, zz = cloud(epsg, lon, lat, z0=30.0)
    write("%s_nocrs.laz" % nm, xx, yy, zz, "1.2", 1)
print("ok")
