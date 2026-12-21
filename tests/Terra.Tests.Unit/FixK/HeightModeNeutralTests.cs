using System.IO;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 M-2, redone for G-03 (fix agent O): a height conversion on data of any place works out of the box with the model the PLACE chooses (the world geoid EGM96 outside the countries whose national grid ships), is never an
/// error about a French grid, and is labelled honestly (and neutrally) in the settings, the wizard and the command line.
/// </summary>
[Collection("WorkingFolder")]
public sealed class HeightModeNeutralTests
{
	private static (int Code, string Out, string Err) BuildWith(string mode, string lang = null)
	{
		string dir = KTestKit.NewFolder("hm");
		try
		{
			KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText("tile.asc", "EPSG:32735", 420000.0, 7210000.0));
			var args = new System.Collections.Generic.List<string> { "build", "j.terrajob", "--out", "out", "--set", "Height.Mode=" + mode };
			if (lang != null) { args.Add("--lang"); args.Add(lang); }
			return KTestKit.RunTerra(dir, args.ToArray());
		}
		finally { Directory.Delete(dir, true); }
	}

	[Theory]
	[InlineData("EllipsoidalToIgn69")]
	[InlineData("Ign69ToEllipsoidal")]
	public void AConversionOnDataElsewhereWorksWithTheWorldGeoidAndNamesNoFrenchGrid(string mode)
	{
		var r = BuildWith(mode);
		string all = r.Out + r.Err;
		Assert.True(r.Code == 0, all);
		Assert.DoesNotContain("E342", all);
		Assert.DoesNotContain("E130", all);
		Assert.DoesNotContain("RAF20", all);
		Assert.DoesNotContain("IGN69", all);
		Assert.Contains("EGM96", all);                 // the model the place chose is named
	}

	[Fact]
	public void TheFrenchRunSaysTheSameInFrench()
	{
		var r = BuildWith("EllipsoidalToIgn69", "fr");
		string all = r.Out + r.Err;
		Assert.True(r.Code == 0, all);
		Assert.DoesNotContain("E342", all);
		Assert.DoesNotContain("RAF20", all);
		Assert.Contains("EGM96", all);
	}

	[Fact]
	public void TheChoicesAreLabelledHonestlyInBothLanguages()
	{
		bool old = Localization.French;
		try
		{
			foreach (bool fr in new[] { false, true })
			{
				Localization.French = fr;
				string asIs = ChoiceLabels.Text("Height.Mode", "Ign69AsSupplied");
				string toAlt = ChoiceLabels.Text("Height.Mode", "EllipsoidalToIgn69");
				string toEll = ChoiceLabels.Text("Height.Mode", "Ign69ToEllipsoidal");
				// the plain choice is neutral
				Assert.DoesNotContain("IGN", asIs);
				Assert.NotEqual(OptionNames.Humanize("Ign69AsSupplied"), asIs);
				// the two conversions say that the model is chosen by the place, and name the world model; no country is named
				foreach (string label in new[] { toAlt, toEll })
				{
					Assert.DoesNotContain("France", label);
					Assert.DoesNotContain("IGN", label);
					Assert.Contains("EGM96", label);
					Assert.NotEqual(OptionNames.Humanize("EllipsoidalToIgn69"), label);
					Assert.NotEqual(OptionNames.Humanize("Ign69ToEllipsoidal"), label);
				}
				Assert.NotEqual(toAlt, toEll);
			}
		}
		finally { Localization.French = old; }
	}

	[Fact]
	public void TheSettingTipsDoNotPresentTheFrenchSystemAsTheGeneralOne()
	{
		foreach (string path in new[] { "Height.Mode", "Height.Grid" })
		{
			SettingEntry e = SettingsCatalog.All.First(x => x.Path == path);
			foreach (bool fr in new[] { false, true })
			{
				bool old = Localization.French;
				Localization.French = fr;
				try
				{
					string tip = e.Tip();
					Assert.DoesNotContain("LiDAR HD", tip);
					Assert.DoesNotContain("France", tip);
					Assert.DoesNotContain("IGN", tip);
					Assert.Contains("EGM96", tip);
				}
				finally { Localization.French = old; }
			}
		}
	}

	[Fact]
	public void TheRhinoCommandOffersTheLocalisedLabelsAndNotTheEnumNames()
	{
		string src = KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/TerrainHeights.cs");
		Assert.Contains("ChoiceLabels.Text(\"Height.Mode\"", src);
		Assert.DoesNotContain("CmdOpt.List((IEnumerable<string>)array)", src);   // the raw enum names
	}

	[Fact]
	public void TheHeightCommandWorksAtAnyPlaceAndChoosesTheNationalGridOnlyInsideItsCountry()
	{
		string dir = KTestKit.NewFolder("hc");
		try
		{
			// Nairobi: no national grid ships; the place chooses the world geoid
			var r = KTestKit.RunTerra(dir, "height", "36.82", "-1.29", "1700");
			Assert.Equal(0, r.Code);
			Assert.Contains("zeta (EGM96)", r.Out);
			Assert.DoesNotContain("IGN69", r.Out);
			Assert.DoesNotContain("RAF20", r.Out);
			// a French point uses the national grid that covers it
			var ok = KTestKit.RunTerra(dir, "height", "2.35", "48.85", "100");
			Assert.Equal(0, ok.Code);
			Assert.Contains("zeta (RAF20)", ok.Out);
		}
		finally { Directory.Delete(dir, true); }
	}
}
