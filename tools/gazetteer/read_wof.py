#!/usr/bin/env python3
"""Reads the populated places that Who's On First carries from GeoNames (lane AD, task AD-3).

Source: the per-country repositories https://github.com/whosonfirst-data/whosonfirst-data-admin-<cc> (the admin data of Who's On First, snapshot of 2024-03), fetched as
    https://codeload.github.com/whosonfirst-data/whosonfirst-data-admin-<cc>/zip/refs/heads/master
into one folder (wof_<cc>.zip). Who's On First states (LICENSE.md of each repository): "Crediting Who's On First is recommended and linking back to this License is required"; the records
whose `src:geom` is `geonames` carry the GeoNames fields (`gn:geonameid`, `gn:feature_code`, `gn:population`, ...) and are GeoNames data, Creative Commons Attribution 4.0 (https://www.geonames.org).
Only those records are read: placetype `locality`, `src:geom` = `geonames`, a GeoNames feature code of a populated place that exists (PPL, PPLA, PPLA2..5, PPLC, PPLG, PPLL, PPLS, PPLF; not PPLH historical,
PPLQ abandoned, PPLW destroyed, PPLX section of a populated place, PPLR religious), not ceased (`mz:is_current` is not 0), not deprecated, not superseded. Nothing else of Who's On First is used
(the records of the other sources, among them Quattroshapes, are not read).
The SHA-256 of every zip read is checked against tools/gazetteer/WOF_SOURCES.txt (written by `--record`).

Usage: python3 -I tools/gazetteer/read_wof.py <folder of wof_<cc>.zip> [--record]      (prints the number of rows read per country)
"""
import glob, hashlib, json, os, re, sys, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
FEATURE_CODES = {"PPL", "PPLA", "PPLA2", "PPLA3", "PPLA4", "PPLA5", "PPLC", "PPLG", "PPLL", "PPLS", "PPLF"}
HEAD = 12000
RX_TYPE = re.compile(r'"wof:placetype":\s*"([a-z]+)"')


def sources_file():
    return os.path.join(HERE, "WOF_SOURCES.txt")


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def check_or_record(folder, record):
    """Returns the list of zip paths; in record mode writes WOF_SOURCES.txt, else checks every hash against it."""
    paths = sorted(glob.glob(os.path.join(folder, "wof_??.zip")))
    sums = {os.path.basename(p): sha256_file(p) for p in paths}
    if record:
        with open(sources_file(), "w", encoding="utf-8", newline="\n") as f:
            f.write("# SHA-256 of the files read by read_wof.py (codeload.github.com/whosonfirst-data/whosonfirst-data-admin-<cc>/zip/refs/heads/master); the comment of each zip names the commit\n")
            for p in paths:
                f.write("%s %s %s\n" % (sums[os.path.basename(p)], os.path.basename(p), zipfile.ZipFile(p).comment.decode("ascii", "replace")))
        return paths
    want = {}
    for l in open(sources_file(), encoding="utf-8"):
        if l.strip() and not l.startswith("#"):
            p = l.split()
            want[p[1]] = p[0]
    for name, h in sums.items():
        if want.get(name) != h:
            sys.exit("%s differs from WOF_SOURCES.txt (%s)" % (name, h))
    missing = sorted(set(want) - set(sums))
    if missing:
        sys.exit("files of WOF_SOURCES.txt are missing from the folder: %s" % " ".join(missing[:10]))
    return paths


def read_zip(path):
    """Yields dicts name, iso, lat, lon, pop, code, gid of the places of one zip."""
    z = zipfile.ZipFile(path)
    for n in z.namelist():
        if not n.endswith(".geojson") or "-alt-" in n:
            continue
        with z.open(n) as f:
            head = f.read(HEAD).decode("utf-8", "replace")
        m = RX_TYPE.search(head)
        if not m or m.group(1) != "locality" or '"src:geom":"geonames"' not in head.replace('": "', '":"'):
            continue
        d = json.loads(z.read(n).decode("utf-8"))
        p = d["properties"]
        if p.get("src:geom") != "geonames" or p.get("wof:placetype") != "locality":
            continue
        if p.get("mz:is_current") == 0 or p.get("wof:superseded_by") or p.get("edtf:deprecated") or p.get("edtf:cessation") not in (None, "", "uuuu"):
            continue
        code = p.get("gn:feature_code", "")
        if code not in FEATURE_CODES:
            continue
        g = d.get("geometry") or {}
        if g.get("type") != "Point":
            continue
        lon, lat = g["coordinates"][:2]
        name = (p.get("wof:name") or "").strip()
        iso = (p.get("wof:country") or p.get("iso:country") or "").upper()
        if not name or len(iso) != 2 or "|" in name or "\n" in name:
            continue
        yield {"name": name, "iso": iso, "lat": float(lat), "lon": float(lon), "pop": int(p.get("gn:population") or 0), "code": code, "gid": int(p.get("gn:geonameid") or 0)}


def read_all(folder, record=False, log=sys.stderr):
    rows = []
    for path in check_or_record(folder, record):
        before = len(rows)
        rows.extend(read_zip(path))
        print(os.path.basename(path), len(rows) - before, file=log, flush=True)
    return rows


if __name__ == "__main__":
    out = read_all(sys.argv[1], "--record" in sys.argv)
    print(len(out), "rows")
