using System.IO;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 M-2: the two height conversions that come with Terra serve France only (IGN69 with RAF20, IGN78 with RAC23). For data anywhere else, choosing one stops with E342 that names the real cause (the grid does not
/// cover the place), never with E130 ("the area is empty"); the choices are labelled honestly in the settings, the wizard and the command line, and the neutral path (a grid file the user gives, a constant offset) is named.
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
	public void AFrenchOnlyConversionOnDataElsewhereStopsWithE342NamingTheRealCause(string mode)
	{
		var r = BuildWith(mode);
		Assert.NotEqual(0, r.Code);
		string all = r.Out + r.Err;
		Assert.Contains("E342", all);
		Assert.DoesNotContain("E130", all);
		Assert.DoesNotContain("empty or outside the data", all);
		Assert.Contains("RAF20", all);                 // the grid is named
		Assert.Contains("does not cover", all);        // the cause is named
		Assert.Matches(@"longitude 2\d\.\d+", all);    // the place (UTM zone 35 south, 27 degrees east)
		Assert.Matches(@"latitude -2\d\.\d+", all);
		Assert.Contains("Height", all);                // and what to do: a grid of the user, or the heights as supplied
		Assert.DoesNotContain("Provide the IGN grid", all);
	}

	[Fact]
	public void TheFrenchRunSaysTheSameInFrench()
	{
		var r = BuildWith("EllipsoidalToIgn69", "fr");
		Assert.NotEqual(0, r.Code);
		string all = r.Out + r.Err;
		Assert.Contains("E342", all);
		Assert.DoesNotContain("E130", all);
		Assert.Contains("ne couvre pas", all);
		Assert.Contains("RAF20", all);
		Assert.DoesNotContain("Fournissez la grille IGN", all);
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
				// the two conversions say that the grid that comes with Terra is French, and that the user may give another
				foreach (string label in new[] { toAlt, toEll })
				{
					Assert.Contains("France", label);
					Assert.Contains(fr ? "grille" : "grid", label);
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
					Assert.Contains("France", tip);
					Assert.Contains(fr ? "grille" : "grid", tip);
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
	public void TheDatumCommandLineKeepsItsFrenchExampleLabelledAndTheHeightCommandStopsOutsideTheGrid()
	{
		string dir = KTestKit.NewFolder("hc");
		try
		{
			// Nairobi: no grid that comes with Terra covers it; the command says so and names the way out (a grid file, a model)
			var r = KTestKit.RunTerra(dir, "height", "36.82", "-1.29", "1700");
			Assert.Equal(2, r.Code);
			string all = r.Out + r.Err;
			Assert.DoesNotContain("The point is outside the grid.", all);
			Assert.DoesNotContain("IGN69", r.Out);
			Assert.Contains("--grid", all);
			Assert.Contains("RAF20", all);
			// a French point still works with the grid that covers it
			var ok = KTestKit.RunTerra(dir, "height", "2.35", "48.85", "100");
			Assert.Equal(0, ok.Code);
			Assert.Contains("zeta (RAF20)", ok.Out);
		}
		finally { Directory.Delete(dir, true); }
	}
}
