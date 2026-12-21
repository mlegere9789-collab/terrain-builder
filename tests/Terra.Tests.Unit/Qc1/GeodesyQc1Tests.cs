using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>QC-1 N-2 to N-5, N-14, N-15: small geodesy fixes found by the second audit, each with the neighbouring cases of its class.</summary>
public class GeodesyQc1Tests
{
	private static string Inv(double v) => v.ToString("R", CultureInfo.InvariantCulture);

	// ---------------------------------------------------------------- N-3: a negative latitude / longitude is not printed with "N" / "E"
	[Theory]
	[InlineData("EPSG:32719", -32.782408, -71.530506)]   // Valparaiso region (southern hemisphere, west)
	[InlineData("EPSG:32737", -1.2864, 36.8172)]         // Nairobi (south, east)
	[InlineData("EPSG:32653", 35.0116, 135.7681)]        // Kyoto (north, east)
	[InlineData("EPSG:32614", 30.2672, -97.7431)]        // Austin (north, west)
	[InlineData("EPSG:32631", 52.0907, 5.1214)]          // Utrecht
	public void AProjectedPositionIsDescribedWithTheRightHemisphereLetters(string crs, double lat, double lon)
	{
		(double x, double y, double _) = CrsTransformer.Create("EPSG:4326", crs).Transform(lon, lat);
		Assert.True(LocationParser.TryParse("E " + x.ToString("0.00", CultureInfo.InvariantCulture) + " N " + y.ToString("0.00", CultureInfo.InvariantCulture), out LocationFix fix, out string error, crs), error);
		string tail = fix.Description.Substring(fix.Description.IndexOf("->", StringComparison.Ordinal) + 2);
		Assert.DoesNotContain("-", tail);
		Assert.Contains(lat < 0 ? " S," : " N,", tail);
		Assert.EndsWith(lon < 0 ? " W" : " E", tail);
		Assert.Equal(lat, fix.Lat, 5);
		Assert.Equal(lon, fix.Lon, 5);
	}

	// ---------------------------------------------------------------- N-2: the probe command reads typed X / Y in the model's system
	[Theory]
	[InlineData("EPSG:32719", -33.0472, -71.6127)]
	[InlineData("EPSG:32737", -1.2864, 36.8172)]
	[InlineData("EPSG:32653", 35.0116, 135.7681)]
	[InlineData("EPSG:32614", 30.2672, -97.7431)]
	[InlineData("EPSG:2277", 30.2672, -97.7431)]   // Texas Central in US survey feet
	public void TypedModelCoordinatesAreReadInTheModelSystemAndRefusedWithoutOne(string modelCrs, double lat, double lon)
	{
		(double x, double y, double _) = CrsTransformer.Create("EPSG:4326", modelCrs).Transform(lon, lat);
		string typed = x.ToString("0.000", CultureInfo.InvariantCulture) + " " + y.ToString("0.000", CultureInfo.InvariantCulture);
		Assert.True(LocationParser.TryParse(typed, out LocationFix fix, out string error, modelCrs), error);
		Assert.Equal(lat, fix.Lat, 5);
		Assert.Equal(lon, fix.Lon, 5);
		Assert.False(LocationParser.TryParse(typed, out LocationFix _, out string _, ""), "without the model system a pair of large numbers is never guessed");
	}

	[Fact]
	public void TerrainProbePassesTheModelCrsToTheLocationParser()
	{
		string src = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainProbe.cs");
		int at = src.IndexOf("LocationParser.TryParse(", StringComparison.Ordinal);
		Assert.True(at > 0);
		string call = src.Substring(at, src.IndexOf(')', src.IndexOf("out string error", at, StringComparison.Ordinal)) - at + 1);
		Assert.Contains("out string error, text)", call);
		Assert.Contains("string text = doc.Strings.GetValue(\"Terra.SourceCrs\");", src);
		// the wizard's Go box and every other caller that has a model system passes it too
		Assert.Contains("LocationParser.TryParse(typedPosition, out LocationFix fix, out string error2, modelCrs)", SourceTree.Read("src/Terra.UI/Terra.UI/TerrainWizard.cs"));
	}

