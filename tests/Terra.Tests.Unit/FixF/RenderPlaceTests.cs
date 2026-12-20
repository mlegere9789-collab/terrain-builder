using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Render;
using Xunit;
using Cy = Terra.City;

namespace Terra.Tests.FixF;

/// <summary>QC-3 M5 and m13: terra render never lights a picture for a place nobody named. The place is typed, or found from the coordinate system of the city file, or the command refuses; a wrong zone, latitude or longitude is said to be wrong.</summary>
[Collection("Localization")]
public sealed class RenderPlaceTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-rp-" + Guid.NewGuid().ToString("N"));

	public RenderPlaceTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private static (int code, string stdout, string stderr) Run(params string[] args)
	{
		StringWriter o = new StringWriter(), e = new StringWriter();
		int rc = RenderCommandLine.Run(new[] { "render" }.Concat(args).ToArray(), o, e);
		return (rc, o.ToString(), e.ToString());
	}

	private static readonly string[] Tiny = { "--quality", "draft", "--width", "64", "--threads", "2" };

	/// <summary>A small city file (three buildings, about 60 m by 8 m) in <paramref name="crs"/> whose middle lies at the native position (<paramref name="nx"/>, <paramref name="ny"/>).</summary>
	private string CityAt(string name, string crs, double unitMetres, double nx, double ny)
	{
		Cy.CityModel m = new Cy.CityModel { Name = name, Crs = crs, HorizontalToMetre = unitMetres };
		for (int i = 0; i < 3; i++)
		{
			Cy.Polygon fp = new Cy.Polygon(new[] { new Cy.Pt(i * 20, 0), new Cy.Pt(i * 20 + 10, 0), new Cy.Pt(i * 20 + 10, 8), new Cy.Pt(i * 20, 8) });
			m.Objects.Add(new Cy.CityObject { Id = "B" + (i + 1), Kind = Cy.CityKind.Building, Footprint = fp, BaseZ = 10.0, Roof = Cy.RoofSpec.Flat(18.0, "parametric") });
		}
		// the middle of the footprints is local (25, 4)
		m.OriginX = nx * unitMetres - 25.0;
		m.OriginY = ny * unitMetres - 4.0;
		string path = Path.Combine(_dir, name + ".json");
		File.WriteAllText(path, Cy.CityModelIo.ToJson(m));
		return path;
	}

	private static (double lat, double lon) PlaceLine(string output)
	{
		Match m = Regex.Match(output, @"(?:latitude) (-?[0-9.]+), (?:longitude|longitude) (-?[0-9.]+)", RegexOptions.CultureInvariant);
		Assert.True(m.Success, "no place line in: " + output);
		return (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
	}

	[Fact]
	public void WithoutAPlaceTheDemoIsRefusedAndNoPlaceIsNamedOrUsed()
	{
		string png = Path.Combine(_dir, "none.png");
		(int code, string so, string se) = Run(new[] { "image", "--demo", "--out", png }.Concat(Tiny).ToArray());
		Assert.Equal(3, code);
		Assert.Contains("E1152", se);
		Assert.Contains("--lat", se);
		Assert.Contains("--place", se);
		Assert.False(File.Exists(png));
		string all = so + se;
		Assert.DoesNotContain("Zurich", all);
		Assert.DoesNotContain("46.95", all);
		Assert.DoesNotContain("Bern", all);
		Assert.DoesNotContain("I1089", all);
		// export and animate too, in French as well
		(int c2, string so2, string se2) = Run("export", "--format", "glb", "--out", Path.Combine(_dir, "x"));
		Assert.Equal(3, c2);
		Assert.Contains("E1152", se2);
		Assert.Empty(Directory.GetFiles(_dir, "x.*"));
		(int c3, _, string se3) = Run("animate", "--kind", "turntable", "--frames", "2", "--out", Path.Combine(_dir, "anim"));
		Assert.Equal(3, c3);
		Assert.Contains("E1152", se3);
		(int c4, _, string se4) = Run("image", "--french", "--demo", "--out", png);
		Assert.Equal(3, c4);
		Assert.Contains("E1152", se4);
		Assert.Contains("BLOCAGE", se4);
		Assert.Contains("lieu", se4);
	}

	[Fact]
	public void TheCommandLineSourceHoldsNoDefaultPlaceAtAll()
	{
		string src = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src/Terra.Render/Terra.Render/RenderCommandLine.cs"));
		foreach (string banned in new[] { "46.95", "7.45", "Zurich", "Bern", "540.0" })
		{
			Assert.DoesNotContain(banned, src);
		}
	}

	[Fact]
	public void ATypedPlaceIsUsedAndTheLineThatSaysSoNamesTheZoneAndTheMoment()
	{
		(int code, string so, string se) = Run(new[] { "image", "--demo", "--lat", "-1.29", "--lon", "36.82", "--date", "2026-03-20", "--time", "12:00", "--out", Path.Combine(_dir, "nairobi.png") }.Concat(Tiny).ToArray());
		Assert.True(code == 0, so + se);
		(double lat, double lon) = PlaceLine(so);
		Assert.Equal(-1.29, lat, 3);
		Assert.Equal(36.82, lon, 3);
		Assert.Contains("given by you", so);
		Assert.Contains("Africa/Nairobi", so);
		Assert.Contains("2026-03-20 12:00", so);
		Assert.DoesNotContain("Zurich", so + se);
		// --place says the same
		(int c2, string so2, string se2) = Run(new[] { "image", "--demo", "--place", "-1.29, 36.82", "--date", "2026-03-20", "--time", "12:00", "--out", Path.Combine(_dir, "nairobi2.png") }.Concat(Tiny).ToArray());
		Assert.True(c2 == 0, so2 + se2);
		Assert.Equal(File.ReadAllBytes(Path.Combine(_dir, "nairobi.png")), File.ReadAllBytes(Path.Combine(_dir, "nairobi2.png")));
		(int c3, string so3, _) = Run(new[] { "image", "--french", "--demo", "--lat", "52.09", "--lon", "5.12", "--out", Path.Combine(_dir, "utrecht.png") }.Concat(Tiny).ToArray());
		Assert.Equal(0, c3);
		Assert.Contains("Lieu : latitude 52.09, longitude 5.12 (donné par vous)", so3);
		Assert.Contains("Europe/Amsterdam", so3);
	}

	public static IEnumerable<object[]> Cities()
	{
		// name, crs, metres per unit, native x, native y, expected latitude, expected longitude, expected zone  (native positions computed with pyproj from the lat/lon)
		yield return new object[] { "newyork", "EPSG:2263", 1200.0 / 3937.0, 987021.6, 205235.4, 40.73, -73.99, "America/New_York" };
		yield return new object[] { "utrecht", "EPSG:28992", 1.0, 136687.5, 455782.6, 52.09, 5.12, "Europe/Amsterdam" };
		yield return new object[] { "nairobi", "EPSG:32737", 1.0, 257422.8, 9857312.1, -1.29, 36.82, "Africa/Nairobi" };
		yield return new object[] { "valparaiso", "EPSG:32719", 1.0, 255353.8, 6340118.2, -33.05, -71.62, "America/Santiago" };
		yield return new object[] { "kyoto", "EPSG:32653", 1.0, 570256.0, 3874422.9, 35.01, 135.77, "Asia/Tokyo" };
		yield return new object[] { "austin", "EPSG:2277", 1200.0 / 3937.0, 3115180.9, 10071477.0, 30.27, -97.74, "America/Chicago" };
	}

	[Theory]
	[MemberData(nameof(Cities))]
	public void ACityFileWithANamedSystemGivesItsOwnPlace(string name, string crs, double unit, double nx, double ny, double lat, double lon, string zone)
	{
		string city = CityAt(name, crs, unit, nx, ny);
		string png = Path.Combine(_dir, name + ".png");
		(int code, string so, string se) = Run(new[] { "image", "--city", city, "--date", "2026-06-21", "--time", "12:00", "--out", png }.Concat(Tiny).ToArray());
		Assert.True(code == 0, so + se);
		(double gotLat, double gotLon) = PlaceLine(so);
		Assert.InRange(gotLat, lat - 0.02, lat + 0.02);
		Assert.InRange(gotLon, lon - 0.02, lon + 0.02);
		Assert.Contains("found from the coordinate system of the city file", so);
		// the zone is the one of the nearest known place: it need not carry the expected name, but it must keep the same time as the expected zone at that moment
		Match zm = Regex.Match(so, "time zone ([^;]+);", RegexOptions.CultureInvariant);
		Assert.True(zm.Success, so);
		long when = Terra.Sun.SunTime.ToUnix(new DateTime(2026, 6, 21, 12, 0, 0));
		Assert.Equal(Terra.Sun.TimeZoneDb.Find(zone).OffsetAt(when), Terra.Sun.TimeZoneDb.Find(zm.Groups[1].Value.Trim()).OffsetAt(when));
		Assert.True(File.Exists(png));
		Assert.DoesNotContain("Zurich", so + se);
	}

	[Fact]
	public void ThePlaceFoundFromTheModelMovesTheSunAndATypedPlaceWins()
	{
		string city = CityAt("sunmove", "EPSG:32719", 1.0, 255353.8, 6340118.2);
		// Valparaiso on 21 June at 15:00 local: the sun is low in the north (southern winter)
		RenderScene fromModel = SceneSource.FromCity(city, new PlaceRequest { Latitude = double.NaN, Longitude = double.NaN, Local = new DateTime(2026, 6, 21, 15, 0, 0) }, QualityPlan.Create(QualityPreset.Draft, 64, 36), new List<Msg>());
		Assert.Equal("model", fromModel.Place.Basis);
		Assert.InRange(fromModel.Place.Latitude, -33.1, -33.0);
		Assert.True(fromModel.Place.SunElevationDeg > 0 && fromModel.Place.SunElevationDeg < 30, "elevation " + fromModel.Place.SunElevationDeg);
		Assert.True(fromModel.Place.SunAzimuthDeg > 300 || fromModel.Place.SunAzimuthDeg < 60, "azimuth " + fromModel.Place.SunAzimuthDeg);
		// a typed place wins over the one of the file
		RenderScene typed = SceneSource.FromCity(city, new PlaceRequest { Latitude = 52.09, Longitude = 5.12, TimeZone = "Europe/Amsterdam", Local = new DateTime(2026, 6, 21, 15, 0, 0) }, QualityPlan.Create(QualityPreset.Draft, 64, 36), new List<Msg>());
		Assert.Equal("typed", typed.Place.Basis);
		Assert.Equal(52.09, typed.Place.Latitude, 3);
	}

	[Fact]
	public void ACityFileThatNamesNoSystemNeedsAPlaceAndSaysSoWithItsFileName()
	{
		string city = CityAt("nocrs", "", 1.0, 100, 100);
		string png = Path.Combine(_dir, "nocrs.png");
		(int code, string so, string se) = Run(new[] { "image", "--city", city, "--out", png }.Concat(Tiny).ToArray());
		Assert.Equal(3, code);
		Assert.Contains("E1152", se);
		Assert.Contains("nocrs.json", se);
		Assert.DoesNotContain("E1080", so + se);
		Assert.False(File.Exists(png));
		// typed, it renders
		(int ok, string so2, string se2) = Run(new[] { "image", "--city", city, "--lat", "35.01", "--lon", "135.77", "--out", png }.Concat(Tiny).ToArray());
		Assert.True(ok == 0, so2 + se2);
		// a system that is not known: the same refusal, naming the system
		string odd = CityAt("oddcrs", "EPSG:99999999", 1.0, 100, 100);
		(int c3, _, string se3) = Run(new[] { "image", "--city", odd, "--out", png }.Concat(Tiny).ToArray());
		Assert.Equal(3, c3);
		Assert.Contains("E1152", se3);
		Assert.Contains("oddcrs.json", se3);
	}

	[Theory]
	[InlineData("Foo/Bar")]
	[InlineData("Europe/Zurichh")]
	[InlineData("Narnia")]
	public void AnUnknownTimeZoneIsRejectedByNameAndNotReplaced(string zone)
	{
		string png = Path.Combine(_dir, "tz.png");
		(int code, string so, string se) = Run(new[] { "image", "--demo", "--lat", "46.95", "--lon", "7.45", "--tz", zone, "--out", png }.Concat(Tiny).ToArray());
		Assert.Equal(3, code);
		Assert.Contains("E1153", se);
		Assert.Contains("\"" + zone + "\"", se);
		Assert.DoesNotContain("W1100", so + se);
		Assert.DoesNotContain("I1089", so);
		Assert.False(File.Exists(png));
		(int c2, _, string se2) = Run(new[] { "image", "--french", "--demo", "--lat", "46.95", "--lon", "7.45", "--tz", zone, "--out", png }.Concat(Tiny).ToArray());
		Assert.Equal(3, c2);
		Assert.Contains("fuseau horaire", se2);
		// an offset and a real zone are accepted
		Assert.Equal(0, Run(new[] { "image", "--demo", "--lat", "46.95", "--lon", "7.45", "--tz", "UTC+05:30", "--out", png }.Concat(Tiny).ToArray()).code);
		Assert.Equal(0, Run(new[] { "image", "--demo", "--lat", "-33.05", "--lon", "-71.6", "--tz", "America/Santiago", "--out", png }.Concat(Tiny).ToArray()).code);
	}

	[Theory]
	[InlineData("--lat", "95", "7", "E1154")]
	[InlineData("--lat", "-90.5", "7", "E1154")]
	[InlineData("--lon", "400", "7", "E1154")]
	[InlineData("--lon", "-180.01", "7", "E1154")]
	public void ALatitudeOrLongitudeOutsideTheEarthIsSaidToBeSoAndNothingElseIsReported(string option, string value, string other, string code)
	{
		string[] place = option == "--lat" ? new[] { "--lat", value, "--lon", other } : new[] { "--lat", other, "--lon", value };
		(int rc, string so, string se) = Run(new[] { "image", "--demo", "--out", Path.Combine(_dir, "bad.png") }.Concat(place).Concat(Tiny).ToArray());
		Assert.Equal(3, rc);
		Assert.Contains(code, se);
		Assert.Contains(option + " " + double.Parse(value, CultureInfo.InvariantCulture).ToString("0.######", CultureInfo.InvariantCulture), se);
		Assert.DoesNotContain("E1080", so + se);
		Assert.DoesNotContain("E1104", so + se);
		Assert.False(File.Exists(Path.Combine(_dir, "bad.png")));
		(int rc2, _, string se2) = Run(new[] { "image", "--french", "--demo", "--out", Path.Combine(_dir, "bad.png") }.Concat(place).Concat(Tiny).ToArray());
		Assert.Equal(3, rc2);
		Assert.Contains("hors de la Terre", se2);
		// the borders themselves are fine
		Assert.Equal(0, Run(new[] { "image", "--demo", "--lat", "90", "--lon", "180", "--out", Path.Combine(_dir, "pole.png") }.Concat(Tiny).ToArray()).code);
	}

	[Fact]
	public void OnlyOneOfLatitudeAndLongitudeIsRefusedNamingTheMissingOne()
	{
		(int rc, _, string se) = Run(new[] { "image", "--demo", "--lat", "10", "--out", Path.Combine(_dir, "half.png") }.Concat(Tiny).ToArray());
		Assert.Equal(3, rc);
		Assert.Contains("E1152", se);
		Assert.Contains("--lon", se);
		(int rc2, _, string se2) = Run(new[] { "image", "--demo", "--lat", "north", "--lon", "1", "--out", Path.Combine(_dir, "half.png") }.Concat(Tiny).ToArray());
		Assert.Equal(2, rc2);
		Assert.Contains("--lat", se2);
		Assert.Contains("north", se2);
	}
}
