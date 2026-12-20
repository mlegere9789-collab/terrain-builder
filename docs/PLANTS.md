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

## Decisions and honest limits

- **Any place on Earth.** There is no default country or latitude. The position comes from the terrain coordinate system, the document's earth anchor point or a latitude the person types; when none is known the dialog asks and the command stops with a message. Without measured data the climate is a preset of the Koppen class (itself taken from the latitude band when not named, and then flagged I1079); the hardiness zone is estimated from the class to about one zone, the frost dates to two or three weeks. When Terra.Env supplies measured monthly normals, `MeasuredClimate` takes them and nothing else changes.
- **Hemispheres.** Bloom, leaf, planting and care are computed from the climate of the site (whose months already carry the hemisphere), so a spring bloomer flowers in September to November south of the equator; tests mirror every rule.
- **Trees.** Trees without a Flora species of their own are drawn with the closest Flora tree shape (`TreeArchetypes`), recorded as `ProxyFloraId`; this is a stand-in, not that species.
- **Water.** The calendar's water need uses Hargreaves evapotranspiration, the SCS effective rain and a crop coefficient by water class, all from Terra.Flora; it is a planning figure.
- **Not modelled:** local soil and shade, wind, frost pockets, pests and diseases, cultivars, plant legality (some plants are regulated in some places: check), and flowering that depends on the weather of the year.
- **Rhino layer unverified.** Never run; steps PL-1 to PL-18 are for the owner.
