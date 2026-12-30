using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>The small pieces behind the QC-6 fixes, each with exact expected values.</summary>
[Xunit.Collection("Localization")]
public sealed class FixKUnitTests
{
	[Theory]
	[InlineData("EPSG:32735", "EPSG:32735", false)]
	[InlineData("epsg:26986", "EPSG:26986", false)]
	[InlineData("EPSG:2056", "EPSG:2056", false)]
	[InlineData("EPSG:4326", "EPSG:4326", true)]
	[InlineData("EPSG:2154@m", "EPSG:2154", false)]
	[InlineData("EPSG:2154+5720", "EPSG:2154", false)]
	[InlineData("UTM 18N", "EPSG:32618", false)]
	[InlineData("", "", false)]
	public void TheShortLabelOfACoordinateSystemIsItsRegistryCode(string id, string text, bool geographic)
	{
		CrsShortLabel.Info info = CrsShortLabel.Of(id);
		Assert.Equal(text, info.Text);
		Assert.Equal(geographic, info.Geographic);
	}

	[Fact]
	public void ACustomSystemHasItsShortNameOrTheWordCustomAndNeverAPlace()
	{
		string proj = CrsShortLabel.Of("+proj=utm +zone=18 +datum=WGS84 +units=m +no_defs").Text;
		Assert.True(proj.Length > 0 && proj.Length <= CrsShortLabel.MaxLength, proj);
		Assert.DoesNotContain("+proj", proj);
		Assert.Equal(CrsShortLabel.Custom, CrsShortLabel.Of("PROJCS[\"" + new string('x', 60) + "\",GEOGCS[\"g\"]]").Text);
		Assert.Equal(CrsShortLabel.Custom, CrsShortLabel.Of("a=b(c)").Text);
		Assert.Equal("my local grid", CrsShortLabel.Of("my local grid").Text);
	}

	[Fact]
	public void TheCoordinatesAreEngravedAsEastingAndNorthingOrAsLongitudeAndLatitude()
	{
		Assert.Equal("E 420060.00 N 7210040.00 EPSG:32735", CrsShortLabel.Coordinates(CrsShortLabel.Of("EPSG:32735"), 420060.0, 7210040.0));
		Assert.Equal("lon 5.12140 lat 52.09070 EPSG:4326", CrsShortLabel.Coordinates(CrsShortLabel.Of("EPSG:4326"), 5.1214, 52.0907));
		Assert.Equal("E 1.00 N 2.00", CrsShortLabel.Coordinates(CrsShortLabel.Of(""), 1.0, 2.0));
	}

	[Fact]
	public void TheLabelTextHoldsOnlyCharactersTheEngravingFontCanDraw()
	{
		Assert.Equal("EPSG:32735", BaseLabels.Printable("EPSG:32735"));
		Assert.Equal("My grid", BaseLabels.Printable("My \u2603grid".Replace("\u2603", "")));
		Assert.DoesNotContain("\u2603", BaseLabels.Printable("a\u2603b"));
		Assert.Equal("E 1.00 N 2.00 EPSG:3857", BaseLabels.CoordinateText(1.0, 2.0, "EPSG:3857"));
		Assert.Equal("E 1.00 N 2.00", BaseLabels.CoordinateText(1.0, 2.0));
		Assert.DoesNotContain("L93", BaseLabels.CoordinateText(1.0, 2.0));
	}

	[Fact]
	public void TheFrenchNumberFormatHasADecimalCommaAndANoBreakSpace()
	{
		Assert.Equal("2\u00a0025", FrFormat.Count(2025));
		Assert.Equal("1\u00a0000\u00a0000", FrFormat.Count(1000000));
		Assert.Equal("0,60", FrFormat.Number(0.6, "F2"));
		Assert.Equal("33,1 %", FrFormat.Number(0.331, "P1"));
		int n = 2025;
		double d = 0.5;
		Assert.Equal("2\u00a0025 nœuds, 0,5 s", FrFormat.Invariant($"{n:N0} nœuds, {d:0.###} s"));
		Assert.Equal("-1,5E-005", FrFormat.Number(-1.5e-5, "0.0E+000"));
		Assert.Equal("2\u00a0025", FrFormat.FromInvariantNumber("2,025"));
		Assert.Equal("0,60", FrFormat.FromInvariantNumber("0.60"));
		Assert.Equal("-1\u00a0234,5", FrFormat.FromInvariantNumber("-1,234.5"));
		Assert.Equal("abc", FrFormat.FromInvariantNumber("abc"));
		Assert.Equal("12 m", FrFormat.FromInvariantNumber("12 m"));
	}

