using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Env;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixA;

/// <summary>AUD-3 M1, M2 and AUD-4 F2, F16, AUD-1 F-08, F-11: positions are never read as Lambert-93 by default; the Env cache only touches its own files.</summary>
public class FixLocationAndCacheTests
{
	[Theory]
	[InlineData("-1.2921, 36.8219", "EPSG:32737")]
	[InlineData("-33.0472 -71.6127", "EPSG:32719")]
	[InlineData("35.0116, 135.7681", "EPSG:32653")]
	[InlineData("52.0907 5.1214", "EPSG:32631")]
	[InlineData("30.2672, -97.7431", "EPSG:32614")]
	[InlineData("46.9480, 7.4474", "EPSG:32632")]
	public void ALatLonPositionBuildsTheAreaInItsOwnUtmZone(string text, string expectedCrs)
	{
		LocationFix fix = LocationParser.Parse(text);
		Assert.Equal(expectedCrs, fix.Crs);
		Assert.DoesNotContain("Lambert", fix.Description);
		Aoi aoi = fix.ToAoi(100, 100);
		Assert.Equal(100, aoi.XMax - aoi.XMin, 6);
		// the area centre converts back to the typed position
		(double lon, double lat) = ModelCrs.ToLonLat(fix.Crs, (aoi.XMin + aoi.XMax) / 2, (aoi.YMin + aoi.YMax) / 2);
		Assert.Equal(fix.Lat, lat, 6);
		Assert.Equal(fix.Lon, lon, 6);
		// UTM eastings and northings, not a cone far away
		Assert.InRange(aoi.XMin, 100000, 900000);
		Assert.InRange(Math.Abs(aoi.YMin), 0, 10000000);
	}

	[Fact]
	public void LambertNumbersAreOnlyAnExtraForAPlaceInFrance()
	{
		LocationFix nairobi = LocationParser.Parse("-1.2921, 36.8219");
		Assert.True(double.IsNaN(nairobi.X));
		Assert.False(nairobi.InMetropolitanFrance);
		LocationFix paris = LocationParser.Parse("48.8566, 2.3522");
		Assert.True(paris.InMetropolitanFrance);
		Assert.InRange(paris.X, 600000, 700000);
		Assert.StartsWith("EPSG:326", paris.Crs);
	}

	[Fact]
	public void ABarePairOfBigNumbersIsNeverAssumedToBeANationalGrid()
	{
		Assert.False(LocationParser.TryParse("1059262 6305777", out _, out string error));
		Assert.DoesNotContain("France", error);
		Assert.Contains("coordinate system", error);
		Assert.False(LocationParser.TryParse("E 263000 N 6370000", out _, out _));
		// with the model's system named, the pair is read in it (a UTM 19S model in Chile)
		LocationFix f = LocationParser.Parse("263000 6370000", "EPSG:32719");
		Assert.Equal("EPSG:32719", f.Crs);
		Assert.InRange(f.Lat, -33.1, -32.7);
		Assert.InRange(f.Lon, -72.0, -71.0);
		Assert.Equal(263000, f.ToAoi(10, 10).XMin + 5, 6);
		// a model in Nairobi (UTM 37S) is read there, not in France
		LocationFix n = LocationParser.Parse("257000 9858000", "EPSG:32737");
		Assert.InRange(n.Lat, -1.5, -1.0);
		// a system that is in degrees cannot take metres
		Assert.False(LocationParser.TryParse("263000 6370000", out _, out _, "EPSG:4326"));
		// explicit systems still work without any hint
		Assert.True(LocationParser.TryParse("EPSG:32631 500000 5770000", out LocationFix e, out _));
		Assert.Equal("EPSG:32631", e.Crs);
		Assert.True(LocationParser.TryParse("Lambert-93 1059262 6305777", out LocationFix l, out _));
		Assert.Equal("EPSG:2154", l.Crs);
		Assert.True(l.InMetropolitanFrance);
	}

