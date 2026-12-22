#!/usr/bin/env python3
"""Rewrites the Terra.AnyPlace section of PROVENANCE.md with the current SHA-256 of the bundled data files (AnyPlaceGuardTests fails when it is stale)."""
import hashlib, os, re, sys
root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
data = os.path.join(root, "src", "Terra.AnyPlace", "Data")
files = ["providers.json", "countries.txt", "gazetteer.txt", "regions.txt", "country_outlines.json.gz"]
def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()
src = {
 "providers.json": ("compiled for this plug-in from each provider's public documentation (see THIRD-PARTY-NOTICES.AnyPlace.md); generated from tools/anyplace data tables", "facts; not copyrightable (each record names the provider's own licence)"),
 "countries.txt": ("compiled from ISO 3166-1 codes and common names (English, French)", "facts; not copyrightable"),
 "gazetteer.txt": ("about 360 hand-made rows (cities and landmarks, public geographic knowledge) and about 4,900 rows of GeoNames cities15000 (https://www.geonames.org) read from the PyPI wheel geonamescache 3.0.2 (SHA-256 b830e8942f2d58c7e68782dcf4dff2ffe8c4104a35ee881ed1ad4023cefcdba4; the wheel's code is MIT), fetched 2026-12-22, selected and written by tools/gazetteer/build_gazetteer.py; centres of towns to about 0.01 degree", "GeoNames data: Creative Commons Attribution 4.0 (credit: GeoNames, https://www.geonames.org); the hand-made rows are facts, not copyrightable"),
 "regions.txt": ("the first-level regions of the United States (states and DC), Canada, Australia and the United Kingdom (nations) with their usual short forms; compiled from ISO 3166-2 codes and common names", "facts; not copyrightable"),
 "country_outlines.json.gz": ("Natural Earth 1:50m Admin 0 - Countries, https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_0_countries.geojson (source file SHA-256 3e458fc036ad0a66411f2c1e6cac49c5d7bfb81cb1123bc513b22511a2b7fdeb), fetched 2026-12-20, simplified by tools/anyplace/make_country_outlines.py", "public domain (Natural Earth); credit: Made with Natural Earth"),
}
lines = ["## Terra.AnyPlace (any place on Earth)", "",
 "Bundled data files, with origin, licence, date (2026-12-20) and SHA-256. `AnyPlaceGuardTests.EveryBundledDataFileMatchesItsRecordedHash` fails when a hash is stale; regenerate with `python3 tools/anyplace/update_provenance.py`.", "",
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
