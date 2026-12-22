using System.Collections.Generic;
using System.Linq;

namespace Terra.Tests.Global;

/// <summary>
/// The files of src/ that may name a place, a country or a national system, what each may name, the class of record it is and ONE LINE saying why it stays (QC-6 neutrality review, docs/NEUTRALITY_REVIEW.md).
/// A file is here because it is one of the classes below; nothing else in src/ may name a place: the guard <c>NoPlace_NoCountryOrCityIsHardCodedOutsideTheLabelledRecords</c> fails on any other file, on a word that is not
/// listed for its file, and (NoPlace_EveryAllowListEntryIsStillNeededAndNamesAnExistingFile) on an entry that is no longer needed. The resource files (string tables, settings catalog, manuals, provider and place data) are
/// guarded the same way by <see cref="Resources"/>, which also fixes how many lines of each may name a place, so a new mention has to be read and recorded.
/// </summary>
internal static class PlaceAllowLists
{
	/// <summary>The classes of record and what they mean (also the headings of docs/NEUTRALITY_REVIEW.md).</summary>
	public static readonly Dictionary<string, string> Classes = new Dictionary<string, string>
	{
		["example"] = "a labelled example or test matrix: the rotating example places (Utrecht, Valparaiso, Nairobi, Kyoto, Bern, Austin ...), never a default",
		["provider"] = "a provider registry record, client, message or button of a data service that covers one country and says so",
		["recogniser"] = "wording or behaviour that applies only when the data name themselves (an IGN tile name, an IGN sidecar, an IGN credit); never for other data",
		["registry"] = "the coordinate-system, datum and height-model registry and the readers of files that state them: national systems are supported among all the others",
		["labelled"] = "a French-only feature or note that is clearly labelled as French (IGN69 notes, the RAF20 grids, the real tutorial example)",
		["synthetic"] = "generated test data, benchmarks and self-tests: the coordinate system of a generated tile is arbitrary",
		["technique"] = "the name of an established technique or projection (Lambert diffuse reflectance, Lambert conformal conic), not a place",
	};

	/// <summary>One allowed file: the words it may name, the class and the reason.</summary>
	public sealed record Entry(string File, string[] Words, string Class, string Reason);

