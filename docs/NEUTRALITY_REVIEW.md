# Neutrality review of `src` (QC-6 follow-up)

Terrain Builder is for every place on Earth. This document is the reading of every line of `src` that names a country, a city, a national agency or a national coordinate system, made one by one (QC-6 had searched the text but had not read the hits). It says what kinds of occurrence there are, which files keep one and why, and which occurrences applied to any place and were fixed. The guards of `tests/Terra.Tests.Unit/Global` keep it true: `PlaceAllowLists` (one line of reason per file, the words each file may name, and for the resource files the number of lines) and `NeutralityReviewTests` (this document names every file of the lists, and every fixed instance names a test that fails without the fix).

## What was read

The words searched are the ones of the guard (`Detectors.PlaceWords`: Lambert, RGF93, EPSG:2154, IGN, Etalab, NGF, France, Paris, Lyon ..., Boston, Utrecht, Zurich, Kyoto, Nairobi, Valparaiso, Austin, Bern ...). **240 lines of C#** in 77 files were read one by one, each in its context (the list was made with the guard's own word list, so the guard and the reading cover the same lines); the Rhino layer (`Terra.Plugin`, `Terra.UI`, `Terra.Rhino`, `Terra.Gh`) was read the same way and keeps no place name except the rotating examples. **374 lines of resource files** were checked as follows: the English string table, the settings catalog, the English manual chapters and the release notes were read line by line; their French twins were compared with them (the guard keeps the counts equal in step, file by file); the provider registry, the place list and the country list are data records of the whole Earth and were read for the fields that could be a default (credit, licence, height system, coverage), not record by record. Words that are not places (the language "French", the species "Platanus x hispanica, London plane", the physics "Lambert diffuse") were read and classed too.

## The rule used to judge a line

1. A place may appear as a **labelled example** (the example places rotate over countries), as a **record of a provider or a registry** that says which place it serves, as a **recogniser** that fires only when the data say they are from there, or as a **French-only feature that is labelled French**.
2. A place may never appear as a **default** (a coordinate system, a height system, a credit, a licence, a unit, a time zone, a language of data), as the **only choice offered as if general**, or as the **wording of a message that is shown for any place**. Such a line applies to any place and is fixed (next sections).

## Classes of occurrence

### Class `example`

