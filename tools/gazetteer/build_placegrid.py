#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/placegrid.bin from src/Terra.AnyPlace/Data/places.bin (lane AD, task AD-2): the spatial index that answers "which populated place is nearest to this point" offline.

Nothing but places.bin is read (no network). Which rows: the populated places, kinds c (city), t (town), v (village), h (hamlet) and l (other locality); neighbourhoods, local administrative
areas, counties, regions, countries and landmarks are not populated places of their own. Of rows that sit on the same spot (about 3 m) in one country (a place and its English form) one is kept:
the one whose name is written in Latin letters, then the larger kind, then the earlier row.

The ordinal of a row is its number in the order of Terra.AnyPlace.Gazetteer.Enumerate (shards sorted by name, rows in file order, starting at 0); the program finds the row again from it
with the row counts of the shards of places.bin, so nothing but a position and a number is stored here.

Format of placegrid.bin: "TPNG1" + LF + 2 bytes padding, a 4-byte little-endian length L, the index (UTF-8 text, L bytes: "#rows|n" (rows of places.bin), "#kept|n", then "tile|offset|length|count" with tile = iy*180+ix,
iy = floor((lat+90)/2), ix = floor((lon+180)/2), offset from the start of the bodies), then the bodies: one gzip stream (mtime 0) per tile of count records of 7 bytes: lat, lon (unsigned 16 bit,
little endian, the position in the tile in 1/65535 of 2 degrees, about 3 m) and the ordinal (unsigned 24 bit), sorted by lat, lon, ordinal.
Usage: python3 -I tools/gazetteer/build_placegrid.py [places.bin] [placegrid.bin]"""
import gzip, os, struct, sys, hashlib, collections

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
KINDS = "ctvhl"
KIND_RANK = {k: i for i, k in enumerate(KINDS)}


def shards(path):
    f = open(path, "rb")
    head = f.read(12)
    assert head[:5] == b"TPLC1", "not a place list"
    n = struct.unpack("<i", head[8:12])[0]
    index = f.read(n).decode("utf-8").split("\n")
    body = 12 + n
    items = []
    for line in index:
        if not line or line[0] == "#":
            continue
        p = line.split("|")
        items.append((p[0], int(p[1]), int(p[2]), int(p[3])))
    items.sort(key=lambda t: t[0])
    for name, off, ln, rows in items:
        f.seek(body + off)
        yield name, rows, gzip.decompress(f.read(ln)).decode("utf-8")


def latin(name):
    return all(ord(c) < 0x250 for c in name)


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "places.bin")
    dst = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "placegrid.bin")
    ordinal = 0
    best = {}   # (iso, tile, qlat, qlon) -> (sortkey, record)
    for shard, rows, text in shards(src):
        n = 0
        for line in text.split("\n"):
            if not line:
                continue
            f = line.split("|")
            if len(f) < 8:
                continue
            n += 1
            kind = f[7][:1] or "p"
            if kind in KIND_RANK:
                lat, lon = float(f[3]), float(f[4])
                iy = min(89, max(0, int((lat + 90.0) // 2)))
                ix = min(179, max(0, int((lon + 180.0) // 2)))
                qa = min(65535, max(0, int(round((lat + 90.0 - 2 * iy) / 2.0 * 65535))))
                qo = min(65535, max(0, int(round((lon + 180.0 - 2 * ix) / 2.0 * 65535))))
                key = (f[1], iy * 180 + ix, qa, qo)
                sk = (0 if latin(f[0]) else 1, KIND_RANK[kind], ordinal)
                cur = best.get(key)
                if cur is None or sk < cur[0]:
                    best[key] = (sk, (qa, qo, ordinal))
            ordinal += 1
        assert n == rows, "shard %s: index says %d rows, %d read" % (shard, rows, n)
    assert ordinal < (1 << 24)
    tiles = collections.defaultdict(list)
    for (iso, tile, qa, qo), (sk, rec) in best.items():
        tiles[tile].append(rec)
    bodies, lines, off = [], [], 0
    for tile in sorted(tiles):
        recs = sorted(tiles[tile])
        raw = b"".join(struct.pack("<HHI", a, o, n)[:7] for a, o, n in recs)
        gz = gzip.compress(raw, 9, mtime=0)
        lines.append("%d|%d|%d|%d" % (tile, off, len(gz), len(recs)))
        bodies.append(gz)
        off += len(gz)
    index = ("#rows|%d\n#kept|%d\n" % (ordinal, len(best)) + "\n".join(lines) + "\n").encode("utf-8")
    with open(dst, "wb") as o:
        o.write(b"TPNG1\n" + b"\0\0")
        o.write(struct.pack("<i", len(index)))
        o.write(index)
        for b in bodies:
            o.write(b)
    print("rows", ordinal, "kept", len(best), "tiles", len(tiles), "bytes", os.path.getsize(dst), hashlib.sha256(open(dst, "rb").read()).hexdigest())


main()
