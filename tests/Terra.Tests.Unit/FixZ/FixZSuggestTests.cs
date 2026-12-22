using System;
using System.Linq;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>
/// FIXZ-20..: "Suggest from the data". The numbers of a file that states no coordinate system, and the place when one is known, give the few registry systems in which those numbers land where the data should be.
/// Test cases rotate over places (Cambridge, Utrecht, Valparaiso, Nairobi, Kyoto); nothing is built in for any of them.
/// </summary>
public sealed class FixZSuggestTests
{
	private static (double X0, double X1, double Y0, double Y1) Box(string epsg, double lon, double lat, double half = 60.0)
	{
		ProjectedCrs crs = (ProjectedCrs)CrsRegistry.Get(epsg);
		double unit = crs.UnitToMetre;
		var (x, y, _) = CrsTransformer.Create("EPSG:4326", epsg).Transform(lon, lat);
		if (crs.AxisDirections.Length > 0 && (crs.AxisDirections[0] == 'N' || crs.AxisDirections[0] == 'S'))
		{
			// the transformer answers in the authority's axis order (northing first); a file stores easting first
			(x, y) = (y, x);
		}
		double h = half / unit;
		return (x - h, x + h, y - h, y + h);
	}

	[Theory]
	[InlineData("EPSG:2249", -71.1106, 42.3736, "usft")]   // Cambridge, Massachusetts: state plane in US survey feet
	[InlineData("EPSG:28992", 5.1214, 52.0907, "m")]       // Utrecht: RD New
	[InlineData("EPSG:32719", -71.6127, -33.0472, "m")]    // Valparaiso: UTM 19S
	[InlineData("EPSG:32737", 36.8219, -1.2921, "m")]      // Nairobi: UTM 37S
	[InlineData("EPSG:6674", 135.7681, 35.0116, "m")]      // Kyoto: JGD2011 plane zone VI
	public void WithThePlaceGiven_TheRightSystemIsAmongTheFirstFive_WithItsUnit(string epsg, double lon, double lat, string unit)
	{
		var b = Box(epsg, lon, lat);
		var s = CrsSuggest.Suggest(b.X0, b.X1, b.Y0, b.Y1, lat, lon);
		Assert.InRange(s.Count, 1, 5);
		CrsSuggestion hit = s.FirstOrDefault(x => x.Id == epsg || (x.Alternatives != null && x.Alternatives.Any(a => a.StartsWith(epsg + "  "))));
		Assert.NotNull(hit);
		Assert.Equal(unit, hit.UnitId);
		Assert.True(hit.DistanceKm < 1.5, epsg + " lands " + hit.DistanceKm + " km away");
		Assert.True(hit.PlaceMatched);
		Assert.All(s, x => Assert.True(x.DistanceKm <= CrsSuggest.DefaultRadiusKm));
	}

	private static bool Has(System.Collections.Generic.IEnumerable<CrsSuggestion> list, string id)
	{
		return list.Any(x => x.Id == id || (x.Alternatives != null && x.Alternatives.Any(a => a.StartsWith(id + "  "))));
	}

	[Fact]
	public void NumbersInFeetAreNotSuggestedAsMetres_AndTheOtherWayRound()
	{
		// the numbers of Cambridge in US survey feet are ~761,000 / 2,961,000: no metre-based system of Massachusetts can put them there
		var b = Box("EPSG:2249", -71.1106, 42.3736);
		var s = CrsSuggest.Suggest(b.X0, b.X1, b.Y0, b.Y1, 42.3736, -71.1106, 20);
		Assert.False(Has(s, "EPSG:26986"));
		Assert.Contains(s, x => x.UnitId == "usft");
		var m = Box("EPSG:26986", -71.1106, 42.3736);
		var sm = CrsSuggest.Suggest(m.X0, m.X1, m.Y0, m.Y1, 42.3736, -71.1106, 20);
		Assert.True(Has(sm, "EPSG:26986"));
		Assert.False(Has(sm, "EPSG:2249"));
	}

	[Fact]
	public void ANearbyButWrongPlace_DoesNotSuggestASystemThatLandsFarAway()
	{
		var b = Box("EPSG:28992", 5.1214, 52.0907);
		// the person typed Nairobi: nothing in the registry puts Dutch RD numbers in Kenya
		var s = CrsSuggest.Suggest(b.X0, b.X1, b.Y0, b.Y1, -1.2921, 36.8219);
		Assert.DoesNotContain(s, x => x.Id == "EPSG:28992");
		Assert.All(s, x => Assert.True(x.DistanceKm <= CrsSuggest.DefaultRadiusKm));
	}