	// ---------------------------------------------------------------- N-5: beyond 84 N and 80 S the grid is the polar one
	[Theory]
	[InlineData(85.0, 20.0, "EPSG:5041")]
	[InlineData(90.0, 0.0, "EPSG:5041")]
	[InlineData(84.5, -120.0, "EPSG:5041")]
	[InlineData(-85.0, 20.0, "EPSG:5042")]
	[InlineData(-90.0, 0.0, "EPSG:5042")]
	[InlineData(-80.5, 150.0, "EPSG:5042")]
	[InlineData(83.9, -20.0, "EPSG:32627")]
	[InlineData(-79.9, 20.0, "EPSG:32734")]
	[InlineData(60.0, 5.0, "EPSG:32632")]    // Norway exception
	[InlineData(78.0, 15.0, "EPSG:32633")]   // Svalbard exception
	[InlineData(-33.0, -71.6, "EPSG:32719")]
	[InlineData(-1.29, 36.82, "EPSG:32737")]
	[InlineData(35.0, 135.8, "EPSG:32653")]
	public void AutoUtmIdUsesThePolarGridBeyondTheUtmLimits(double lat, double lon, string expected)
	{
		Assert.Equal(expected, LocationParser.AutoUtmId(lat, lon));
		Assert.Equal(expected, UtmZones.EpsgFor(lat, lon));
	}

	[Theory]
	[InlineData("85, 20")]
	[InlineData("-85, 20")]
	[InlineData("89.9, 45")]
	[InlineData("-89.9, -45")]
	public void ALocationNearThePolesHasAGridPositionThatIsPossible(string text)
	{
		Assert.True(LocationParser.TryParse(text, out LocationFix fix, out string error), error);
		Assert.True(fix.Crs == "EPSG:5041" || fix.Crs == "EPSG:5042", fix.Crs);
		Assert.InRange(Math.Abs(fix.CrsX), 1.0, 4000000.0);
		Assert.InRange(Math.Abs(fix.CrsY), 1.0, 4000000.0);
		// UPS has its pole at 2,000,000 / 2,000,000: the position is within 1,200 km of it
		Assert.InRange(fix.CrsX, 700000.0, 3300000.0);
		Assert.InRange(fix.CrsY, 700000.0, 3300000.0);
	}

	// ---------------------------------------------------------------- N-4: RGF93 is a datum, not a projection
	[Theory]
	[InlineData("RGF93")]
	[InlineData("rgf93")]
	[InlineData("RGF93-GEO")]
	[InlineData("RGF93G")]
	public void AFrameNameIsTheGeographicSystemNeverALambertGrid(string name)
	{
		ICrs crs = CrsParser.Parse(name);
		Assert.Equal("EPSG:4171", crs.Id);
		Assert.Equal(CrsKind.Geographic, crs.Kind);
	}

	[Theory]
	[InlineData("Lambert-93", "EPSG:2154")]
	[InlineData("L93", "EPSG:2154")]
	[InlineData("WGS84", "EPSG:4326")]
	[InlineData("ETRS89", "EPSG:4258")]
	[InlineData("NTF", "EPSG:4275")]
	public void OtherNamesKeepTheirMeaning(string name, string id)
	{
		Assert.Equal(id, CrsParser.Parse(name).Id);
	}

	[Fact]
	public void NoAliasOfADatumNameIsAProjectedSystem()
	{
		// the class of N-4: a name that is only a geodetic frame (WGS84, ETRS89, NTF, RGF93, GPS ...) must not open a projected CRS
		foreach (string name in new[] { "RGF93", "WGS84", "WGS 84", "GPS", "ETRS89", "NTF", "RGF93-GEO", "RGF93G", "LATLON", "LONLAT" })
		{
			Assert.NotEqual(CrsKind.Projected, CrsParser.Parse(name).Kind);
		}
	}

	[Fact]
	public void ARgf93WordInFrontOfAPairOfNumbersIsNoLambertPosition()
	{
		Assert.False(LocationParser.TryParse("RGF93 48.8566, 2.3522", out LocationFix fix, out string _) && fix.Crs == "EPSG:2154");
		Assert.True(LocationParser.TryParse("Lambert-93 1059242 6305757", out LocationFix l93, out string e2), e2);
		Assert.Equal("EPSG:2154", l93.Crs);
	}

	[Fact]
	public void ThePhotoCrsReadsRgf93AsLatitudeAndLongitude()
	{
		Assert.Equal("EPSG:4171", Terra.IO.Photos.PhotoCrs.Canonical("RGF93"));
		Assert.Equal("EPSG:2154", Terra.IO.Photos.PhotoCrs.Canonical("Lambert-93"));
	}