a labelled example or test matrix: the rotating example places (Utrecht, Valparaiso, Nairobi, Kyoto, Bern, Austin ...), never a default.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.AnyPlace/AnyPlaceMessages.cs` | Netherlands, Utrecht | the example place of the "could not be understood" message (Utrecht), one of the rotating example places |
| `src/Terra.AnyPlace/PlaceMatrix.cs` | Austin, Bern, France, Germany, Italy, Kyoto, Nairobi, Netherlands, Paris, Spain, Switzerland, Utrecht | the labelled test matrix of places: one row per city on every continent, never a default |
| `src/Terra.AnyPlace/PlaceParser.cs` | Netherlands, Utrecht | documentation and error examples of the accepted spellings of a place (Utrecht, Netherlands) |
| `src/Terra.City/Terra.City/SampleKit.cs` | Austin, EPSG:2154, France, IGN, Lambert | the labelled sample data of terra sample: invented files named by their test place, and one REAL COPC file of France that states no system, so the job beside it names Lambert-93 (EPSG:2154); written to a folder only when the person asks |
| `src/Terra.City/Terra.City/CityFixtures.cs` | Austin, Berlin, Bern, EPSG:2056, EPSG:2154, EPSG:27700, France, Germany, Kyoto, Lyon, Nairobi, Netherlands, Paris, Switzerland, Tokyo, Utrecht, Valparaiso, Zurich | the labelled city fixtures of the city module tests (one place per continent, each with its own coordinate system) |
| `src/Terra.Cli/EnvCli.cs` | Valparaiso | the usage example of terra env (--place "Valparaiso, Chile"), one of the rotating examples |
| `src/Terra.Core/Terra.Core/EnvOptions.cs` | Kyoto, Nairobi, Valparaiso | documentation examples of the place and time-zone settings (Kyoto, Valparaiso, Africa/Nairobi) |
| `src/Terra.Core/Terra.Core/FirstRun.cs` | Kyoto, Netherlands, Utrecht | the first-run hint that shows how to type a place (Utrecht, Kyoto): an example, not a default |
| `src/Terra.Core/Terra.Core/SunOptions.cs` | Zurich | the documentation example of an IANA time-zone name (Europe/Zurich) |
| `src/Terra.Env/Terra.Env/EnvProviders.cs` | Kyoto | the example request of the place-search provider record (q=Kyoto) |
| `src/Terra.Intent/Examples.cs` | Austin, Bern, Kyoto, Nairobi, Utrecht, Valparaiso | the example phrases of the natural-language layer, rotating over countries (Valparaiso, Nairobi, Bern, Kyoto, Austin, Utrecht) |
| `src/Terra.Intent/OpsSunPlace.cs` | Austin, Bern, Kyoto, Nairobi, Valparaiso | the example phrases and question hints of the sun and place commands, rotating over countries |
| `src/Terra.Sun/Terra.Sun/SunMessages.cs` | Zurich | the example of an IANA time-zone name in the message that asks for one (Europe/Zurich) |
| `src/Terra.Sun/Terra.Sun/SunReport.cs` | Zurich | a documentation comment that shows the shape of the sun line with an IANA zone (Europe/Zurich) |
| `src/Terra.Sun/Terra.Sun/ZoneInfo.cs` | Zurich | a documentation comment that names an IANA zone (Europe/Zurich) |
| `src/Terra.AnyPlace/Data/gazetteer.txt` | 22 line(s) | the built-in place list (about 360 cities of every continent, with their countries); data, not a default |
| `src/Terra.Figures/Terra.Figures.Manual.en.md` | 3 line(s) | the figures chapter: the rotating example places (Valparaiso, Nairobi, Kyoto, Bern, Austin, Utrecht) |
| `src/Terra.Figures/Terra.Figures.Manual.fr.md` | 3 line(s) | the French figures chapter: the same lines |
| `src/Terra.Flora/Terra.Flora.species.psv` | 1 line(s) | a species record whose common name contains a place word (London plane): a plant name, not a place |
| `src/Terra.Intent/Terra.Intent.Manual.en.md` | 2 line(s) | the natural-language chapter: the rotating example phrases (one place per country) |
| `src/Terra.Intent/Terra.Intent.Manual.fr.md` | 2 line(s) | the French natural-language chapter: the same lines |
| `src/Terra.Plants/Terra.Plants.species.psv` | 9 line(s) | species records whose common names contain a place word (French rose, Cyprès de Lambert): plant names, not places |
| `src/Terra.Render/Terra.Render.Manual.en.md` | 4 line(s) | the rendering chapter: the rotating example places for the sun and the light |
| `src/Terra.Render/Terra.Render.Manual.fr.md` | 4 line(s) | the French rendering chapter: the same lines |

### Class `provider`

a provider registry record, client, message or button of a data service that covers one country and says so.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.AnyPlace/IndexSelectors.cs` | IGN | the WFS tile-index selector of the IGN LiDAR HD provider |
| `src/Terra.AnyPlace/Provider.cs` | IGN | a documentation comment that lists IGN among the web coverage services |
| `src/Terra.City/Terra.City/CityCloud.cs` | IGN | documentation of the LiDAR HD classification codes 64-67 that the IGN adds |
| `src/Terra.Cli/PointsCli.cs` | Etalab, IGN | terra download is the IGN (France) tile download verb: its credit line is the IGN one |
| `src/Terra.Core/Terra.Core/NetworkGate.cs` | IGN | the host and the address check of the IGN clients, documented as such |
| `src/Terra.IO/Terra.IO.Download/DownloadMessages.cs` | Etalab, IGN | the messages of the IGN tile download assistant (France only) |
| `src/Terra.IO/Terra.IO.Download/IgnImageryClient.cs` | EPSG:2154, IGN | the IGN orthophotograph client (France only; the service answers in Lambert-93 only) |
| `src/Terra.IO/Terra.IO.Download/IgnImageryOptions.cs` | EPSG:2154, Etalab, IGN | the options and defaults of the IGN orthophotograph client |
| `src/Terra.IO/Terra.IO.Download/IgnServiceOptions.cs` | IGN | the options of the IGN tile download client |
| `src/Terra.IO/Terra.IO.Download/ImageryMessages.cs` | EPSG:2154, Etalab, France, IGN, Lambert | the messages of the IGN orthophotograph client (France only) |
| `src/Terra.Pipeline/Terra.Pipeline/DataStartModel.cs` | France, IGN | the IGN download button is offered only when the area is inside metropolitan France |
| `src/Terra.Pipeline/Terra.Pipeline/IgnAccess.cs` | EPSG:2154, France, IGN, Lambert | what the IGN services need from a job: the area in Lambert-93 and inside metropolitan France, with errors E1124 and E1125 |
| `src/Terra.Pipeline/Terra.Pipeline/ImageryStage.cs` | EPSG:2154, IGN, Lambert, RGF93 | the IGN imagery stage (France only; it refuses a job whose coordinate system is not named) |
| `src/Terra.UI/Terra.UI/FindDataBlock.cs` | France, IGN | the IGN France download button of the data block, shown only inside France |
| `src/Terra.AnyPlace/Data/providers.json` | 118 line(s) | the provider registry: one record per data service of a country, state or territory (the IGN records and the Massachusetts and New York state portals are among the lines counted), each with its own credit, licence and coverage; state and place names here are data, never defaults |
| `src/Terra.Core/Terra.SettingsCatalog.json` | 22 line(s) | the settings catalog: the IGN imagery settings (labelled France only) and the rotating examples of the tips |
| `src/Terra.Core/Terra.Strings.Strings.en.json` | 56 line(s) | the English string table: IGN (France) download and imagery texts, the labelled French tutorial example, and the rotating examples |
| `src/Terra.Core/Terra.Strings.Strings.fr.json` | 57 line(s) | the French string table: the same lines as the English one, in French |

