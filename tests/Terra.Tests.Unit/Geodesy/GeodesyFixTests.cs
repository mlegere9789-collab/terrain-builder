using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.Geodesy;

/// <summary>Regression tests of the geodesy findings F-03 (vertical units), F-12 (antimeridian), F-13 (UTM) of audit AUD-1 and the area-of-use helpers.</summary>
public class GeodesyFixTests
{
	private static JsonDocument Ref()
	{
		return JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Geodesy", "Data", "datum_reference_proj.json")));
	}

	private static string RepoFile(string relative)
	{
		string dir = AppContext.BaseDirectory;
		while (dir != null && !File.Exists(Path.Combine(dir, "Terrain.sln")))
		{
			dir = Path.GetDirectoryName(dir);
		}
		Assert.NotNull(dir);
		return Path.Combine(dir, relative.Replace('/', Path.DirectorySeparatorChar));
	}

	// ------------------------------------------------------------------ F-03 vertical units of the same datum

	private const double FtUs = 1200.0 / 3937.0;

	[Theory]
	[InlineData("EPSG:6339+5703", "EPSG:6339+6360", 1.0 / FtUs)]     // NAVD88 height (m) -> NAVD88 height (ftUS)
	[InlineData("EPSG:6339+5703", "EPSG:6339+8228", 1.0 / 0.3048)]   // -> NAVD88 height (ft)
	[InlineData("EPSG:6339+6360", "EPSG:6339+5703", FtUs)]           // ftUS -> m
	[InlineData("EPSG:6339+6360", "EPSG:6339+8228", FtUs / 0.3048)]  // ftUS -> ft
	public void SameVerticalDatum_OtherUnit_IsAPureScale_NoGridNeeded(string from, string to, double factor)
	{
		CrsTransformer t = CrsTransformer.Create(from, to);
		(double _, double _, double z) = t.Transform(600000.0, 4500000.0, 100.0);
		Assert.Equal(100.0 * factor, z, 6);
		(double _, double _, double zBack) = t.Inverse.Transform(600000.0, 4500000.0, z);
		Assert.Equal(100.0, zBack, 6);
		Assert.DoesNotContain(t.Notes, (string n) => n.Contains("Height conversion"));
	}

	[Fact]
	public void VerticalCrs_CarryTheirDatum_AndOnlyTheSameDatumIsAScale()
	{
		VerticalCrs navd = (VerticalCrs)CrsRegistry.Get("EPSG:5703");
		VerticalCrs navdFtUs = (VerticalCrs)CrsRegistry.Get("EPSG:6360");
		VerticalCrs ign69 = (VerticalCrs)CrsRegistry.Get("EPSG:5720");
		Assert.NotEqual("", navd.DatumId);
		Assert.Equal(navd.DatumId, navdFtUs.DatumId);
		Assert.NotEqual(navd.DatumId, ign69.DatumId);
		// two different datums still need a model: the message says so without naming another country's grid as the fix
		CrsException ex = Assert.Throws<CrsException>(() => CrsTransformer.Create("EPSG:6339+5703", "EPSG:2154+5720"));
		Assert.Contains("NAVD88", ex.Message);
	}

	[Fact]
	public void MissingHeightModel_MessageIsBuiltFromTheHeightSystem_AndReferencesFilesThatExist()
	{
		CrsException ex = Assert.Throws<CrsException>(() => CrsTransformer.Create("EPSG:4979", "EPSG:6339+5703"));
		Assert.Contains("NAVD88", ex.Message);
		Assert.Contains("EPSG:5703", ex.Message);
		Assert.DoesNotContain("IGN69 altitudes needs", ex.Message);
		Assert.DoesNotContain("place fr_ign_RAF20.tif", ex.Message);
		// QC-1 N-15 / N-20: an end user message names settings and options, not a programmer call or a repository path
		Assert.DoesNotContain("HeightModels.Register", ex.Message);
		Assert.DoesNotContain("docs/", ex.Message);
		Assert.DoesNotContain("ships only the French", ex.Message);
		Assert.Contains("--height-grid", ex.Message);
		Assert.True(File.Exists(RepoFile("docs/HEIGHT_GRIDS.md")), "the document about the height grids must exist");
		string doc = File.ReadAllText(RepoFile("docs/HEIGHT_GRIDS.md"));
		Assert.Contains("EGM2008", doc);
		Assert.Contains("NAVD88", doc);
		Assert.Contains("HeightModels.Register", doc);
		// the IGN grids that ship are real files of the repository
		Assert.True(File.Exists(RepoFile("src/Terra.Geodesy/fr_ign_RAF20.tif")));
		Assert.True(File.Exists(RepoFile("src/Terra.Geodesy/fr_ign_RAC23.tif")));
	}

