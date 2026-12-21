using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Tests.FixG;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>
/// QC-7 M-1 and m-2: tiles in different height systems or different coordinate systems are refused with a message that names the systems that were found and the tiles that carry them, in English and in French,
/// for any place; nothing French or Corsican is said to a user of another country.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FixUMixedSystemsTests
{
	private static ArraySource Tile(int index, string vertical, string crs = MKit.Crs) => MKit.Tile(11, 11, 1.0, MKit.X0 + 10.0 * index, MKit.YTop, (x, y) => 100.0 + 0.1 * (x - MKit.X0), null, crs, vertical);

	private static TerraException Refused(params (string vertical, string name)[] tiles)
	{
		List<(IElevationSource, string)> list = tiles.Select((t, i) => ((IElevationSource)Tile(i, t.vertical), t.name)).ToList();
		return Assert.Throws<TerraException>(() => new MosaicSource(list, OverlapRule.First));
	}

	private static readonly string[] FrenchWords = { "IGN69", "IGN78", "IGN78C", "Corsica", "Corsican", "Corse", "corse", "mainland", "France", "RAF20", "RAC23", "Lambert" };

	private static void AssertNeutral(Msg m)
	{
		string all = m.Text + " | " + m.Evidence + " | " + m.Fix;
		foreach (string w in FrenchWords)
		{
			Assert.DoesNotContain(w, all);
		}
	}

	[Fact]
	public void NavdAgainstOrdnanceDatum_NamesBothSystemsByCodeAndName_AndTheTileOfEach()
	{
		TerraException ex = Refused(("EPSG:5703", "a-usa.tif"), ("EPSG:5701", "b-gbr.tif"));
		Assert.Equal("E202", ex.Msg.Code);
		Assert.Equal("The tiles use different height systems: EPSG:5703 (NAVD88 height) and EPSG:5701 (ODN height); they cannot be mixed in one model.", ex.Msg.Text);
		Assert.Equal("EPSG:5703 (NAVD88 height): a-usa.tif; EPSG:5701 (ODN height): b-gbr.tif", ex.Msg.Evidence);
		Assert.Contains("one height system", ex.Msg.Fix);
		AssertNeutral(ex.Msg);
	}

	[Fact]
	public void WorldGeoidAgainstANationalDatum_IsNamedTheSameWay_InTheOrderTheTilesAreSorted()
	{
		TerraException ex = Refused(("EPSG:5773", "t1.tif"), ("EPSG:5705", "t2.tif"));
		Assert.Equal("E202", ex.Msg.Code);
		Assert.Equal("The tiles use different height systems: EPSG:5773 (EGM96 height) and EPSG:5705 (Baltic 1977 height); they cannot be mixed in one model.", ex.Msg.Text);
		AssertNeutral(ex.Msg);
	}

	[Fact]
	public void TwoTilesOfTheSameName_AreBothListedUnderTheirOwnSystem()
	{
		TerraException ex = Refused(("EPSG:5703", "tile.tif"), ("EPSG:5701", "tile.tif"));
		Assert.Equal("EPSG:5703 (NAVD88 height): tile.tif; EPSG:5701 (ODN height): tile.tif", ex.Msg.Evidence);
	}

	[Fact]
	public void ThreeSystems_AreCountedAndListed_AndManyTilesOfOneSystemAreAbbreviated()
	{
		TerraException ex = Refused(("EPSG:5703", "a1"), ("EPSG:5703", "a2"), ("EPSG:5703", "a3"), ("EPSG:5703", "a4"), ("EPSG:5703", "a5"), ("EPSG:5701", "b1"), ("EPSG:5773", "c1"));
		Assert.Equal("The tiles use 3 different height systems: EPSG:5703 (NAVD88 height), EPSG:5701 (ODN height), EPSG:5773 (EGM96 height); they cannot be mixed in one model.", ex.Msg.Text);
		Assert.Equal("EPSG:5703 (NAVD88 height): a1, a2, a3, a4 +1 more; EPSG:5701 (ODN height): b1; EPSG:5773 (EGM96 height): c1", ex.Msg.Evidence);
	}

	[Fact]
	public void ATileThatStatesNoHeightSystem_JoinsAnyOther_ButCannotHideAClashBetweenTwoOthers()
	{
		MosaicSource ok = new MosaicSource(new List<(IElevationSource, string)> { (Tile(0, ""), "a"), (Tile(1, "EPSG:5714"), "b") }, OverlapRule.First);
		Assert.Equal("EPSG:5714", ok.Info.Vertical);   // the mosaic has the height system its tiles state, not that of whichever tile sorts first (1.0.0 lost it)
		// 1.0.0 compared every tile with the first one only: an unnamed first tile let two different systems through
		Assert.Equal("E202", Refused(("", "a"), ("EPSG:5703", "b"), ("EPSG:5701", "c")).Msg.Code);
	}

	[Fact]
	public void TheSameHeightSystemOnEveryTile_IsAccepted()
	{
		MosaicSource ok = new MosaicSource(new List<(IElevationSource, string)> { (Tile(0, "EPSG:5703"), "a"), (Tile(1, "EPSG:5703"), "b") }, OverlapRule.First);
		Assert.Equal("EPSG:5703", ok.Info.Vertical);
	}

	[Fact]
	public void TheFrenchText_NamesTheSameSystems_AndTheFixIsFrench()
	{
		TerraException ex = Refused(("EPSG:5703", "a.tif"), ("EPSG:5701", "b.tif"));
		Msg fr = MessageLocalization.Localize(ex.Msg, french: true);
		Assert.StartsWith("Les dalles utilisent des systèmes d'altitude différents : EPSG:5703", fr.Text);
		Assert.Contains("EPSG:5701", fr.Text);
		Assert.Contains("ils ne peuvent pas être mélangés dans un même modèle", fr.Text);
		Assert.StartsWith("Utilisez des dalles d'un seul système d'altitude", fr.Fix);
		AssertNeutral(fr);
		Msg three = MessageLocalization.Localize(Refused(("EPSG:5703", "a"), ("EPSG:5701", "b"), ("EPSG:5773", "c")).Msg, french: true);
		Assert.StartsWith("Les dalles utilisent 3 systèmes d'altitude différents : EPSG:5703", three.Text);
	}

	[Fact]
	public void AMessageWithNoNamesToGive_StillSaysNothingFrench_InBothLanguages()
	{
		Msg plain = Messages.E202();
		Assert.Equal("The tiles use different height systems.", plain.Text);
		Msg fr = MessageLocalization.Localize(plain, french: true);
		Assert.Equal("Les dalles utilisent des systèmes d'altitude différents.", fr.Text);
		AssertNeutral(plain);
		AssertNeutral(fr);
	}

	[Fact]
	public void TilesInDifferentCoordinateSystems_AreRefusedWithE1210_NotTheTextOfAMissingSystem()
	{
		List<(IElevationSource, string)> list = new List<(IElevationSource, string)> { (Tile(0, "", "EPSG:32631"), "a"), (Tile(1, "", "EPSG:32735"), "b") };
		TerraException ex = Assert.Throws<TerraException>(() => new MosaicSource(list, OverlapRule.First));
		Assert.Equal("E1210", ex.Msg.Code);
		Assert.Equal("The tiles use different coordinate systems: EPSG:32631 and EPSG:32735; reproject them to one system.", ex.Msg.Text);
		Assert.DoesNotContain("No coordinate system found", ex.Msg.Text);
	}

	// ---- the audit and the build, through real GeoTIFF files ------------------------------------------------------------------

	[Fact]
	public void TheAuditOfTwoGeoTiffsWithOtherHeightSystems_BlocksAndNamesThem_InEnglishAndInFrench()
	{
		string dir = FixUKit.NewDir("hs");
		try
		{
			FixUKit.WriteTile(dir, "a", Tile(0, ""), 5703);
			FixUKit.WriteTile(dir, "b", Tile(1, ""), 5701);
			var en = CliHarness.Run(dir, "audit", dir);
			Assert.Equal(2, en.Code);
			string row = en.Out.Split('\n').Single(l => l.StartsWith("A-07") && l.Contains("Mosaic"));
			Assert.Contains("BLOCK", row);
			Assert.Contains("EPSG:5703 (NAVD88 height) and EPSG:5701 (ODN height)", row);
			Assert.Contains("a.tif", row);
			foreach (string w in FrenchWords)
			{
				Assert.DoesNotContain(w, en.Out.Replace("LHD", ""));
			}
			var fr = CliHarness.Run(dir, "audit", dir, "--lang", "fr");
			string rowFr = fr.Out.Split('\n').Single(l => l.StartsWith("A-07") && l.Contains("Mosaïque"));
			Assert.Contains("Les dalles utilisent des systèmes d'altitude différents", rowFr);
			Assert.DoesNotContain("The tiles use", rowFr);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheBuildOfTwoGeoTiffsWithOtherHeightSystems_StopsWithTheNamedMessage()
	{
		string dir = FixUKit.NewDir("hsb");
		try
		{
			string a = FixUKit.WriteTile(dir, "a", Tile(0, ""), 5703);
			string b = FixUKit.WriteTile(dir, "b", Tile(1, ""), 5701);
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, a);
			TerraApi.AddSource(job, b);
			TerraApi.SetRectangle(job, MKit.X0 + 2, MKit.YTop - 8, MKit.X0 + 18, MKit.YTop - 2);
			TerraException ex = Assert.Throws<TerraException>(() => PipelineRunner.Run(job).Dispose());
			Assert.Equal("E202", ex.Msg.Code);
			Assert.Contains("EPSG:5703 (NAVD88 height)", ex.Msg.Text);
			Assert.Contains("EPSG:5701 (ODN height)", ex.Msg.Text);
			AssertNeutral(ex.Msg);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheAuditOfTilesInTwoCoordinateSystems_SaysE1210OnTheMosaicRow_AndTheRowIsFrenchInAFrenchRun()
	{
		string dir = FixUKit.NewDir("crs");
		try
		{
			FixUKit.WriteTile(dir, "n", Tile(0, "", "EPSG:32631"), 0);
			FixUKit.WriteTile(dir, "s", Tile(1, "", "EPSG:32735"), 0);
			var en = CliHarness.Run(dir, "audit", dir);
			Assert.Equal(2, en.Code);
			string row = en.Out.Split('\n').Single(l => l.StartsWith("A-07") && l.Contains("Mosaic"));
			Assert.Contains("different coordinate systems: EPSG:32631 and EPSG:32735", row);
			Assert.DoesNotContain("No coordinate system found", en.Out);
			var fr = CliHarness.Run(dir, "audit", dir, "--lang", "fr");
			string rowFr = fr.Out.Split('\n').Single(l => l.StartsWith("A-07") && l.Contains("Mosaïque"));
			Assert.Contains("systèmes de coordonnées différents : EPSG:32631 et EPSG:32735", rowFr);
			Assert.DoesNotContain("No coordinate system", fr.Out);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}
}