	[Fact]
	public void WithoutAPlace_TheSuggestionsStillLandInsideTheirOwnAreaOfUse_AndSaySoByHavingNoDistance()
	{
		var b = Box("EPSG:2249", -71.1106, 42.3736);
		var s = CrsSuggest.Suggest(b.X0, b.X1, b.Y0, b.Y1, double.NaN, double.NaN);
		Assert.NotEmpty(s);
		Assert.All(s, x => { Assert.False(x.PlaceMatched); Assert.True(double.IsNaN(x.DistanceKm)); });
		Assert.Contains(s, x => x.Id.StartsWith("EPSG:2249") || x.Name.Contains("Massachusetts"));
	}

	[Fact]
	public void Nonsense_GivesNoSuggestionAndNoException()
	{
		Assert.Empty(CrsSuggest.Suggest(double.NaN, 1, 1, 2, 0, 0));
		Assert.Empty(CrsSuggest.Suggest(5, 1, 1, 2, 0, 0));
		Assert.Empty(CrsSuggest.Suggest(0, 1, 0, 1, 0, 0, max: 0));
	}

	[Theory]
	[InlineData("m", 1.0)]
	[InlineData("usft", 1200.0 / 3937.0)]
	[InlineData("US survey feet", 1200.0 / 3937.0)]
	[InlineData("ft", 0.3048)]
	[InlineData("international foot", 0.3048)]
	[InlineData("Metres", 1.0)]
	public void TheVerticalUnitNames_AreReadInAnyCase(string text, double metres)
	{
		Assert.True(VerticalUnitChoice.TryParse(text, out var c));
		Assert.Equal(metres, c.MetresPerUnit.Value, 12);
	}

	[Fact]
	public void TheDefaultUnitOfTheHeights_IsTheOneOfTheHorizontalSystem_AndAnEmptyNameIsNoUnit()
	{
		Assert.Equal("usft", VerticalUnitChoice.DefaultFor("EPSG:2249"));
		Assert.Equal("m", VerticalUnitChoice.DefaultFor("EPSG:26986"));
		Assert.Equal("", VerticalUnitChoice.DefaultFor("EPSG:999999"));
		Assert.False(VerticalUnitChoice.TryParse("", out _));
		Assert.False(VerticalUnitChoice.TryParse("furlongs", out _));
		Assert.True(VerticalUnitChoice.IsEllipsoidal("Ellipsoidal"));
	}
}

/// <summary>FIXZ-25..: the search box of the chooser: by name, code, country, state or zone, with the unit stated.</summary>
public sealed class FixZSearchTests
{
	[Theory]
	[InlineData("Massachusetts", "EPSG:2249", "usft")]
	[InlineData("Massachusetts Mainland ftUS", "EPSG:2249", "usft")]
	[InlineData("EPSG:2249", "EPSG:2249", "usft")]
	[InlineData("2249", "EPSG:2249", "usft")]
	[InlineData("UTM 19N", "EPSG:26919", "m")]
	[InlineData("UTM zone 37S", "EPSG:32737", "m")]
	[InlineData("Netherlands", "EPSG:28992", "m")]
	[InlineData("Kenya UTM 37S", "EPSG:32737", "m")]
	[InlineData("RD New", "EPSG:28992", "m")]
	public void TheSearchFindsTheSystem_ByNameCodeCountryStateOrZone_AndStatesTheUnit(string typed, string expected, string unit)
	{
		var found = Terra.AnyPlace.CrsSearch.Find(typed, 400);
		var hit = found.FirstOrDefault(f => f.Id == expected);
		Assert.True(hit != null, typed + " did not find " + expected + "; got " + string.Join(", ", found.Take(5).Select(f => f.Id)));
		Assert.Equal(unit, hit.UnitId);
		Assert.Contains(hit.Id, hit.Label(false));
	}

	[Fact]
	public void WithAPlace_TheSystemsThatCoverItComeFirst()
	{
		var found = Terra.AnyPlace.CrsSearch.Find("UTM zone", 40, 52.0907, 5.1214);
		Assert.True(found[0].ContainsPlace);
		Assert.Contains("31N", found[0].Name);
	}

	[Fact]
	public void NothingTypedGivesNothing_AndNonsenseGivesNothing()
	{
		Assert.Empty(Terra.AnyPlace.CrsSearch.Find(""));
		Assert.Empty(Terra.AnyPlace.CrsSearch.Find("qzxjv"));
	}
}
