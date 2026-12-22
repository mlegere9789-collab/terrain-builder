# Fix round Y (fix agent Y): the place box, one real-data example out, the panel, version 1.0.2

Branch `fixy`, from master 1a216f7. Rhino was never run in this round: everything in the Rhino, plug-in and UI layers is compiled against RhinoCommon 8.0.23304.9001 and its decisions are in headless helpers with exact tests. What only a person can check in Rhino is in `docs/RHINO_VERIFICATION.md` (steps AP-2, AP-3, AP-12 and CO-8 were rewritten for this round).

## English only

The owner said not to spend any effort on another language than English. This round therefore **does not extend French**. French strings were added or changed only where a test of the repository forces a French sentence to exist (the table of every message needs both languages, the guard that finds a French sentence equal to its English one, the key parity guards, and the guides that are kept in both languages when a number or a label they quote changes). Those French sentences are short and mechanical, written once, and not reviewed beyond that. No French place names, French postal code rules or French examples were added to the place box beyond the postal formats that identify a country.

## What the place box does now

| Rule | What happens | Test |
|---|---|---|
| (a) any qualifier | `boston, ma`, `Boston MA`, `Boston, Massachusetts`, `portland, or` against `portland, me`, `toronto, on`, `vancouver, bc`, `sydney nsw`, `perth, wa`, `london, uk`, `london, england`, `cambridge, ma` against `cambridge, uk`: case, spaces and commas do not count. A state, province, territory, nation, country or ISO code at the end (up to two words of up to three) names the place at once, with no list. Of several places that fit, the one of a higher *kind* than all the others (a city among villages, hamlets and neighbourhoods of the same name) is taken; two of the highest kind are a list. | `FixYPlaceTests`, `FixYPlacesTests` |
| (b) postal codes | the way to be exact when a name is not enough: US ZIP and ZIP+4, CA FSA, UK full or outward, IE Eircode, AU, NZ, DE, FR, ES, IT, NL (`1234 AB`), BE, CH, AT, Nordic, PL, CZ, PT, BR CEP, MX, AR, CL, CO, PE, ZA, IN PIN, JP (`123-4567`), KR, CN, SG and the rest of the 122 countries that GeoNames has data for. A format that tells the country resolves with no country word; a number several countries use is a short clickable list of the countries; `02139 us`, `us 02139`, `02139, USA`, `Cambridge, MA 02139` resolve exactly. The status line shows the place, the postal code, the country and the map zone. | `FixYPostalTests` (+ 200 generated cases) |
| (c) bare name | exactly one place: resolved at once. Several places: a list of at most 8, the most populous first (that order is only the order of the list), one click to use it, a list control with Enter and double-click in the box, a numbered list in `TerrainLocate`, and the same list in `terra place` (`--pick N`). | `FixYPlaceTests`, `FixYShipTests` |
| (d) never by size without saying | no code path takes a place because it is the biggest: a bare name is a list; a qualified name that leaves several places takes the one of the highest *kind* and the line says so (I1411: how many others there are, and that a postal code is exact). The online search still reports its own ranking with W1042 (the provider's first answer, told to the person). | `NoPathPicksAPlaceBySizeWithoutSayingSo` |
| failure | one short line with the online-search tip (E1041; a second wording when the online search already found nothing). The *Where?* intro is two lines. | `FixYPlaceTests` |

## The offline list of places (`places.bin`)

The place list bundled in the package holds **5,345,918 named places of 274 countries and territories**: localities (cities, towns, villages, hamlets, other localities), local administrative areas, neighbourhoods, counties, regions and countries, whatever their population. The package size was not a constraint. The list is **one file of 1,373 gzip shards (61.6 MB)** read through a seekable stream: the index is read at once (3 ms), a shard is read when a name needs it (about 0.1 s for a typical one, 0.8 s for the largest), the last 48 shards are kept. A name is found by its folded key (case, accents, punctuation and `Saint`/`St` do not count).

| Source | Licence | Read |
|---|---|---|
| Overture Maps Foundation divisions, release 2026-12-16.0 (585 MB parquet, SHA-256 `76aa5514…314b4b`), from the public S3 bucket of the project | per record: OpenStreetMap ODbL 1.0, CC0, CC BY 4.0 (geoBoundaries) | 4,714,452 places |
| GeoNames cities500 (PyPI wheel geonamescache 3.0.2, SHA-256 `b830e894…cdba4`) | CC BY 4.0 | the places of 500 inhabitants and over, with their population |
| USGS GNIS Domestic Names (`DomesticNames_AllStates_Text.zip`, SHA-256 `070d15cd…bc887c`) | public domain | the populated places the others do not hold |
| the 360 hand-made rows (`tools/gazetteer/base_gazetteer.txt`) | facts | cities and landmarks with their alternative names |

`tools/gazetteer/build_places.py` writes the file and `docs/PLACES_COVERAGE.md`, which lists for **every country** the rows read from each source, the repeats, the English forms, the GeoNames rows, the GNIS rows kept and the rows kept once because two sources name one place (the same name in the same country within 15 km), and asserts `bundled = Overture - repeats + English forms + GeoNames + GNIS kept + hand-made - one place` per country. `FixYPlacesTests.TheNumberOfPlacesOfEveryCountryIsTheNumberTheCoverageDocumentStates` reads the table and compares it with the number the program counts for each country, and the total with the number of places it enumerates. Credits and the ODbL share-alike statement are in `docs/THIRD-PARTY-NOTICES.md`, `docs/THIRD-PARTY-NOTICES.AnyPlace.md` and the SBOM notes.

**Probed and refused by this machine's network** (so not read): `download.geonames.org` (the complete GeoNames dump, allCountries and the per-country files), `geonames.usgs.gov`, `geonames.nga.mil`, `download.geofabrik.de`, `overpass-api.de`, `huggingface.co`, `www.wikidata.org`, `dumps.wikimedia.org`, `www2.census.gov`, `zenodo.org`, `data.humdata.org`, `www.naturalearthdata.com`, `naciscdn.org`, `registry.opendata.aws`, `unpkg.com`, `cdn.jsdelivr.net`, `opendata.arcgis.com`, `services2.arcgis.com`, and the GitHub API. Reachable and used: `raw.githubusercontent.com` (the postal files), `pypi.org` (the GeoNames wheel), `prd-tnm.s3.amazonaws.com` (GNIS), the Overture bucket. **Consequence:** the national gazetteers of countries other than the United States could not be read, and the villages of a country are those that OpenStreetMap has, so a country where OpenStreetMap is thin is shorter here than on the ground (the table of `docs/PLACES_COVERAGE.md` shows each country's count). No country was reduced to a download pack: nothing is downloaded to find a place.