	public static readonly List<Entry> Entries = new List<Entry>
	{
		new Entry("src/Terra.AnyPlace/AnyPlaceMessages.cs", new[] { "Netherlands", "Utrecht" }, "example", "the example place of the \"could not be understood\" message (Utrecht), one of the rotating example places"),
		new Entry("src/Terra.AnyPlace/PlaceMatrix.cs", new[] { "Austin", "Bern", "France", "Germany", "Italy", "Kyoto", "Nairobi", "Netherlands", "Paris", "Spain", "Switzerland", "Utrecht" }, "example", "the labelled test matrix of places: one row per city on every continent, never a default"),
		new Entry("src/Terra.AnyPlace/PlaceParser.cs", new[] { "Netherlands", "Utrecht" }, "example", "documentation and error examples of the accepted spellings of a place (Utrecht, Netherlands)"),
		new Entry("src/Terra.City/Terra.City/SampleKit.cs", new[] { "Austin", "EPSG:2154", "France", "IGN", "Lambert" }, "labelled", "the labelled sample data of terra sample: invented files named by their test place, and one REAL COPC file of France that states no system, so the job beside it names Lambert-93 (EPSG:2154); written to a folder only when the person asks"),
		new Entry("src/Terra.City/Terra.City/CityFixtures.cs", new[] { "Austin", "Berlin", "Bern", "EPSG:2056", "EPSG:2154", "EPSG:27700", "France", "Germany", "Kyoto", "Lyon", "Nairobi", "Netherlands", "Paris", "Switzerland", "Tokyo", "Utrecht", "Valparaiso", "Zurich" }, "example", "the labelled city fixtures of the city module tests (one place per continent, each with its own coordinate system)"),
		new Entry("src/Terra.Cli/EnvCli.cs", new[] { "Valparaiso" }, "example", "the usage example of terra env (--place \"Valparaiso, Chile\"), one of the rotating examples"),
		new Entry("src/Terra.Core/Terra.Core/EnvOptions.cs", new[] { "Kyoto", "Nairobi", "Valparaiso" }, "example", "documentation examples of the place and time-zone settings (Kyoto, Valparaiso, Africa/Nairobi)"),
		new Entry("src/Terra.Core/Terra.Core/FirstRun.cs", new[] { "Kyoto", "Netherlands", "Utrecht" }, "example", "the first-run hint that shows how to type a place (Utrecht, Kyoto): an example, not a default"),
		new Entry("src/Terra.Core/Terra.Core/SunOptions.cs", new[] { "Zurich" }, "example", "the documentation example of an IANA time-zone name (Europe/Zurich)"),
		new Entry("src/Terra.Env/Terra.Env/EnvProviders.cs", new[] { "Kyoto" }, "example", "the example request of the place-search provider record (q=Kyoto)"),
		new Entry("src/Terra.Intent/Examples.cs", new[] { "Austin", "Bern", "Kyoto", "Nairobi", "Utrecht", "Valparaiso" }, "example", "the example phrases of the natural-language layer, rotating over countries (Valparaiso, Nairobi, Bern, Kyoto, Austin, Utrecht)"),
		new Entry("src/Terra.Intent/OpsSunPlace.cs", new[] { "Austin", "Bern", "Kyoto", "Nairobi", "Valparaiso" }, "example", "the example phrases and question hints of the sun and place commands, rotating over countries"),
		new Entry("src/Terra.Sun/Terra.Sun/SunMessages.cs", new[] { "Zurich" }, "example", "the example of an IANA time-zone name in the message that asks for one (Europe/Zurich)"),
		new Entry("src/Terra.Sun/Terra.Sun/SunReport.cs", new[] { "Zurich" }, "example", "a documentation comment that shows the shape of the sun line with an IANA zone (Europe/Zurich)"),
		new Entry("src/Terra.Sun/Terra.Sun/ZoneInfo.cs", new[] { "Zurich" }, "example", "a documentation comment that names an IANA zone (Europe/Zurich)"),
		new Entry("src/Terra.AnyPlace/IndexSelectors.cs", new[] { "IGN" }, "provider", "the WFS tile-index selector of the IGN LiDAR HD provider"),
		new Entry("src/Terra.AnyPlace/Provider.cs", new[] { "IGN" }, "provider", "a documentation comment that lists IGN among the web coverage services"),
		new Entry("src/Terra.City/Terra.City/CityCloud.cs", new[] { "IGN" }, "provider", "documentation of the LiDAR HD classification codes 64-67 that the IGN adds"),
		new Entry("src/Terra.Cli/PointsCli.cs", new[] { "Etalab", "IGN" }, "provider", "terra download is the IGN (France) tile download verb: its credit line is the IGN one"),
		new Entry("src/Terra.Core/Terra.Core/NetworkGate.cs", new[] { "IGN" }, "provider", "the host and the address check of the IGN clients, documented as such"),
		new Entry("src/Terra.IO/Terra.IO.Download/DownloadMessages.cs", new[] { "Etalab", "IGN" }, "provider", "the messages of the IGN tile download assistant (France only)"),
		new Entry("src/Terra.IO/Terra.IO.Download/IgnImageryClient.cs", new[] { "EPSG:2154", "IGN" }, "provider", "the IGN orthophotograph client (France only; the service answers in Lambert-93 only)"),
		new Entry("src/Terra.IO/Terra.IO.Download/IgnImageryOptions.cs", new[] { "EPSG:2154", "Etalab", "IGN" }, "provider", "the options and defaults of the IGN orthophotograph client"),
		new Entry("src/Terra.IO/Terra.IO.Download/IgnServiceOptions.cs", new[] { "IGN" }, "provider", "the options of the IGN tile download client"),
		new Entry("src/Terra.IO/Terra.IO.Download/ImageryMessages.cs", new[] { "EPSG:2154", "Etalab", "France", "IGN", "Lambert" }, "provider", "the messages of the IGN orthophotograph client (France only)"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/DataStartModel.cs", new[] { "France", "IGN" }, "provider", "the IGN download button is offered only when the area is inside metropolitan France"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/IgnAccess.cs", new[] { "EPSG:2154", "France", "IGN", "Lambert" }, "provider", "what the IGN services need from a job: the area in Lambert-93 and inside metropolitan France, with errors E1124 and E1125"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/ImageryStage.cs", new[] { "EPSG:2154", "IGN", "Lambert", "RGF93" }, "provider", "the IGN imagery stage (France only; it refuses a job whose coordinate system is not named)"),
		new Entry("src/Terra.UI/Terra.UI/FindDataBlock.cs", new[] { "France", "IGN" }, "provider", "the IGN France download button of the data block, shown only inside France"),
		new Entry("src/Terra.Audit/Terra.Audit/AuditOptions.cs", new[] { "IGN" }, "recogniser", "the expected pulse density: IGN LiDAR HD tiles use the 10 per m2 the IGN publishes only when they are recognised as IGN and none is stated"),
		new Entry("src/Terra.Audit/Terra.Audit/Auditor.cs", new[] { "IGN" }, "recogniser", "IGN origin is recognised from tile names or sidecars (A-16) and the credit written only then, never by default"),
		new Entry("src/Terra.Audit/Terra.Audit/DataFileFacts.cs", new[] { "IGN" }, "recogniser", "the origin \"IGN\" is set only when the tile name parses as an IGN name or the sidecar says so"),
		new Entry("src/Terra.Audit/Terra.Audit/FileStatusAudit.cs", new[] { "Lambert" }, "recogniser", "the audit note \"the name says Lambert-93 but the file says X\" applies only to IGN-named tiles"),
		new Entry("src/Terra.Core/Terra.Core/Credit.cs", new[] { "Etalab", "France", "IGN" }, "recogniser", "the IGN credit and licence are attached only to data recognised as IGN; every other provider writes its own credit into the data"),
		new Entry("src/Terra.Core/Terra.Core/DuplicateMessages.cs", new[] { "IGN" }, "recogniser", "W395 names the IGN tile grid: raised only for two files that parse to the same IGN tile name"),
		new Entry("src/Terra.IO/Terra.IO/IgnNameParser.cs", new[] { "IGN", "NGF" }, "recogniser", "the parser of IGN LiDAR HD tile names: it recognises IGN data and never invents it"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/ContractReports.cs", new[] { "IGN" }, "recogniser", "the verification report names the IGN file-name scheme only when tiles actually carry such a name (QC-6 m-3)"),
		new Entry("src/Terra.Verify/Terra.Verify/ContractReportWriter.cs", new[] { "IGN" }, "recogniser", "the IGN accuracy limits are written into a report only when the credit names IGN (SourceAccuracy.IsIgn)"),
		new Entry("src/Terra.Verify/Terra.Verify/SourceAccuracy.cs", new[] { "France", "IGN" }, "recogniser", "a provider's published accuracy is quoted only for that provider's data (IGN here); any other data get the neutral statement"),
		new Entry("src/Terra.Cli/CrsCli.cs", new[] { "IGN", "RGF93" }, "registry", "the help of terra crs lists the aliases it understands (L93, CC48, UTM32N ...) among all the others"),
		new Entry("src/Terra.Core/Terra.Core/DataSummary.cs", new[] { "Lambert" }, "registry", "the plain-language label of the coordinate system EPSG:2154 (Lambert-93) among the others"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/Crs.cs", new[] { "EPSG:2154" }, "registry", "the constant of the Lambert-93 code among the supported systems"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/CrsParser.cs", new[] { "EPSG:2154", "NGF", "RGF93" }, "registry", "the aliases of the parser (L93, RGF93, NGF-IGN69 ...) among all the other names it understands"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/CrsRegistry.cs", new[] { "RGF93" }, "registry", "the registry entry of RGF93 among the supported datums"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/CrsTransformer.cs", new[] { "IGN", "RGF93" }, "registry", "the note of the NTF to RGF93 grid shift, written only when that transformation is used"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/Ellipsoid.cs", new[] { "IGN" }, "registry", "the Clarke 1880 (IGN) ellipsoid among the supported ellipsoids"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/GeocentricGridShift.cs", new[] { "France" }, "registry", "the error message of the French NTF grid names its own area"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/GeodeticDatum.cs", new[] { "IGN", "Paris", "RGF93" }, "registry", "the NTF and RGF93 datums among the supported datums"),
		new Entry("src/Terra.Cli/GeoCli.cs", new[] { "Lambert" }, "labelled", "terra lookup adds Lambert-93 only for a point inside metropolitan France"),
		new Entry("src/Terra.Cli/CliHelp.cs", new[] { "Valparaiso" }, "provider", "the usage lines: the examples rotate over places (Valparaiso)"),
		new Entry("src/Terra.Flora/Terra.Flora/KoppenMap.cs", new[] { "Valparaiso" }, "provider", "a comment names a labelled test place of the map (Valparaiso is Csb; the old latitude guess said Cfa)"),
		new Entry("src/Terra.AnyPlace/DownloadRouting.cs", new[] { "IGN" }, "recogniser", "the providers that the IGN-specific downloader serves are recognised by their id (fr-ign-*); every other provider of the registry goes through the neutral tile finder"),
		new Entry("src/Terra.Cli/PlaceDownload.cs", new[] { "IGN" }, "recogniser", "terra download and terra imagery send a request to the IGN downloader only when the registry chose an IGN provider for the place"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/HeightMethods.cs", new[] { "France", "IGN", "NGF" }, "registry", "the list of height methods of a place names the two national grids that come with Terra (RAF20, RAC23) and their height systems; each is listed only for a place inside its country's outline"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegionData.cs", new[] { "France" }, "registry", "the outlines (Natural Earth, public domain) of the two places where a national grid that comes with Terra is chosen by the place; generated by tools/geoid/gen_local_regions.py"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/LocalHeightRegions.cs", new[] { "France" }, "registry", "the choice by place between the national grids that come with Terra and the world geoid; a comment names the country of the grid, which is chosen only inside its outline"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/HeightGrid.cs", new[] { "IGN" }, "registry", "the reader of the IGN text format of height grids, and the names of the two grids that come with Terra"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/LocationFix.cs", new[] { "France", "Lambert" }, "registry", "the Lambert-93 coordinates of a position, filled only for a point in metropolitan France and NaN elsewhere"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/LocationParser.cs", new[] { "EPSG:2154", "France", "Lambert" }, "registry", "the position text \"Lambert-93 x y\" is one of the notations understood; the Lambert-93 extra is filled only inside metropolitan France"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/ModelCrs.cs", new[] { "EPSG:2154", "France", "Lambert", "RGF93" }, "registry", "the Lambert-93 helpers and the note about RGF93 among the supported systems; no default: a missing system is E201"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/ProjString.cs", new[] { "IGN" }, "registry", "the Clarke 1880 (IGN) ellipsoid of the PROJ reader"),
		new Entry("src/Terra.IO/Terra.IO.Photos/GeoRefSources.cs", new[] { "EPSG:2154" }, "registry", "the names under which a georeferencing file may say Lambert-93, among the other names it knows"),
		new Entry("src/Terra.IO/Terra.IO.Photos/PhotoCrs.cs", new[] { "EPSG:2154", "Lambert", "RGF93" }, "registry", "the photo coordinate systems: Lambert-93 is one of those the photo reader knows, with RGF93 treated as WGS 84"),
		new Entry("src/Terra.IO/Terra.IO/AoiCrsResolver.cs", new[] { "France", "RGF93" }, "registry", "the boundary reader treats RGF93 as WGS 84 and reads Lambert-93 only when the model is Lambert-93"),
		new Entry("src/Terra.IO/Terra.IO/CrsText.cs", new[] { "EPSG:2154", "Lambert" }, "registry", "the reader of the coordinate-system text of a file recognises Lambert-93 among the systems it knows"),
		new Entry("src/Terra.IO/Terra.IO/FootprintReader.cs", new[] { "EPSG:2154", "Lambert", "RGF93" }, "registry", "the footprint reader recognises the Lambert-93 name only when the name says Lambert-93, and only for a Lambert-93 model"),
		new Entry("src/Terra.IO/Terra.IO/HfaSource.cs", new[] { "EPSG:2154", "Lambert" }, "registry", "the Erdas reader recognises the parameters of Lambert-93 among the projections it decodes"),
		new Entry("src/Terra.IO/Terra.IO/Lambert93Crs.cs", new[] { "EPSG:2154", "Lambert", "RGF93" }, "registry", "the Lambert-93 boundary system, used only when the model is Lambert-93"),
		new Entry("src/Terra.IO/Terra.IO/UtmDatum.cs", new[] { "RGF93" }, "registry", "the datums the UTM reader knows (RGF93 among them) and the message that names them"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/PipelineRunner.cs", new[] { "EPSG:2154", "RGF93" }, "registry", "the log line that says WGS 84, ETRS89 and RGF93 are treated as one datum for photos"),
		new Entry("src/Terra.Core/Terra.Core/DatumNotes.cs", new[] { "EPSG:2154", "France", "IGN", "Lambert", "NGF", "Paris", "RGF93" }, "labelled", "the long notes about IGN69/IGN78, RAF20 and Lambert-93 are written only for French heights or a French grid (IsFrenchDatum); every other place gets the generic notes"),
		new Entry("src/Terra.Core/Terra.Core/TutorialCatalog.cs", new[] { "EPSG:2154", "Lambert", "RGF93" }, "labelled", "the tutorial entry for the REAL example (a villa in France): listed after the two synthetic ones, labelled real data, never the default"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/HeightHandling.cs", new[] { "France" }, "labelled", "the E342 texts name the national grids that come with Terra (RAF20, RAC23, IGN69, IGN78) beside the world geoid EGM96, and say which place each serves: that is what is true about them"),
		new Entry("src/Terra.Cli/Cli.cs", new[] { "IGN" }, "synthetic", "the dev verbs (bench, scale, golden, selftest) build synthetic tiles in a UTM zone; the golden tiles are NAMED like IGN tiles to exercise the IGN name reader, and the text says \"Synthetic: not IGN data\""),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/ExportService.cs", new[] { "EPSG:2154" }, "synthetic", "a documentation comment about a synthetic grid of the export read-back self-check"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/FuzzTargets.cs", new[] { "EPSG:2154" }, "synthetic", "the fuzzing targets feed readers with generated files that need some coordinate system"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/MachineSpeed.cs", new[] { "EPSG:2154" }, "synthetic", "the machine-speed benchmark builds a synthetic grid with an arbitrary coordinate system"),
		new Entry("src/Terra.Pipeline/Terra.Pipeline/ScalingBench.cs", new[] { "EPSG:2154" }, "synthetic", "the scaling benchmark builds synthetic tiles with an arbitrary coordinate system"),
		new Entry("src/Terra.Plugin/Terra.Plugin/SelfTest.cs", new[] { "IGN", "Paris" }, "synthetic", "the self-test builds synthetic grids in a UTM zone and checks the French RAF20 conversion (R-01) and the world geoid (R-01b) against PROJ values, labelled as such"),
		new Entry("src/Terra.Verify/Terra.Verify/KnownSurface.cs", new[] { "EPSG:2154" }, "synthetic", "the analytic surfaces of the known-answer checks are written on a synthetic grid with an arbitrary coordinate system"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/LambertAzimuthalEqualArea.cs", new[] { "Lambert" }, "technique", "the Lambert azimuthal equal-area projection: the name of a map projection, not a place"),
		new Entry("src/Terra.Geodesy/Terra.Geodesy/WktCrs.cs", new[] { "Lambert" }, "technique", "the Lambert conformal conic projection method in the list of implemented projections: a projection name"),
		new Entry("src/Terra.Render/Terra.Render/Bsdf.cs", new[] { "Lambert" }, "technique", "Lambert diffuse reflectance: the physics of light"),
	};

	/// <summary>The same list as file to words (what the guard tests read).</summary>
	public static readonly Dictionary<string, string[]> Files = Entries.ToDictionary(e => e.File, e => e.Words);

	/// <summary>
	/// The resource files of src/ (string tables, catalogs, manuals, release notes, provider and place data): how many of their lines may name a place or a national system, and why. A file that gets one more such line fails
	/// the guard until the line is read and the number and the reason are changed here.
	/// </summary>
	public sealed record ResourceEntry(string File, int Lines, string Class, string Reason);

	public static readonly List<ResourceEntry> Resources = new List<ResourceEntry>
	{
		new ResourceEntry("src/Terra.AnyPlace/Data/providers.json", 118, "provider", "the provider registry: one record per data service of a country, state or territory (the IGN records and the Massachusetts and New York state portals are among the lines counted), each with its own credit, licence and coverage; state and place names here are data, never defaults"),
		new ResourceEntry("src/Terra.AnyPlace/Data/gazetteer.txt", 22, "example", "the built-in place list (about 360 cities of every continent, with their countries); data, not a default"),
		new ResourceEntry("src/Terra.AnyPlace/Data/countries.txt", 7, "registry", "the country list of the place finder (all countries; the lines that match are the countries named in the guard word list)"),
		new ResourceEntry("src/Terra.Core/Terra.Strings.Strings.en.json", 56, "provider", "the English string table: IGN (France) download and imagery texts, the labelled French tutorial example, and the rotating examples"),
		new ResourceEntry("src/Terra.Core/Terra.Strings.Strings.fr.json", 57, "provider", "the French string table: the same lines as the English one, in French"),
		new ResourceEntry("src/Terra.Core/Terra.SettingsCatalog.json", 22, "provider", "the settings catalog: the IGN imagery settings (labelled France only) and the rotating examples of the tips"),
		new ResourceEntry("src/Terra.Core/Terra.Manual.Manual.en.md", 33, "labelled", "the manual: the IGN download assistant and imagery sections (France only, optional), the French altitude example and the labelled villa tutorial"),
		new ResourceEntry("src/Terra.Core/Terra.Manual.Manual.fr.md", 30, "labelled", "the French manual: the same sections as the English one"),
		new ResourceEntry("src/Terra.Core/Terra.RELEASE_NOTES.md", 5, "labelled", "the release notes name the neutrality work itself (no country default any more), the optional IGN services and the border places of the national height model (fix round T)"),
		new ResourceEntry("src/Terra.Core/Terra.RELEASE_NOTES.fr.md", 4, "labelled", "the French release notes: the same lines"),
		new ResourceEntry("src/Terra.Figures/Terra.Figures.Manual.en.md", 3, "example", "the figures chapter: the rotating example places (Valparaiso, Nairobi, Kyoto, Bern, Austin, Utrecht)"),
		new ResourceEntry("src/Terra.Figures/Terra.Figures.Manual.fr.md", 3, "example", "the French figures chapter: the same lines"),
		new ResourceEntry("src/Terra.Flora/Terra.Flora.species.psv", 1, "example", "a species record whose common name contains a place word (London plane): a plant name, not a place"),
		new ResourceEntry("src/Terra.Intent/Terra.Intent.Manual.en.md", 2, "example", "the natural-language chapter: the rotating example phrases (one place per country)"),
		new ResourceEntry("src/Terra.Intent/Terra.Intent.Manual.fr.md", 2, "example", "the French natural-language chapter: the same lines"),
		new ResourceEntry("src/Terra.Plants/Terra.Plants.species.psv", 9, "example", "species records whose common names contain a place word (French rose, Cyprès de Lambert): plant names, not places"),
		new ResourceEntry("src/Terra.Render/Terra.Render.Manual.en.md", 4, "example", "the rendering chapter: the rotating example places for the sun and the light"),
		new ResourceEntry("src/Terra.Render/Terra.Render.Manual.fr.md", 4, "example", "the French rendering chapter: the same lines"),
	};
}
