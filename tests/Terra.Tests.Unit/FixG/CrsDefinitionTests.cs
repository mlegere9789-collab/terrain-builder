using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Geodesy;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-05: a LAS file (or GeoTIFF) whose coordinate system is written as WKT or as user-defined GeoKeys WITHOUT an EPSG identifier is recognised by what it is (projection, parameters, ellipsoid, unit),
/// the same way in every verb, in every dialect (ESRI WKT, WKT 1, WKT 2); a definition no registry entry has is kept and used as a custom system. Nothing is guessed from a country or a name.
/// </summary>
public sealed class CrsDefinitionTests
{
	private static Dictionary<string, string> Wkts()
	{
		string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FixG", "Data", "wkts.json"), Encoding.UTF8);
		return JsonSerializer.Deserialize<Dictionary<string, string>>(json);
	}

	private static LasVlr Wkt(string text) => new LasVlr("LASF_Projection", 2112, "OGC WKT", Encoding.UTF8.GetBytes(text + "\0"), false);

	[Theory]
	[InlineData(2994)]
	[InlineData(2926)]
	[InlineData(32610)]
	[InlineData(27700)]
	[InlineData(2154)]
	public void AWktWithoutIdentifiersIsMatchedToItsRegistryEntryInEveryDialect(int code)
	{
		Dictionary<string, string> all = Wkts();
		foreach (string dialect in new[] { "gdal", "esri", "wkt2" })
		{
			var (horizontal, _, basis) = LasCrs.Parse(new[] { Wkt(all[code + "_" + dialect]) });
			Assert.True(horizontal == "EPSG:" + code, $"EPSG:{code} {dialect}: got {horizontal} ({basis})");
			Assert.Contains("WKT record", basis);
		}
	}

	[Fact]
	public void AWktWithItsIdentifierKeepsItAndTheTwoSpellingsAgree()
	{
		Dictionary<string, string> all = Wkts();
		foreach (string dialect in new[] { "gdal", "wkt2" })
		{
			Assert.Equal("EPSG:2994", LasCrs.Parse(new[] { Wkt(all["2994_" + dialect + "_id"]) }).Horizontal);
		}
		// the same projection with and without the identifier is the same answer
		Assert.Equal(LasCrs.Parse(new[] { Wkt(all["2926_gdal_id"]) }).Horizontal, LasCrs.Parse(new[] { Wkt(all["2926_gdal"]) }).Horizontal);
	}

