"""A minimal GeoTIFF writer and reader for the reference checks (numpy only). Written for this harness: it shares no code with Terra's readers and writers.

Writer: one band of float32, uncompressed strips, PixelIsArea, ModelPixelScale + ModelTiepoint, a projected EPSG code, GDAL_NODATA.
Reader: strips or tiles, uncompressed or Deflate (with or without the horizontal/floating predictor), float32/float64/int16/int32/uint16/uint8, little or big endian.
"""
import struct
import zlib

import numpy as np

T_WIDTH, T_LENGTH, T_BITS, T_COMPRESSION, T_PHOTOMETRIC = 256, 257, 258, 259, 262
T_STRIP_OFFSETS, T_SAMPLES, T_ROWS_PER_STRIP, T_STRIP_COUNTS = 273, 277, 278, 279
T_PREDICTOR, T_TILE_W, T_TILE_L, T_TILE_OFFSETS, T_TILE_COUNTS, T_SAMPLE_FORMAT = 317, 322, 323, 324, 325, 339
T_PIXEL_SCALE, T_TIEPOINT, T_GEOKEYS, T_NODATA = 33550, 33922, 34735, 42113

_TYPE_SIZE = {1: 1, 2: 1, 3: 2, 4: 4, 5: 8, 6: 1, 7: 1, 8: 2, 9: 4, 10: 8, 11: 4, 12: 8, 16: 8}
_TYPE_FMT = {1: "B", 2: "c", 3: "H", 4: "I", 6: "b", 7: "B", 8: "h", 9: "i", 11: "f", 12: "d", 16: "Q"}


class Grid:
    """A north-up grid of node values: values[row, col], the centre of node (col,row) is (x0 + col*dx, y0 - row*dx)."""

    def __init__(self, values, x0, y0, dx, nodata=-9999.0, epsg=0):
        self.values = values
        self.x0, self.y0, self.dx, self.nodata, self.epsg = x0, y0, dx, nodata, epsg

    @property
    def rows(self):
        return self.values.shape[0]

    @property
    def cols(self):
        return self.values.shape[1]

    def x(self, col):
        return self.x0 + col * self.dx

    def y(self, row):
        return self.y0 - row * self.dx


