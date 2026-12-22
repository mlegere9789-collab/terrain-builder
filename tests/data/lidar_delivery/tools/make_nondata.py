"""Writes the non-elevation files that a LiDAR delivery folder carries (tile index in four formats, a README, FGDC-style metadata XML, a PDF stub, a CSV that is not points).
Usage: python make_nondata.py OUTDIR"""
import os, sys, struct, json
out = sys.argv[1]
os.makedirs(out, exist_ok=True)
# four tile outlines in a projected system (units of the delivery)
tiles = [("19TCH2030", 761000, 2961000), ("19TCH2031", 761500, 2961000), ("19TCH2130", 761000, 2961500), ("19TCH2131", 761500, 2961500)]
def ring(x, y, s=500):
    return [(x, y), (x + s, y), (x + s, y + s), (x, y + s), (x, y)]
# DXF (ASCII, R12 style closed polylines on a layer)
lines = ["0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1009", "0", "ENDSEC", "0", "SECTION", "2", "ENTITIES"]
for name, x, y in tiles:
    lines += ["0", "POLYLINE", "8", "TILES", "66", "1", "70", "1"]
    for (px, py) in ring(x, y)[:-1]:
        lines += ["0", "VERTEX", "8", "TILES", "10", repr(float(px)), "20", repr(float(py)), "30", "0.0"]
    lines += ["0", "SEQEND", "8", "TILES"]
    lines += ["0", "TEXT", "8", "NAMES", "10", repr(float(x + 20)), "20", repr(float(y + 20)), "30", "0.0", "40", "20.0", "1", name]
lines += ["0", "ENDSEC", "0", "EOF"]
open(os.path.join(out, "Lidar_Index_Tiles.dxf"), "w", newline="\n").write("\n".join(lines) + "\n")
# GeoJSON polygons
fc = {"type": "FeatureCollection", "features": [{"type": "Feature", "properties": {"TILE": n}, "geometry": {"type": "Polygon", "coordinates": [[list(p) for p in ring(x, y)]]}} for n, x, y in tiles]}
open(os.path.join(out, "lidar_tile_index.geojson"), "w").write(json.dumps(fc))
# KML polygons
kml = ['<?xml version="1.0" encoding="UTF-8"?>', '<kml xmlns="http://www.opengis.net/kml/2.2"><Document>']
for n, x, y in tiles:
    pts = " ".join("%f,%f,0" % (-71.0 + (px - 761000) * 1e-5, 42.0 + (py - 2961000) * 1e-5) for px, py in ring(x, y))
    kml.append("<Placemark><name>%s</name><Polygon><outerBoundaryIs><LinearRing><coordinates>%s</coordinates></LinearRing></outerBoundaryIs></Polygon></Placemark>" % (n, pts))
kml.append("</Document></kml>")
open(os.path.join(out, "tile_outlines.kml"), "w").write("\n".join(kml))
# Shapefile (polygon type 5) with .shx .dbf .prj
def shp(path):
    recs = []
    for n, x, y in tiles:
        r = ring(x, y)
        xs = [p[0] for p in r]; ys = [p[1] for p in r]
        content = struct.pack("<i4d2i", 5, min(xs), min(ys), max(xs), max(ys), 1, len(r)) + struct.pack("<i", 0) + b"".join(struct.pack("<2d", *p) for p in r)
        recs.append(content)
    body = b""; idx = b""; off = 50
    for i, c in enumerate(recs):
        rec = struct.pack(">2i", i + 1, len(c) // 2) + c
        idx += struct.pack(">2i", off, len(c) // 2)
        body += rec; off += len(rec) // 2
    allx = [p[0] for _, x, y in tiles for p in ring(x, y)]; ally = [p[1] for _, x, y in tiles for p in ring(x, y)]
    def header(length_words):
        return struct.pack(">i5ii", 9994, 0, 0, 0, 0, 0, length_words) + struct.pack("<2i4d4d", 1000, 5, min(allx), min(ally), max(allx), max(ally), 0, 0, 0, 0)
    open(path + ".shp", "wb").write(header(50 + len(body) // 2) + body)
    open(path + ".shx", "wb").write(header(50 + len(idx) // 2) + idx)
    fields = struct.pack("<32x")  # placeholder replaced below
    # dBase III with one character field TILE (10)
    n = len(tiles)
    hdr = struct.pack("<BBBBIHH20x", 3, 126, 1, 1, n, 32 + 32 + 1, 1 + 10)
    fld = b"TILE".ljust(11, b"\0") + b"C" + b"\0" * 4 + bytes([10, 0]) + b"\0" * 14
    recs_dbf = b"".join(b" " + t[0].ljust(10).encode() for t in tiles)
    open(path + ".dbf", "wb").write(hdr + fld + b"\r" + recs_dbf + b"\x1a")
    open(path + ".prj", "w").write('PROJCS["NAD83 / Massachusetts Mainland (ftUS)",GEOGCS["NAD83",DATUM["North_American_Datum_1983",SPHEROID["GRS 1980",6378137,298.257222101]],PRIMEM["Greenwich",0],UNIT["degree",0.0174532925199433]],PROJECTION["Lambert_Conformal_Conic_2SP"],PARAMETER["standard_parallel_1",42.6833333333333],PARAMETER["standard_parallel_2",41.7166666666667],PARAMETER["latitude_of_origin",41],PARAMETER["central_meridian",-71.5],PARAMETER["false_easting",656166.666666667],PARAMETER["false_northing",2460625],UNIT["US survey foot",0.304800609601219]]')
shp(os.path.join(out, "Latest_and_Best_Lidar_Index"))
open(os.path.join(out, "README.txt"), "w").write("Delivery notes\nLiDAR tiles are in the sub folders; the index file shows the tile outlines.\nCoordinates: state plane, feet.\n")
open(os.path.join(out, "tile_metadata.xml"), "w").write('<?xml version="1.0"?>\n<metadata><idinfo><citation><citeinfo><origin>Example survey</origin><title>Lidar delivery</title></citeinfo></citation></idinfo></metadata>\n')
open(os.path.join(out, "delivery_report.pdf"), "wb").write(b"%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n")
open(os.path.join(out, "tile_list.csv"), "w").write("tile,date,points\n19TCH2030,2021-04-02,12000000\n19TCH2031,2021-04-02,11800000\n")
print("ok")
