# Plants and gardens (module M5, library `Terra.Plants`)

Two commands: `TerrainGarden` and `TerrainGardenSchedule` (manual chapter "Plants and gardens" / "Plantes et jardins", anchor `#plants`). Everything that decides something is in the Rhino-independent library `src/Terra.Plants` (targets net7.0 and net48, invariant culture, deterministic output). The Rhino code (`src/Terra.Rhino/Terra.RhinoPlants`, `src/Terra.Plugin/Terra.Plugin/{PlantsCommon,TerrainGarden,TerrainGardenSchedule}.cs`, `src/Terra.UI/Terra.UI/PlantsDialog.cs`) only turns library results into Rhino objects. **The Rhino layer has never been run**: it compiles against RhinoCommon 8.0.23304.9001 and is checked by the steps of `docs/RHINO_VERIFICATION.md` (section "Plants and gardens", steps PL-1 to PL-18).

## What the plant table is, and what it is not

`src/Terra.Plants/Terra.Plants.species.psv` holds 3,500+ plants. It was **authored** for Terrain Builder from general botanical and horticultural knowledge, with no dataset copied. It is a **curated approximation** to be checked by a horticulturist; it is never presented as authoritative (the dialog, the manual and this file say so).

- Every value is a **class or a range**, never a measurement: adult height class (1 to 8, bands of metres), hardiness zone range (USDA-style 1 to 13), Koppen climate classes, light and water classes, growth rate, pollinator and habitat value (0 to 3), bloom seasons in local terms, flower colour class, tags.
- Every row carries a **confidence** field: `H` (high) only for the 91 Terra.Flora trees and the species of `tools/plants/data/well_known.lst` (standard horticultural knowledge), `L` for rows whose traits are mostly inferred from the genus, `M` for the rest. The rule is in `tools/plants/build_species.py`; a test forbids more than a third of the rows from claiming `H`.
- **Native and invasive flags** use 20 coarse biogeographic regions (`PlantRegions`), not countries: a plant native to a region is not native to every place in it, and "reported invasive in a region" is not a statement about one garden. The source of the flags is the authors' knowledge; check the local list.
- **French names** are present only where the authors know an established name (about 60 percent of the rows); elsewhere the field is empty and the Latin name is shown. Some French names may be descriptive translations: check them.
- Companion planting (`Terra.Plants.companions.psv`, 160 pairs) is traditional advice; much of it is anecdotal (confidence `L` or `M`), and the program says so.

The source is `tools/plants/data/*.txt` (genus blocks with defaults and per-species overrides); `python3 tools/plants/build_species.py` expands, validates (regions, climate classes, zone ranges, native and invasive never overlapping, climate classes consistent with the cold limit, Flora ids linked) and writes the table. The SHA-256 of the three bundled files is in `docs/PROVENANCE.md` and a test checks it.

## Library map