The owner's site, Rutland, Massachusetts, a small town, resolves as `rutland, ma`, `Rutland, Massachusetts`, `rutland ma 01543`, `01543 us`; the number `01543` alone is a list of the countries that use it with the US entry for Rutland; the bare `rutland` is a list of Rutlands. `FixYPlacesTests` holds those, 148 villages and hamlets of 18 countries (US, CA, GB, AU, NZ, IE, IN, BR, NG, PL, DE, FR, JP, MX, ZA, KE, ID, TR) whose coordinates are checked against GeoNames rows (`tools/gazetteer/gen_place_tests.py`), the equivalence of the keys written by the builder (Python) and read by the program (C#) over a sample that includes every non-Latin script, and the count of every country.

## The postal codes

`postal.txt.gz` (3.5 MB): 122 countries from the GeoNames postal-code data (CC BY 4.0), one row per code, or, for a country with more than 21,000 codes (except the US), one row per leading part of the code (the precision of each country is in `docs/POSTAL_COVERAGE.md`). Countries that have no postal code (the United Arab Emirates) or that GeoNames has no data for (for example IL, SA, EG, NG, KW, QA) are listed there as not bundled; their places are found by name.

## The other items

* **House tile and the real sample out.** The tutorial option for the real-data house, its tile and attribution, the real COPC sample and the `real-lidar-france` folder of `terra sample` no longer ship; the wording is gone from the start guides, README, manuals, release notes, the Rhino verification guides, the wizard and the panel. The tile stays only as test data under `tests/data/` (with its attribution and a PROVENANCE row). The tutorial has the two invented examples; the guides state their real face counts, read by running them: 20,004 faces (20,788 with Clean walls off) and 16,204 (16,908). The IGN service is one provider among 129: no default, no mention at first run, its imagery setting among the advanced ones, not in the panel or wizard.
* **Panel.** Blocks in order with a thin line above each: Where, Current terrain, Actions, What do you want to do, More tools, Quick settings; texts of at most 140 characters; the buttons are named consistently (`PanelLayout`, guarded by `FixYShipTests` and the UiLayout guards).
* **Version 1.0.2** (Directory.Build.props, the guide builder, the Rhino guides, the signing guide, the release workflow). The plug-in GUID is unchanged.
* **Traceability.** Rows FFIXY-01 to FFIXY-11 in `docs/traceability_expansion.json`; every test named by a row.

## Not done (not in this round's brief)

The owner also reported that the Add file and Add folder buttons did nothing with LiDAR data, that JPEG 2000 is not supported, and that MassGIS and other state and federal GIS services are missing from the provider list; a zip of LiDAR files was sent. **None of this was addressed here.** A nearest-place lookup (a coordinate to a name) was not built.

## Results

(Filled in at the end of the round: see the report of the agent and the lines below.)
