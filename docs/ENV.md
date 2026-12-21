# The site data module (M3): weather, climate, soil, hazards and the site report

`Terra.Env` is a Rhino-independent library (net7.0 and net48). The Rhino shell is `Terra.Rhino/Terra.RhinoEnv` (namespace `Terra.RhinoSite`), the commands are `TerrainReport` (the site report; the former verification-report behaviour is its `BuildReport` action) and `TerrainEnvCache` (Terra.Plugin), the window is `EnvDialog` (Terra.UI), the command line is `terra env` and `terra report --site`. Nothing in it depends on a country: a place appears only as a labelled fixture of the test matrix.

## What it does

| Part | Code |
|---|---|
| The place of the site: the Earth anchor of the Rhino file, the position stamped by a Terrain Builder model, typed coordinates (any notation: decimal, DMS, UTM, MGRS, plus codes, map links) or a place name. Names and notations are read by the place module (`Terra.AnyPlace.PlaceParser` and `PlaceResolver`); a name that is not in its built-in list goes to the online place search through the same gate as every request | `EnvPlace.cs`, `EnvService.FindPlace` |
| **Consent gate**: every request of the module goes through `EnvClient`. An address is allowed only when its host and path belong to a provider of `EnvProviderRegistry` (https, port 443, exact host); a fresh saved copy answers without the network; with no permission, or in offline mode, the transport is never reached and an old copy is used with warning W1056 or the request fails with E1050 (no permission) or E1051 (offline); redirects are not followed; answers are size-limited; hosts are throttled (Open-Meteo, USGS and Nominatim 1 s, SoilGrids 12 s); 429 and 5xx are retried once. `EnvConsent.Decide`: offline mode wins over consent; the default of every setting is "no permission" | `EnvClient.cs`, `EnvProviders.cs` |
| **Provider registry** with licence, credit, terms address, what is sent and conditions of use; the consent text, the credits of a report and this document's table are all generated from it (`EnvNetworkStatement`). Other modules can `EnvProviderRegistry.Register` a service | `EnvProviders.cs` |
| **On-disk cache**: one small JSON file per request (SHA-256 of provider and normalised address, parameters sorted), written atomically, corrupt or foreign files ignored and removed, oldest-first pruning to `Env.CacheMaxMb`, clear, list | `EnvCache.cs` |
| **Privacy**: only the coordinates rounded to `Env.PrivacyDecimals` (0 to 4, default 2 = about 1.1 km), the elevation when given, or the typed place name leave the computer; a generic client name; the report lists the exact addresses sent | `EnvApis.cs`, `EnvReport.Network` |
| **Weather** (Open-Meteo forecast): now and 1 to 16 days | `EnvApis.ParseForecast` |
| **Climate** (Open-Meteo archive, ERA5 reanalysis): monthly highs, lows, means, rain, wet days, wind, solar energy, heating and cooling degree days (any base), frost, ice, hot and growing days, extremes with dates, wind rose (16 sectors), Koppen-Geiger zone (Terra.Flora), USDA hardiness zone | `EnvClimate.cs` |
| **Soil** (ISRIC SoilGrids): sand, silt, clay, pH, organic carbon, bulk density, CEC, nitrogen for 0-30 cm; USDA texture class (all 5151 points of the triangle have exactly one class), USDA soil reaction class, drainage and hydrologic group typical of the texture | `EnvSoil.cs` |
| **Hazards**: earthquakes of the USGS catalogue near the site, heat, cold, heavy rain, strong wind, dry spells (from the climate) and low site height (from the elevation), with levels from published thresholds and the figures they rest on; never claims more than the data | `EnvHazards.cs` |
| **Time zone and sun** (work offline): the zone named in the settings, else by the weather service, the place search, the document, the nearest place of the bundled IANA database (flagged near borders), else the longitude; daylight through the year, polar day and night, solstices (Terra.Sun) | `EnvSite.cs` |
| **Report**: sections, tables, an SVG climate diagram and wind rose, as HTML (self-contained, dark mode, print), text, JSON and CSV; English or French chosen by the caller (never by the global language), metric or imperial, decimal comma in French; identical bytes for identical data; credits from the providers whose data is in it | `EnvReport.cs`, `EnvReportDoc.cs`, `EnvCharts.cs`, `EnvFormat.cs` |
| **Window model**: pages, what each page needs, consent text, plan line, advanced settings | `EnvUi.cs` |
| **Summary kept in the Rhino file** (`Terra.Env.Summary`, `Terra.Site.TimeZone`) and optional note | `EnvRunner.cs` (`EnvDocSummary`), `RhinoEnvStore.cs` |

## Services (generated from the registry; the code is the reference)

