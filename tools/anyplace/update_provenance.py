#!/usr/bin/env python3
"""Rewrites the Terra.AnyPlace section of PROVENANCE.md with the current SHA-256 of the bundled data files (AnyPlaceGuardTests fails when it is stale)."""
import hashlib, os, re, sys
root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
data = os.path.join(root, "src", "Terra.AnyPlace", "Data")
files = ["providers.json", "countries.txt", "gazetteer.txt", "country_outlines.json.gz", "region_outlines.json.gz"]
def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()
src = {
 "providers.json": ("compiled for this plug-in from each provider's public documentation (see THIRD-PARTY-NOTICES.AnyPlace.md); generated from tools/anyplace data tables", "facts; not copyrightable (each record names the provider's own licence)"),
 "countries.txt": ("compiled from ISO 3166-1 codes and common names (English, French)", "facts; not copyrightable"),
 "gazetteer.txt": ("compiled from public geographic knowledge: town centres to about 0.01 degree", "facts; not copyrightable"),
 "region_outlines.json.gz": ("Natural Earth 1:50m Admin 1 - States and Provinces (the 50 states and the District of Columbia), https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_1_states_provinces.geojson (source file SHA-256 69a0e06e640b2d505858ae1cb63034e4677f3000b35a98e16312932b98c426b9), fetched 2026-12-22, simplified by tools/anyplace/make_region_outlines.py", "public domain (Natural Earth); credit: Made with Natural Earth"),
 "country_outlines.json.gz": ("Natural Earth 1:50m Admin 0 - Countries, https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_0_countries.geojson (source file SHA-256 3e458fc036ad0a66411f2c1e6cac49c5d7bfb81cb1123bc513b22511a2b7fdeb), fetched 2026-12-20, simplified by tools/anyplace/make_country_outlines.py", "public domain (Natural Earth); credit: Made with Natural Earth"),
}
lines = ["## Terra.AnyPlace (any place on Earth)", "",
 "Bundled data files, with origin, licence, date (2026-12-20; the region outlines 2026-12-22) and SHA-256. `AnyPlaceGuardTests.EveryBundledDataFileMatchesItsRecordedHash` fails when a hash is stale; regenerate with `python3 tools/anyplace/update_provenance.py`.", "",
 "| File | Origin | Licence | SHA-256 |", "|---|---|---|---|"]
for f in files:
    lines.append("| `%s` | %s | %s | %s |" % (f, src[f][0], src[f][1], sha(os.path.join(data, f))))
lines += ["", "The data the plug-in *fetches* on request (tiles, catalogues, place search) is never bundled; each downloaded file gets a `.provenance.json` with its provider, credit, licence, address and SHA-256. The recorded service answers used as test fixtures are listed in THIRD-PARTY-NOTICES.AnyPlace.md.", "",
 "Terra.Install bundles nothing: the package layout is written from McNeel's public Yak documentation.", ""]
section = "\n".join(lines)
path = os.path.join(root, "docs", "PROVENANCE.md")
head = "# PROVENANCE of bundled assets\n\nEvery bundled asset is listed with its origin, licence, date and SHA-256.\n\n"
begin, end = "<!-- anyplace:begin -->", "<!-- anyplace:end -->"
text = open(path, encoding="utf-8").read() if os.path.exists(path) else head
block = begin + "\n" + section + end + "\n"
if begin in text:
    text = re.sub(re.escape(begin) + r".*?" + re.escape(end) + r"\n?", lambda m: block, text, flags=re.S)
else:
    text = text.rstrip("\n") + "\n\n" + block
open(path, "w", encoding="utf-8", newline="\n").write(text)
print("docs/PROVENANCE.md updated")