	[Fact]
	public void French_IgnHeights_StillConvertWithTheBundledGrids()
	{
		CrsTransformer t = CrsTransformer.Create("EPSG:4979", "EPSG:2154+5720");
		(double _, double _, double h) = t.Transform(2.35, 48.85, 100.0);
		Assert.InRange(h, 56.0, 56.4);   // RAF20 zeta about 43.8 m at Paris
	}

	// ------------------------------------------------------------------ F-12 convergence at the antimeridian

	[Fact]
	public void GridConvergence_MatchesProj_AlsoAtTheAntimeridian()
	{
		using JsonDocument d = Ref();
		int n = 0;
		foreach (JsonElement c in d.RootElement.GetProperty("convergence").EnumerateArray())
		{
			string crs = "EPSG:" + c[0].GetInt32();
			double x = c[1].GetDouble(), y = c[2].GetDouble(), want = c[5].GetDouble();
			double got = ModelCrs.GridConvergenceDeg(crs, x, y);
			Assert.True(Math.Abs(got - want) < 2e-3, $"{crs} at lon {c[3]} lat {c[4]}: convergence {got:F6} but PROJ says {want:F6}");
			n++;
		}
		Assert.True(n >= 12);
	}

	[Fact]
	public void GridConvergence_JustWestAndEastOfTheAntimeridian_HaveOppositeSigns()
	{
		// EPSG:32660 at lon 179.9999999 (east of the zone-60 central meridian) and EPSG:32601 at -179.9999999 (west of the zone-1 one)
		double east = ModelCrs.GridConvergenceDeg("EPSG:32660", 636118.0655, 7323166.5118);
		double west = ModelCrs.GridConvergenceDeg("EPSG:32601", 363881.9345, 7323166.5118);
		Assert.Equal(2.741, east, 2);
		Assert.Equal(-2.741, west, 2);
	}

	// ------------------------------------------------------------------ F-13 UTM parsing

	private static IEnumerable<(string Label, int Zone, bool South, double E, double N, double Lon, double Lat)> UtmRef()
	{
		using JsonDocument d = Ref();
		foreach (JsonElement u in d.RootElement.GetProperty("utm").EnumerateArray())
		{
			int code = u[1].GetInt32();
			yield return (u[0].GetString(), code % 100, code >= 32700, u[2].GetDouble(), u[3].GetDouble(), u[4].GetDouble(), u[5].GetDouble());
		}
	}

	[Fact]
	public void UtmWithTheKeyword_ReadsTheHemisphere_InBothParsers_AndMatchesProj()
	{
		int n = 0;
		foreach (var u in UtmRef())
		{
			string text = $"UTM {u.Zone}{(u.South ? "S" : "N")} {u.E.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} {u.N.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}";
			PlaceFix p = PlaceParser.Parse(text);
			Assert.True(Math.Abs(p.Lon - u.Lon) < 2e-6 && Math.Abs(p.Lat - u.Lat) < 2e-6, u.Label + " (PlaceParser) " + text);
			LocationFix l = LocationParser.Parse(text);
			Assert.True(Math.Abs(l.Lon - u.Lon) < 2e-6 && Math.Abs(l.Lat - u.Lat) < 2e-6, u.Label + " (LocationParser) " + text);
			n++;
		}
		Assert.True(n >= 10);
	}

	[Fact]
	public void UtmWithABandLetter_IsCheckedAgainstTheBand()
	{
		foreach (var u in UtmRef())
		{
			char band = UtmZones.BandFor(u.Lat, u.Lon);
			string text = $"{u.Zone}{band} {u.E.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} {u.N.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}";
			PlaceFix p = PlaceParser.Parse(text);
			Assert.True(Math.Abs(p.Lon - u.Lon) < 2e-6 && Math.Abs(p.Lat - u.Lat) < 2e-6, u.Label + " " + text);
			LocationFix l = LocationParser.Parse(text);
			Assert.True(Math.Abs(l.Lat - u.Lat) < 2e-6, u.Label + " " + text);
		}
		// a band letter that does not fit the northing is refused
		Assert.False(PlaceParser.TryParse("37T 257422.439 1000000", out _, out Msg e1));
		Assert.Contains("band", e1.Evidence);
		Assert.False(LocationParser.TryParse("37T 257422.439 1000000", out _, out string e2));
		Assert.Contains("band", e2);
	}