	[Fact]
	public void TheAreaCanBeBuiltInTheModelsOwnSystemWhenOneIsNamed()
	{
		LocationFix fix = LocationParser.Parse("-33.0472 -71.6127");
		Aoi inModel = fix.ToAoi(100, 100, "AOI", "EPSG:32719");
		Assert.InRange(inModel.XMin, 250000, 280000);
		Aoi other = fix.ToAoi(100, 100, "AOI", "EPSG:32718");
		Assert.NotEqual(inModel.XMin, other.XMin);
	}

	[Fact]
	public void TheEarthAnchorNoteIsWrittenFromTheModelsSystemNotFromFrance()
	{
		string nairobi = ModelCrs.AnchorDatumNote("EPSG:32737");
		Assert.DoesNotContain("France", nairobi);
		Assert.DoesNotContain("RGF93", nairobi);
		Assert.Contains("32737", nairobi + ModelCrs.Describe("EPSG:32737"));
		Assert.Contains("France", ModelCrs.AnchorDatumNote("EPSG:2154"));
		EarthAnchorData a = ModelCrs.EarthAnchor("EPSG:32737", 257000, 9858000);
		Assert.DoesNotContain("France", a.ToString());
	}

	private static EnvCacheEntry Entry(string url)
	{
		return new EnvCacheEntry { ProviderId = "p", Url = url, Body = "{\"a\":1}", RetrievedUtc = "2026-12-01T10:00:00Z" };
	}

	[Fact]
	public void TheEnvCacheNeverCountsPrunesOrClearsFilesItDidNotWrite()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixa-cache-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(dir, "my-project"));
		string[] foreign =
		{
			Path.Combine(dir, "my-project", "settings.json"),
			Path.Combine(dir, "report_site.json"),
			Path.Combine(dir, "site-report-2026-12-01.json"),
			Path.Combine(dir, "ab", "notes.json"),
			Path.Combine(dir, "ab", new string('a', 64) + ".json") // looks like an entry but is not one
		};
		Directory.CreateDirectory(Path.Combine(dir, "ab"));
		foreach (string f in foreign)
		{
			File.WriteAllText(f, "{\"keep\":\"me\"}");
		}
		try
		{
			EnvCache c = new EnvCache(dir);
			Assert.Equal(0, c.Count());
			Assert.Equal(0, c.Prune(0));
			Assert.Equal(0, c.Clear());
			Assert.All(foreign, f => Assert.True(File.Exists(f), f));
			// its own entries are counted, pruned and cleared as before, still without touching the others
			c.Put(Entry("https://api.open-meteo.com/v1/forecast?latitude=1&longitude=2"));
			c.Put(Entry("https://api.open-meteo.com/v1/forecast?latitude=3&longitude=4"));
			Assert.Equal(2, c.Count());
			Assert.Equal(1, c.Prune(c.SizeBytes() - 1));
			Assert.Equal(1, c.Count());
			Assert.Equal(1, c.Clear());
			Assert.Equal(0, c.Count());
			Assert.All(foreign, f => Assert.True(File.Exists(f), f));
			Assert.True(File.Exists(Path.Combine(dir, EnvCache.MarkerName)));
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void AUtmZoneLetterSIsNeverGuessedWhenBothReadingsArePossible()
	{
		// F16: S is the southern hemisphere ("UTM 53S") but also latitude band S; Kyoto's numbers fit both, so the plug-in asks
		Assert.False(PlaceParser.TryParse("53S 500000 4000000", out _, out Msg error));
		Assert.Equal("E1040", error.Code);
		Assert.Contains("ambiguous", error.Evidence);
		Assert.Contains("north", error.Evidence);
		// with the word UTM the letter is the hemisphere, and the words give the same position
		PlaceFix s = PlaceParser.Parse("UTM 53S 500000 4000000");
		Assert.True(s.Lat < 0);
		PlaceFix w = PlaceParser.Parse("UTM 53 south 500000 4000000");
		Assert.Equal(s.Lat, w.Lat, 9);
		PlaceFix north = PlaceParser.Parse("UTM 53 north 500000 4000000");
		Assert.InRange(north.Lat, 35.5, 36.5);
		// the other letters are latitude bands and are checked against the position
	}
}
