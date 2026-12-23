"""The key function of tools/gazetteer/build_places.py and a reader of places.bin, for the tools that need them without running the builder (which does its work at import)."""
import gzip, os, struct

HERE = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(HERE, "build_places.py"), encoding="utf-8").read().split("def main")[0].replace("__file__", repr(os.path.join(HERE, "build_places.py")))
_ns = {}
exec(compile(_src, "build_places_head", "exec"), _ns)
key_of = _ns["key_of"]
dist = _ns["dist"]


def rows(path):
    f = open(path, "rb")
    head = f.read(12)
    n = struct.unpack("<i", head[8:12])[0]
    idx = f.read(n).decode("utf-8").split("\n")
    body = 12 + n
    items = []
    for line in idx:
        if not line or line[0] == "#":
            continue
        p = line.split("|")
        items.append((p[0], int(p[1]), int(p[2])))
    items.sort()
    for name, off, ln in items:
        f.seek(body + off)
        for l in gzip.decompress(f.read(ln)).decode("utf-8").split("\n"):
            if l:
                yield name, l.split("|")
