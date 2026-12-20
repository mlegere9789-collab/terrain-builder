using System;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m10: terra height and terra datumnotes say plainly which national registry they cover, and take any other system by name.</summary>
[Collection("Localization")]
public sealed class DatumCliTests
{
	[Fact]
	public void HeightWithoutAModelNamesTheFrenchSystemItUsesAndSaysItIsTheOnlyOneShipped()
	{
		(int code, string so, string se) = TestKit.RunTerra("height", "2.35", "48.85", "100");
		Assert.True(code == 0, so + se);
		Assert.Contains("Height system: EPSG:5720 (IGN69)", so);
		Assert.Contains("only height grids that ship with the program are the French ones", so);
		Assert.Contains("--model EPSG:n", so);
		Assert.Contains("zeta (", so);
		(int c2, string so2, _) = TestKit.RunTerra(true, "height", "2.35", "48.85", "100");
		Assert.Equal(0, c2);
		Assert.Contains("Système de hauteurs : EPSG:5720 (IGN69)", so2);
		Assert.Contains("seules grilles de hauteurs fournies", so2);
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
	public void TheHelpLineNamesTheFrenchDefaultAndTheOptionForAnyOtherSystem()
	{
		(int code, string so, string se) = TestKit.RunTerra("help", "height");
		string all = so + se;
		Assert.Contains("--model EPSG:n", all);
		// QC-6 m-3: the line no longer presents the French system as the default of any place: it says the grids that come with Terra serve France only
		Assert.Contains("France only", all);
		Assert.DoesNotContain("French IGN69", all);
		(int c2, string so2, string se2) = TestKit.RunTerra("help");
		Assert.Contains("French IGN69", so2 + se2);
		(int c3, string so3, string se3) = TestKit.RunTerra("help", "datumnotes");
		Assert.Contains("--horizontal EPSG:n --vertical EPSG:n", so3 + se3);
	}

	[Fact]
	public void DatumnotesForYourOwnSystemsClaimsNothingAboutACountryAndTheDefaultSaysItIsTheFrenchExample()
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
		Assert.StartsWith("These notes are for the French example", so2);
		(int c3, string so3, _) = TestKit.RunTerra(true, "datumnotes", "--lang", "fr");
		Assert.Equal(0, c3);
		Assert.StartsWith("Ces notes concernent l'exemple français", so3);
	}
}
