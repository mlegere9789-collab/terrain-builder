#!/usr/bin/env python3
"""Writes tests/Terra.Tests.Unit/FixY/FixYPostalCases.cs: postal-code cases whose expected positions are computed here, from the raw GeoNames rows, independently of the table that build_postal.py writes
(the mean of the rows of the code; for a country whose table is cut, the mean of the rows that start with the kept characters). Usage: python3 -I tools/postal/gen_tests.py <folder of the <CC>.zip files>"""
import collections, csv, glob, io, os, sys, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def compact(raw):
    parts = raw.split()
    if len(parts) > 1 and parts[0].isdigit() and len(parts[0]) >= 4 and not parts[1].isdigit():
        raw = parts[0]
    return raw, "".join(ch for ch in raw if ch.isalnum()).upper()


def load(folder):
    data = {}
    for p in sorted(glob.glob(os.path.join(folder, "??.zip"))):
        cc = os.path.basename(p)[:2]
        if cc in ("AE", "MT"):
            continue
        z = zipfile.ZipFile(p)
        rows = list(csv.DictReader(io.StringIO(z.read("zipcodes.%s.csv" % cc.lower()).decode("utf-8"))))
        keys = collections.defaultdict(list)
        raws = {}
        for r in rows:
            if not r["latitude"] or not r["longitude"]:
                continue
            raw, c = compact(r["zipcode"].strip())
            if c:
                keys[c].append(r)
                raws.setdefault(c, raw)
        data[cc] = (keys, raws)
    return data


def mean(rows):
    return sum(float(r["latitude"]) for r in rows) / len(rows), sum(float(r["longitude"]) for r in rows) / len(rows)


def main():
    folder = sys.argv[1]
    data = load(folder)
    # key length of every country as build_postal.py decides it
    import gzip
    meta = {}
    fulllen = {}
    for l in gzip.open(os.path.join(HERE, "..", "..", "src", "Terra.AnyPlace", "Data", "postal.txt.gz"), "rt", encoding="utf-8"):
        if l.startswith("#"):
            f = l[1:].rstrip("\n").split("|")
            meta[f[0]] = int(f[1])
            fulllen[f[0]] = (int(f[2]), f[3].split(","))
    names = {}
    for l in open(os.path.join(HERE, "..", "..", "src", "Terra.AnyPlace", "Data", "countries.txt"), encoding="utf-8"):
        f = l.rstrip("\n").split("|")
        if len(f) > 2 and not l.startswith("#"):
            names[f[0]] = f[2]

    def expected(cc, c):
        keys, _ = data[cc]
        kl = meta[cc]
        sel = [r for k, v in keys.items() if k.startswith(c[:kl]) for r in v]
        return mean(sel)

    out = []
    # 1. one code of every country, typed in its national writing with the country's name
    pick = {}
    for cc, (keys, raws) in sorted(data.items()):
        ks = sorted(keys)
        c = ks[int(len(ks) * 0.37)]
        pick[cc] = c
        lat, lon = expected(cc, c)
        out.append(("WithCountry", "%s, %s" % (raws[c], names.get(cc, cc)), cc, lat, lon))
    # 2. the shape of the code tells the country
    shapes = []
    for cc in ("GB", "CA", "NL", "IE", "JP", "PL", "PT", "BR", "LV", "LU", "AZ"):
        keys, raws = data[cc]
        ks = sorted(keys)
        for q in (0.1, 0.5, 0.9):
            c = ks[int(len(ks) * q)]
            typed = raws[c]
            if cc == "GB":
                typed = raws[c] + " 1AA"
            elif cc == "CA":
                typed = raws[c] + " 1A1"
            elif cc == "NL":
                typed = raws[c] + " AB"
            elif cc == "IE":
                typed = raws[c] + " X285"
            lat, lon = expected(cc, c if cc not in ("GB", "CA", "NL", "IE") else c)
            shapes.append(("ByShape", typed, cc, lat, lon))
    out += shapes
    # 3. a number several countries use: the countries it fits (2 to 8)
    # a typed number fits a country when it has the length of the country's full codes (all digits) and its first characters, as many as the table keeps, are a row of the table
    cands = set()
    for cc, (keys, raws) in data.items():
        for k in keys:
            if k.isdigit() and len(k) in (4, 5, 6) and fulllen[cc][0] == len(k):
                cands.add(k)
    shared = {}
    prefixes = {cc: set(k[:meta[cc]] for k in keys) for cc, (keys, raws) in data.items()}
    for n in cands:
        fits = set()
        for cc, (keys, raws) in data.items():
            fl, masks = fulllen[cc]
            if fl == len(n) and "9" * fl in masks and n[:meta[cc]] in prefixes[cc]:
                fits.add(cc)
        if 2 <= len(fits) <= 8:
            shared[n] = fits
    cand = sorted((k for k, v in shared.items() if 2 <= len(v) <= 8))
    for k in cand[:: max(1, len(cand) // 14)][:14]:
        out.append(("Shared", k, ",".join(sorted(shared[k])), 0.0, 0.0))
    # 4. the United States in every way of writing
    us_keys, us_raws = data["US"]
    for z in ("02139", "90210", "10001", "60601", "98101", "30301", "33101", "77001", "80202", "94103", "99501", "96813", "04101", "59601", "87101", "73101", "55401", "37201", "84101", "20001"):
        lat, lon = expected("US", z)
        out.append(("Us", z, "US", lat, lon))
    # 5. not understood
    for t in ("00000", "99999 de", "12345 xx", "6100000 il", "ZZ9 9ZZ", "100-0001 us"):
        out.append(("Unknown", t, "", 0.0, 0.0))
    lines = ["// <auto-generated> by tools/postal/gen_tests.py from the raw GeoNames postal-code files; do not edit. </auto-generated>",
             "using System.Collections.Generic;", "", "namespace Terra.Tests.FixY;", "",
             "/// <summary>Postal-code cases whose expected positions were computed from the raw GeoNames rows, independently of the bundled table.</summary>",
             "internal static class FixYPostalCases", "{"]
    for grp, ctor in (("WithCountry", True), ("ByShape", True), ("Us", True)):
        lines.append("\tpublic static IEnumerable<object[]> %s()\n\t{" % grp)
        for g, typed, cc, lat, lon in out:
            if g == grp:
                lines.append('\t\tyield return new object[] { "%s", "%s", %.4f, %.4f };' % (typed.replace('"', '\\"'), cc, lat, lon))
        lines.append("\t}\n")
    lines.append("\tpublic static IEnumerable<object[]> Shared()\n\t{")
    for g, typed, cc, lat, lon in out:
        if g == "Shared":
            lines.append('\t\tyield return new object[] { "%s", "%s" };' % (typed, cc))
    lines.append("\t}\n")
    lines.append("\tpublic static IEnumerable<object[]> Unknown()\n\t{")
    for g, typed, cc, lat, lon in out:
        if g == "Unknown":
            lines.append('\t\tyield return new object[] { "%s" };' % typed)
    lines.append("\t}\n}")
    open(os.path.join(HERE, "..", "..", "tests", "Terra.Tests.Unit", "FixY", "FixYPostalCases.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    print({g: sum(1 for o in out if o[0] == g) for g in ("WithCountry", "ByShape", "Shared", "Us", "Unknown")})


main()