| Area | Files | What it does |
|---|---|---|
| Table | `PlantTypes.cs`, `PlantSpecies.cs` | Enums, regions (`PlantRegions.Of(lat, lon)`), climate groups, the row type, sizes and spacing from classes, the loader and the accent- and language-blind search. Rows of Terra.Flora trees carry the Flora id and take heights and growth from Flora, so both modules agree. |
| Climate | `SiteClimate.cs` | `ISiteClimate` (the interface Terra.Env will implement with measured data), `KoppenPresetClimate` (any place from a class and a latitude), `ExplicitZoneClimate`, `MeasuredClimate`; hardiness zones from the average annual extreme minimum; presets for all 30 Koppen classes; frost dates from monthly minima; local seasons for both hemispheres and for aseasonal climates. |
| Advisor | `PlantAdvisor.cs` | Rates a plant for a site as a transparent sum of notes (hardiness, climate class, light, moisture, rain, soil reaction, salt, height, native or invasive, toxic), ranks, filters, and scores the goals. |
| Growth | `Growth.cs` | Chapman-Richards height and spread over years by form and growth rate, stock sizes, vigour from the site rating, display height. |
| Seasons | `PlantSeasons.cs` | Bloom months in local seasons, leaf density and colour, flower and fruit share on a date at a site (Flora's model for Flora trees). |
| Ecology | `Ecology.cs` | Native or invasive status, pollinator and habitat value, months with pollinator flowers, diversity, companion findings. |
| Schedule | `Schedule.cs` | Planting and care calendar from frost dates and monthly climate, with CSV and iCalendar export. |
| Layout | `BedLayout.cs` | Fills a polygon (with islands) with plants in four styles, tall to the back or to the middle, understory patches. |
| Meshes | `PlantMesh.cs` | Generators for shrubs, climbers, clumps, tufts, bamboos, ferns, rosettes, mats and pads; trees through the Flora generator; stand-in archetypes. |
| Plan | `GardenPlan.cs` | Rates, lays out, sizes by age and season, groups plants into shared blocks, builds the ecology report and the calendar; `GardenAdvisor.Suggest`; `BedSurface`. |
| Settings | `PlantsSettings.cs`, `Terra.Plants.SettingsCatalog.json` | 45 options with ranges, JSON persistence, the searchable EN/FR catalogue, dialog rows, window sizes, texts. |
| Record | `PlantsRecord.cs` | What is stored on bed and plant objects (`Terra.Plants.Kind`, `Terra.Plants.Data`, format version 1). |
| Messages | `PlantsMessages.cs` | Codes 1060 to 1079 (see `docs/MESSAGE_CODES.md`). |

## How good the offline hardiness zone is (fix round R, QC-8 M7)

Without a site report the zone comes from the Koppen class alone: the coldest monthly mean minimum of the class preset minus a margin that depends on the first letter of the class. Every place of a class gets the same number, so Utrecht, Reykjavik and Bern (all Cfb or Cfc) are all the same zone, and so are Tromso and Fairbanks (Dfc).

* **Measured here, once:** Valparaiso. The class preset (Csb) gives zone 9 (an annual minimum of about -2 C); the cached 10-year Open-Meteo record of the place gives an average annual minimum of 4.77 C, which is zone 11a. That is **two zones too cold**.
* **Indicative, not measured here:** the auditor compared 30 places with the zones of published USDA-style maps from memory (not fetched or verified): in 8 of the 30 the preset was two zones or more off, in the worst places (cold continental and high latitude: Tromso, Fairbanks, Ulaanbaatar; high tropical altitude: Quito, Nairobi) three or four zones. In mild coastal and lowland tropical places it was usually within one.
* **What to rely on:** treat an estimated zone as **two zones either way, up to four** in cold continental, high-latitude and mountain places. The frost dates have no measurement behind them at all; use them as a guide.

What the program does about it:

1. A site report saved in the file (`TerrainReport`, measured record of the place, within 25 km of the garden) is used as the measured climate: the zone comes from its average annual minimum and no estimate is made. The command line says so.
2. A zone typed in the settings (`Site.Hardiness`) is taken as given.
3. Only for an estimate: a plant of the site's own climate class that is up to two zones too tender is **not excluded** for cold (a plant of another climate class still is: a coconut palm is not offered in Utrecht). It loses 45 points, is marked as needing winter protection and its note says that the zone is an estimate that can be two zones off (`plants.fit.cold.estimated`). A plant three or more zones too tender is still excluded. With a measured climate or a typed zone nothing changes: one zone too tender loses 25 points, two or more exclude.
4. The message that says the climate was assumed (I1079) says that the zone is an estimate that can be two zones off.

## Decisions and honest limits

- **Any place on Earth.** There is no default country or latitude. The position comes from the terrain coordinate system, the document's earth anchor point or a latitude the person types; when none is known the dialog asks and the command stops with a message. Without measured data the climate is a preset of the Koppen class (itself taken from the latitude band when not named, and then flagged I1079); the hardiness zone and the frost dates are only estimates (see "How good the offline hardiness zone is" below). When the file holds a site report (Terra.Env measured normals, saved by `TerrainReport`) for the same place, the garden tools use it as a `MeasuredClimate` and nothing else changes.
- **Hemispheres.** Bloom, leaf, planting and care are computed from the climate of the site (whose months already carry the hemisphere), so a spring bloomer flowers in September to November south of the equator; tests mirror every rule.
- **Trees.** Trees without a Flora species of their own are drawn with the closest Flora tree shape (`TreeArchetypes`), recorded as `ProxyFloraId`; this is a stand-in, not that species.
- **Water.** The calendar's water need uses Hargreaves evapotranspiration, the SCS effective rain and a crop coefficient by water class, all from Terra.Flora; it is a planning figure.
- **Not modelled:** local soil and shade, wind, frost pockets, pests and diseases, cultivars, plant legality (some plants are regulated in some places: check), and flowering that depends on the weather of the year.
- **Rhino layer unverified.** Never run; steps PL-1 to PL-18 are for the owner.