### Class `recogniser`

wording or behaviour that applies only when the data name themselves (an IGN tile name, an IGN sidecar, an IGN credit); never for other data.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.Audit/Terra.Audit/AuditOptions.cs` | IGN | the expected pulse density: IGN LiDAR HD tiles use the 10 per m2 the IGN publishes only when they are recognised as IGN and none is stated |
| `src/Terra.Audit/Terra.Audit/Auditor.cs` | IGN | IGN origin is recognised from tile names or sidecars (A-16) and the credit written only then, never by default |
| `src/Terra.Audit/Terra.Audit/DataFileFacts.cs` | IGN | the origin "IGN" is set only when the tile name parses as an IGN name or the sidecar says so |
| `src/Terra.Audit/Terra.Audit/FileStatusAudit.cs` | Lambert | the audit note "the name says Lambert-93 but the file says X" applies only to IGN-named tiles |
| `src/Terra.Core/Terra.Core/Credit.cs` | Etalab, France, IGN | the IGN credit and licence are attached only to data recognised as IGN; every other provider writes its own credit into the data |
| `src/Terra.Core/Terra.Core/DuplicateMessages.cs` | IGN | W395 names the IGN tile grid: raised only for two files that parse to the same IGN tile name |
| `src/Terra.IO/Terra.IO/IgnNameParser.cs` | IGN, NGF | the parser of IGN LiDAR HD tile names: it recognises IGN data and never invents it |
| `src/Terra.Pipeline/Terra.Pipeline/ContractReports.cs` | IGN | the verification report names the IGN file-name scheme only when tiles actually carry such a name (QC-6 m-3) |
| `src/Terra.Verify/Terra.Verify/ContractReportWriter.cs` | IGN | the IGN accuracy limits are written into a report only when the credit names IGN (SourceAccuracy.IsIgn) |
| `src/Terra.Verify/Terra.Verify/SourceAccuracy.cs` | France, IGN | a provider's published accuracy is quoted only for that provider's data (IGN here); any other data get the neutral statement |

### Class `registry`

the coordinate-system, datum and height-model registry and the readers of files that state them: national systems are supported among all the others.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.Cli/CrsCli.cs` | IGN, RGF93 | the help of terra crs lists the aliases it understands (L93, CC48, UTM32N ...) among all the others |
| `src/Terra.Core/Terra.Core/DataSummary.cs` | Lambert | the plain-language label of the coordinate system EPSG:2154 (Lambert-93) among the others |
| `src/Terra.Geodesy/Terra.Geodesy/Crs.cs` | EPSG:2154 | the constant of the Lambert-93 code among the supported systems |
| `src/Terra.Geodesy/Terra.Geodesy/CrsParser.cs` | EPSG:2154, NGF, RGF93 | the aliases of the parser (L93, RGF93, NGF-IGN69 ...) among all the other names it understands |
| `src/Terra.Geodesy/Terra.Geodesy/CrsRegistry.cs` | RGF93 | the registry entry of RGF93 among the supported datums |
| `src/Terra.Geodesy/Terra.Geodesy/CrsTransformer.cs` | IGN, RGF93 | the note of the NTF to RGF93 grid shift, written only when that transformation is used |
| `src/Terra.Geodesy/Terra.Geodesy/Ellipsoid.cs` | IGN | the Clarke 1880 (IGN) ellipsoid among the supported ellipsoids |
| `src/Terra.Geodesy/Terra.Geodesy/GeocentricGridShift.cs` | France | the error message of the French NTF grid names its own area |
| `src/Terra.Geodesy/Terra.Geodesy/GeodeticDatum.cs` | IGN, Paris, RGF93 | the NTF and RGF93 datums among the supported datums |
| `src/Terra.Geodesy/Terra.Geodesy/HeightGrid.cs` | IGN | the reader of the IGN text format of height grids, and the names of the two grids that come with Terra |
| `src/Terra.Geodesy/Terra.Geodesy/LocationFix.cs` | France, Lambert | the Lambert-93 coordinates of a position, filled only for a point in metropolitan France and NaN elsewhere |
| `src/Terra.Geodesy/Terra.Geodesy/LocationParser.cs` | EPSG:2154, France, Lambert | the position text "Lambert-93 x y" is one of the notations understood; the Lambert-93 extra is filled only inside metropolitan France |
| `src/Terra.Geodesy/Terra.Geodesy/ModelCrs.cs` | EPSG:2154, France, Lambert, RGF93 | the Lambert-93 helpers and the note about RGF93 among the supported systems; no default: a missing system is E201 |
| `src/Terra.Geodesy/Terra.Geodesy/ProjString.cs` | IGN | the Clarke 1880 (IGN) ellipsoid of the PROJ reader |
| `src/Terra.IO/Terra.IO.Photos/GeoRefSources.cs` | EPSG:2154 | the names under which a georeferencing file may say Lambert-93, among the other names it knows |
| `src/Terra.IO/Terra.IO.Photos/PhotoCrs.cs` | EPSG:2154, Lambert, RGF93 | the photo coordinate systems: Lambert-93 is one of those the photo reader knows, with RGF93 treated as WGS 84 |
| `src/Terra.IO/Terra.IO/AoiCrsResolver.cs` | France, RGF93 | the boundary reader treats RGF93 as WGS 84 and reads Lambert-93 only when the model is Lambert-93 |
| `src/Terra.IO/Terra.IO/CrsText.cs` | EPSG:2154, Lambert | the reader of the coordinate-system text of a file recognises Lambert-93 among the systems it knows |
| `src/Terra.IO/Terra.IO/FootprintReader.cs` | EPSG:2154, Lambert, RGF93 | the footprint reader recognises the Lambert-93 name only when the name says Lambert-93, and only for a Lambert-93 model |
| `src/Terra.IO/Terra.IO/HfaSource.cs` | EPSG:2154, Lambert | the Erdas reader recognises the parameters of Lambert-93 among the projections it decodes |
| `src/Terra.IO/Terra.IO/Lambert93Crs.cs` | EPSG:2154, Lambert, RGF93 | the Lambert-93 boundary system, used only when the model is Lambert-93 |
| `src/Terra.IO/Terra.IO/UtmDatum.cs` | RGF93 | the datums the UTM reader knows (RGF93 among them) and the message that names them |
| `src/Terra.Pipeline/Terra.Pipeline/PipelineRunner.cs` | EPSG:2154, RGF93 | the log line that says WGS 84, ETRS89 and RGF93 are treated as one datum for photos |
| `src/Terra.AnyPlace/Data/countries.txt` | 7 line(s) | the country list of the place finder (all countries; the lines that match are the countries named in the guard word list) |