	[Fact]
	public void TheOregonFileOfTheQcReportIsEpsg2994WhetherReadByTheLibraryOrByTheDefinition()
	{
		// the real file: ESRI-style WKT (datum code 6152 only inside the datum) plus user-defined GeoKeys
		string path = Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "tests", "data", "autzen_trim.las");
		using PointCloudFile file = PointCloudFile.Open(path);
		Assert.Equal("EPSG:2994", file.Crs);
		Assert.Contains("WKT record", file.CrsBasis);
		// the GeoKeys alone say the same (the WKT record removed)
		var keysOnly = file.Vlrs.Where(v => v.RecordId != 2112).ToList();
		var fromKeys = LasCrs.Parse(keysOnly);
		Assert.Equal("EPSG:2994", fromKeys.Horizontal);
		Assert.Contains("GeoKeyDirectory", fromKeys.Basis);
	}

	[Fact]
	public void ADefinitionNoRegistryEntryHasIsKeptAsACustomSystemAndUsed()
	{
		// a Lambert conformal conic of a made-up zone, in metres, GRS 80
		string wkt = "PROJCS[\"Local zone\",GEOGCS[\"GCS\",DATUM[\"D\",SPHEROID[\"GRS_1980\",6378137,298.257222101]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic_2SP\"],PARAMETER[\"false_easting\",111000],PARAMETER[\"false_northing\",222000],PARAMETER[\"central_meridian\",7.25],PARAMETER[\"standard_parallel_1\",46.1],PARAMETER[\"standard_parallel_2\",47.9],PARAMETER[\"latitude_of_origin\",47],UNIT[\"metre\",1]]";
		CrsIdentification id = CrsIdentify.FromWkt(wkt);
		Assert.NotNull(id);
		Assert.False(id.Matched);
		Assert.StartsWith("PROJCS[", id.Crs);
		ICrs crs = ModelCrs.TryResolve(id.Crs);
		Assert.IsType<ProjectedCrs>(crs);
		// the custom system really works: the origin of the zone is where the definition puts it
		var (x, y) = ModelCrs.FromLonLat(id.Crs, 7.25, 47.0);
		Assert.Equal(111000.0, x, 3);
		Assert.Equal(222000.0, y, 3);
		var (lon, lat) = ModelCrs.ToLonLat(id.Crs, x + 1000, y + 1000);
		Assert.InRange(lon, 7.25, 7.27);
		Assert.InRange(lat, 47.0, 47.02);
		// and the file reader hands it on instead of "no coordinate system"
		Assert.Equal(id.Crs, LasCrs.Parse(new[] { Wkt(wkt) }).Horizontal);
	}

	[Fact]
	public void ADefinitionThatIsNotACoordinateSystemIsNotInvented()
	{
		Assert.Null(CrsIdentify.FromWkt("this is not a definition"));
		Assert.Null(CrsIdentify.FromWkt(""));
		Assert.Equal("", LasCrs.Parse(new[] { Wkt("LOCAL_CS[\"site grid\",UNIT[\"metre\",1]]") }).Horizontal);
	}

	[Fact]
	public void TheVerticalSystemOfAWktIsRecognisedByItsDatumAndUnitNotByAName()
	{
		string vertMetre = "VERT_CS[\"height\",VERT_DATUM[\"North American Vertical Datum 1988\",2005,AUTHORITY[\"EPSG\",\"5103\"]],UNIT[\"metre\",1],AXIS[\"Up\",UP]]";
		string vertFoot = "VERT_CS[\"height\",VERT_DATUM[\"North American Vertical Datum 1988\",2005,AUTHORITY[\"EPSG\",\"5103\"]],UNIT[\"US survey foot\",0.304800609601219],AXIS[\"Up\",UP]]";
		CrsIdentification m = CrsIdentify.VerticalFromWkt(vertMetre);
		CrsIdentification f = CrsIdentify.VerticalFromWkt(vertFoot);
		Assert.Equal("EPSG:5703", m.Crs);
		Assert.Equal("EPSG:6360", f.Crs);
		string proj = "PROJCS[\"p\",GEOGCS[\"GCS_North_American_1983\",DATUM[\"D_North_American_1983\",SPHEROID[\"GRS_1980\",6378137,298.257222101]],PRIMEM[\"Greenwich\",0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"False_Easting\",500000],PARAMETER[\"False_Northing\",0],PARAMETER[\"Central_Meridian\",-123],PARAMETER[\"Scale_Factor\",0.9996],PARAMETER[\"Latitude_Of_Origin\",0],UNIT[\"Meter\",1]]";
		var parsed = LasCrs.Parse(new[] { Wkt("COMPD_CS[\"c\"," + proj + "," + vertFoot + "]") });
		Assert.Equal("EPSG:6360", parsed.Vertical);
		Assert.StartsWith("EPSG:", parsed.Horizontal);
	}

	private static GeoKeyDirectory Keys(Dictionary<int, int> shorts, Dictionary<int, double> doubles, string citation = "")
	{
		GeoKeyDirectory d = new GeoKeyDirectory();
		foreach (var kv in shorts)
		{
			d.Shorts[kv.Key] = kv.Value;
		}
		foreach (var kv in doubles)
		{
			d.Doubles[kv.Key] = kv.Value;
		}
		if (citation.Length > 0)
		{
			d.Texts[1026] = citation;
		}
		return d;
	}

	[Fact]
	public void UserDefinedGeoKeysOfAFootProjectionAreMatchedToTheirRegistryEntry()
	{
		// Oregon GIC Lambert, international feet: the keys of the QC file (no EPSG code anywhere), datum 6152
		var shorts = new Dictionary<int, int> { [1024] = 1, [2048] = 32767, [2050] = 6152, [3072] = 32767, [3074] = 32767, [3075] = 8, [3076] = 9002 };
		var doubles = new Dictionary<int, double> { [3078] = 43.0, [3079] = 45.5, [3084] = -120.5, [3085] = 41.75, [3086] = 1312335.958005249, [3087] = 0.0, [2057] = 6378137.0, [2059] = 298.257222101 };
		GeoKeyDirectory k = Keys(shorts, doubles, "NAD_1983_HARN_Lambert_Conformal_Conic");
		Assert.True(GeoKeyCrs.IsUserDefinedProjected(k));
		CrsIdentification id = GeoKeyCrs.Identify(k, "NAD_1983_HARN_Lambert_Conformal_Conic", out string why);
		Assert.True(id.Matched, why + " " + id.Basis);
		Assert.Equal("EPSG:2994", id.Crs);
		// the same keys in US survey feet are a different system, never the international-foot one
		shorts[3076] = 9003;
		doubles[3086] = 1312333.3333333333;
		CrsIdentification us = GeoKeyCrs.Identify(Keys(shorts, doubles), "", out _);
		Assert.NotEqual("EPSG:2994", us.Crs);
	}

	[Fact]
	public void UserDefinedGeoKeysOfAMetreProjectionAreMatchedAndAnUnknownOneIsKept()
	{
		// UTM zone 10 north on WGS 84 written as transverse Mercator keys
		var shorts = new Dictionary<int, int> { [1024] = 1, [2048] = 32767, [2050] = 6326, [3072] = 32767, [3074] = 32767, [3075] = 1, [3076] = 9001 };
		var doubles = new Dictionary<int, double> { [3080] = -123.0, [3081] = 0.0, [3082] = 500000.0, [3083] = 0.0, [3092] = 0.9996, [2057] = 6378137.0, [2059] = 298.257223563 };
		CrsIdentification utm = GeoKeyCrs.Identify(Keys(shorts, doubles), "", out string why);
		Assert.True(utm.Matched, why);
		Assert.Equal("EPSG:32610", utm.Crs);
		// no registry entry has this central meridian: the definition is kept and works
		doubles[3080] = -122.123;
		CrsIdentification custom = GeoKeyCrs.Identify(Keys(shorts, doubles), "", out _);
		Assert.False(custom.Matched);
		ICrs crs = ModelCrs.TryResolve(custom.Crs);
		Assert.IsType<ProjectedCrs>(crs);
		var (x, y) = ModelCrs.FromLonLat(custom.Crs, -122.123, 0.0);
		Assert.Equal(500000.0, x, 3);
		Assert.Equal(0.0, y, 3);
	}

	[Fact]
	public void AGeoKeySetThatCannotBeBuiltSaysWhyInsteadOfGuessing()
	{
		var shorts = new Dictionary<int, int> { [1024] = 1, [3072] = 32767, [3075] = 99, [3076] = 9001 };
		var noEllipsoid = new Dictionary<int, int> { [1024] = 1, [3072] = 32767, [3075] = 1, [3076] = 9001 };
		Assert.Null(GeoKeyCrs.Identify(Keys(shorts, new Dictionary<int, double> { [2057] = 6378137.0, [2059] = 298.257 }), "", out string why));
		Assert.Contains("not implemented", why);
		Assert.Null(GeoKeyCrs.Identify(Keys(noEllipsoid, new Dictionary<int, double> { [3080] = 3.0 }), "", out string why2));
		Assert.Contains("ellipsoid", why2);
	}

	[Fact]
	public void TheDirectoryReaderFollowsTheOffsetsOfTheDoubleAndTextTags()
	{
		// (key, tag location, count, value): a short, a double at index 1 and a text of 4 characters (with its "|") at offset 3
		long[] dir = { 1, 1, 0, 3, 3072, 0, 1, 2994, 3078, 34736, 1, 1, 1026, 34737, 4, 3 };
		GeoKeyDirectory k = GeoKeyDirectory.Parse(dir, new[] { 1.0, 43.5 }, "ab|cde|f");
		Assert.Equal(2994, k.Short(3072));
		Assert.True(k.TryDouble(3078, out double v));
		Assert.Equal(43.5, v);
		Assert.Equal("cde", k.Text(1026));
	}

	[Fact]
	public void TheNamesOfTheSameDatumInEveryDialectAgree()
	{
		Assert.True(CrsIdentify.NameScore("GCS_North_American_1983_HARN D_North_American_1983_HARN", "NAD83(HARN) NAD83 (High Accuracy Reference Network)") >= 0.9);
		Assert.True(CrsIdentify.NameScore("D_North_American_1983", "NAD83 North American Datum 1983") >= 0.9);
		Assert.True(CrsIdentify.NameScore("GCS_North_American_1983_HARN", "NAD83") < CrsIdentify.NameScore("GCS_North_American_1983_HARN", "NAD83(HARN)"));
	}
}
