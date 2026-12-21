#!/usr/bin/env python3
"""Builds Terra.Sun.tzgrid.bin: a compact quadtree of the legal time zone of every place on Earth (QC-8 M2).

Source: the zone boundary polygons of timezone-boundary-builder (release 2026f, derived from OpenStreetMap, licence ODbL 1.0),
read through the Python package timezonefinder 9.x (MIT) and its data package timezonefinder-data (ODbL 1.0).
The polygons are rasterised on tiles of 10 x 10 degrees with 1024 x 1024 pixels (0.00977 degrees, about 1.1 km), and each tile
is stored as a quadtree whose leaves hold one zone (or "no land zone"; the Etc/GMT+-N zones of the open sea count as "no land zone").

Run:  python3 tools/sun/gen_tzgrid.py --out src/Terra.Sun/Terra.Sun/Terra.Sun.tzgrid.bin
Needs: pip install timezonefinder timezonefinder-data numpy pillow
Deterministic: same inputs, same bytes (gzip header time is fixed).
"""
import argparse, gzip, struct, sys, time
import numpy as np
from PIL import Image, ImageDraw
from timezonefinder import TimezoneFinder

TILE_DEG = 10
PIX = 1024
MIN_PIX = 1


def varint(v, out):
    while True:
        b = v & 0x7F
        v >>= 7
        if v:
            out.append(b | 0x80)
        else:
            out.append(b)
            return


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', required=True)
    ap.add_argument('--min-pix', type=int, default=MIN_PIX)
    a = ap.parse_args()
    tf = TimezoneFinder()
    names = [tf.zone_name_from_id(i) for i in range(tf.nr_of_zones)]
    land = np.array([0 if n.startswith('Etc/') else 2 + i for i, n in enumerate(names)], dtype=np.int64)  # leaf value of each zone: 1 = no land zone
    # load every polygon: (zone value, outer ring array, [hole arrays], bbox)
    polys = []
    t0 = time.time()
    for bid in range(tf.nr_of_polygons):
        zid = tf.zone_id_of(bid)
        rings = tf.get_polygon(bid, coords_as_pairs=True)
        arrs = [np.asarray(r, dtype=np.float64) for r in rings]
        outer = arrs[0]
        polys.append((int(land[zid]) if land[zid] else 1, outer, arrs[1:], outer[:, 0].min(), outer[:, 0].max(), outer[:, 1].min(), outer[:, 1].max()))
    print('polygons', len(polys), 'loaded in', round(time.time() - t0, 1), 's', file=sys.stderr)

    tokens = bytearray()
    leaves = 0
    nodes = 0

    def build(arr, y0, x0, size):
        nonlocal leaves, nodes
        blk = arr[y0:y0 + size, x0:x0 + size]
        nodes += 1
        mx = int(blk.max())
        if mx <= 1:
            varint(1, tokens)
            leaves += 1
            return
        nz = blk[blk > 1]
        mn = int(nz.min())
        mxz = int(nz.max())
        if mn == mxz:
            varint(mn, tokens)
            leaves += 1
            return
        if size <= a.min_pix:
            vals, cnt = np.unique(nz, return_counts=True)
            varint(int(vals[np.argmax(cnt)]), tokens)
            leaves += 1
            return
        tokens.append(0)
        h = size // 2
        build(arr, y0, x0, h)
        build(arr, y0, x0 + h, h)
        build(arr, y0 + h, x0, h)
        build(arr, y0 + h, x0 + h, h)

    scale = PIX / TILE_DEG
    for j in range(180 // TILE_DEG):
        lat1 = 90 - TILE_DEG * j
        lat0 = lat1 - TILE_DEG
        for i in range(360 // TILE_DEG):
            lon0 = -180 + TILE_DEG * i
            lon1 = lon0 + TILE_DEG
            img = Image.new('I', (PIX, PIX), 0)
            dr = ImageDraw.Draw(img)
            for val, outer, holes, bx0, bx1, by0, by1 in polys:
                if bx1 < lon0 or bx0 > lon1 or by1 < lat0 or by0 > lat1:
                    continue
                def xy(r):
                    p = np.empty_like(r)
                    p[:, 0] = (r[:, 0] - lon0) * scale
                    p[:, 1] = (lat1 - r[:, 1]) * scale
                    return [tuple(q) for q in p.tolist()]
                if not holes:
                    dr.polygon(xy(outer), fill=val)
                else:
                    m = Image.new('L', (PIX, PIX), 0)
                    md = ImageDraw.Draw(m)
                    md.polygon(xy(outer), fill=255)
                    for h in holes:
                        md.polygon(xy(h), fill=0)
                    img.paste(val, mask=m)
            arr = np.asarray(img, dtype=np.int64)
            build(arr, 0, 0, PIX)
        print('row', j, 'nodes', nodes, 'bytes', len(tokens), round(time.time() - t0, 1), 's', file=sys.stderr)

    version = ('tz ' + str(tf.data_version)).encode('utf-8')
    head = bytearray(b'TZG1')
    head += struct.pack('<H', len(version)) + version
    head += struct.pack('<HHH', TILE_DEG, PIX, len(names))
    for n in names:
        b = n.encode('utf-8')
        head += struct.pack('<B', len(b)) + b
    body = bytes(head) + struct.pack('<I', len(tokens)) + bytes(tokens)
    with open(a.out, 'wb') as f:
        f.write(gzip.compress(body, 9, mtime=0))
    print('leaves', leaves, 'nodes', nodes, 'raw', len(body), 'gz', len(gzip.compress(body, 9, mtime=0)), file=sys.stderr)


if __name__ == '__main__':
    main()