### Class `labelled`

a French-only feature or note that is clearly labelled as French (IGN69 notes, the RAF20 grids, the real tutorial example).

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.Cli/GeoCli.cs` | Lambert | terra lookup adds Lambert-93 only for a point inside metropolitan France |
| `src/Terra.Core/Terra.Core/DatumNotes.cs` | EPSG:2154, France, IGN, Lambert, NGF, Paris, RGF93 | the long notes about IGN69/IGN78, RAF20 and Lambert-93 are written only for French heights or a French grid (IsFrenchDatum); every other place gets the generic notes |
| `src/Terra.Core/Terra.Core/TutorialCatalog.cs` | EPSG:2154, Lambert, RGF93 | the tutorial entry for the REAL example (a villa in France): listed after the two synthetic ones, labelled real data, never the default |
| `src/Terra.Geodesy/Terra.Geodesy/HeightHandling.cs` | France | the E342 texts name the national grids that come with Terra (RAF20, RAC23, IGN69, IGN78) beside the world geoid EGM96, and say which place each serves: that is what is true about them |
| `src/Terra.Cli/CliHelp.cs` | Valparaiso | the usage lines: the examples rotate over places (Valparaiso) |
| `src/Terra.Flora/Terra.Flora/KoppenMap.cs` | Valparaiso | a comment names a labelled test place of the map (Valparaiso is Csb; the old latitude guess said Cfa) |
| `src/Terra.AnyPlace/DownloadRouting.cs` | IGN | the providers that the IGN-specific downloader serves are recognised by their id (fr-ign-*); every other provider of the registry goes through the neutral tile finder |
| `src/Terra.Cli/PlaceDownload.cs` | IGN | terra download and terra imagery send a request to the IGN downloader only when the registry chose an IGN provider for the place |
| `src/Terra.Geodesy/Terra.Geodesy/HeightMethods.cs` | France, IGN, NGF | the list of height methods of a place names the two national grids that come with Terra (RAF20, RAC23) and their height systems; each is listed only for a place inside its country's outline |
| `src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegionData.cs` | France | the outlines (Natural Earth, public domain) of the two places where a national grid that comes with Terra is chosen by the place; generated by tools/geoid/gen_local_regions.py |
| `src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegions.cs` | France | the choice by place between the national grids that come with Terra and the world geoid; a comment names the country of the grid, which is chosen only inside its outline |
| `src/Terra.Core/Terra.Manual.Manual.en.md` | 33 line(s) | the manual: the IGN download assistant and imagery sections (France only, optional), the French altitude example and the labelled villa tutorial |
| `src/Terra.Core/Terra.Manual.Manual.fr.md` | 30 line(s) | the French manual: the same sections as the English one |
| `src/Terra.Core/Terra.RELEASE_NOTES.fr.md` | 4 line(s) | the French release notes: the same lines |
| `src/Terra.Core/Terra.RELEASE_NOTES.md` | 5 line(s) | the release notes name the neutrality work itself (no country default any more), the optional IGN services and the border places of the national height model (fix round T) |

### Class `synthetic`

generated test data, benchmarks and self-tests: the coordinate system of a generated tile is arbitrary.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.Cli/Cli.cs` | IGN | the dev verbs (bench, scale, golden, selftest) build synthetic tiles in a UTM zone; the golden tiles are NAMED like IGN tiles to exercise the IGN name reader, and the text says "Synthetic: not IGN data" |
| `src/Terra.Pipeline/Terra.Pipeline/ExportService.cs` | EPSG:2154 | a documentation comment about a synthetic grid of the export read-back self-check |
| `src/Terra.Pipeline/Terra.Pipeline/FuzzTargets.cs` | EPSG:2154 | the fuzzing targets feed readers with generated files that need some coordinate system |
| `src/Terra.Pipeline/Terra.Pipeline/MachineSpeed.cs` | EPSG:2154 | the machine-speed benchmark builds a synthetic grid with an arbitrary coordinate system |
| `src/Terra.Pipeline/Terra.Pipeline/ScalingBench.cs` | EPSG:2154 | the scaling benchmark builds synthetic tiles with an arbitrary coordinate system |
| `src/Terra.Plugin/Terra.Plugin/SelfTest.cs` | IGN, Paris | the self-test builds synthetic grids in a UTM zone and checks the French RAF20 conversion (R-01) and the world geoid (R-01b) against PROJ values, labelled as such |
| `src/Terra.Verify/Terra.Verify/KnownSurface.cs` | EPSG:2154 | the analytic surfaces of the known-answer checks are written on a synthetic grid with an arbitrary coordinate system |

