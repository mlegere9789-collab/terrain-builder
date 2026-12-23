#!/usr/bin/env python3
"""Reads postal codes from the Overture Maps places theme for countries whose codes are missing from the GeoNames table (lane AD, task AD-3).

Source: Overture Maps Foundation, theme places, type place, release 2026-12-16.0, the public bucket s3://overturemaps-us-west-2/release/2026-12-16.0/theme=places/type=place/ (16 parquet files,
13 GB; only the row groups whose bounding box meets a country are read, and only the columns addresses, sources and geometry). Each record states the licence of its source
(sources[].license): only records whose every source licence is in OK_LICENCES are used (CDLA-Permissive-2.0, Apache-2.0, CC0-1.0, CC-BY-4.0, ODbL-1.0 ...). The postal code of a place is
addresses[].postcode, the country addresses[].country (a record without a country, or a position outside the country's box, is not used).
Output: one line per code: CC|code|lat|lon|count|place, where the position is the component-wise median of the places that carry the code (outliers more than 25 km from it are dropped first), count the
number of places kept, place the most frequent locality name; a code carried by fewer than MIN_PLACES places is not kept, nor a code that is one character repeated ("0000000", "00000": the filler that some sources write for an unknown code) or whose digits are all zeros (MT: "ATD0000"); the codes of Israel, Saudi Arabia, Egypt, Nigeria and Kuwait never begin with 0 (the regular expressions of COUNTRIES), so "00002" and "000001" are fillers. The line "#" gives the release and the licences found.
Usage: python3 -I tools/postal/read_overture_postcodes.py <out.tsv>
"""
import collections, math, re, struct, sys
import pyarrow.fs as pafs
import pyarrow.parquet as pq

RELEASE = "2026-12-16.0"
OK_LICENCES = {"CDLA-Permissive-2.0", "Apache-2.0", "CC0-1.0", "CC-BY-4.0", "ODbL-1.0", "MIT", "BSD-3-Clause"}
MIN_PLACES = 3
# country -> (xmin, ymin, xmax, ymax, regex of a valid code written without spaces, how to write it)
COUNTRIES = {
    "IL": (34.2, 29.4, 35.95, 33.4, r"^[1-9][0-9]{6}$"),
    "SA": (34.5, 16.3, 55.7, 32.2, r"^[1-9][0-9]{4}$"),
    "EG": (24.6, 21.9, 36.95, 31.7, r"^[1-9][0-9]{4}$"),
    "NG": (2.6, 4.2, 14.7, 13.95, r"^[1-9][0-9]{5}$"),
    "KW": (46.5, 28.5, 48.5, 30.1, r"^[1-9][0-9]{4}$"),
    "MT": (14.1, 35.8, 14.6, 36.1, r"^[A-Z]{3}[0-9]{4}$"),
}


# the digits of Arabic and Persian writing (the places of Egypt and Saudi Arabia write them) are read as the digits 0 to 9
DIGITS = {0x660 + i: 48 + i for i in range(10)}
DIGITS.update({0x6F0 + i: 48 + i for i in range(10)})


def km(a, b, c, d):
    x = math.radians(d - b) * math.cos(math.radians((a + c) / 2))
    return 6371.0 * math.hypot(x, math.radians(c - a))


def main():
    out = sys.argv[1]
    fs = pafs.S3FileSystem(anonymous=True, region="us-west-2")
    files = sorted(fs.get_file_info(pafs.FileSelector("overturemaps-us-west-2/release/%s/theme=places/type=place/" % RELEASE, recursive=False)), key=lambda f: f.path)
    pts = collections.defaultdict(list)       # (cc, code) -> [(lat, lon, locality)]
    seen_lic = collections.Counter()
    rejected_lic = collections.Counter()
    nrows = 0
    for fi in files:
        pf = pq.ParquetFile(fi.path, filesystem=fs)
        md = pf.metadata
        for i in range(md.num_row_groups):
            rg = md.row_group(i)
            st = {rg.column(j).path_in_schema: rg.column(j).statistics for j in range(rg.num_columns) if rg.column(j).path_in_schema.startswith("bbox.")}
            xmin, xmax, ymin, ymax = st["bbox.xmin"].min, st["bbox.xmax"].max, st["bbox.ymin"].min, st["bbox.ymax"].max
            if all(xmax < b[0] or xmin > b[2] or ymax < b[1] or ymin > b[3] for b in COUNTRIES.values()):
                continue
            t = pf.read_row_group(i, columns=["addresses", "sources", "geometry"]).to_pylist()
            print(fi.path.split("/")[-1][:12], "row group", i, len(t), file=sys.stderr, flush=True)
            for r in t:
                g = r["geometry"]
                if g is None or len(g) < 21:
                    continue
                lon, lat = struct.unpack_from("<dd", g, 5)
                for cc, (x0, y0, x1, y1, rx) in COUNTRIES.items():
                    if not (x0 <= lon <= x1 and y0 <= lat <= y1):
                        continue
                    for a in r["addresses"] or []:
                        if (a.get("country") or "").upper() != cc or not a.get("postcode"):
                            continue
                        lic = {s.get("license") for s in (r["sources"] or []) if s.get("license")}
                        for l in lic:
                            seen_lic[l] += 1
                        if not lic or not lic <= OK_LICENCES:
                            for l in lic - OK_LICENCES:
                                rejected_lic[l] += 1
                            continue
                        code = re.sub(r"[\s-]", "", a["postcode"]).translate(DIGITS).upper()
                        if re.match(rx, code) and len(set(code)) > 1 and set(re.sub(r"[A-Z]", "", code)) != {"0"}:
                            pts[(cc, code)].append((lat, lon, (a.get("locality") or "").strip()))
                        nrows += 1
    lines = ["#|overture places %s|licences of the records read: %s|rejected (not in the permitted list): %s" % (RELEASE, ",".join("%s=%d" % kv for kv in sorted(seen_lic.items())), ",".join("%s=%d" % kv for kv in sorted(rejected_lic.items())) or "none")]
    kept = collections.Counter()
    for (cc, code) in sorted(pts):
        p = pts[(cc, code)]
        mla = sorted(x[0] for x in p)[len(p) // 2]
        mlo = sorted(x[1] for x in p)[len(p) // 2]
        p = [x for x in p if km(mla, mlo, x[0], x[1]) <= 25.0]
        if len(p) < MIN_PLACES:
            continue
        la = sorted(x[0] for x in p)[len(p) // 2]
        lo = sorted(x[1] for x in p)[len(p) // 2]
        loc = collections.Counter(x[2] for x in p if x[2]).most_common(1)
        lines.append("%s|%s|%.5f|%.5f|%d|%s" % (cc, code, la, lo, len(p), loc[0][0] if loc else ""))
        kept[cc] += 1
    open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    print("records with a postal code read:", nrows, "codes kept per country:", dict(kept), file=sys.stderr)


main()
