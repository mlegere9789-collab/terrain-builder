#!/usr/bin/env python3
"""Writes the two SYNTHETIC tutorial tiles of Terrain Builder (QC-1 N-17): small elevation rasters that are invented, not measured, so that the tutorial
works for a person anywhere on Earth and in other coordinate-system families than the one of the real example (metric Lambert grid, France).

    python3 tools/tutorial/gen_synthetic_tiles.py [out_dir]       (default: src/Terra.Plugin, where the plug-in embeds them)

  Terra.Tutorial.Synthetic_UTM35S_metres.tif      WGS 84 / UTM zone 35S (EPSG:32735), transverse Mercator, metres, southern hemisphere; 120 x 120 pixels of 1 m
  Terra.Tutorial.Synthetic_Albers_metres.tif     GDA94 / Australian Albers (EPSG:3577), Albers equal-area conic, metres, southern hemisphere; 110 x 110 pixels of 1 m
(A tile in US survey feet was tried and the build refuses it on purpose: error E207, "not a plane in metres": horizontal coordinates must be metric.)

Both are float32 GeoTIFFs (heights in metres, no vertical datum named: the heights are invented). The surface is a gentle slope with four smooth hills and a
hollow, plus three flat-roofed "buildings" of 5 to 11 m that stand out of it, so that the tutorial shows terrain and built volumes. Everything is computed with
+ - * / and nothing else (no sin, no random numbers): the files are byte-identical on every machine and every run. Licence: CC0 1.0 (made for Terrain Builder).
Prints the SHA-256 of each file (recorded in docs/PROVENANCE.md and checked by a test).
"""
import hashlib, os, struct, sys

BUILDINGS = [  # (u0, v0, width, depth, height above the ground at the middle), metres from the south-west corner of the tile
    (40.0, 55.0, 16.0, 12.0, 8.0),
    (62.0, 30.0, 10.0, 10.0, 5.0),
    (75.0, 70.0, 14.0, 9.0, 11.0),
]


def bump(u, v, cx, cy, r, h):
    d2 = ((u - cx) * (u - cx) + (v - cy) * (v - cy)) / (r * r)
    if d2 >= 1.0:
        return 0.0
    t = 1.0 - d2
    return h * t * t * (3.0 - 2.0 * t)


def ground(u, v):
    z = 100.0 + 0.05 * u + 0.03 * v
    z += bump(u, v, 35.0, 40.0, 55.0, 14.0) + bump(u, v, 90.0, 85.0, 40.0, 9.0) + bump(u, v, 95.0, 25.0, 30.0, -4.0) + bump(u, v, 20.0, 100.0, 35.0, 6.0)
    return z


def surface(u, v):
    for u0, v0, w, d, h in BUILDINGS:
        if u0 <= u <= u0 + w and v0 <= v <= v0 + d:
            return ground(u0 + w / 2.0, v0 + d / 2.0) + h
    return ground(u, v)


def tiff(path, width, height, east0, north_top, step, epsg, linear_unit, step_m):
    rows = []
    for r in range(height):
        v = (height - 1 - r + 0.5) * step_m          # north first
        rows.append(struct.pack("<%df" % width, *[surface((c + 0.5) * step_m, v) for c in range(width)]))
    data = b"".join(rows)
    keys = [(1024, 0, 1, 1), (1025, 0, 1, 1), (3072, 0, 1, epsg), (3076, 0, 1, linear_unit), (4099, 0, 1, 9001)]
    geokeys = struct.pack("<%dH" % (4 + 4 * len(keys)), 1, 1, 0, len(keys), *[x for k in keys for x in k])
    nodata = b"-9999\x00"
    scale = struct.pack("<3d", step, step, 0.0)
    tie = struct.pack("<6d", 0.0, 0.0, 0.0, east0, north_top, 0.0)
    entries = []   # (tag, type, count, payload bytes or int)
    entries.append((256, 4, 1, width))
    entries.append((257, 4, 1, height))
    entries.append((258, 3, 1, 32))
    entries.append((259, 3, 1, 1))
    entries.append((262, 3, 1, 1))
    entries.append((273, 4, 1, None))                # strip offset, patched below
    entries.append((277, 3, 1, 1))
    entries.append((278, 4, 1, height))
    entries.append((279, 4, 1, len(data)))
    entries.append((284, 3, 1, 1))
    entries.append((339, 3, 1, 3))
    entries.append((33550, 12, 3, scale))
    entries.append((33922, 12, 6, tie))
    entries.append((34735, 3, len(geokeys) // 2, geokeys))
    entries.append((42113, 2, len(nodata), nodata))
    entries.sort(key=lambda e: e[0])
    header = 8
    ifd_size = 2 + 12 * len(entries) + 4
    pos = header + len(data)
    pos += pos % 2
    ifd_at = pos
    extra_at = ifd_at + ifd_size
    extra = b""
    body = struct.pack("<H", len(entries))
    for tag, typ, count, payload in entries:
        if tag == 273:
            payload = header
        if isinstance(payload, int):
            val = struct.pack("<I", payload) if typ == 4 else struct.pack("<HH", payload, 0)
            body += struct.pack("<HHI", tag, typ, count) + val
        else:
            if len(payload) <= 4:
                body += struct.pack("<HHI", tag, typ, count) + payload.ljust(4, b"\x00")
            else:
                off = extra_at + len(extra)
                body += struct.pack("<HHII", tag, typ, count, off)
                extra += payload + (b"\x00" if len(payload) % 2 else b"")
    body += struct.pack("<I", 0)
    blob = b"II*\x00" + struct.pack("<I", ifd_at) + data + (b"\x00" if (header + len(data)) % 2 else b"") + body + extra
    with open(path, "wb") as fh:
        fh.write(blob)
    return hashlib.sha256(blob).hexdigest()


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "Terra.Plugin")
    os.makedirs(out, exist_ok=True)
    a = tiff(os.path.join(out, "Terra.Tutorial.Synthetic_UTM35S_metres.tif"), 120, 120, 420000.0, 7210120.0, 1.0, 32735, 9001, 1.0)
    b = tiff(os.path.join(out, "Terra.Tutorial.Synthetic_Albers_metres.tif"), 110, 110, 278000.0, -3602290.0, 1.0, 3577, 9001, 1.0)
    print("Terra.Tutorial.Synthetic_UTM35S_metres.tif", a)
    print("Terra.Tutorial.Synthetic_Albers_metres.tif", b)


if __name__ == "__main__":
    main()