### Class `technique`

the name of an established technique or projection (Lambert diffuse reflectance, Lambert conformal conic), not a place.

| File | Words | Why it stays |
|---|---|---|
| `src/Terra.Geodesy/Terra.Geodesy/LambertAzimuthalEqualArea.cs` | Lambert | the Lambert azimuthal equal-area projection: the name of a map projection, not a place |
| `src/Terra.Geodesy/Terra.Geodesy/WktCrs.cs` | Lambert | the Lambert conformal conic projection method in the list of implemented projections: a projection name |
| `src/Terra.Render/Terra.Render/Bsdf.cs` | Lambert | Lambert diffuse reflectance: the physics of light |

## Found and fixed

Each row is an occurrence that applied to any place. The test fails on the code before the fix and passes after it (the commits are in the report of fix agent K, and in `docs/traceability_expansion.json` under FFIXK).

| # | What applied to any place | How it is fixed | Test |
|---|---|---|---|
| 1 | The engraved base label printed `L93` for every coordinate system (QC-6 M-1) | The label prints the short code of the job's coordinate system (`EPSG:32735`), its short name, or `custom CRS`; degrees for a geographic system; nothing if none is named | `Terra.Tests.FixK.BaseLabelCrsTests.TheEngravedCoordinateTextNamesTheCoordinateSystemOfTheJob` |
| 2 | The height conversions offered by `Height.Mode` were presented as general and, for data elsewhere, ended in E130 (QC-6 M-2); then still only France converted out of the box (G-03) | the world geoid EGM96 comes with Terra and the place chooses the model (a national grid only inside its country's outline); labels, tips and the Rhino command say so and name no country | `Terra.Tests.FixK.HeightModeNeutralTests.AConversionOnDataElsewhereWorksWithTheWorldGeoidAndNamesNoFrenchGrid` |
| 3 | The labels of `Height.Mode` read `Ign69 as supplied` ... in the wizard, the settings and the Rhino command | Localised honest labels from the string table (EN and FR) in all three places | `Terra.Tests.FixK.HeightModeNeutralTests.TheChoicesAreLabelledHonestlyInBothLanguages` |
| 4 | The tips of `Height.Mode` and `Height.Grid` said `IGN69, as LiDAR HD does` and named only the French grids | Tips say what the conversion is, that the grid that comes with Terra covers France only, and that a grid file of the place can be given | `Terra.Tests.FixK.HeightModeNeutralTests.TheSettingTipsDoNotPresentTheFrenchSystemAsTheGeneralOne` |
| 5 | `terra height` without `--model` or `--grid` assumed IGN69 and RAF20 for any point (QC-6 m-3) | The grid that comes with Terra and covers the point is used; for any other point the command says no shipped grid covers it and how to give one | `Terra.Tests.FixK.HeightModeNeutralTests.TheHeightCommandWorksAtAnyPlaceAndChoosesTheNationalGridOnlyInsideItsCountry` |
| 6 | `terra origin --aoi` said `(Lambert-93 metres)` and exited 1 (QC-6 m-3) | The message names the unit of the job's own system and the exit code is 2, localised | `Terra.Tests.FixK.NeutralWordingTests.TerraOriginNamesTheUnitOfTheJobAndNotLambert93` |
| 7 | W330 said `that IGN specifies` whoever set the expected density (QC-6 m-3) | `expected for these data` (EN and FR) | `Terra.Tests.FixK.NeutralWordingTests.TheLowDensityWarningNamesNoAgencyWhoeverSetTheExpectedDensity` |
| 8 | Every verification report had the row `tiles with a parsed IGN file name: 0` (QC-6 m-3) | The row exists only when tiles do carry an IGN name | `Terra.Tests.FixK.NeutralWordingTests.AVerificationReportOfDataOfAnotherPlaceNamesNoIgn` |
| 9 | `terra ingest` said `0 follow the usual IGN layout` for any data (QC-6 m-3) | The layout line says what it counts (one data file and one sidecar per folder) without naming an agency | `Terra.Tests.FixK.NeutralWordingTests.TerraIngestDoesNotCallTheLayoutOfADeliveryIgn` |
| 10 | `terra aoi import` and `terra aoi area add --file` converted a boundary into Lambert-93 when no model system was named | The model system comes from `--model-crs` or the job (Place.Crs or the CRS of a source); with none the command stops with E201 and says how to name it | `Terra.Tests.FixK.NeutralityFixesTests.ABoundaryImportNeverTakesLambert93AsTheModelSystemByDefault` |
| 11 | The boundary import errors (E171) named Lambert-93 and EPSG:2154 as the general expectation | They name the model system and EPSG codes in general | `Terra.Tests.FixK.NeutralityFixesTests.TheBoundaryImportErrorsDoNotNameLambert93AsTheGeneralExpectation` |
| 12 | The footprint reader took any coordinate-system name that contains `Lambert` (Lambert II, a provincial Lambert ...) for Lambert-93 | Only a name that says Lambert-93 (or the code 2154) is Lambert-93; any other goes through the coordinate-system library | `Terra.Tests.FixK.NeutralityFixesTests.AFootprintFileNamedWithAnotherLambertIsNotTakenForLambert93` |
| 13 | A height conversion with a grid the person gave was described, targeted, noted and drawn as IGN69 (description, target system, long French notes, the drawing sheet, the datum of the export) | The description, the target system, the notes and the sheet name the stated system and the grid the person gave; the French notes remain for the grids that come with Terra | `Terra.Tests.FixK.NeutralityFixesTests.AGridThePersonRegisteredConvertsThePlaceItCoversAndNothingIsCalledIgn69` |
| 14 | The same with a grid file (Height.Grid) on data that state no height system | The file is used as given; its name is in the description | `Terra.Tests.FixK.NeutralityFixesTests.AGridFileThePersonGivesIsUsedWithoutAssumingIgn69` |
| 15 | A grid that does not cover the whole area silently turned nodes into nodata | The conversion stops with E342 before the build | `Terra.Tests.FixK.NeutralityFixesTests.TheConversionStopsWithE342WhenTheGridDoesNotCoverTheWholeArea` |
| 16 | E341 (a coordinate system that cannot be used) gave a French example code in its hint and its French text never applied | The hint's example is EPSG:32631 in both languages and the French text applies | `Terra.Tests.FixK.NeutralityFixesTests.TheHintOfTheCoordinateSystemErrorCarriesItsFrenchTextAndANeutralExample` |
| 17 | The tip of `Height.Bicubic` compared with `the IGN recommendation`; the audit explanation of A-03 gave only IGN69 as the example | General wording; the A-03 example lists EGM2008, NAVD88 and IGN69 | `Terra.Tests.FixK.NeutralityFixesTests.TheTipsOfTheHeightSettingsNameNoAgencyWhereTheyAreGeneral` |
| 18 | Two runtime messages sent the reader to `docs/FEATURE_STATUS.md`, a document that does not ship (QC-6 m-6) | They point to the manual | `Terra.Tests.FixK.NeutralityFixesTests.NoMessageSendsTheReaderToADocumentThatDoesNotShip` |

## Read and left (judgement calls)

- **`OriginMode.Lambert93Raw`, `OriginChoice.Lambert93()`, `IAoiCrs.TryToLambert93`, `PhotoCrs.Lambert93Crs`**: internal identifiers of 1.0.0 that job files and the differential suite name; the text a person sees is neutral ("Raw map coordinates (precision warning)", "the model coordinate system"). Renaming them would break saved jobs. Kept, listed in the allow-list reason of their file.
- **`terra datumnotes` without arguments** prints the general notes, which name no country; with `--lon X --lat Y` it names the model the place chooses; the long French notes appear only for French heights or a French grid (fix O, G-03).
- **Credits and licences**: `Credit.cs` attaches the IGN credit and its licence only to data recognised as IGN (tile name or sidecar); nothing is written for other data (`Credit.LicenceOf` returns the empty text).
- **`SourceAccuracy`**: the IGN accuracy limits (50 cm, 10 cm) are quoted only when the credit names IGN; any other data get the neutral statement.
- **The expected pulse density of 10 per m2** applies only to point clouds whose names parse as IGN tile names and only when none is stated.
- **`AoiCrsResolver.Guess`** reads a box of numbers as Lambert-93 only when the model system is Lambert-93; for any other model it assumes the model system or degrees.
- **The tutorial**: the real example (a villa in France, IGN LiDAR HD, Lambert-93) is the third entry after two synthetic ones, is labelled real and French, and is never the default.
- **The sun and zone examples** (`Europe/Zurich`, `Africa/Nairobi`) are documentation of the IANA zone format.
- **Synthetic grids with EPSG:2154 / EPSG:5720** in the benchmarks and self-tests are generated data whose coordinate system is arbitrary; the text of those verbs says so.
- **The IGN verbs** (`terra download`, `terra imagery`) and their messages E601-E629 are the French data assistant of 1.0.0; their summary says `(France)` and the data-start model offers the button only inside metropolitan France (E1124, E1125).

## Fix round U (QC-7 M-1): a French example in a generic error

QC-7 found that the error for tiles in different height systems (E202) named "IGN69 and IGN78C" and told every user not to mix "mainland and Corsican tiles": the whole-word search of the guard (`\bIGN\b`) did not see "IGN69", so the line had stayed through the review above. It was fixed (E202 now names the systems that were found, by code and name) and the search was repeated for the words the guard misses: IGN69, IGN78, Corsica, Corse, RAF20, RAC23. The only other generic text found was the reason `VerticalDatum.TryConvert` gave ("only ellipsoidal <-> IGN69 / IGN78 is provided"), which was rewritten. Two guards now keep it so (`Terra.Tests.FixU.FixUNeutralityTests`): no generic message of the catalogue may name an agency, a country or a national system (the ten codes of the IGN services and credits are listed with their reason), and the five French height words may stand only in the files listed there, each with its reason (the notes of the French systems, the registry of the grids that come with Terra, the recogniser of IGN tile names, the audit lines that apply to such tiles, the labelled synthetic tiles).

## Not in this list

Places inside test code (`tests/`) are the labelled test matrices; the guard `NoPlace_*` reads only `src`. The data files of the places themselves (`gazetteer.txt`, `countries.txt`, `providers.json`) are records of the whole Earth, not defaults, and are in the resource table above.
