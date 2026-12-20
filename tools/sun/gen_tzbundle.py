#!/usr/bin/env python3
"""Packs the IANA time zone database (compiled TZif files + zone.tab + iso3166.tab) into src/Terra.Sun/Terra.Sun/Terra.Sun.tzdata.bin.
Source: the Python 'tzdata' package (https://pypi.org/project/tzdata/, Apache-2.0 packaging of the public-domain IANA tz database, https://www.iana.org/time-zones).
Usage: python3 gen_tzbundle.py <tzdata/zoneinfo dir> <out .bin>
Format (all little endian, then gzip): "TZB1", i32 version-string length + UTF8, i32 blobCount, blobCount x (i32 length + bytes),
i32 nameCount, nameCount x (i32 length + UTF8 name, i32 blobIndex) sorted by ordinal name, then three UTF-8 text blocks (i32 length + bytes): zone.tab, iso3166.tab, zone1970.tab."""
import gzip, os, struct, sys, io
root, out = sys.argv[1], sys.argv[2]
skip = {"zone.tab", "zone1970.tab", "iso3166.tab", "zonenow.tab", "tzdata.zi", "leapseconds", "leap-seconds.list", "SECURITY", "+VERSION", "posixrules", "Factory"}
names = {}
for dp, dn, fn in os.walk(root):
    dn[:] = [d for d in dn if d not in ("posix", "right")]
    for f in fn:
        if f in skip or f.endswith(".tab") or f.endswith(".zi"):
            continue
        p = os.path.join(dp, f)
        rel = os.path.relpath(p, root).replace(os.sep, "/")
        data = open(p, "rb").read()
        if data[:4] != b"TZif":
            continue
        names[rel] = data
version = open(os.path.join(root, "tzdata.zi")).readline().strip().replace("# version ", "") if os.path.exists(os.path.join(root, "tzdata.zi")) else "unknown"
blobs, index = [], {}
for n in sorted(names, key=lambda s: s.encode("utf8")):
    d = names[n]
    if d not in index:
        index[d] = len(blobs); blobs.append(d)
buf = io.BytesIO()
buf.write(b"TZB1")
v = version.encode(); buf.write(struct.pack("<i", len(v))); buf.write(v)
buf.write(struct.pack("<i", len(blobs)))
for b in blobs:
    buf.write(struct.pack("<i", len(b))); buf.write(b)
ordered = sorted(names, key=lambda s: s.encode("utf8"))
buf.write(struct.pack("<i", len(ordered)))
for n in ordered:
    e = n.encode(); buf.write(struct.pack("<i", len(e))); buf.write(e); buf.write(struct.pack("<i", index[names[n]]))
for tab in ("zone.tab", "iso3166.tab", "zone1970.tab"):
    t = open(os.path.join(root, tab), "rb").read()
    buf.write(struct.pack("<i", len(t))); buf.write(t)
raw = buf.getvalue()
# mtime=0 and a fixed compression level make the file reproducible
with open(out, "wb") as fh:
    with gzip.GzipFile(fileobj=fh, mode="wb", mtime=0, compresslevel=9) as gz:
        gz.write(raw)
print("version", version, "zones", len(ordered), "unique blobs", len(blobs), "raw", len(raw), "gz", os.path.getsize(out))