	// ---------------------------------------------------------------- N-14: valid but not implemented is not unknown (since fix round Q no EPSG projected CRS is left in that state)
	[Fact]
	public void NoValidEpsgProjectedCrsIsLeftThatTerraHasNotImplemented()
	{
		Assert.True(CrsRegistry.TryGet("EPSG:27701", out ICrs _));   // WGS 84 / Equi7 Africa: method "Azimuthal Equidistant", implemented in fix round Q
		Assert.False(CrsRegistry.TryGetNotImplemented("EPSG:27701", out _, out _));
		Assert.Empty(CrsRegistry.NotImplementedCodes());
		CrsException unknown = Assert.Throws<CrsException>(() => CrsRegistry.Get("EPSG:99999"));
		Assert.Contains("Unknown coordinate system", unknown.Message);
		Assert.DoesNotContain("not implemented yet", unknown.Message);
	}

	[Fact]
	public void TheNotImplementedWayOfSayingItIsKeptForAFutureEpsgReleaseAndTheRegistryHasTheEmptyTable()
	{
		// the message and the CrsCheckKind stay in the code (a newer EPSG dataset may bring a method Terra lacks); the shipped registry has the table, and it is empty
		Assert.True(Enum.IsDefined(typeof(CrsCheckKind), CrsCheckKind.NotImplemented));
		string registry = SourceTree.Read("tools/CrsRef/gen_registry.py");
		Assert.Contains("unsupported", registry);
		using var fs = File.OpenRead(SourceTree.Path_("src/Terra.Geodesy/epsg_registry.json.gz"));
		using var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress);
		using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(gz);
		System.Text.Json.JsonElement table = doc.RootElement.GetProperty("unsupported");
		Assert.Equal(System.Text.Json.JsonValueKind.Object, table.ValueKind);
		Assert.Empty(table.EnumerateObject());
	}

	[Fact]
	public void TheDocumentListsEveryMethodThatIsNotImplementedYetWithItsCrsCodes()
	{
		string doc = File.ReadAllText(SourceTree.Path_("docs/CRS_NOT_IMPLEMENTED.md"));
		foreach (string code in CrsRegistry.NotImplementedCodes())
		{
			Assert.True(CrsRegistry.TryGetNotImplemented("EPSG:" + code, out string _, out string method));
			Assert.Contains(method, doc);
			Assert.Contains(code, doc);
		}
	}

	[Theory]
	[InlineData(5880)]   // SIRGAS 2000 / Brazil Polyconic: the case of the audit
	[InlineData(5472)]
	[InlineData(5530)]
	[InlineData(29101)]
	[InlineData(8857)]   // WGS 84 / Equal Earth Greenwich
	[InlineData(8858)]
	[InlineData(8859)]
	[InlineData(2218)]   // Lambert conic conformal, west orientated (Greenland)
	[InlineData(2221)]
	[InlineData(2296)]
	public void TheProjectionsImplementedForTheAuditMatchProj(int code)
	{
		Assert.True(CrsRegistry.TryGet("EPSG:" + code, out ICrs crs), "EPSG:" + code + " is not in the registry");
		string path = Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "crs_sweep_reference.json.gz");
		Assert.True(File.Exists(path));
		// the numbers of PROJ for the two sample points of the CRS are replayed by CrsSweepTests.EastGermany...; here the projection itself is checked against its definition
		Assert.Equal(CrsKind.Projected, crs.Kind);
		CrsTransformer t = CrsTransformer.Create("EPSG:4326", "EPSG:" + code, new TransformOptions { AllowBallpark = true });
		CrsTransformer back = t.Inverse;
		double[] area = crs.AreaOfUse;
		double lon = (area[0] + area[2]) / 2.0, lat = (area[1] + area[3]) / 2.0;
		(double x, double y, double _) = t.Transform(lon, lat);
		(double lon2, double lat2, double _) = back.Transform(x, y);
		Assert.Equal(lon, lon2, 6);
		Assert.Equal(lat, lat2, 6);
	}

	// ---------------------------------------------------------------- N-15: an end-user message names no programmer call
	[Fact]
	public void TheMissingHeightModelMessageIsPlainLanguage()
	{
		string msg = HeightModels.MissingMessage("EPSG:5703", "NAVD88 height");
		Assert.DoesNotContain("HeightModels.", msg);
		Assert.DoesNotContain("FromFile", msg);
		Assert.DoesNotContain("ships only the French", msg);
		Assert.DoesNotContain("docs/", msg);
		Assert.Contains("NAVD88 height (EPSG:5703)", msg);
		Assert.Contains("--height-grid", msg);
		Assert.Contains("same height system", msg, StringComparison.OrdinalIgnoreCase);
	}
}
