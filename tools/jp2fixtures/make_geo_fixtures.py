#!/usr/bin/env python3
"""Writes the georeferenced JPEG 2000 test files of tests/data/jp2 (formats/ and massgis_like/); see README.md."""
import os, struct, sys, shutil
import numpy as np
import opjtools as t

OUT = sys.argv[1] if len(sys.argv) > 1 else '.'
for d in ('formats', 'massgis_like'):
    os.makedirs(f'{OUT}/{d}', exist_ok=True)


def box(typ, payload):
    return struct.pack('>I', 8 + len(payload)) + typ + payload


def codestream_of(path):
    b = open(path, 'rb').read()
    if b[:2] == b'\xff\x4f':
        return b
    # a JP2 made by OpenJPEG: find the jp2c box
    pos = 0
    while pos < len(b):
        n, typ = struct.unpack('>I4s', b[pos:pos + 8])
        if typ == b'jp2c':
            return b[pos + 8:pos + n]
        pos += n
    raise ValueError('no codestream')


def siz_of(cs):
    return struct.unpack('>IIIIIIIIH', cs[6:6 + 34])  # Xsiz,Ysiz,XO,YO,XT,YT,XTO,YTO,Csiz  (after marker, Lsiz, Rsiz)


def wrap_jp2(cs, extra_boxes=(), prec=16, signed=True, ncomp=1, palette=None):
    w, h = struct.unpack('>I', cs[8:12])[0], struct.unpack('>I', cs[12:16])[0]
    ihdr = box(b'ihdr', struct.pack('>IIHBBBB', h, w, ncomp, (prec - 1) | (0x80 if signed else 0), 7, 0, 0))
    colr = box(b'colr', struct.pack('>BBBI', 1, 0, 0, 17 if ncomp == 1 else 16))
    inner = ihdr + colr
    if palette is not None:
        n = len(palette)
        pclr = struct.pack('>HB', n, 3) + bytes([7, 7, 7]) + b''.join(bytes(c) for c in palette)
        cmap = b''.join(struct.pack('>HBB', 0, 1, i) for i in range(3))
        inner += box(b'pclr', pclr) + box(b'cmap', cmap)
    out = box(b'jP  ', b'\r\n\x87\n') + box(b'ftyp', b'jp2 \x00\x00\x00\x00jp2 ') + box(b'jp2h', inner)
    for b in extra_boxes:
        out += b
    out += box(b'jp2c', cs)
    return out


def geotiff(width, height, scale, tie_xy, epsg, point=False, nodata=None, vert_unit=None):
    """A little-endian GeoTIFF header (no image data) as the GeoJP2 box wants: pixel scale, tie point at the top-left corner of the first pixel, the keys."""
    keys = [(1, 1, 0, 3 + (1 if vert_unit else 0)), (1024, 0, 1, 1), (1025, 0, 1, 2 if point else 1), (3072, 0, 1, epsg)]
    if vert_unit:
        keys.append((4099, 0, 1, vert_unit))
    gk = [v for k in keys for v in k]
    entries = []  # (tag,type,count,data bytes)
    entries.append((256, 4, 1, struct.pack('<I', width)))
    entries.append((257, 4, 1, struct.pack('<I', height)))
    entries.append((33550, 12, 3, struct.pack('<3d', scale[0], scale[1], 0.0)))
    entries.append((33922, 12, 6, struct.pack('<6d', 0, 0, 0, tie_xy[0], tie_xy[1], 0.0)))
    entries.append((34735, 3, len(gk), struct.pack('<%dH' % len(gk), *gk)))
    if nodata is not None:
        s = (str(nodata) + '\0').encode()
        entries.append((42113, 2, len(s), s))
    entries.sort()
    n = len(entries)
    off = 8 + 2 + 12 * n + 4
    blob = b''
    ifd = b''
    for tag, typ, cnt, data in entries:
        if len(data) <= 4:
            ifd += struct.pack('<HHI', tag, typ, cnt) + data.ljust(4, b'\0')
        else:
            ifd += struct.pack('<HHII', tag, typ, cnt, off + len(blob))
            blob += data + (b'\0' if len(data) % 2 else b'')
    return b'II*\0' + struct.pack('<I', 8) + struct.pack('<H', n) + ifd + struct.pack('<I', 0) + blob


