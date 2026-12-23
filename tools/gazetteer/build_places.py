#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/places.bin (the offline list of named places of the whole Earth) and docs/PLACES_COVERAGE.md.

Sources (all read through the proxy of the build machine; hashes below are checked):
  * Overture Maps Foundation, theme divisions, type division, release 2026-12-16.0 (https://docs.overturemaps.org/): the named localities (cities, towns, villages, hamlets), local administrative areas,
    neighbourhoods, counties, regions and countries of every country, 4.7 million places. Licences are per record: OpenStreetMap contributors (ODbL 1.0), CC0 1.0, CC BY 4.0 (geoBoundaries).
    File: https://overturemaps-us-west-2.s3.us-west-2.amazonaws.com/release/2026-12-16.0/theme=divisions/type=division/part-00000-bae4b817-420b-5b7b-9954-a59edf2cdea3-c000.zstd.parquet
  * GeoNames cities500 (CC BY 4.0) from the PyPI wheel geonamescache 3.0.2 (MIT code): the populated places of 500 inhabitants and over, with their population.
  * USGS Geographic Names Information System, Domestic Names (public domain): populated places, census designated places, civil divisions and military sites of the United States and its territories.
  * the 360 hand-made rows of tools/gazetteer/base_gazetteer.txt (cities and landmarks with their alternative names).
  * Who's On First (lane AD, AD-3), the GeoNames villages it carries (records with src:geom geonames; see tools/gazetteer/read_wof.py): the populated places of GeoNames below the 500 inhabitants of
    cities500, for every country but the United States, Canada, Australia and the United Kingdom (whose first-level regions the places need). CC BY 4.0 (GeoNames), credit "Who's On First".
Usage (needs numpy and shapely): python3 tools/gazetteer/build_places.py <geonamescache wheel> <DomesticNames_AllStates_Text.zip> <division.parquet> <folder of the wof_<cc>.zip files>

Format of places.bin: the 8 bytes "TPLC1" + LF + 2 bytes padding, a 4-byte little-endian length L of the index, the index (UTF-8 text, L bytes), then the bodies. The index has lines
  "#country|ISO2|rows"  (rows bundled for the country) and "shard|offset|length|rows" (offset from the start of the bodies).
Each body is a gzip stream of UTF-8 lines  name|ISO2|region|lat|lon|popK|rank|kind|alts , sorted by the matching key of the name (Terra.AnyPlace.Gazetteer.Key); the shard of a name is the first two
characters of its key (a letter or digit followed by a letter or digit), "<c>_" for a key of one character, "u<hex>" (the Unicode block of its first character) for any other script.
"""
import collections, csv, glob, gzip, hashlib, io, json, math, os, struct, sys, unicodedata, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
WHEEL_SHA256 = "b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4"
GNIS_SHA256 = "070d15cd8cc658f7be74926cd93995a2532a8db8fa42fbc6e7ce12babbc3887c"
OVERTURE_SHA256 = "76aa551488ef9e04b932d1c749ea2096dc47a280baab727be394a168a5314b4b"
SYN = {"saint": "st", "sainte": "ste", "mount": "mt", "fort": "ft"}
REPL = (("ß", "ss"), ("æ", "ae"), ("œ", "oe"), ("ł", "l"), ("đ", "d"), ("ı", "i"), ("ø", "o"))


def fold_token(w):
    out = []
    for ch in unicodedata.normalize("NFD", w):
        cat = unicodedata.category(ch)
        if cat == "Mn":
            continue
        if cat[0] == "L" or cat == "Nd":
            out.append(ch.lower())
    s = "".join(out)
    for a, b in REPL:
        s = s.replace(a, b)
    return s


def key_of(s):
    """Same as Terra.AnyPlace.Gazetteer.Key (a test compares them on a sample of the places)."""
    toks, cur = [], []
    for ch in s:
        cat = unicodedata.category(ch)
        if cat[0] == "L" or cat == "Nd" or cat == "Mn":
            cur.append(ch)
        elif cur:
            toks.append("".join(cur)); cur = []
    if cur:
        toks.append("".join(cur))
    return "".join(SYN.get(w, w) for w in (fold_token(t) for t in toks))


def shard_of(key):
    if not key:
        return None
    a = key[0]
    ascii_alnum = lambda c: ("0" <= c <= "9") or ("a" <= c <= "z")
    if ascii_alnum(a):
        if len(key) == 1:
            return a + "_"
        if ascii_alnum(key[1]):
            return key[:2]
        return a + "-"
    return "u%x" % (ord(a) >> 8)


def dist(a, b, c, d):
    x = math.radians(d - b) * math.cos(math.radians((a + c) / 2))
    y = math.radians(c - a)
    return 6371.0 * math.hypot(x, y)


def rank_of(pop_k):
    return 5 if pop_k >= 2500 else 4 if pop_k >= 600 else 3 if pop_k >= 150 else 2 if pop_k >= 40 else 1


CA = {"01": "AB", "02": "BC", "03": "MB", "04": "NB", "05": "NL", "07": "NS", "08": "ON", "09": "PE", "10": "QC", "11": "SK", "12": "YT", "13": "NT", "14": "NU"}
AU = {"01": "ACT", "02": "NSW", "03": "NT", "04": "QLD", "05": "SA", "06": "TAS", "07": "VIC", "08": "WA"}


def admin(cc, code):
    return CA.get(code, "") if cc == "CA" else AU.get(code, "") if cc == "AU" else code if cc in ("US", "GB") else ""


def main():
    whl, gnis_zip, parquet, wof_dir = sys.argv[1:5]
    sys.path.insert(0, HERE)
    import read_wof
    import pyarrow.parquet as pq
    import pyarrow.compute as pc
    for path, want in ((whl, WHEEL_SHA256), (gnis_zip, GNIS_SHA256), (parquet, OVERTURE_SHA256)):
        h = hashlib.sha256(open(path, "rb").read()).hexdigest()
        if h != want:
            sys.exit("%s differs: %s" % (path, h))
    regions = {}
    valid_regions = set()
    for l in open(os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "regions.txt"), encoding="utf-8"):
        if l.startswith("#") or not l.strip():
            continue
        f = l.rstrip("\n").split("|")
        valid_regions.add((f[0], f[1]))
        if f[0] == "US":
            regions[key_of(f[2])] = f[1]
    # ---------------------------------------------------------------- the extra sources
    extras = []  # dicts: name, iso, lat, lon, adm, pop, rank, kind, alts, src
    base_alts = {}
    for line in open(os.path.join(HERE, "base_gazetteer.txt"), encoding="utf-8"):
        line = line.rstrip("\n")
        if not line or line[0] == "#":
            continue
        f = line.split("|")
        extras.append({"name": f[0], "iso": f[1], "lat": float(f[2]), "lon": float(f[3]), "adm": "", "pop": 0, "rank": int(f[4]), "kind": "c" if int(f[4]) >= 3 else "p", "alts": f[5] if len(f) > 5 else "", "src": "base", "prec": 4})
    z = zipfile.ZipFile(whl)
    gcities = list(json.loads(z.read("geonamescache/data/cities500.json")).values())
    geo_rows = collections.Counter()
    for c in gcities:
        if any(w in c["name"] for w in ("Central Business District", "City Centre", "Business District")):
            continue
        nm = c["name"].split(",")[0].strip()
        pk = c["population"] // 1000
        kind = "c" if c["population"] >= 100000 else "t" if c["population"] >= 10000 else "v" if c["population"] >= 1000 else "h"
        extras.append({"name": nm, "iso": c["countrycode"], "lat": c["latitude"], "lon": c["longitude"], "adm": admin(c["countrycode"], c["admin1code"]), "pop": pk, "rank": rank_of(pk), "kind": kind, "alts": "", "src": "geonames", "prec": 3})
        geo_rows[c["countrycode"]] += 1
    # base rows take region and population from the GeoNames row with the same name close by
    gidx = collections.defaultdict(list)
    for e in extras:
        if e["src"] == "geonames":
            gidx[(e["iso"], key_of(e["name"]))].append(e)
    for b in extras:
        if b["src"] != "base":
            continue
        names = {key_of(b["name"])} | {key_of(a) for a in b["alts"].split(";") if a}
        best = None
        for n in names:
            for g in gidx.get((b["iso"], n), []):
                if dist(b["lat"], b["lon"], g["lat"], g["lon"]) < 60 and (best is None or g["pop"] > best["pop"]):
                    best = g
        if best is not None:
            b["adm"], b["pop"] = best["adm"], best["pop"]
    territories = {"puertorico": "PR", "guam": "GU", "americansamoa": "AS", "virginislands": "VI", "usvirginislands": "VI", "commonwealthofthenorthernmarianaislands": "MP", "northernmarianaislands": "MP"}
    import re
    strip = re.compile(r"^(?:Charter Township|Town|City|Village|Borough|Township|Municipality|Plantation|City and Borough|City and County|Consolidated Government|Metropolitan Government|Urban County Government|Unified Government)(?: and (?:Village|Borough|County|City))? of (.+)$")
    prio = {"Populated Place": 0, "Census": 1, "Civil": 2, "Military": 3}
    gz = zipfile.ZipFile(gnis_zip)
    gnis_read = collections.Counter()
    gnis_rows = []
    seen = {}
    for n in sorted(gz.namelist()):
        if not n.endswith(".txt"):
            continue
        for x in csv.DictReader(io.StringIO(gz.read(n).decode("utf-8-sig")), delimiter="|"):
            cl = x["feature_class"]
            if cl not in prio:
                continue
            try:
                lat = float(x["prim_lat_dec"]); lon = float(x["prim_long_dec"])
            except ValueError:
                continue
            nm = x["feature_name"].strip()
            m = strip.match(nm)
            if m:
                nm = m.group(1).strip()
            if not nm or "|" in nm:
                continue
            sk = key_of(x["state_name"])
            if sk in regions:
                iso, adm = "US", regions[sk]
            elif sk in territories:
                iso, adm = territories[sk], ""
            else:
                continue
            gnis_read[iso] += 1
            kk = (iso, adm, key_of(nm))
            prev = [e for e in seen.get(kk, []) if dist(lat, lon, e["lat"], e["lon"]) < 15]
            if prev:
                if prio[cl] < prev[0]["prio"]:
                    prev[0].update(lat=lat, lon=lon, prio=prio[cl])
                continue
            kind = "o" if (cl == "Civil" and nm.endswith((" County", " Parish", " Borough"))) else "t" if cl == "Civil" else "v"
            e = {"name": nm, "iso": iso, "lat": lat, "lon": lon, "adm": adm, "pop": 0, "rank": 1, "kind": kind, "alts": "", "src": "gnis", "prec": 3, "prio": prio[cl], "covered": False}
            seen.setdefault(kk, []).append(e)
            gnis_rows.append(e)
    extras.extend(gnis_rows)
    # extras by (iso, key) for the comparison with the Overture rows
    xidx = collections.defaultdict(list)
    for e in extras:
        e["key"] = key_of(e["name"])
        xidx[(e["iso"], e["key"])].append(e)
        for a in e["alts"].split(";"):
            if a:
                xidx[(e["iso"], key_of(a))].append(e)
    # ---------------------------------------------------------------- Overture
    shards = collections.defaultdict(list)   # shard -> [(key, -sortpop, line)]
    per_country = collections.Counter()
    ov_read = collections.Counter()
    ov_dup = collections.Counter()
    ov_alias = collections.Counter()
    pf = pq.ParquetFile(parquet)
    reg_ok = valid_regions
    kindmap = {"city": "c", "town": "t", "village": "v", "hamlet": "h"}
    submap = {"localadmin": "a", "county": "o", "macrocounty": "o", "region": "r", "macroregion": "r", "country": "y", "dependency": "y", "neighborhood": "n", "macrohood": "m", "microhood": "i", "borough": "n"}

    def add(name, iso, adm, lat, lon, pk, rank, kind, alts):
        k = key_of(name)
        sh = shard_of(k)
        if sh is None or "|" in name or "\n" in name:
            return False
        shards[sh].append([k, iso, name, adm, lat, lon, pk, rank, kind])
        per_country[iso] += 1
        return True

    for rg in range(pf.num_row_groups):
        t = pf.read_row_group(rg, columns=["country", "region", "subtype", "class", "names", "geometry", "population"])
        names = t.column("names")
        prim = pc.struct_field(names, "primary").to_pylist()
        en = pc.map_lookup(pc.struct_field(names, "common"), "en", "first").to_pylist()
        country = t.column("country").to_pylist()
        region = t.column("region").to_pylist()
        sub = t.column("subtype").to_pylist()
        cls = t.column("class").to_pylist()
        geom = t.column("geometry").to_pylist()
        pop = t.column("population").to_pylist()
        for i in range(len(prim)):
            nm = prim[i]
            iso = country[i]
            if not nm or not iso or geom[i] is None or len(geom[i]) < 21:
                continue
            nm = nm.strip()
            lon, lat = struct.unpack_from("<dd", geom[i], 5)
            k = key_of(nm)
            hit = False
            ex = xidx.get((iso, k))
            if ex:
                for e in ex:
                    if dist(lat, lon, e["lat"], e["lon"]) < 15:
                        if e["src"] == "gnis":
                            e["covered"] = True   # the Overture row stays (the same place, a name of OpenStreetMap)
                        else:
                            hit = True
                if hit:
                    ov_read[iso] += 1
                    ov_dup[iso] += 1
                    continue
            adm = ""
            r = region[i]
            if r and iso in ("US", "CA", "AU", "GB") and r.startswith(iso + "-"):
                code = r[3:]
                if (iso, code) in reg_ok:
                    adm = code
            pk = (pop[i] or 0) // 1000
            kind = kindmap.get(cls[i], "l") if sub[i] == "locality" else submap.get(sub[i], "p")
            if add(nm, iso, adm, lat, lon, pk, rank_of(pk), kind, ""):
                ov_read[iso] += 1
                e2 = en[i]
                if e2 and key_of(e2) != k and key_of(e2):
                    if add(e2.strip(), iso, adm, lat, lon, pk, rank_of(pk), kind, ""):
                        ov_alias[iso] += 1
        if rg % 32 == 0:
            print("row group", rg, "of", pf.num_row_groups, file=sys.stderr)
    # ---------------------------------------------------------------- Who's On First (the GeoNames villages)
    # A row is kept when the list holds no place of the same name within 15 km (the rule of every source) and no populated place of any name within 300 m (the same place under another spelling).
    wof_stats = collections.defaultdict(collections.Counter)
    by_key = collections.defaultdict(list)
    grid = collections.defaultdict(list)
    POP_KINDS = set("ctvhlanmi")

    def note(iso, k, lat, lon, kind):
        by_key[(iso, k)].append((lat, lon))
        if kind in POP_KINDS:
            grid[(math.floor(lat * 200), math.floor(lon * 200))].append((lat, lon))

    for rows_ in shards.values():
        for r in rows_:
            note(r[1], r[0], r[4], r[5], r[8])
    for e in extras:
        if not (e["src"] == "gnis" and e["covered"]):
            note(e["iso"], e["key"], e["lat"], e["lon"], e["kind"])
    names_ok = set()
    for l in open(os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "countries.txt"), encoding="utf-8"):
        f = l.rstrip("\n").split("|")
        if len(f) > 2 and not l.startswith("#"):
            names_ok.add(f[0])
    wof_all = read_wof.read_all(wof_dir)
    # the outlines of the countries as the program reads them (Natural Earth 1:50m, quantised): a village none of whose nine points (itself and the eight 0.15 degree away) lies in its own country, with the outline widened by 0.02 degree (the test of the guard
    # CountryLocatorTests) is a wrong position or a border that the outline cannot place, and is not bundled. A country with no outline of its own is not tested.
    import numpy as np
    import shapely
    from shapely.geometry import Polygon
    outl = json.load(gzip.open(os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "country_outlines.json.gz"), "rt", encoding="utf-8"))
    own = collections.defaultdict(list)
    for c in outl["c"]:
        for poly in c["p"]:
            rings = [[(ring[i] / outl["q"], ring[i + 1] / outl["q"]) for i in range(0, len(ring), 2)] for ring in poly]
            own[c["i"]].append(Polygon(rings[0], rings[1:]).buffer(0.02))
    own = {iso: shapely.union_all(ps) for iso, ps in own.items()}
    for g in own.values():
        shapely.prepare(g)
    by_iso = collections.defaultdict(list)
    for w in wof_all:
        by_iso[w["iso"]].append(w)
    for iso, ws in by_iso.items():
        if iso in own:
            xs, ys = np.array([w["lon"] for w in ws]), np.array([w["lat"] for w in ws])
            ok = np.zeros(len(ws), dtype=bool)
            for dy in (-0.15, 0.0, 0.15):   # the guard accepts a place when one of the nine points around it (0.15 degree away) is in its country
                for dx in (-0.15, 0.0, 0.15):
                    ok |= shapely.contains_xy(own[iso], xs + dx, ys + dy)
            for w, o in zip(ws, ok):
                w["inside"] = bool(o)
    for w in sorted(wof_all, key=lambda w: (w["iso"], w["gid"])):
        iso = w["iso"]
        if iso not in names_ok or iso in ("US", "CA", "AU", "GB"):
            continue
        st = wof_stats[iso]
        st["read"] += 1
        if iso.startswith("X") and iso != "XK":
            st["unusable"] += 1   # a code of a disputed or special area: the place box cannot be told it by a country word
            continue
        k = key_of(w["name"])
        if not k or shard_of(k) is None:
            st["unusable"] += 1
            continue
        if not w.get("inside", True):
            st["outside its country"] += 1
            continue
        lat, lon = w["lat"], w["lon"]
        if any(dist(lat, lon, a, b) < 15 for a, b in by_key.get((iso, k), ())):
            st["same name"] += 1
            continue
        cx, cy = math.floor(lat * 200), math.floor(lon * 200)
        if any(dist(lat, lon, a, b) < 0.3 for dx in (-1, 0, 1) for dy in (-1, 0, 1) for a, b in grid.get((cx + dx, cy + dy), ())):
            st["near"] += 1
            continue
        pk = w["pop"] // 1000
        kind = "c" if w["pop"] >= 100000 else "t" if w["pop"] >= 10000 else "v" if w["pop"] >= 1000 else "h" if w["pop"] > 0 else "l"
        e = {"name": w["name"], "iso": iso, "lat": lat, "lon": lon, "adm": "", "pop": pk, "rank": rank_of(pk), "kind": kind, "alts": "", "src": "wof", "prec": 3, "key": k}
        extras.append(e)
        note(iso, k, lat, lon, kind)
        st["kept"] += 1
    # ---------------------------------------------------------------- the extras that stay
    kept_extra = collections.Counter()
    for e in extras:
        if e["src"] == "gnis" and e["covered"]:
            continue
        fmt_lat = e["lat"]
        if add(e["name"], e["iso"], e["adm"], e["lat"], e["lon"], e["pop"], e["rank"], e["kind"], ""):
            kept_extra[(e["iso"], e["src"])] += 1
        # an alternative name of a hand-made row (Londres, Zuerich, ...) is a row of its own, found under its own key
        for a in e["alts"].split(";"):
            if a and key_of(a) != e["key"] and add(a, e["iso"], e["adm"], e["lat"], e["lon"], e["pop"], e["rank"], e["kind"], ""):
                kept_extra[(e["iso"], e["src"])] += 1
    # the 4-digit coordinates of the hand-made rows are kept as 3 digits too (the list is good to about a kilometre)
    # ---------------------------------------------------------------- write
    bodies, index = [], []
    off = 0
    merged = collections.Counter()
    PRIO = {"c": 0, "t": 1, "v": 2, "h": 3, "l": 4, "a": 5, "n": 6, "m": 7, "i": 8, "o": 20, "r": 21, "y": 22, "p": 23}
    POPULATED = set("ctvhlanmi")
    per_country = collections.Counter()

    def best_first(rows):
        return sorted(rows, key=lambda r: (PRIO.get(r[8], 30), -r[6], r[2]))

    def cluster(rows, radius):
        out = []
        for r in best_first(rows):
            for w in out:
                if dist(r[4], r[5], w[4], w[5]) < radius:
                    w[6] = max(w[6], r[6])
                    if not w[3]:
                        w[3] = r[3]
                    w[7] = max(w[7], r[7])
                    merged[r[1]] += 1
                    break
            else:
                out.append(list(r))
        return out

    def collapse(group):
        """The same name in one country: the same place is listed once (a city and its municipality, the English and the local spelling of one place, a neighbourhood named like its town);
        a county, a region or a country that is named like a populated place of the same country within 200 km is that place's name, not another place."""
        pop = [r for r in group if r[8] in POPULATED]
        adm = [r for r in group if r[8] not in POPULATED]
        keep = cluster(pop, 15.0)
        for r in adm:
            if any(dist(r[4], r[5], w[4], w[5]) < 200.0 for w in keep):
                merged[r[1]] += 1
        keep += cluster([r for r in adm if not any(dist(r[4], r[5], w[4], w[5]) < 200.0 for w in keep)], 50.0)
        return keep

    for sh in sorted(shards):
        rows = sorted(shards[sh], key=lambda r: (r[0], r[1]))
        final = []
        i = 0
        while i < len(rows):
            j = i
            while j < len(rows) and rows[j][0] == rows[i][0] and rows[j][1] == rows[i][1]:
                j += 1
            final.extend(collapse(rows[i:j]) if j - i > 1 else [rows[i]])
            i = j
        lines = []
        for r in sorted(final, key=lambda r: (r[0], -(r[6] if r[6] > 0 else {"c": 60, "t": 15, "v": 4, "h": 1}.get(r[8], 0)), r[1], r[2])):
            lines.append("%s|%s|%s|%.3f|%.3f|%d|%d|%s|" % (r[2], r[1], r[3], r[4], r[5], r[6], r[7], r[8]))
            per_country[r[1]] += 1
        text = "\n".join(lines) + "\n"
        buf = io.BytesIO()
        with gzip.GzipFile(filename="", mode="wb", fileobj=buf, compresslevel=9, mtime=0) as g:
            g.write(text.encode("utf-8"))
        bb = buf.getvalue()
        index.append("%s|%d|%d|%d" % (sh, off, len(bb), len(lines)))
        bodies.append(bb)
        off += len(bb)
        shards[sh] = None
    idx = ("\n".join(["#format|TPLC1"] + ["#country|%s|%d" % (iso, n) for iso, n in sorted(per_country.items())] + index) + "\n").encode("utf-8")
    out = os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "places.bin")
    with open(out, "wb") as f:
        f.write(b"TPLC1\n\0\0")
        f.write(struct.pack("<I", len(idx)))
        f.write(idx)
        for b in bodies:
            f.write(b)
    total = sum(per_country.values())
    print(total, "places,", len(index), "shards,", os.path.getsize(out), "bytes", file=sys.stderr)
    # ---------------------------------------------------------------- the coverage document and its numbers for the test
    names_en = {}
    for l in open(os.path.join(ROOT, "src", "Terra.AnyPlace", "Data", "countries.txt"), encoding="utf-8"):
        f = l.rstrip("\n").split("|")
        if len(f) > 2 and not l.startswith("#"):
            names_en[f[0]] = f[2]
    rows = []
    for iso in sorted(per_country):
        ge = kept_extra[(iso, "geonames")]
        gn = kept_extra[(iso, "gnis")]
        bs = kept_extra[(iso, "base")]
        wf = kept_extra[(iso, "wof")]
        rows.append((iso, ov_read[iso], ov_dup[iso], ov_alias[iso], ge, gn, wf, bs, merged[iso], per_country[iso]))
        assert per_country[iso] == ov_read[iso] - ov_dup[iso] + ov_alias[iso] + ge + gn + wf + bs - merged[iso], (iso,)
    md = ["# Places: what is bundled", "",
          "Terrain Builder finds a place by its name offline, anywhere on Earth: the file `places.bin` of the plug-in holds **%s named places** of %d countries and territories: the localities (cities, towns, villages, hamlets), local administrative areas, neighbourhoods, counties, regions and countries of every country. The file is made by `tools/gazetteer/build_places.py` from five sources (below); each row is a name, a country, a region (a US state, a Canadian province, an Australian state or a UK nation where the place box knows it), a position (good to about 100 m), a population when a source has one and a kind (city, town, village, hamlet, ...)." % (format(total, ","), len(per_country)), "",
          "| Source | Licence | What was read |", "|---|---|---|",
          "| Overture Maps Foundation, divisions theme, release 2026-12-16.0 (https://docs.overturemaps.org/), file SHA-256 `%s` | per record: OpenStreetMap contributors, ODbL 1.0 (about 99 %%); CC0 1.0; CC BY 4.0 (geoBoundaries) | %s places of the world (the names, countries and positions of the places, the population where the record has one) |" % (OVERTURE_SHA256, format(sum(ov_read.values()), ",")),
          "| GeoNames cities500 (https://www.geonames.org/), from the PyPI wheel geonamescache 3.0.2 (SHA-256 `%s`) | Creative Commons Attribution 4.0 | %s populated places of 500 inhabitants and over, with their population |" % (WHEEL_SHA256, format(sum(geo_rows.values()), ",")),
          "| USGS Geographic Names Information System, Domestic Names, `DomesticNames_AllStates_Text.zip` of https://prd-tnm.s3.amazonaws.com/StagedProducts/GeographicNames/DomesticNames/ (SHA-256 `%s`) | public domain (US Government work) | %s populated places, census designated places, civil divisions and military sites of the United States and its territories |" % (GNIS_SHA256, format(sum(gnis_read.values()), ",")),
          "| Who's On First, the repositories `whosonfirst-data/whosonfirst-data-admin-<cc>` of GitHub (snapshot of 2024-03; the SHA-256 of each of the %d files read is in `tools/gazetteer/WOF_SOURCES.txt`), only the records of placetype locality whose geometry source is GeoNames (`src:geom` = `geonames`: the populated places of GeoNames below 500 inhabitants that cities500 does not hold; feature codes PPL, PPLA..PPLA5, PPLC, PPLG, PPLL, PPLS, PPLF; not ceased, not deprecated, not superseded), read by `tools/gazetteer/read_wof.py` for every country but the United States, Canada, Australia and the United Kingdom | GeoNames data: Creative Commons Attribution 4.0 (credit: GeoNames, https://www.geonames.org); the repositories ask for the credit \"Data from Who's On First\" with a link to https://github.com/whosonfirst-data/whosonfirst-data/blob/master/LICENSE.md | %s populated places read, %s kept (below) |" % (len(wof_all) and len(glob.glob(os.path.join(wof_dir, "wof_??.zip"))), format(sum(v["read"] for v in wof_stats.values()), ","), format(sum(v["kept"] for v in wof_stats.values()), ",")),
          "| the 360 hand-made rows (`tools/gazetteer/base_gazetteer.txt`) | facts | cities and landmarks with their alternative names |", "",
          "A place of one source that another source also has (the same name in the same country within 15 km) is bundled once: the GeoNames and hand-made rows win (they carry the population), the GNIS rows stand when no other source has the place, the Overture row stands otherwise. A name that has an English form in Overture is also bundled under it; the same name in the same country is kept once for one place (within 15 km; a county, region or country named like a populated place of the same country within 200 km is that place). The columns below are exact: *bundled = Overture rows - repeats + English forms + GeoNames + GNIS rows kept + Who's On First rows kept + hand-made - one place* (*one place*: rows of one country with the same name that name the same place, a city and its municipality, the English and the local spelling, a county named like its main town, are kept once); `PlacesCoverageTests` checks them against the file.", "",
          "Credit: \"Places: (c) OpenStreetMap contributors (ODbL 1.0, https://www.openstreetmap.org/copyright), Overture Maps Foundation, GeoNames (CC BY 4.0, https://www.geonames.org), Who's On First, US Geological Survey GNIS\". The file `places.bin` is a database made from these sources and is offered under the ODbL 1.0 for its OpenStreetMap part (the share-alike rule is about the database, not about the program that reads it).", "",
          "| Country | Overture rows | repeats | English forms | GeoNames | GNIS kept | Who's On First kept | hand-made | one place | bundled |", "|---|---|---|---|---|---|---|---|---|---|"]
    for r in rows:
        md.append("| %s (%s) | %d | %d | %d | %d | %d | %d | %d | %d | %d |" % ((names_en.get(r[0], r[0]), r[0]) + r[1:]))
    md += ["", "## Who's On First: the villages of GeoNames, country by country", "",
           "A row is kept when the list holds no place of the same name in the same country within 15 km (the rule of every source) and no populated place of any name within 300 m (the same place under another spelling). *outside its country*: none of the nine points around it (itself and eight 0.15 degree away) in its own country (Natural Earth 1:50m, the outlines the program uses, widened by 0.02 degree), a wrong position or a border that the outline cannot place. *unusable*: a name with no letter or digit, or the code of a disputed or special area (`XW` ...), which the place box cannot be told by a country word.", "",
           "| Country | read | same name within 15 km | a place within 300 m | outside its country | unusable | kept |", "|---|---|---|---|---|---|---|"]
    for iso in sorted(wof_stats):
        st = wof_stats[iso]
        md.append("| %s (%s) | %d | %d | %d | %d | %d | %d |" % (names_en.get(iso, iso), iso, st["read"], st["same name"], st["near"], st["outside its country"], st["unusable"], st["kept"]))
    md += ["", "## What is not here", "",
           "**No claim of completeness.** Overture Maps carries the places that OpenStreetMap carries, GeoNames cities500 the places of 500 inhabitants and over, Who's On First the villages that GeoNames held in its 2024 snapshot: a country whose villages are in none of them is shorter here than on the ground, and a village founded or renamed after these snapshots is missing. Villages missing from the list are found by the online place search if you tick it, or by a postal code (`docs/POSTAL_COVERAGE.md`). The United States, Canada, Australia and the United Kingdom have no Who's On First rows (the first-level region of a place is needed there, and the OpenStreetMap and GNIS rows are the thick ones).", "",
           "**Hosts tried for this list (the answers of the build machine's network).** Reached, and used: `raw.githubusercontent.com` (the postal files, test data), `codeload.github.com` (the repository archives of Who's On First and of countries-states-cities-database), `pypi.org` (the GeoNames wheel), `prd-tnm.s3.amazonaws.com` (GNIS), the public bucket of Overture Maps (divisions and places themes). Reached, nothing usable beyond what is above: `registry.npmjs.org` (the npm packages that carry GeoNames, such as `all-the-cities`, carry cities500 again), `pypi.org` packages (`reverse_geocoder`, `pgeocode` and others read cities1000 or download at run time), `gitlab.com`, `bitbucket.org`, `proxy.golang.org`, `index.crates.io`, `api.nuget.org`, `rubygems.org`. Reached, read, not merged: the repository `dr5hn/countries-states-cities-database` (ODbL 1.0, 176,659 cities: 8,012 have no place of that name in the list, mostly districts and provinces named like a town, and its README says that the redistribution basis of 233 of its sources is still under review, so none of it is bundled). Refused (connection rejected by the proxy, or no answer): `download.geonames.org`, `www.geonames.org`, `public.opendatasoft.com`, `data.opendatasoft.com`, `geonames.usgs.gov`, `geonames.nga.mil`, `download.geofabrik.de`, `planet.openstreetmap.org`, `overpass-api.de`, `dist.whosonfirst.org`, `data.whosonfirst.org`, `www.naturalearthdata.com`, `naciscdn.org`, `huggingface.co`, `www.wikidata.org`, `query.wikidata.org`, `en.wikipedia.org`, `dumps.wikimedia.org`, `www2.census.gov`, `zenodo.org`, `data.humdata.org`, `data.gov.il`, `www.geoboundaries.org`, `registry.opendata.aws`, `unpkg.com`, `cdn.jsdelivr.net`, `opendata.arcgis.com`, `services2.arcgis.com`, `api.github.com`. Answered with an error page and not used: `github.com` (the archive link redirects; the search and the repository pages answer 403), `www.npmjs.com`, `crates.io`, `sourceforge.net` (403), `repo1.maven.org` (429). The complete GeoNames dump (allCountries) and the national gazetteers of countries other than the United States could therefore not be read.", ""]
    open(os.path.join(ROOT, "docs", "PLACES_COVERAGE.md"), "w", encoding="utf-8", newline="\n").write("\n".join(md))


main()
