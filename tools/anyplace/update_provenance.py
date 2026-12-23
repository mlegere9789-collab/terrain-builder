#!/usr/bin/env python3
"""Rewrites the Terra.AnyPlace section of PROVENANCE.md with the current SHA-256 of the bundled data files (AnyPlaceGuardTests fails when it is stale)."""
import hashlib, os, re, sys
root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
data = os.path.join(root, "src", "Terra.AnyPlace", "Data")
files = ["providers.json", "countries.txt", "places.bin", "placegrid.bin", "regions.txt", "postal.txt.gz", "country_outlines.json.gz", "region_outlines.json.gz"]
def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()
src = {
 "providers.json": ("compiled for this plug-in from each provider's public documentation (see THIRD-PARTY-NOTICES.AnyPlace.md); generated from tools/anyplace data tables", "facts; not copyrightable (each record names the provider's own licence)"),
 "countries.txt": ("compiled from ISO 3166-1 codes and common names (English, French)", "facts; not copyrightable"),
 "region_outlines.json.gz": ("Natural Earth 1:50m Admin 1 - States and Provinces (the 50 states and the District of Columbia), https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_1_states_provinces.geojson (source file SHA-256 69a0e06e640b2d505858ae1cb63034e4677f3000b35a98e16312932b98c426b9), fetched 2026-12-22, simplified by tools/anyplace/make_region_outlines.py", "public domain (Natural Earth); credit: Made with Natural Earth"),
 "places.bin": ("the named places of the whole Earth, about 7 million (localities, local administrative areas, neighbourhoods, counties, regions, countries): Overture Maps Foundation divisions release 2026-12-16.0 (OpenStreetMap contributors, ODbL 1.0; CC0 1.0; CC BY 4.0 geoBoundaries), GeoNames cities500 (CC BY 4.0, through the PyPI wheel geonamescache 3.0.2), the GeoNames villages that Who's On First carries (CC BY 4.0; the repositories whosonfirst-data/whosonfirst-data-admin-<cc> fetched through codeload.github.com on 2026-12-22, the SHA-256 of each file in tools/gazetteer/WOF_SOURCES.txt; read by tools/gazetteer/read_wof.py), USGS GNIS Domestic Names (public domain) and 360 hand-made rows; selected, merged and written by tools/gazetteer/build_places.py; the SHA-256 of every source file is in docs/PLACES_COVERAGE.md, with the number of places of each country", "ODbL 1.0 for the database (the OpenStreetMap part; credit: (c) OpenStreetMap contributors, Overture Maps Foundation), CC BY 4.0 for the GeoNames part, cities500 and Who's On First alike (credit: GeoNames, https://www.geonames.org; Who's On First), public domain for the GNIS part"),
 "placegrid.bin": ("the spatial index of the populated places of places.bin (cities, towns, villages, hamlets, other localities; the rows that sit on one spot are kept once): for each 2 by 2 degree tile the position of each place (about 3 m) and its row number in places.bin; made from places.bin and nothing else by tools/gazetteer/build_placegrid.py; it answers \"the populated place nearest to this point\" offline", "same as places.bin (a database made from it): ODbL 1.0 for the OpenStreetMap part (credit: (c) OpenStreetMap contributors, Overture Maps Foundation), CC BY 4.0 for the GeoNames part (credit: GeoNames, https://www.geonames.org), public domain for the GNIS part"),
 "postal.txt.gz": ("postal codes of 128 countries: the GeoNames postal-code data (https://www.geonames.org/postal-codes/), read as the per-country CSV files data/<CC>.zip of the GitHub repository zauberware/postal-codes-json-xml-csv (a conversion of the GeoNames files, also marked CC BY 4.0; the SHA-256 of each file is in tools/postal/SOURCES.txt), fetched 2026-12-22, selected and written by tools/postal/build_postal.py (one centre per code; the codes of the countries with more than 21,000 codes are cut to their first characters; Malta and the United Arab Emirates are left out of the GeoNames part); the codes of Israel, Saudi Arabia, Egypt, Nigeria, Kuwait and Malta are read from the places of Overture Maps (theme places, release 2026-12-16.0, records with the licences CDLA-Permissive-2.0, Apache-2.0 and CC0-1.0; tools/postal/read_overture_postcodes.py, result tools/postal/overture_postcodes.tsv); docs/POSTAL_COVERAGE.md lists every country and its precision", "GeoNames data: Creative Commons Attribution 4.0 (credit: GeoNames, https://www.geonames.org); Overture Maps places: CDLA-Permissive-2.0, Apache-2.0, CC0-1.0 (credit: Overture Maps Foundation)"),
 "regions.txt": ("the first-level regions of the United States (states and DC), Canada, Australia and the United Kingdom (nations) with their usual short forms; compiled from ISO 3166-2 codes and common names", "facts; not copyrightable"),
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
