using System;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m10: terra height and terra datumnotes say plainly which national registry they cover, and take any other system by name.</summary>
[Collection("Localization")]
public sealed class DatumCliTests
{
	[Fact]
	public void HeightWithoutAModelNamesTheModelThePlaceChoseAndHowToUseAnother()
	{
		(int code, string so, string se) = TestKit.RunTerra("height", "2.35", "48.85", "100");
		Assert.True(code == 0, so + se);
		Assert.Contains("Height system: EPSG:5720, model RAF20 (chosen by the place of the point", so);
		Assert.Contains("--model EPSG:n", so);
		Assert.Contains("zeta (", so);
		(int c2, string so2, _) = TestKit.RunTerra(true, "height", "2.35", "48.85", "100");
		Assert.Equal(0, c2);
		Assert.Contains("Système de hauteurs : EPSG:5720, modèle RAF20 (choisi selon le lieu du point", so2);
		Assert.Contains("--model EPSG:n", so2);
	}

	[Fact]
	public void AnotherHeightSystemIsAskedByNameAndRefusedPlainlyWhenNoGridIsRegisteredForIt()
	{
		(int code, string so, string se) = TestKit.RunTerra("height", "-71.6", "-33.05", "100", "--model", "EPSG:5703");
		Assert.Equal(2, code);
		Assert.Contains("No height model is available for EPSG:5703", se);
		Assert.Contains("--height-grid", se);
		// the named French system gives the same numbers as the default
		(int c3, string so3, _) = TestKit.RunTerra("height", "2.35", "48.85", "100", "--model", "EPSG:5720");
		(int c4, string so4, _) = TestKit.RunTerra("height", "2.35", "48.85", "100");
		Assert.Equal(0, c3);
		Assert.Equal(0, c4);
		Assert.Contains("Height system: EPSG:5720, from", so3);
		Assert.Equal(so3.Substring(so3.IndexOf("zeta", StringComparison.Ordinal)), so4.Substring(so4.IndexOf("zeta", StringComparison.Ordinal)));
	}

	[Fact]
	public void TheHelpLineSaysThePlaceDecidesAndNamesTheOptionForAnyOtherSystem()
	{
		(int code, string so, string se) = TestKit.RunTerra("help", "height");
		string all = so + se;
		Assert.Contains("--model EPSG:n", all);
		// the line does not present a country's system as the default of any place: the place decides (G-03)
		Assert.Contains("the place decides", all);
		Assert.DoesNotContain("French IGN69", all);
		Assert.DoesNotContain("France only", all);
		(int c2, string so2, string se2) = TestKit.RunTerra("help");
		Assert.Contains("terra grids", so2 + se2);
		(int c3, string so3, string se3) = TestKit.RunTerra("help", "datumnotes");
		Assert.Contains("--horizontal EPSG:n --vertical EPSG:n", so3 + se3);
	}

	[Fact]
	public void DatumnotesForYourOwnSystemsClaimsNothingAboutACountryAndTheDefaultAreTheGeneralNotes()
	{
		(int code, string so, string se) = TestKit.RunTerra("datumnotes", "--horizontal", "EPSG:32719", "--vertical", "EPSG:5703");
		Assert.True(code == 0, so + se);
		Assert.Contains("EPSG:32719", so);
		Assert.Contains("EPSG:5703", so);
		Assert.DoesNotContain("IGN", so);
		Assert.DoesNotContain("RAF20", so);
		Assert.DoesNotContain("Lambert-93", so);
		(int c2, string so2, _) = TestKit.RunTerra("datumnotes");
		Assert.Equal(0, c2);
		Assert.StartsWith("These are the general notes: they name no country", so2);
		(int c3, string so3, _) = TestKit.RunTerra(true, "datumnotes", "--lang", "fr");
		Assert.Equal(0, c3);
		Assert.StartsWith("Ce sont les notes générales : elles ne nomment aucun pays", so3);
	}
}
