using System.Collections.Generic;

namespace Terra.Tests.Global;

/// <summary>
/// The files of src/ that may name a place, a country or a national system, and what each may name. A file is here because it is one of: a provider record, a coordinate-system or datum registry entry,
/// a labelled example or test matrix, a synthetic-data generator, or one of the French 1.0.0 data tools that say so in their own name. Nothing else in src/ may name one: the guard
/// <c>NoPlace_NoCountryOrCityIsHardCodedOutsideTheLabelledRecords</c> fails on any other file, and on an entry that is no longer needed.
/// </summary>
internal static class PlaceAllowLists
{
	public static readonly Dictionary<string, string[]> Files = new Dictionary<string, string[]>
	{
		// Labelled examples and test matrices: the places of the rotating examples (Utrecht, Valparaiso, Nairobi, Kyoto, Bern, Austin ...) in documentation comments, example texts and place fixtures, never a default
		["src/Terra.AnyPlace/AnyPlaceMessages.cs"] = new[] { "Netherlands", "Utrecht" },
		["src/Terra.AnyPlace/PlaceMatrix.cs"] = new[] { "Austin", "Bern", "France", "Germany", "Italy", "Kyoto", "Nairobi", "Netherlands", "Paris", "Spain", "Switzerland", "Utrecht" },
		["src/Terra.AnyPlace/PlaceParser.cs"] = new[] { "Netherlands", "Utrecht" },
		["src/Terra.City/Terra.City/CityFixtures.cs"] = new[] { "Austin", "Berlin", "Bern", "EPSG:2056", "EPSG:2154", "EPSG:27700", "France", "Germany", "Kyoto", "Lyon", "Nairobi", "Netherlands", "Paris", "Switzerland", "Tokyo", "Utrecht", "Valparaiso", "Zurich" },
		["src/Terra.Cli/EnvCli.cs"] = new[] { "Valparaiso" },
		["src/Terra.Cli/Terra.Cli/DataOpsCommands.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Core/Terra.Core/EnvOptions.cs"] = new[] { "Kyoto", "Nairobi", "Valparaiso" },
		["src/Terra.Core/Terra.Core/FirstRun.cs"] = new[] { "Kyoto", "Netherlands", "Utrecht" },
		["src/Terra.Core/Terra.Core/SunOptions.cs"] = new[] { "Zurich" },
		["src/Terra.Core/Terra.Core/TutorialCatalog.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },   // the labelled REAL example of the tutorial (a villa), listed after the two synthetic ones and never the default
		["src/Terra.Env/Terra.Env/EnvProviders.cs"] = new[] { "Kyoto" },
		["src/Terra.Intent/Examples.cs"] = new[] { "Austin", "Bern", "Kyoto", "Nairobi", "Utrecht", "Valparaiso" },
		["src/Terra.Intent/OpsSunPlace.cs"] = new[] { "Austin", "Bern", "Kyoto", "Nairobi", "Valparaiso" },
		["src/Terra.Render/Terra.Render/RenderCommandLine.cs"] = new[] { "Zurich" },
		["src/Terra.Sun/Terra.Sun/SunMessages.cs"] = new[] { "Zurich" },
		["src/Terra.Sun/Terra.Sun/SunReport.cs"] = new[] { "Zurich" },
		["src/Terra.Sun/Terra.Sun/ZoneInfo.cs"] = new[] { "Zurich" },
		["src/Terra.Cli/CliHelp.cs"] = new[] { "France", "IGN", "Valparaiso" },
		// Synthetic test data generators, benchmarks and self-tests: the coordinate system of the generated tiles is arbitrary
		["src/Terra.Cli/Cli.cs"] = new[] { "EPSG:2154", "IGN" },
		["src/Terra.Cli/CrsCli.cs"] = new[] { "IGN", "RGF93" },
		["src/Terra.Cli/GeoCli.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },
		["src/Terra.Cli/PointsCli.cs"] = new[] { "EPSG:2154", "Etalab", "IGN" },
		["src/Terra.Pipeline/Terra.Pipeline/ExportService.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Pipeline/Terra.Pipeline/FuzzTargets.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Pipeline/Terra.Pipeline/MachineSpeed.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Pipeline/Terra.Pipeline/ScalingBench.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Plugin/Terra.Plugin/SelfTest.cs"] = new[] { "EPSG:2154", "IGN", "Paris" },
		["src/Terra.Verify/Terra.Verify/KnownSurface.cs"] = new[] { "EPSG:2154" },
		// The IGN data assistant and IGN recognition of 1.0.0: download client, tile-name parser, provider credit, audit and contract-report texts that apply when the data are named IGN
		["src/Terra.AnyPlace/IndexSelectors.cs"] = new[] { "IGN" },
		["src/Terra.AnyPlace/Provider.cs"] = new[] { "IGN" },
		["src/Terra.Audit/Terra.Audit/AuditOptions.cs"] = new[] { "IGN" },
		["src/Terra.Audit/Terra.Audit/Auditor.cs"] = new[] { "IGN" },
		["src/Terra.Audit/Terra.Audit/DataFileFacts.cs"] = new[] { "IGN" },
		["src/Terra.Audit/Terra.Audit/FileStatusAudit.cs"] = new[] { "Lambert" },
		["src/Terra.City/Terra.City/CityCloud.cs"] = new[] { "IGN" },
		["src/Terra.Core/Terra.Core/Credit.cs"] = new[] { "Etalab", "France", "IGN" },
		["src/Terra.Core/Terra.Core/DuplicateMessages.cs"] = new[] { "IGN" },
		["src/Terra.IO/Terra.IO.Download/DownloadMessages.cs"] = new[] { "Etalab", "IGN" },
		["src/Terra.IO/Terra.IO.Download/IgnImageryClient.cs"] = new[] { "EPSG:2154", "IGN" },
		["src/Terra.IO/Terra.IO.Download/IgnImageryOptions.cs"] = new[] { "EPSG:2154", "Etalab", "IGN" },
		["src/Terra.IO/Terra.IO.Download/IgnServiceOptions.cs"] = new[] { "IGN" },
		["src/Terra.IO/Terra.IO.Download/ImageryMessages.cs"] = new[] { "EPSG:2154", "Etalab", "France", "IGN", "Lambert" },
		["src/Terra.IO/Terra.IO/IgnNameParser.cs"] = new[] { "IGN", "NGF" },
		["src/Terra.IO/Terra.IO/Ingest.cs"] = new[] { "IGN" },
		["src/Terra.Pipeline/Terra.Pipeline/ContractReports.cs"] = new[] { "IGN" },
		["src/Terra.Pipeline/Terra.Pipeline/ImageryStage.cs"] = new[] { "EPSG:2154", "IGN", "RGF93", "Lambert" },
		["src/Terra.Pipeline/Terra.Pipeline/PipelineRunner.cs"] = new[] { "EPSG:2154", "RGF93" },
		["src/Terra.Verify/Terra.Verify/ContractReportWriter.cs"] = new[] { "IGN" },
		["src/Terra.Verify/Terra.Verify/SourceAccuracy.cs"] = new[] { "France", "IGN" },
		// Coordinate-system, datum and height-model registry and readers (Lambert-93 / RGF93 / IGN69 are supported systems among all the others)
		["src/Terra.Core/Terra.Core/DataSummary.cs"] = new[] { "Lambert" },
		["src/Terra.Core/Terra.Core/DatumNotes.cs"] = new[] { "EPSG:2154", "France", "IGN", "Lambert", "NGF", "Paris", "RGF93" },
		["src/Terra.Core/Terra.Core/GeodesyMessages.cs"] = new[] { "IGN" },
		["src/Terra.Geodesy/Terra.Geodesy/ConvertedElevationSource.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Geodesy/Terra.Geodesy/Crs.cs"] = new[] { "EPSG:2154" },
		["src/Terra.Geodesy/Terra.Geodesy/CrsParser.cs"] = new[] { "EPSG:2154", "NGF", "RGF93" },
		["src/Terra.Geodesy/Terra.Geodesy/CrsRegistry.cs"] = new[] { "RGF93" },
		["src/Terra.Geodesy/Terra.Geodesy/CrsTransformer.cs"] = new[] { "IGN", "RGF93" },
		["src/Terra.Geodesy/Terra.Geodesy/Ellipsoid.cs"] = new[] { "IGN" },
		["src/Terra.Geodesy/Terra.Geodesy/GeocentricGridShift.cs"] = new[] { "France" },
		["src/Terra.Geodesy/Terra.Geodesy/GeodeticDatum.cs"] = new[] { "IGN", "Paris", "RGF93" },
		["src/Terra.Geodesy/Terra.Geodesy/HeightGrid.cs"] = new[] { "IGN" },
		["src/Terra.Geodesy/Terra.Geodesy/LambertAzimuthalEqualArea.cs"] = new[] { "Lambert" },
		["src/Terra.Geodesy/Terra.Geodesy/LocationParser.cs"] = new[] { "EPSG:2154", "France", "Lambert" },
		["src/Terra.Geodesy/Terra.Geodesy/ModelCrs.cs"] = new[] { "EPSG:2154", "France", "Lambert", "RGF93" },
		["src/Terra.Geodesy/Terra.Geodesy/ProjString.cs"] = new[] { "IGN" },
		["src/Terra.Geodesy/Terra.Geodesy/WktCrs.cs"] = new[] { "Lambert" },
		["src/Terra.IO/Terra.IO.Photos/GeoRefSources.cs"] = new[] { "EPSG:2154" },
		["src/Terra.IO/Terra.IO.Photos/PhotoCrs.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },
		["src/Terra.IO/Terra.IO/AoiCrsResolver.cs"] = new[] { "France", "RGF93" },
		["src/Terra.IO/Terra.IO/AoiImport.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },
		["src/Terra.IO/Terra.IO/CrsText.cs"] = new[] { "EPSG:2154", "Lambert" },
		["src/Terra.IO/Terra.IO/FootprintReader.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },
		["src/Terra.IO/Terra.IO/GeoTiffSource.cs"] = new[] { "EPSG:2154", "Lambert" },
		["src/Terra.IO/Terra.IO/HfaSource.cs"] = new[] { "EPSG:2154", "Lambert" },
		["src/Terra.IO/Terra.IO/Lambert93Crs.cs"] = new[] { "EPSG:2154", "Lambert", "RGF93" },
		["src/Terra.IO/Terra.IO/LasCrs.cs"] = new[] { "EPSG:2154", "Lambert", "NGF", "RGF93" },
		["src/Terra.IO/Terra.IO/RasterOpener.cs"] = new[] { "EPSG:2154" },
		["src/Terra.IO/Terra.IO/UtmDatum.cs"] = new[] { "RGF93" },
		["src/Terra.Pipeline/Terra.Pipeline/DataStartModel.cs"] = new[] { "France", "IGN" },
		["src/Terra.UI/Terra.UI/FindDataBlock.cs"] = new[] { "France", "IGN" },
		["src/Terra.Core/Terra.Core/NetworkGate.cs"] = new[] { "IGN" },
		["src/Terra.Core/Terra.Core/PointMessages.cs"] = new[] { "IGN" },
		["src/Terra.Geodesy/Terra.Geodesy/LocationFix.cs"] = new[] { "Lambert", "France" },
		["src/Terra.Pipeline/Terra.Pipeline/IgnAccess.cs"] = new[] { "Lambert", "EPSG:2154", "France", "IGN" },
		// Names of established techniques: Lambert diffuse reflectance (the physics of light)
		["src/Terra.Render/Terra.Render/Bsdf.cs"] = new[] { "Lambert" },
		// The unchanged 1.0.0 commands and options of the French data tools (terra loc, terra height, TerrainOrigin raw mode, wizard texts) whose names say what they do
	};
}
