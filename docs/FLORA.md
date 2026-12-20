# Trees and lawns (module M-FLORA, library `Terra.Flora`)

Three commands: `TerrainTree`, `TerrainLawn`, `TerrainFloraEdit` (manual chapter "Trees and lawns" / "Arbres et pelouses", anchor `#flora`). Everything that decides something is in the Rhino-independent library `src/Terra.Flora` (targets net7.0 and net48, invariant culture, deterministic output); the Rhino code (`src/Terra.Rhino/Terra.RhinoFlora`, `src/Terra.Plugin/Terra.Plugin/{FloraCommon,TerrainTree,TerrainLawn,TerrainFloraEdit}.cs`, `src/Terra.UI/Terra.UI/FloraDialog.cs`) only turns library results into Rhino objects.

## Library map

| Area | Files | What it does |
|---|---|---|
| Species | `Species.cs`, `Terra.Flora.species.psv` | 91 tree species (all inhabited continents) with EN/FR names, growth form, leaf kind, phenology, generator, heights, crown/trunk ratios, colours, flower/fruit windows, Koppen zones. Accent- and language-blind search. |
| Climate | `Climate.cs` | Koppen-Geiger classification (Peel et al. rules) from monthly normals, latitude fallback, species suitability and recommendations. |
| Seasons | `Season.cs` | Hemisphere-aware leaf density, colour, blossom and fruit for a date and latitude (spring 1.2 days per degree later towards the poles). |
| Trees | `LSystem.cs`, `Colonisation.cs`, `Skeleton.cs`, `TreeMesh.cs`, `TreeGenerator.cs` | Parametric L-system (conifers, columnar, umbrella, palms) and space colonisation (broadleaves); pipe-model radii; exact height, species DBH and crown width; four levels of detail with triangle budgets; foliage cards, blossom, fruit, blobs, proxies. |
| Blocks | `Blocks.cs` | Plans shared block definitions (species x variant x height class x season state x detail) and instances with a scale inside the tolerance; placement (random with crown clearance, row, grid, holes). |
| Planting | `Planting.cs` | Turns the person's points/outline plus settings into requests, warnings (climate, height, crowding, limits) and a block plan. |
| Lawns | `Polygon.cs`, `Lawn.cs`, `Grass.cs`, `LawnCare.cs`, `GroundField.cs` | Polygon validation, ear-clip triangulation with hole bridges, conforming longest-edge refinement, draping on a sampled ground, colours (mixture, stripes, season), seed quantities, tufts; FAO-56 radiation, Hargreaves evapotranspiration, SCS effective rain, irrigation systems, greenness, one-third mowing rule. |
| Edit | `Record.cs` | The record stored in each object's user text (`Terra.Flora.Kind`, `Terra.Flora.Data`, format version 1), what an edit changes (`EditEffect`), applying only the changed settings. |
| Settings | `Settings.cs`, `Terra.Flora.SettingsCatalog.json` | 33 options with ranges, JSON persistence and a searchable EN/FR catalogue (own catalogue: the main SettingsCatalog is tied to the terrain `Job` options). |
| Dialog model | `FormModel.cs`, `Units.cs` | Rows, controls and choices of the dialog without a UI toolkit; unit table; latitude/zone resolution; window sizes. |
| Messages | `FloraMessages.cs` | Codes 1380-1409 (see `docs/MESSAGE_CODES.md`). |
| Leaf maps | `LeafTexture.cs` | Leaf-shaped RGBA PNG masks for the transparency maps. |

## Decisions and honest limits

- **Not specific to a place.** The tables carry climate zones, not countries. The place comes from the terrain (its coordinate system), the document's earth anchor point, or a latitude the person types (the dialog asks when it is unknown; there is no default country or latitude). Seasons flip in the southern hemisphere.
- **The season model, in the tropics.** South of the equator the seasons are those of the southern hemisphere. A tree that is bare in a cold winter does not get that winter near the equator: within 10 degrees of it the temperate leaf-off calendar is not used (the tree is in leaf all year, an assumption that is recorded in `LeafState.Basis` and reported as message I1406), between 10 and 20 degrees the two calendars are blended so that nothing jumps with the latitude or at the equator, and beyond 20 degrees the temperate calendar is used as it was. A dry season exists only when monthly rainfall is given for the site (`BlockSettings.Climate`, `Seasons.StateOn(..., climate)`): months below 20 mm are fully dry, 60 mm and above not dry, and a deciduous tree loses up to 90 percent of its leaves (a semi-evergreen one 45 percent) in step with that (I1407). A species with its own dry season (teak) keeps it up to 3 degrees from the equator, where the rainfall decides. No latitude is assumed anywhere: the generators refuse an unknown latitude with E1405 (E1340 in the plants module).
- **Trees are plausible models, not scans.** Heights, crown ratios and trunk ratios are species typical values authored for this plug-in (`docs/PROVENANCE.md`); a given real tree is not reproduced.
- **Climate figures for lawns** are presets per Koppen zone (checked to classify back to their own zone in both hemispheres), used when no site data is supplied. Measured normals can be passed to `LawnCare.Plan` (the Env module's site data is the intended source); the dialog uses the presets.
- **Shared blocks**: instances may differ from their block's height by at most the tolerance (default 5 percent, so scales stay inside 0.95 to 1.05 of the nominal height; the requested height is stored in the object's record). Leaf colours rely on mesh vertex colours; the verification steps FL-8 ask the owner to confirm how Rhino draws them.
- **Leaf transparency** uses `Material.SetTransparencyTexture` with a generated RGBA PNG in `%TEMP%\TerrainFlora`; the polarity (alpha or luminance) can only be settled in Rhino (step FL-8).
- **Not done**: trees derived from LiDAR vegetation classes (the plan excludes automatic tree modelling), shrubs and flower beds, root and shade analysis, irrigation zones layout. A multi-species mix in one `TerrainTree` run is not offered (plant one species at a time).
- **Threading**: tree meshes, terrain height sampling and lawn meshing run on a worker thread through `WorkRunner` (Esc cancels); only standalone mesh copies are used there; all document changes happen on the UI thread inside one undo record.

## Test summary

`tests/Terra.Tests.Unit/Flora/` (namespace `Terra.Tests.Flora`): about 1,520 test cases (91 species x several properties, 4 LODs, seasons x latitudes, polygons, lawns, care model, planning, edits, settings, catalogue search, messages EN/FR, guards). `docs/traceability_expansion.json` rows `FFLORA-01` to `FFLORA-37` name the tests; `TraceabilityGateTests` checks that every named test exists.
