#!/usr/bin/env python3
"""Builds src/Terra.AnyPlace/Data/postal.txt.gz (the postal-code table) and docs/POSTAL_COVERAGE.md from the GeoNames postal-code data.

Source: GeoNames postal codes (https://www.geonames.org/postal-codes/, Creative Commons Attribution 4.0), read as the per-country files data/<CC>.zip of the GitHub repository
zauberware/postal-codes-json-xml-csv (the GeoNames files converted to CSV; the repository states CC BY 4.0 too), fetched with
    https://raw.githubusercontent.com/zauberware/postal-codes-json-xml-csv/master/data/<CC>.zip
into one folder. Usage:   python3 -I tools/postal/build_postal.py <folder of the <CC>.zip files>
The SHA-256 of every file read is checked against tools/postal/SOURCES.txt (written by --record when the folder is the first one read).

Table: one line per code, sorted: CC|key|lat|lon|place|region, preceded for each country by a line
    #CC|keyLength|fullLength|masks|separators|rows
where masks are the shapes of the full codes (9 = digit, A = letter), separators the positions inside the code where the national writing has a space or a hyphen, rows the number of keys.
A country with more than CAP distinct codes (except the United States) keeps the first characters of its codes: the key is a prefix and the position is the centre of the codes that start with it.
"""
import collections, csv, glob, gzip, hashlib, io, os, sys, zipfile

CAP = 21000          # distinct keys kept per country (the United States keeps every ZIP code)
US_CAP = 45000
SKIP = {"AE", "MT"}        # AE: the GeoNames rows of the United Arab Emirates are place names with a number, not postal codes (the country has no postal-code system); MT: the rows of Malta are three-letter locality abbreviations, not codes a person types
NAMES = {}
HERE = os.path.dirname(os.path.abspath(__file__))


def compact(raw):
    # "75001 PARIS" (France and its territories write the town after the code): the code is the first word when it is all digits
    parts = raw.split()
    if len(parts) > 1 and parts[0].isdigit() and len(parts[0]) >= 4 and not parts[1].isdigit():
        raw = parts[0]
    return raw, "".join(ch for ch in raw if ch.isalnum()).upper()


def mask(s):
    return "".join("9" if ch.isdigit() else "A" for ch in s)


def seps(raw):
    out, n = set(), 0
    for ch in raw:
        if ch.isalnum():
            n += 1
        elif ch in "- ":
            out.add(n)
    return out


