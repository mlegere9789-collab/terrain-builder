using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.FixQ;

/// <summary>
/// Fix round Q, finding 2: Flora and Plants no longer call a latitude-only guess of the climate class (Koppen.FromLatitude is gone): the class is the one named, else the one of the bundled world map for the
/// place (latitude and longitude, threaded from the model's position to every caller), else the climate is "not known" (E1211) and a zone has to be chosen. A latitude is never enough.
/// </summary>
public sealed class FixQClimateTests
{
	private static string Repo(string relative) => File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, relative.Replace('/', Path.DirectorySeparatorChar)));

	[Fact]
	public void NoSourceFileCallsTheLatitudeOnlyGuessAnyMore()
	{
		string src = Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "src");
		foreach (string file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
		{
			if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
			{
				continue;
			}
			string text = File.ReadAllText(file);
			Assert.False(text.Contains("FromLatitude(") && !file.EndsWith("Climate.cs", StringComparison.Ordinal), file + " still calls FromLatitude");
		}
		Assert.DoesNotContain("static string FromLatitude", Repo("src/Terra.Flora/Terra.Flora/Climate.cs"));
		// the two assumed latitudes of 45 degrees of the flora edit and of the lawn preview are gone with it
		Assert.DoesNotContain(": 45.0", Repo("src/Terra.Plugin/Terra.Plugin/TerrainFloraEdit.cs"));
		Assert.DoesNotContain("? 45.0 :", Repo("src/Terra.UI/Terra.UI/FloraDialog.cs"));
		Assert.Contains("Koppen.ZoneAt(place.Latitude, place.Longitude)", Repo("src/Terra.Render/Terra.Render/DemoScene.cs"));
	}

	[Theory]
	[InlineData(-33.05, -71.62, "Csb")]    // Valparaiso (Chile): the band guess said Cfa
	[InlineData(-33.87, 151.2, "Cfa")]     // Sydney: the same latitude, another class
	[InlineData(52.09, 5.12, "Cfb")]       // Utrecht
	[InlineData(35.01, 135.77, "Cfa")]     // Kyoto
	[InlineData(30.27, -97.74, "Cfa")]     // Austin
	public void ThePlantsClimateOfASiteIsTheClassOfItsPlaceAndNotOfItsLatitude(double lat, double lon, string zone)
	{
		KoppenPresetClimate c = new KoppenPresetClimate(null, lat, lon);
		Assert.Equal(zone, c.Koppen);
		Assert.True(c.ZoneFromMap);
		Assert.Equal("preset-from-map", c.Source);
		Assert.Equal(zone, new ExplicitZoneClimate(8, null, lat, lon).Koppen);
		Assert.Equal(zone, SiteClimates.Resolve(null, 0, lat, lon).Koppen);
		Assert.Equal(zone, KoppenPresets.For(null, lat, lon).Zone);
	}

	[Fact]
	public void WithNoLongitudeAndNoClassTheClimateIsNotKnownAndThePlantsAskForAClass()
	{
		TerraException e1 = Assert.Throws<TerraException>(() => new KoppenPresetClimate(null, -33.05));
		Assert.Equal("E1211", e1.Msg.Code);
		Assert.Contains("never guessed from the latitude", e1.Msg.Fix);
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => new ExplicitZoneClimate(8, "", 40.0)).Msg.Code);
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => SiteClimates.Resolve(null, 0, 40.0, double.NaN)).Msg.Code);
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => KoppenPresets.For("nonsense", 40.0)).Msg.Code);
		// open sea has no class either
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => new KoppenPresetClimate(null, 20.0, -30.0)).Msg.Code);
		// a named class needs neither the longitude nor the map
		Assert.Equal("Csb", new KoppenPresetClimate("Csb", -33.05).Koppen);
		// no latitude at all is still the E1340 refusal
		Assert.Equal("E1340", Assert.Throws<TerraException>(() => new KoppenPresetClimate(null, double.NaN, 5.0)).Msg.Code);
		// the message exists in both languages
		Assert.Equal("Le climat du site n'est pas connu.", Localization.Table("fr")["msg.E1211.text"]);
		Assert.Equal("The climate of the site is not known.", Localization.Table("en")["msg.E1211.text"]);
	}

	[Fact]
	public void TheFloraLawnTakesItsClimateFromTheMapByLatitudeAndLongitudeOrFromANamedZoneAndRefusesToGuess()
	{
		List<Vec2> square = new List<Vec2> { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) };
		LawnSpec Spec(double lat, double lon, string zone) => new LawnSpec { Outer = square, Mix = LawnMix.Single("lolium-perenne"), MaxEdge = 3, Latitude = lat, Longitude = lon, Zone = zone };
		// Valparaiso: a dry-summer class from the map; Sydney, the same latitude: a humid one: the two plans differ
		LawnResult valparaiso = LawnBuilder.Build(Spec(-33.05, -71.62, ""));
		LawnResult sydney = LawnBuilder.Build(Spec(-33.87, 151.2, ""));
		Assert.NotEqual(valparaiso.Plan.AnnualDeficitMm, sydney.Plan.AnnualDeficitMm);   // the water deficit of the year follows the climate of the place
		// the latitude alone: refused with E1211
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => LawnBuilder.Build(Spec(-33.05, double.NaN, ""))).Msg.Code);
		// a named zone needs no longitude
		Assert.NotNull(LawnBuilder.Build(Spec(-33.05, double.NaN, "Csb")));
		// the open sea
		Assert.Equal("E1211", Assert.Throws<TerraException>(() => LawnBuilder.Build(Spec(20.0, -30.0, ""))).Msg.Code);
		// no latitude and no zone is still E1405
		Assert.Equal("E1405", Assert.Throws<TerraException>(() => LawnBuilder.Build(Spec(double.NaN, 5.0, ""))).Msg.Code);
	}

	[Fact]
	public void TheLongitudeTravelsWithTheSettingsTheRecordAndTheSite()
	{
		FloraSettings s = new FloraSettings();
		LawnSpec l = s.ToLawnSpec(52.09, new DateTime(2025, 6, 15), 5.12);
		Assert.Equal(5.12, l.Longitude);
		Assert.Equal(52.09, l.Latitude);
		LawnSpec none = s.ToLawnSpec(52.09, new DateTime(2025, 6, 15));
		Assert.True(double.IsNaN(none.Longitude));
		// the record keeps it and an old record (no longitude) still reads
		FloraRecord r = new FloraRecord { Kind = FloraKind.Lawn, Outer = new List<Vec2> { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10) }, Latitude = 52.09, Longitude = 5.12, Mix = "lolium-perenne:100" };
		string json = r.ToJson();
		Assert.Contains("\"lonSet\":true", json);
		FloraRecord back = FloraRecord.FromJson(json);
		Assert.Equal(5.12, back.Longitude);
		FloraRecord old = FloraRecord.FromJson(json.Replace(",\"lon\":5.12,\"lonSet\":true", ""));
		Assert.True(double.IsNaN(old.Longitude));
		Assert.Equal(52.09, old.Latitude);
		// the edit of a stored lawn gets the climate of its place
		LawnSpec spec = FloraEdit.ToSpec(back, null, double.NaN, new DateTime(2025, 6, 15));
		Assert.Equal(5.12, spec.Longitude);
		Assert.Equal("Cfb", FloraSite.Zone("", spec.Latitude, spec.Longitude));
		// the site: setting, then the model, then the earth anchor point (not the 0, 0 default)
		Assert.Equal(7.0, FloraSite.Longitude(7.0, 8.0, 9.0, 10.0));
		Assert.Equal(8.0, FloraSite.Longitude(double.NaN, 8.0, 9.0, 10.0));
		Assert.Equal(9.0, FloraSite.Longitude(double.NaN, double.NaN, 9.0, 10.0));
		Assert.True(double.IsNaN(FloraSite.Longitude(double.NaN, double.NaN, 0.0, 0.0)));
		Assert.True(double.IsNaN(FloraSite.Longitude(double.NaN, double.NaN, double.NaN, 10.0)));
	}

	[Fact]
	public void ThePlantingClimateCheckUsesThePlaceOfTheSite()
	{
		// an oak that the map says does not belong in a hot desert: the check names the zone read for the place (Dubai, BWh) and is silent when the zone is unknown
		Assert.Equal("BWh", FloraSite.Zone("", 25.2, 55.27));
		Assert.Equal("", FloraSite.Zone("", 25.2));
		Assert.Equal(Suitability.Related, SpeciesAdvisor.Rate(SpeciesLibrary.Get("quercus-robur"), FloraSite.Zone("", 25.2)));
	}
}