	[Fact]
	public void TheNumberFormatOfTheRunFollowsTheLanguage()
	{
		bool old = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Equal("0.60", 0.6.ToString("F2", FrFormat.RunCulture));
			Localization.French = true;
			Assert.Equal("0,60", 0.6.ToString("F2", FrFormat.RunCulture));
			Assert.Equal("0,5 s", FrFormat.ForRun($"{0.5:0.###} s"));
		}
		finally { Localization.French = old; }
	}

	[Fact]
	public void TheFrenchOfTheSolidMeasurementKeepsEveryNumberAndTranslatesTheSentences()
	{
		string fr = SolidTextFr.Rules("1,234 floor faces, 5 not on a whole number of 0.5 sheets above the base elevation");
		Assert.Equal("1\u00a0234 faces de plancher, dont 5 ne sont pas à un nombre entier de feuilles de 0,5 au-dessus de l'altitude de la base", fr);
		Assert.Equal("la coque n'a pas la disposition d'une surface supérieure suivie de sa copie décalée", SolidTextFr.Rules("the shell does not have the layout of a top surface followed by its offset copy"));
		Assert.StartsWith("fond plat : prismes entre le terrain", SolidTextFr.Method("flat base: prisms between the terrain and the base elevation; area = top (Heron) + wall trapezoids + projected footprint"));
		Assert.Equal("2\u00a0000 décalages d'exactement l'épaisseur 0,5 le long des normales exactes aux sommets, aucun inversé", SolidTextFr.Rules("2,000 offsets of exactly the thickness 0.5 along the exact vertex normals, none inverted"));
		Assert.Equal("a sentence that is not known", SolidTextFr.Rules("a sentence that is not known"));
		TopologyReport t = new TopologyReport(true, true, true, 1, 2029, 6081, 4054, 2, 0, 0, 0, 50614.5, 0);
		Assert.StartsWith("fermé=oui variété=oui orienté=oui composantes=1 S=2029 A=6081 F=4054 euler=2", t.ToFrench());
		Assert.EndsWith("volume=50614,5", t.ToFrench());
		Assert.StartsWith("closed=True manifold=True oriented=True components=1 V=2029", t.ToString());
	}

	[Fact]
	public void ThePortableFormOfAPathIsItsNameWithAsManyFoldersAsAreNeededToTellTwoApart()
	{
		var map = ProvenancePaths.Map(new[] { "/home/ana/data/north/dem.tif", "/home/ana/data/south/dem.tif", "/home/ana/data/other.tif", @"C:\Users\bob\scans\tile.tif", "https://example.org/a.tif" });
		Assert.Equal("north/dem.tif", map["/home/ana/data/north/dem.tif"]);
		Assert.Equal("south/dem.tif", map["/home/ana/data/south/dem.tif"]);
		Assert.Equal("other.tif", map["/home/ana/data/other.tif"]);
		Assert.Equal("tile.tif", map[@"C:\Users\bob\scans\tile.tif"]);
		Assert.False(map.ContainsKey("https://example.org/a.tif"));
		Assert.Equal("y.tif", ProvenancePaths.Map(new[] { "../x/y.tif", "../z/q.tif" })["../x/y.tif"]);
		Assert.Equal("a.tif", ProvenancePaths.Map(new[] { "a.tif" })["a.tif"]);
		Assert.Equal("kept", ProvenancePaths.Of("kept", map));
	}

	[Fact]
	public void ThePortableJobHoldsNoRootedPath()
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = "/home/ana/data/north/dem.tif" });
		job.Sources.Add(new JobSource { Path = "/home/ana/data/south/dem.tif" });
		job.Height.Grid = "/home/ana/grids/my-geoid.gtx";
		var map = ProvenancePaths.MapFor(job, null);
		string json = ProvenancePaths.PortableJobText(job, map);
		Assert.DoesNotContain("/home/ana", json);
		Assert.Contains("north/dem.tif", json);
		Assert.Contains("my-geoid.gtx", json);
	}
}