	[Fact]
	public void NairobiWrittenTheNaturalWay_37S_IsTheSouthernHemisphere_WithANote()
	{
		// audit F-13: "37S 257000 9858000" was read as band S (northern hemisphere): latitude 87.49, longitude -21.07
		LocationFix l = LocationParser.Parse("37S 257000 9858000");
		Assert.InRange(l.Lat, -1.4, -1.2);
		Assert.InRange(l.Lon, 36.7, 36.9);
		Assert.Contains(l.Notes, (string n) => n.Contains("southern hemisphere") && n.Contains("37S"));
		PlaceFix p = PlaceParser.Parse("37S 257000 9858000");
		Assert.InRange(p.Lat, -1.4, -1.2);
		Assert.InRange(p.Lon, 36.7, 36.9);
		Assert.Contains("southern hemisphere", p.Label);
	}

	[Fact]
	public void ImpossibleNorthings_AreRejected_InBothParsers()
	{
		foreach (string text in new[] { "UTM 37N 257000 9858000", "37N 257000 9858000", "UTM 37 north 257000 9858000", "UTM 37 south 500000 1000000", "UTM 37S 500000 500000" })
		{
			Assert.False(LocationParser.TryParse(text, out _, out string e), "LocationParser accepted " + text);
			Assert.Contains("impossible", e);
			Assert.False(PlaceParser.TryParse(text, out _, out Msg m), "PlaceParser accepted " + text);
			Assert.Contains("impossible", m.Evidence);
		}
	}

	[Fact]
	public void AmbiguousLoneS_AsksInsteadOfGuessing()
	{
		// northing 4 000 000 is possible both as band S (32-40 N) and as the southern hemisphere (about 54 S)
		Assert.False(LocationParser.TryParse("37S 500000 4000000", out _, out string e));
		Assert.Contains("ambiguous", e);
		Assert.Contains("UTM 37 south", e);
		Assert.False(PlaceParser.TryParse("37S 500000 4000000", out _, out Msg m));
		Assert.Contains("ambiguous", m.Evidence);
		// the keyword removes the ambiguity: UTM 37S is the southern hemisphere
		Assert.Equal("UTM 37S", PlaceParser.Parse("UTM 37S 500000 4000000").Label);
	}

	[Fact]
	public void Mgrs_NeedsAFullGridReference_ZoneAndBandAloneAreNotMgrs()
	{
		Assert.False(Mgrs.LooksLikeMgrs("37S"));
		Assert.False(Mgrs.LooksLikeMgrs("37S 257000"));
		Assert.False(PlaceParser.TryParse("37S", out _, out _));
		Assert.True(Mgrs.LooksLikeMgrs("37MBU 12345 12345"));
		(double lat, double lon, double acc) = Mgrs.Parse("31UDQ 48251 11932");
		Assert.InRange(lat, 48.8, 48.9);
		Assert.InRange(lon, 2.29, 2.30);
		Assert.True(acc <= 1.0);
	}

	// ------------------------------------------------------------------ area of use helpers

	[Fact]
	public void OutsideAreaOfUse_FlagsALambert93PositionInChile_AndNotNairobiInUtm37S()
	{
		(double x, double y) = ModelCrs.FromLonLat("EPSG:2154", -71.6127, -33.0472);   // extrapolated far outside France
		Assert.True(ModelCrs.OutsideAreaOfUse("EPSG:2154", x, y, out string msg));
		Assert.Contains("RGF93", msg);
		Assert.False(ModelCrs.OutsideAreaOfUse("EPSG:32737", 257422.439, 9857710.268, out _));
		Assert.False(ModelCrs.OutsideAreaOfUse("EPSG:4326", 36.0, -1.0, out _));
	}

	[Fact]
	public void Geolocation_WorksForAChineseNationalGrid_AndStatesTheAccuracy()
	{
		(double lon, double lat) = ModelCrs.ToLonLat("EPSG:4548", 500000.0, 4059889.3721);
		Assert.Equal(117.0, lon, 6);
		Assert.Equal(36.67, lat, 6);
		double acc = ModelCrs.GeolocationAccuracyM("EPSG:4548", 500000.0, 4059889.3721);
		Assert.Equal(2.0, acc, 3);
		// a datum with no known shift: geolocation is still possible (ballpark) and says the accuracy is not stated
		(double lon2, double lat2) = ModelCrs.ToLonLat("EPSG:2327", 13500000.0, 4500000.0);
		Assert.True(lon2 > 70.0 && lon2 < 80.0);
		Assert.True(double.IsNaN(ModelCrs.GeolocationAccuracyM("EPSG:2327", 13500000.0, 4500000.0)));
	}
}