| Id | Host and path | Topic | Licence | Sends |
|---|---|---|---|---|
| `open-meteo-forecast` | api.open-meteo.com/v1/forecast | weather | CC BY 4.0 | rounded coordinates, elevation if given |
| `open-meteo-archive` | archive-api.open-meteo.com/v1/archive | climate | CC BY 4.0; ERA5 under the Copernicus licence | rounded coordinates, elevation if given |
| `open-meteo-elevation` | api.open-meteo.com/v1/elevation | elevation | CC BY 4.0; Copernicus DEM GLO-90 | rounded coordinates |
| `osm-nominatim` | nominatim.openstreetmap.org/search | place search | ODbL 1.0 | the typed name |
| `isric-soilgrids` | rest.isric.org/soilgrids/v2.0/ | soil | CC BY 4.0 | rounded coordinates |
| `usgs-earthquakes` | earthquake.usgs.gov/fdsnws/event/1/ | hazards | public domain (U.S. Government work) | rounded coordinates |

The one HTTP implementation of the plug-in is shared: the transport of `EnvClient` is `Terra.AnyPlace.HttpBlobGet` (on a client that does not follow redirects), and the place search is the place module's `PlaceResolver` through `EnvGateHttpGet`. `Terra.Env` adds the consent gate, the saved copies and the registry of API-answer providers; the place module's provider registry (`providers.json`) lists tile sources (LiDAR, DEM, imagery, buildings), a different thing.

## Message codes

E1050 to I1059, see `docs/MESSAGE_CODES.md`; `EnvMessages` fills the catalog texts and `EnvMessages.Format` gives the French or English text of a message without touching the interface language.

## Verification done here

- About 910 unit tests (theory cases counted) in `tests/Terra.Tests.Unit/Env`, traceability rows `FM3-xx` in `docs/traceability_expansion.json`.
- A matrix of 15 labelled places on all inhabited continents, both hemispheres, the equator, the polar circle and both sides of the antimeridian (Utrecht, Valparaiso, Nairobi, Kyoto, Bern, Austin, Tromso, Singapore, Ulaanbaatar, Cairo, Reykjavik, Perth, Auckland, Suva, Taveuni): each has a synthetic climate whose Koppen class is known by construction and checked, and the whole run (place, five services, report in both languages) is made against a fixture network.
- No test uses the network. The consent gate is tested with a transport that fails the test when reached (no permission, offline mode, every provider).
- The real transport code (the shared HTTP layer of the place module and System.Net.Http) is tested through an in-process message handler (status, body, size limit, redirects not followed, time-out, cancel, https only).

## Limits imposed by data or by the method (honest list)

- **No service was called while building this module, except one** that answered in fix round O (2026-12-21: `archive-api.open-meteo.com` gave HTTP 200 and the climate of Valparaiso was read live: Csb, mean 14.4 degrees); the other four hosts (`api.open-meteo.com`, `rest.isric.org`, `earthquake.usgs.gov`, and the elevation service) are refused by the build machine's proxy with HTTP 403 and were never read. The addresses and the shape of the answers follow the public documentation of each service; the fixtures are authored from that documented shape and are synthetic, not recorded answers (the one live answer agreed with the reader). A first run on a connected machine (`docs/RHINO_VERIFICATION.md`, EV-3) is the real test of the readers. The licence and credit lines come from the providers' published terms as known to the builder and must be re-read at release (`docs/PROVENANCE.md`).
- Weather, climate and elevation describe grid cells (about 9 to 25 km for the history, 90 m for elevation); soil is a modelled 250 m map of the top 30 cm; the hardiness zone from 10 years is indicative; hazard levels are rules of thumb on past records and cover only the seven hazards listed (no floods, landslides, wildfire, tsunami, volcanoes or snow load).
- The free Open-Meteo services are for non-commercial use (the report and the consent text say so); SoilGrids allows only a few requests per minute.
- A redirect from a service is treated as a failure (none of the documented addresses redirects).
- The Rhino layer (window, commands, document keys, note) was compiled against RhinoCommon 8.0.23304.9001 but never run.


## Automatic fetch after a build, and the offline climate zone (fix round O)

* **`EnvAutoFetch.cs`, `EnvAutoMessages.cs`, Rhino shell `EnvAutoRun.cs`**: the setting **Fetch site data automatically** (`Env.AutoFetch`, off by default; also a check box in the wizard's data card and a line of the site report window and its command-line menu). After a successful build the site data (time zone, weather, climate, soil, hazards) is fetched and the site report written without running TerrainReport. Nothing goes on the network until the person has said yes once: switching the setting on asks one question (the list of services that are contacted and what is sent; Yes = always, No = never, Cancel = not now), and Yes stores two visible settings, `Env.AutoFetch` and `Env.OnlineConsent`, which Settings can switch off at any time. Offline mode overrides both; a failed build, a model with no place (W1191) or the same site already fetched in this session fetch nothing; a failure (W1192) never touches the model. The decisions are headless and tested (`EnvAutoFetchTests`); the question and the run are a compile-only Rhino shell (`docs/RHINO_VERIFICATION.md` CO-67).
* **`Terra.Flora/KoppenMap.cs`** replaces the latitude-only guess of the climate zone offline: a bundled 0.5 degree world map of Koppen-Geiger classes (Rubel et al. 2016, via the BSD-3 package kgcpy; `docs/PROVENANCE.md`). Valparaiso is Csb (the old guess said Cfa). The map is coarse and published maps disagree near boundaries, and the report says so; where the map has no land near the site (open sea) the zone is **unknown offline** and nothing is guessed. When climate data is loaded the zone is computed from it as before.