GEOJP2_UUID = bytes.fromhex('b14bf8bd083d4b43a5ae8cd7d5a6ce03')


def grid(h, w, lo, hi, seed, nodata_value=None, nodata_share=0.0):
    r = np.random.default_rng(seed)
    y, x = np.mgrid[0:h, 0:w]
    z = np.sin(x / 40.0) * 20 + np.cos(y / 25.0) * 15 + (x + y) * 0.03 + r.normal(0, 0.6, (h, w))
    z = (z - z.min()) / (z.max() - z.min()) * (hi - lo) + lo
    z = np.round(z).astype(int)
    if nodata_value is not None:
        edge = (x - w * 0.15) * 0.6 + (y - h * 0.5) + np.sin(x / 90.0) * 120
        z[edge < 0] = nodata_value
    return z


def enc(path, planes, prec, signed, **kw):
    t.enc(planes, path, prec=prec, signed=signed, **kw)
    return open(path, 'rb').read()


def write(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(data)


tmp = f'{OUT}/_tmp.j2k'
# ---- the owner's kind of file: 16-bit signed whole metres, nodata 1099, 0.5 m cells, UTM 19N, RPCL, 30 layers, precincts, one tile ----
z = grid(900, 1400, -60, 180, 11, 1099)
cs = codestream_of_path = None
t.enc([z], tmp, prec=16, signed=True, n=8, prog=2, layers=30, prec_sizes='6,6;6,6;7,7;7,7;7,7;7,7;7,7;7,7', cbw=64, cbh=64)
cs = codestream_of(tmp)
write(f'{OUT}/massgis_like/Lidar_Elevation_2013to2021.jp2', wrap_jp2(cs, prec=16, signed=True))
np.save(tmp + '.npy', z)
import hashlib
open(f'{OUT}/massgis_like/expected_sha256.txt', 'w').write(hashlib.sha256(z.astype('<i2').tobytes()).hexdigest() + '\n')
# a window of the expected heights, to read back: columns 1020..1099, rows 0..39 (80 x 40, int16 little-endian), on the coast: heights and no-data both
write(f'{OUT}/massgis_like/expected_window_1020_0_80x40.bin', z[0:40, 1020:1100].astype('<i2').tobytes())

# ---- formats: GeoJP2, GMLJP2, world file, GDAL aux.xml, feet, scaled integers, classes ----
f = grid(120, 160, 100, 400, 3)
cs = None
t.enc([f], tmp, prec=16, signed=False, n=4, tw=64, th=64)
cs = codestream_of(tmp)
# GeoJP2: UTM 17N (EPSG:32617), 2 m cells, upper-left corner of the first cell (500000, 4400000), pixel is area
write(f'{OUT}/formats/geojp2_utm17.jp2', wrap_jp2(cs, [box(b'uuid', GEOJP2_UUID + geotiff(160, 120, (2.0, 2.0), (500000.0, 4400000.0), 32617, nodata=0))], prec=16, signed=False))
# GMLJP2 in an xml box: Dutch RD (EPSG:28992), 1 m cells, origin = centre of the first pixel
gml = ('<?xml version="1.0"?><gml:FeatureCollection xmlns:gml="http://www.opengis.net/gml"><gml:featureMember><gml:RectifiedGridCoverage><gml:rectifiedGridDomain><gml:RectifiedGrid dimension="2">'
       '<gml:limits><gml:GridEnvelope><gml:low>0 0</gml:low><gml:high>159 119</gml:high></gml:GridEnvelope></gml:limits><gml:axisName>x</gml:axisName><gml:axisName>y</gml:axisName>'
       '<gml:origin><gml:Point gml:id="P1" srsName="urn:ogc:def:crs:EPSG::28992"><gml:pos>136500.5 456999.5</gml:pos></gml:Point></gml:origin>'
       '<gml:offsetVector srsName="urn:ogc:def:crs:EPSG::28992">1 0</gml:offsetVector><gml:offsetVector srsName="urn:ogc:def:crs:EPSG::28992">0 -1</gml:offsetVector>'
       '</gml:RectifiedGrid></gml:rectifiedGridDomain></gml:RectifiedGridCoverage></gml:featureMember></gml:FeatureCollection>')
write(f'{OUT}/formats/gmljp2_rd.jp2', wrap_jp2(cs, [box(b'xml ', gml.encode())], prec=16, signed=False))
# a raw codestream with a world file and a .prj (Chilean UTM 19S, EPSG:32719), 5 m cells
write(f'{OUT}/formats/worldfile.j2k', cs)
write(f'{OUT}/formats/worldfile.j2w', b'5.0\n0.0\n0.0\n-5.0\n350002.5\n6300002.5\n')
write(f'{OUT}/formats/worldfile.prj', b'PROJCS["WGS 84 / UTM zone 19S",GEOGCS["WGS 84",DATUM["WGS_1984",SPHEROID["WGS 84",6378137,298.257223563]],PRIMEM["Greenwich",0],UNIT["degree",0.0174532925199433]],PROJECTION["Transverse_Mercator"],PARAMETER["latitude_of_origin",0],PARAMETER["central_meridian",-69],PARAMETER["scale_factor",0.9996],PARAMETER["false_easting",500000],PARAMETER["false_northing",10000000],UNIT["metre",1],AUTHORITY["EPSG","32719"]]')
# GDAL .aux.xml: SRS, GeoTransform, NoDataValue, UnitType, Scale and Offset, statistics
write(f'{OUT}/formats/auxxml.j2k', cs)
write(f'{OUT}/formats/auxxml.j2k.aux.xml', ('<PAMDataset><SRS dataAxisToSRSAxisMapping="1,2">PROJCS[&quot;NAD83 / UTM zone 10N&quot;,GEOGCS[&quot;NAD83&quot;,DATUM[&quot;North_American_Datum_1983&quot;,SPHEROID[&quot;GRS 1980&quot;,6378137,298.257222101]],PRIMEM[&quot;Greenwich&quot;,0],UNIT[&quot;degree&quot;,0.0174532925199433]],PROJECTION[&quot;Transverse_Mercator&quot;],PARAMETER[&quot;latitude_of_origin&quot;,0],PARAMETER[&quot;central_meridian&quot;,-123],PARAMETER[&quot;scale_factor&quot;,0.9996],PARAMETER[&quot;false_easting&quot;,500000],PARAMETER[&quot;false_northing&quot;,0],UNIT[&quot;metre&quot;,1],AUTHORITY[&quot;EPSG&quot;,&quot;26910&quot;]]</SRS>'
    '<GeoTransform>  5.5000000000000000e+05,  1.0000000000000000e+00,  0.0000000000000000e+00,  5.0500000000000000e+06,  0.0000000000000000e+00, -1.0000000000000000e+00</GeoTransform>'
    '<PAMRasterBand band="1"><NoDataValue>0</NoDataValue><UnitType>ft</UnitType><Offset>-50</Offset><Scale>0.1</Scale>'
    '<Metadata><MDI key="STATISTICS_MINIMUM">100</MDI><MDI key="STATISTICS_MAXIMUM">400</MDI><MDI key="STATISTICS_MEAN">250</MDI><MDI key="STATISTICS_STDDEV">60</MDI></Metadata></PAMRasterBand></PAMDataset>').encode())
# a raster of classes: 8-bit values 1..5 with a palette in the file and a table of 5 rows beside it
cls = np.random.default_rng(5).integers(1, 6, (100, 120))
t.enc([cls], tmp, prec=8, signed=False, n=3)
cs8 = codestream_of(tmp)
write(f'{OUT}/formats/landcover_palette.jp2', wrap_jp2(cs8, [box(b'xml ', gml.encode())], prec=8, signed=False, palette=[(0, 0, 0), (200, 0, 0), (0, 200, 0), (0, 0, 200), (200, 200, 0), (0, 200, 200)] + [(9, 9, 9)] * 250))
# classes without a palette: a handful of values, discrete in the metadata of the producer
write(f'{OUT}/formats/classes_plain.jp2', wrap_jp2(cs8, [box(b'xml ', gml.encode())], prec=8, signed=False))
# an elevation raster with nothing stated (no unit, no no-data, no statistics): the audit has to say so
write(f'{OUT}/formats/nothing_stated.jp2', wrap_jp2(cs, [box(b'xml ', gml.encode())], prec=16, signed=False))
os.remove(tmp)
os.remove(tmp + '.npy')
print('geo fixtures written')