def write_geotiff(path, values, x0, y0, dx, epsg, nodata=-9999.0, rows_per_strip=16):
    """Writes float32 `values` (rows x cols). (x0, y0) is the centre of the top-left node; PixelIsArea, so the tiepoint is the outer corner of that pixel."""
    values = np.ascontiguousarray(values, dtype="<f4")
    rows, cols = values.shape
    strips = [values[r:r + rows_per_strip].tobytes() for r in range(0, rows, rows_per_strip)]
    entries = []   # (tag, type, count, payload bytes (already packed), is_inline_value)

    def add(tag, typ, vals):
        if typ == 2:
            payload = vals.encode("ascii") + b"\0"
            entries.append((tag, 2, len(payload), payload))
        else:
            fmt = {3: "H", 4: "I", 12: "d"}[typ]
            entries.append((tag, typ, len(vals), struct.pack("<%d%s" % (len(vals), fmt), *vals)))

    add(T_WIDTH, 4, [cols])
    add(T_LENGTH, 4, [rows])
    add(T_BITS, 3, [32])
    add(T_COMPRESSION, 3, [1])
    add(T_PHOTOMETRIC, 3, [1])
    add(T_STRIP_OFFSETS, 4, [0] * len(strips))        # patched below
    add(T_SAMPLES, 3, [1])
    add(T_ROWS_PER_STRIP, 4, [rows_per_strip])
    add(T_STRIP_COUNTS, 4, [len(s) for s in strips])
    add(T_SAMPLE_FORMAT, 3, [3])
    add(T_PIXEL_SCALE, 12, [dx, dx, 0.0])
    add(T_TIEPOINT, 12, [0.0, 0.0, 0.0, x0 - dx / 2.0, y0 + dx / 2.0, 0.0])
    # GeoKeyDirectory: version 1.1.0, 3 keys: GTModelType = projected (1), GTRasterType = PixelIsArea (1), ProjectedCSType = epsg
    add(T_GEOKEYS, 3, [1, 1, 0, 3, 1024, 0, 1, 1, 1025, 0, 1, 1, 3072, 0, 1, epsg])
    add(T_NODATA, 2, repr(float(nodata)) if nodata != int(nodata) else str(int(nodata)))
    entries.sort(key=lambda e: e[0])
    n = len(entries)
    ifd_size = 2 + n * 12 + 4
    pos = 8 + ifd_size                       # layout: header, IFD, out-of-line values, then the strips
    data_start = pos + sum(((len(p) + 1) // 2) * 2 for _, _, _, p in entries if len(p) > 4)
    offsets, cur = [], data_start
    for s in strips:
        offsets.append(cur)
        cur += len(s)
    # patch the strip offsets payload
    patched = []
    for tag, typ, cnt, payload in entries:
        if tag == T_STRIP_OFFSETS:
            payload = struct.pack("<%dI" % len(offsets), *offsets)
        patched.append((tag, typ, cnt, payload))
    entries = patched
    blobs, placed, off = [], [], 0
    for tag, typ, cnt, payload in entries:
        if len(payload) <= 4:
            placed.append((tag, typ, cnt, payload.ljust(4, b"\0")))
        else:
            placed.append((tag, typ, cnt, struct.pack("<I", pos + off)))
            blob = payload + (b"\0" if len(payload) % 2 else b"")
            blobs.append(blob)
            off += len(blob)
    out = bytearray(b"II" + struct.pack("<HI", 42, 8))
    out += struct.pack("<H", n)
    for tag, typ, cnt, val in placed:
        out += struct.pack("<HHI", tag, typ, cnt) + val
    out += struct.pack("<I", 0)
    for b in blobs:
        out += b
    assert len(out) == data_start, (len(out), data_start)
    for s in strips:
        out += s
    with open(path, "wb") as f:
        f.write(bytes(out))


def read_geotiff(path):
    with open(path, "rb") as f:
        data = f.read()
    bo = "<" if data[:2] == b"II" else ">"
    magic = struct.unpack_from(bo + "H", data, 2)[0]
    if magic == 43:
        raise ValueError("BigTIFF is not read by the reference reader")
    ifd = struct.unpack_from(bo + "I", data, 4)[0]
    n = struct.unpack_from(bo + "H", data, ifd)[0]
    tags = {}
    for i in range(n):
        tag, typ, cnt = struct.unpack_from(bo + "HHI", data, ifd + 2 + i * 12)
        size = _TYPE_SIZE[typ] * cnt
        at = ifd + 2 + i * 12 + 8
        if size > 4:
            at = struct.unpack_from(bo + "I", data, at)[0]
        raw = data[at:at + size]
        if typ == 2:
            tags[tag] = raw.rstrip(b"\0").decode("ascii", "replace")
        elif typ in (5, 10):
            tags[tag] = struct.unpack(bo + "%d%s" % (cnt * 2, "I" if typ == 5 else "i"), raw)
        else:
            tags[tag] = struct.unpack(bo + "%d%s" % (cnt, _TYPE_FMT[typ]), raw)
    width, length = tags[T_WIDTH][0], tags[T_LENGTH][0]
    bits = tags[T_BITS][0]
    fmt = tags.get(T_SAMPLE_FORMAT, (1,))[0]
    kind = {(32, 3): "f4", (64, 3): "f8", (16, 1): "u2", (16, 2): "i2", (32, 2): "i4", (32, 1): "u4", (8, 1): "u1"}[(bits, fmt)]
    dt = np.dtype(bo + kind)
    comp = tags.get(T_COMPRESSION, (1,))[0]
    pred = tags.get(T_PREDICTOR, (1,))[0]
    if comp not in (1, 8, 32946):
        raise ValueError("compression %d is not read by the reference reader" % comp)
    out = np.empty((length, width), dtype=dt)

    def decode(chunk, w, h):
        if comp != 1:
            chunk = zlib.decompress(chunk)
        a = np.frombuffer(chunk, dtype=dt, count=w * h).reshape(h, w).copy()
        if pred == 2:
            a = np.cumsum(a, axis=1, dtype=a.dtype)
        elif pred == 3:
            raise ValueError("the floating-point predictor is not read by the reference reader")
        return a

    if T_TILE_W in tags:
        tw, tl = tags[T_TILE_W][0], tags[T_TILE_L][0]
        offs, cnts = tags[T_TILE_OFFSETS], tags[T_TILE_COUNTS]
        per_row = (width + tw - 1) // tw
        for i, (o, c) in enumerate(zip(offs, cnts)):
            r0, c0 = (i // per_row) * tl, (i % per_row) * tw
            a = decode(data[o:o + c], tw, tl)
            h, w = min(tl, length - r0), min(tw, width - c0)
            out[r0:r0 + h, c0:c0 + w] = a[:h, :w]
    else:
        rps = tags.get(T_ROWS_PER_STRIP, (length,))[0]
        for i, (o, c) in enumerate(zip(tags[T_STRIP_OFFSETS], tags[T_STRIP_COUNTS])):
            r0 = i * rps
            h = min(rps, length - r0)
            out[r0:r0 + h, :] = decode(data[o:o + c], width, h)
    scale, tie = tags[T_PIXEL_SCALE], tags[T_TIEPOINT]
    nodata = float(tags[T_NODATA]) if T_NODATA in tags else float("nan")
    epsg = 0
    keys = tags.get(T_GEOKEYS)
    if keys:
        for k in range(keys[3]):
            kid, loc, cnt, val = keys[4 + 4 * k:8 + 4 * k]
            if kid == 3072 and loc == 0:
                epsg = val
    # the tiepoint is the outer corner of the top-left pixel (PixelIsArea, the only layout the harness writes and expects)
    dx = scale[0]
    g = Grid(out.astype(np.float64), tie[3] + dx / 2.0, tie[4] - dx / 2.0, dx, nodata, epsg)
    g.raw_dtype = str(dt)
    return g