def main():
    folder = sys.argv[1]
    record = "--record" in sys.argv
    sources = {}
    sp = os.path.join(HERE, "SOURCES.txt")
    if os.path.exists(sp) and not record:
        for l in open(sp):
            if l.strip() and not l.startswith("#"):
                h, n = l.split()
                sources[n] = h
    blocks, report, rec = {}, [], []
    for path in sorted(glob.glob(os.path.join(folder, "??.zip"))):
        cc = os.path.basename(path)[:2]
        if cc in SKIP:
            continue
        data = open(path, "rb").read()
        h = hashlib.sha256(data).hexdigest()
        rec.append("%s %s" % (h, os.path.basename(path)))
        if sources and sources.get(os.path.basename(path)) != h:
            sys.exit("the file %s differs from SOURCES.txt" % path)
        z = zipfile.ZipFile(io.BytesIO(data))
        rows = list(csv.DictReader(io.StringIO(z.read("zipcodes.%s.csv" % cc.lower()).decode("utf-8"))))
        keys = collections.defaultdict(list)
        masks = collections.Counter()
        sepset = collections.Counter()
        for r in rows:
            if not r["latitude"] or not r["longitude"]:
                continue
            raw, c = compact(r["zipcode"].strip())
            if not c:
                continue
            keys[c].append(r)
            masks[mask(c)] += 1
            for p in seps(raw):
                sepset[p] += 1
        if not keys:
            continue
        full = max(masks.items(), key=lambda kv: (kv[1], len(kv[0])))[0]
        full_len = len(full)
        cap = US_CAP if cc == "US" else CAP
        key_len = max(len(k) for k in keys)
        while True:
            if len(set(k[:key_len] for k in keys)) <= cap or key_len <= 2:
                break
            key_len -= 1
        groups = collections.defaultdict(list)
        for k, v in keys.items():
            groups[k[:key_len]].extend(v)
        topmasks = [m for m, _ in masks.most_common(3)]
        sepok = sorted(p for p, n in sepset.items() if n >= max(1, len(rows) // 20))
        lines = blocks.setdefault(cc, [])
        lines.append("#%s|%d|%d|%s|%s|%d" % (cc, key_len, full_len, ",".join(topmasks), ",".join(str(p) for p in sepok), len(groups)))
        for k in sorted(groups):
            v = groups[k]
            lat = sum(float(x["latitude"]) for x in v) / len(v)
            lon = sum(float(x["longitude"]) for x in v) / len(v)
            place = v[0]["place"].replace("|", " ").strip()[:28]
            lines.append("%s|%s|%.3f|%.3f|%s|%s" % (cc, k, lat, lon, place, v[0]["state_code"].replace("|", " ")))
        report.append((cc, len(keys), key_len, full_len, len(groups)))
    # Countries that the GeoNames data lacks (lane AD, AD-3): the postal codes carried by the places of Overture Maps (tools/postal/read_overture_postcodes.py; each code is the centre of the
    # places that carry it, at least three of them; the licences of the records are CDLA-Permissive-2.0, Apache-2.0 and CC0-1.0). MT is written with a space after the third letter ("ATD 1400").
    overture_cc = set()
    extra = os.path.join(HERE, "overture_postcodes.tsv")
    if os.path.exists(extra):
        by = collections.defaultdict(list)
        for l in open(extra, encoding="utf-8"):
            if l.startswith("#") or not l.strip():
                continue
            cc, code, lat, lon, n, place = l.rstrip("\n").split("|")
            by[cc].append((code, float(lat), float(lon), place.replace("|", " ").strip()[:28]))
        for cc, rows_ in sorted(by.items()):
            assert cc not in blocks, cc
            masks = collections.Counter(mask(c[0]) for c in rows_)
            full = max(masks.items(), key=lambda kv: (kv[1], len(kv[0])))[0]
            seps_ = "3" if cc == "MT" else ""
            lines = blocks.setdefault(cc, [])
            lines.append("#%s|%d|%d|%s|%s|%d" % (cc, len(full), len(full), ",".join(m for m, _ in masks.most_common(3)), seps_, len(rows_)))
            for code, lat, lon, place in sorted(rows_):
                lines.append("%s|%s|%.3f|%.3f|%s|" % (cc, code, lat, lon, place))
            report.append((cc, len(rows_), len(full), len(full), len(rows_)))
            overture_cc.add(cc)
    report.sort()
    lines = [l for cc in sorted(blocks) for l in blocks[cc]]
    txt = "\n".join(lines) + "\n"
    out = os.path.join(HERE, "..", "..", "src", "Terra.AnyPlace", "Data", "postal.txt.gz")
    with open(out, "wb") as f:
        with gzip.GzipFile(filename="", mode="wb", fileobj=f, compresslevel=9, mtime=0) as g:
            g.write(txt.encode("utf-8"))
    if record:
        open(sp, "w").write("# SHA-256 of the files of the GeoNames postal-code data (zauberware/postal-codes-json-xml-csv, data/<CC>.zip) that tools/postal/build_postal.py reads\n" + "\n".join(rec) + "\n")
    names = {}
    for l in open(os.path.join(HERE, "..", "..", "src", "Terra.AnyPlace", "Data", "countries.txt"), encoding="utf-8"):
        f = l.rstrip("\n").split("|")
        if len(f) > 2 and not l.startswith("#"):
            names[f[0]] = f[2]
    have = {r[0] for r in report}
    md = ["# Postal codes: what is bundled", "",
          "Terrain Builder understands a postal code in the *Where?* box, in `TerrainLocate`, in `terra place` and in `terra lookup`, offline, for the countries below. The table is made by `tools/postal/build_postal.py` from the GeoNames postal-code data (https://www.geonames.org/postal-codes/, Creative Commons Attribution 4.0; read as the per-country CSV files of the GitHub repository zauberware/postal-codes-json-xml-csv, the SHA-256 of each file is in `tools/postal/SOURCES.txt`). A position is the centre of the places that share the code, good to a few hundred metres to a few kilometres; a code that is not a whole code of the country is the centre of the area it names.", "",
          "**Precision** says what the table keeps: *every code* is one row per postal code; *the first N of M characters* means the table is too large to bundle whole, so the codes that start with the same N characters share one row (the centre of that area). The United Kingdom and Ireland are the outward part (`SW1A`, `D02`), Canada the first three characters (`M5V`), the Netherlands the four digits: that is what the free GeoNames data holds, and a typed full code is looked up by that part.", "",
          "| Country | Postal codes (distinct) | Precision | Rows bundled |", "|---|---|---|---|"]
    for cc, n, kl, fl, g in report:
        md.append("| %s (%s) | %d | %s | %d |" % (names.get(cc, cc), cc, n, ("every code" if kl >= fl else "the first %d of %d characters" % (kl, fl)) + (" (Overture Maps places: the centre of the places that carry the code)" if cc in overture_cc else ""), g))
    missing = sorted(names[c] + " (" + c + ")" for c in names if c not in have)
    ov_names = ", ".join(names.get(c, c) + " (" + c + ")" for c in sorted(overture_cc))
    md += ["", "## Codes that do not come from GeoNames", "",
           "The GeoNames data has no usable rows for " + (ov_names or "none") + ". Their codes are read from the places of Overture Maps (theme places, release 2026-12-16.0, https://docs.overturemaps.org/; the records carry the licences CDLA-Permissive-2.0 (Meta), Apache-2.0 and CC0-1.0, which `tools/postal/read_overture_postcodes.py` checks record by record): a code is kept when at least three places carry it, its position is the median of their positions (places more than 25 km from it are left out), its place name the most frequent locality of those places, and codes that are one character repeated (`00000`) or all zeros are left out. These codes are therefore as exact as the addresses that the places carry: good to a district, not to a house, and a code that no three places carry is missing. Credit: \"Postal codes: GeoNames (CC BY 4.0), Overture Maps Foundation (CDLA-Permissive-2.0, Apache-2.0, CC0-1.0)\".", "",
           "## Countries with no postal data bundled", "",
           "Neither the GeoNames postal-code data nor the places of Overture Maps give a usable table for these countries (the United Arab Emirates and Qatar have no postal-code system, and the places of the others carry too few codes), so a code typed for them is not understood offline: " + ", ".join(missing) + ".", "",
           "Typing the country with the code (`1234 AB nl`, `02139 us`, `us 02139`, `02139, USA`) picks the country; without it a code that several countries use is shown with the countries it fits, to choose from.", ""]
    open(os.path.join(HERE, "..", "..", "docs", "POSTAL_COVERAGE.md"), "w", encoding="utf-8", newline="\n").write("\n".join(md))
    print(len(report), "countries,", sum(r[4] for r in report), "keys,", len(txt), "bytes of text,", os.path.getsize(out), "bytes compressed")


main()
