using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.City;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Residuals;

/// <summary>
/// R9: the city window offers coordinate systems for a point cloud whose files name none (a drop-down that still accepts typing). What is offered is decided by <see cref="CityCrsSuggestions"/>,
/// which needs no Rhino, so it is tested exactly here; that the dialog fills its list from it and that the command uses it are checked on the source (the dialog itself is Rhino-only).
/// </summary>
public sealed class CityCrsSuggestionTests
{
	/// <summary>The UTM system of a point worked out here from the definition, not from the library: zone from the longitude, 326xx north and 327xx south (exceptions of Norway and Svalbard left out: no test place is there).</summary>
	private static string Utm(double lat, double lon)
	{
		int zone = (int)Math.Floor((lon + 180.0) / 6.0) + 1;
		return "EPSG:" + (lat >= 0 ? "326" : "327") + zone.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
	}

	public static IEnumerable<object[]> Places()
	{
		yield return new object[] { "Utrecht", 52.0907, 5.1214, "EPSG:32631" };
		yield return new object[] { "Valparaiso", -33.05, -71.60, "EPSG:32719" };
		yield return new object[] { "Nairobi", -1.2921, 36.8219, "EPSG:32737" };
		yield return new object[] { "Kyoto", 35.0116, 135.7681, "EPSG:32653" };
		yield return new object[] { "Bern", 46.9480, 7.4474, "EPSG:32632" };
		yield return new object[] { "Austin", 30.2672, -97.7431, "EPSG:32614" };
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void ATypedPositionOffersTheUtmZoneOfThePlace(string place, double lat, double lon, string expected)
	{
		Assert.Equal(expected, Utm(lat, lon)); // the table agrees with the definition
		string text = lat.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + ", " + lon.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
		Assert.Equal(new[] { expected }, CityCrsSuggestions.For("", text, 0, 0));
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void WithoutAPositionTheEarthAnchorPointOfTheDocumentIsUsed(string place, double lat, double lon, string expected)
	{
		Assert.Equal(new[] { expected }, CityCrsSuggestions.For(null, null, lat, lon));
		Assert.Equal(new[] { expected }, CityCrsSuggestions.For("  ", "Some Town, Some Country", lat, lon)); // a name is not coordinates: the anchor decides
	}

	[Fact]
	public void TheSystemAlreadyNamedForTheModelComesFirstAndIsNotRepeated()
	{
		Assert.Equal(new[] { "EPSG:2056", "EPSG:32632" }, CityCrsSuggestions.For(" EPSG:2056 ", "46.9480, 7.4474", 0, 0));
		Assert.Equal(new[] { "EPSG:32632" }, CityCrsSuggestions.For("EPSG:32632", "46.9480, 7.4474", 0, 0));
		Assert.Equal(new[] { "EPSG:25832" }, CityCrsSuggestions.For("EPSG:25832", "", 0, 0)); // a named system alone: nothing is added
	}

	[Fact]
	public void ThePositionOfTheJobWinsOverTheAnchorAndNothingIsAssumedWhenThereIsNeither()
	{
		Assert.Equal(new[] { "EPSG:32631" }, CityCrsSuggestions.For("", "52.0907, 5.1214", 35.0116, 135.7681));
		Assert.Empty(CityCrsSuggestions.For("", "", 0, 0)); // an anchor at 0, 0 means it was never set
		Assert.Empty(CityCrsSuggestions.For(null, null, 0, 0));
		Assert.Empty(CityCrsSuggestions.For("", "Utrecht, Netherlands", 0, 0)); // a place name alone is not enough: the finder works it out elsewhere
		Assert.Empty(CityCrsSuggestions.For("", "", 123.0, 400.0)); // an impossible anchor offers nothing
	}

	[Fact]
	public void NoNationalSystemIsEverOfferedOnItsOwn()
	{
		// a place in every region of the world gives its UTM zone, never a grid of one country
		foreach (object[] p in Places())
		{
			foreach (string s in CityCrsSuggestions.For("", ((double)p[1]).ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + ", " + ((double)p[2]).ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture), 0, 0))
			{
				Assert.Matches("^EPSG:32[67][0-9]{2}$", s);
			}
		}
	}

	[Fact]
	public void TheDialogFillsItsDropDownFromTheSuggestionsAndTheCommandAsksTheHelper()
	{
		string dialog = SourceTree.Read("src/Terra.UI/Terra.UI/CityDialog.cs");
		Assert.Contains("new ComboBox { Text = _m.CrsText }", dialog);
		Assert.Contains("foreach (string suggestion in _m.CrsSuggestions)", dialog);
		Assert.Contains("crs.Items.Add(suggestion)", dialog);
		Assert.Contains("_m.CrsText = crs.Text", dialog); // typing is still possible and is what is used
		string command = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainCity.cs");
		Assert.Contains("CityCrsSuggestions.For(", command);
		Assert.Contains("model.CrsSuggestions.Add(suggestion)", command);
		// the command no longer decides anything itself
		Assert.DoesNotContain("AutoUtmId", command);
		// the model keeps the list, empty by default, and the text the person types stays empty by default (nothing is assumed)
		var model = new CityDialogModel(new Terra.Core.CityOptions());
		Assert.Empty(model.CrsSuggestions);
		Assert.Equal("", model.CrsText);
	}
}
