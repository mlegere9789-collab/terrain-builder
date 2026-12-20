# PROVENANCE of bundled assets

Every bundled asset is listed with its origin, licence, date and SHA-256.

<!-- anyplace:begin -->
## Terra.AnyPlace (any place on Earth)

Bundled data files, with origin, licence, date (2026-12-20) and SHA-256. `AnyPlaceGuardTests.EveryBundledDataFileMatchesItsRecordedHash` fails when a hash is stale; regenerate with `python3 tools/anyplace/update_provenance.py`.

| File | Origin | Licence | SHA-256 |
|---|---|---|---|
| `providers.json` | compiled for this plug-in from each provider's public documentation (see THIRD-PARTY-NOTICES.AnyPlace.md); generated from tools/anyplace data tables | facts; not copyrightable (each record names the provider's own licence) | c3e8fef1bb3059ead6d1b45318d36b6122246cdcc188243aabb2fd3322c439fe |
| `countries.txt` | compiled from ISO 3166-1 codes and common names (English, French) | facts; not copyrightable | 17db1c9d115552d98c95a867cddbc0809c2c09c47bf239ff0d076413d73ed53d |
| `gazetteer.txt` | compiled from public geographic knowledge: town centres to about 0.01 degree | facts; not copyrightable | 8429353e7e082e8e6fbfa64282e0cc5a67b5784a26cbf1f0993219e91d002750 |
| `country_outlines.json.gz` | Natural Earth 1:50m Admin 0 - Countries, https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_0_countries.geojson (source file SHA-256 3e458fc036ad0a66411f2c1e6cac49c5d7bfb81cb1123bc513b22511a2b7fdeb), fetched 2026-12-20, simplified by tools/anyplace/make_country_outlines.py | public domain (Natural Earth); credit: Made with Natural Earth | b32c987aad8f0f1b149bb10012546c2f5d16979dcb8d4e510add0c1f66bcc443 |

The data the plug-in *fetches* on request (tiles, catalogues, place search) is never bundled; each downloaded file gets a `.provenance.json` with its provider, credit, licence, address and SHA-256. The recorded service answers used as test fixtures are listed in THIRD-PARTY-NOTICES.AnyPlace.md.

Terra.Install bundles nothing: the package layout is written from McNeel's public Yak documentation.
<!-- anyplace:end -->
