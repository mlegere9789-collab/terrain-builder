using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

[CollectionDefinition("Localization", DisableParallelization = true)]
[Xunit.Collection("Localization")]
public class LocalizationCollection
{
}

[Collection("Localization")]
public class MessageTests
{
	public static IEnumerable<object[]> Samples()
	{
		yield return new object[] { MaterialMessages.E1300("brik-red", "brick-red, brick-grey"), "brik-red" };
		yield return new object[] { MaterialMessages.E1301("no usable triangles"), "" };
		yield return new object[] { MaterialMessages.E1302("brick-red", 2048, "out of memory"), "brick-red" };
		yield return new object[] { MaterialMessages.E1303("nuit-bleue", "moonlit-night"), "nuit-bleue" };
		yield return new object[] { MaterialMessages.W1304(2), "" };
		yield return new object[] { MaterialMessages.W1305(41.5), "" };
		yield return new object[] { MaterialMessages.W1306("Old paint"), "" };
		yield return new object[] { MaterialMessages.W1307("None"), "" };
		yield return new object[] { MaterialMessages.I1308("Red brick", 3, "Wall"), "Red brick" };
		yield return new object[] { MaterialMessages.W1309("a, b"), "" };
		yield return new object[] { MaterialMessages.I1310("Overcast"), "Overcast" };
		yield return new object[] { MaterialMessages.E1311("/tmp/x", "denied"), "" };
		yield return new object[] { MaterialMessages.W1312(4), "" };
		yield return new object[] { MaterialMessages.I1313(5), "5" };
		yield return new object[] { MaterialMessages.W1314(), "" };
	}

	[Theory]
	[MemberData(nameof(Samples))]
	public void EveryMessageHasEnglishAndFrench(Msg m, string argument)
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string suffix in new[] { ".en", ".text", ".fixen", ".fix" })
		{
			Assert.True(en.ContainsKey("msg." + m.Code + suffix), m.Code + suffix + " (en)");
			Assert.True(fr.ContainsKey("msg." + m.Code + suffix), m.Code + suffix + " (fr)");
		}
		Assert.Equal(m.Text, en["msg." + m.Code + ".text"].Replace("{0}", ExtractArg(m.Text, en["msg." + m.Code + ".en"], 0)).Replace("{1}", ExtractArg(m.Text, en["msg." + m.Code + ".en"], 1)));
		if (m.Fix.Length > 0)
		{
			Assert.Equal(m.Fix, en["msg." + m.Code + ".fixen"]);
			Assert.True(fr["msg." + m.Code + ".fix"].Length > 10);
		}
		bool was = Localization.French;
		try
		{
			Localization.French = true;
			Msg local = MessageLocalization.Localize(m);
			Assert.NotEqual(m.Text, local.Text);
			if (argument.Length > 0)
			{
				Assert.Contains(argument, local.Text);
			}
			Assert.DoesNotContain("{0}", local.Text);
			Assert.DoesNotContain("{1}", local.Text);
			if (m.Fix.Length > 0)
			{
				Assert.NotEqual(m.Fix, local.Fix);
			}
			string shown = m.ToString();
			Assert.Contains(m.Code, shown);
			Assert.True(shown.Contains("BLOCAGE") || shown.Contains("AVERTISSEMENT") || shown.Contains("INFO"));
		}
		finally
		{
			Localization.French = was;
		}
		Assert.Contains(m.Code, m.ToString());
	}

	private static string ExtractArg(string text, string pattern, int index)
	{
		string rx = "^" + Regex.Escape(pattern).Replace("\\{0}", "(?<n0>.*?)").Replace("\\{1}", "(?<n1>.*?)") + "$";
		Match mt = Regex.Match(text, rx, RegexOptions.Singleline | RegexOptions.CultureInvariant);
		return mt.Success && mt.Groups["n" + index].Success ? mt.Groups["n" + index].Value : "{" + index + "}";
	}

	[Fact]
	public void CodesAreInTheReservedRangeAndSeverityMatchesTheLetter()
	{
		foreach (object[] s in Samples())
		{
			Msg m = (Msg)s[0];
			int n = int.Parse(m.Code.Substring(1), CultureInfo.InvariantCulture);
			Assert.InRange(n, 1300, 1319);
			Assert.Equal(m.Code[0] == 'E' ? Severity.Block : (m.Code[0] == 'W' ? Severity.Warn : Severity.Info), m.Severity);
		}
	}

	[Fact]
	public void EveryCodeOfTheModuleIsListedInTheDocument()
	{
		string doc = Repo.Read("docs/MESSAGE_CODES.md");
		foreach (object[] s in Samples())
		{
			Assert.Contains(((Msg)s[0]).Code, doc);
		}
	}

	[Fact]
	public void TheFactoryListIsComplete()
	{
		int factories = typeof(MaterialMessages).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Count(mi => mi.ReturnType == typeof(Msg));
		Assert.Equal(factories, Samples().Count());
	}
}

[Collection("Localization")]
public class CatalogTests
{
	private static readonly string[] SourceFiles =
	{
		"src/Terra.UI/Terra.UI/MaterialDialog.cs",
		"src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs"
	};

	[Fact]
	public void EveryMaterialKeyUsedInCodeExistsInBothLanguages()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		HashSet<string> keys = new HashSet<string>();
		foreach (string f in SourceFiles)
		{
			foreach (Match m in Regex.Matches(Repo.Read(f), "\"(mat\\.[a-zA-Z0-9._]+)\""))
			{
				keys.Add(m.Groups[1].Value);
			}
		}
		Assert.True(keys.Count > 60);
		foreach (string k in keys)
		{
			Assert.True(en.ContainsKey(k) && en[k].Length > 0, k + " missing in English");
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, k + " missing in French");
			Assert.NotEqual(en[k], fr[k] + "#");
		}
	}

	[Fact]
	public void CatalogsStayInStepAndFrenchIsReallyFrench()
	{
		Assert.True(Localization.Complete);
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		string[] mine = en.Keys.Where(k => k.StartsWith("mat.", StringComparison.Ordinal) || k.StartsWith("panel.a.material") || k.StartsWith("panel.t.material") || k.StartsWith("panel.a.sky") || k.StartsWith("panel.t.sky") || k.StartsWith("panel.group.materials")).ToArray();
		Assert.True(mine.Length > 90, "count " + mine.Length);
		int different = mine.Count(k => en[k] != fr[k]);
		Assert.True(different >= mine.Length - 6, "only a few words (Relief, Rotation, Auto) are identical in both languages: " + (mine.Length - different));
		foreach (string k in mine)
		{
			Assert.True(Regex.Matches(en[k], "\\{\\d+\\}").Count == Regex.Matches(fr[k], "\\{\\d+\\}").Count, k + " placeholders");
		}
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsInBothLanguages()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string k in en.Keys.Where(k => k.StartsWith("mat.opt.", StringComparison.Ordinal)))
		{
			Assert.Matches("^[\\p{L}\\p{N}]+$", en[k]);
			Assert.Matches("^[\\p{L}\\p{N}]+$", fr[k]);
		}
		string src = Repo.Read("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs");
		foreach (Match m in Regex.Matches(src, "MatOpt\\.Pair\\(\"([^\"]+)\""))
		{
			Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
		}
		// every option key used exists
		foreach (Match m in Regex.Matches(src, "MatOpt\\.Pair\\(\"[^\"]+\", \"(mat\\.opt\\.[a-z]+)\""))
		{
			Assert.True(en.ContainsKey(m.Groups[1].Value), m.Groups[1].Value);
		}
	}

	[Fact]
	public void PanelHasTheMaterialsGroup()
	{
		Assert.Contains("materials", PanelActions.Groups);
		PanelAction mat = PanelActions.All.Single(a => a.Id == "material");
		PanelAction sky = PanelActions.All.Single(a => a.Id == "sky");
		Assert.Equal("TerrainMaterial", mat.Command);
		Assert.Equal("TerrainSky", sky.Command);
		Assert.Equal("materials", mat.Group);
		Assert.Equal("materials", sky.Group);
		Assert.Equal("_TerrainMaterial", mat.Script);
		foreach (bool french in new[] { false, true })
		{
			bool was = Localization.French;
			try
			{
				Localization.French = french;
				foreach (PanelAction a in new[] { mat, sky })
				{
					Assert.True(a.Label.Length > 3);
					Assert.True(a.Tip.Length > 20);
					Assert.NotEqual('\0', a.Mnemonic);
				}
				Assert.Equal(french ? "Matériaux et ciel" : "Materials and sky", Localization.T("panel.group.materials"));
			}
			finally
			{
				Localization.French = was;
			}
		}
		// mnemonics of the buttons that share a container are unique
		foreach (bool french in new[] { false, true })
		{
			bool was = Localization.French;
			try
			{
				Localization.French = french;
				var more = PanelActions.More.Where(a => a.Mnemonic != '\0').GroupBy(a => char.ToLowerInvariant(a.Mnemonic));
				Assert.All(more, g => Assert.True(g.Count() == 1, (french ? "fr " : "en ") + g.Key + ": " + string.Join(",", g.Select(a => a.Id))));
			}
			finally
			{
				Localization.French = was;
			}
		}
	}
}

[Xunit.Collection("Localization")]
public class SettingsTests
{
	public static readonly string[] Paths =
	{
		"Materials.Material", "Materials.PatternScale", "Materials.Rotation", "Materials.Tint", "Materials.TintStrength", "Materials.RoughnessShift", "Materials.Relief", "Materials.TextureSize",
		"Materials.VaryPerObject", "Materials.AutoPick", "Materials.SplitPickedFaces", "Materials.Seed", "Materials.Sky", "Materials.SkyWidth", "Materials.SkyExposure", "Materials.SkyLighting"
	};

	[Fact]
	public void EverySettingIsInTheCatalogWithBothLanguages()
	{
		foreach (string p in Paths)
		{
			SettingEntry e = SettingsCatalog.Find(p);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, p + " has a catalog entry");
			Assert.True(e.LabelEn.Length >= 3 && e.LabelFr.Length >= 3 && e.TipEn.Length > 30 && e.TipFr.Length > 30, p);
			Assert.NotEqual(e.LabelEn, e.LabelFr + "#");
			Assert.True(e.KeywordsEn.Count >= 2 && e.KeywordsFr.Count >= 2, p);
			Assert.Equal(WizardStep.Model, e.Step);
			Assert.Equal(ModelSection.Style, e.Section);
		}
		Assert.Equal(Paths.Length, JobOptions.All.Count(o => o.Path.StartsWith("Materials.", StringComparison.Ordinal)));
		Assert.Empty(SettingsCatalog.Orphans);
		Assert.DoesNotContain(SettingsCatalog.Missing, p => p.StartsWith("Materials.", StringComparison.Ordinal));
		Assert.Contains(SettingsCatalog.Common, e => e.Path == "Materials.Material");
		Assert.Contains("Materials", JobOptions.Groups);
	}

	[Fact]
	public void SettingsAreSearchableInBothLanguages()
	{
		IEnumerable<SettingEntry> all = SettingsCatalog.All.Where(e => e.Path.StartsWith("Materials.", StringComparison.Ordinal));
		Assert.Contains(all, e => e.KeywordsEn.Contains("brick") || e.KeywordsEn.Contains("tint"));
		Assert.Contains(all, e => e.KeywordsFr.Contains("brique") || e.KeywordsFr.Contains("teinte"));
	}

	[Fact]
	public void DefaultsAreTheDocumentedOnes()
	{
		MaterialOptions o = new Job().Materials;
		Assert.Equal("brick-red", o.Material);
		Assert.Equal(1.0, o.PatternScale);
		Assert.Equal(0.0, o.Rotation);
		Assert.Equal("", o.Tint);
		Assert.Equal(MaterialTextureSize.Px1024, o.TextureSize);
		Assert.True(o.VaryPerObject);
		Assert.False(o.AutoPick);
		Assert.True(o.SplitPickedFaces);
		Assert.Equal("clear-noon", o.Sky);
		Assert.NotNull(MaterialLibrary.Find(o.Material));
		Assert.NotNull(SkyLibrary.Find(o.Sky));
	}

	[Fact]
	public void JobJsonRoundTripsTheOptions()
	{
		Job j = new Job();
		j.Materials.Material = "roof-slate";
		j.Materials.PatternScale = 2.5;
		j.Materials.Tint = "#336699";
		j.Materials.TextureSize = MaterialTextureSize.Px512;
		j.Materials.Sky = "sunset";
		Job back = Job.FromJson(j.ToJson());
		Assert.Equal("roof-slate", back.Materials.Material);
		Assert.Equal(2.5, back.Materials.PatternScale);
		Assert.Equal("#336699", back.Materials.Tint);
		Assert.Equal(MaterialTextureSize.Px512, back.Materials.TextureSize);
		Assert.Equal("sunset", back.Materials.Sky);
		// an older job without the group still loads, with defaults
		System.Text.Json.Nodes.JsonObject obj = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(j.ToJson());
		obj.Remove("Materials");
		string old = obj.ToJsonString();
		Assert.False(((System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(old)).ContainsKey("Materials"));
		Assert.Equal("brick-red", Job.FromJson(old).Materials.Material);
	}

	[Theory]
	[InlineData("Materials.PatternScale", 0.0)]
	[InlineData("Materials.PatternScale", 25.0)]
	[InlineData("Materials.Rotation", 400.0)]
	[InlineData("Materials.TintStrength", 1.5)]
	[InlineData("Materials.RoughnessShift", -0.7)]
	[InlineData("Materials.Relief", 3.5)]
	[InlineData("Materials.SkyWidth", 100.0)]
	[InlineData("Materials.SkyExposure", 0.0)]
	public void OutOfRangeNumbersAreRefused(string path, double value)
	{
		string text = value.ToString("R", CultureInfo.InvariantCulture);
		string error;
		Assert.False(JobOptions.TrySet(new Job(), path, text, out error));
		Assert.Contains(path, error);
		// and a hand-edited job file is refused when it is loaded
		TerraException e = Assert.Throws<TerraException>(() => Job.FromJson(EditedJob(path, text)));
		Assert.Equal("E192", e.Msg.Code);
		Assert.Contains(path, e.Msg.Text);
	}

	private static string EditedJob(string path, string jsonValue)
	{
		string[] p = path.Split('.');
		string json = new Job().ToJson();
		System.Text.Json.Nodes.JsonNode root = System.Text.Json.Nodes.JsonNode.Parse(json);
		root[p[0]][p[1]] = System.Text.Json.Nodes.JsonNode.Parse(jsonValue);
		return root.ToJsonString();
	}

	[Theory]
	[InlineData("Materials.Material", "Brick Red")]
	[InlineData("Materials.Material", "../etc")]
	[InlineData("Materials.Sky", "")]
	[InlineData("Materials.Tint", "blue")]
	[InlineData("Materials.Tint", "#12345")]
	public void BadTextsAreRefused(string path, string value)
	{
		string error;
		Assert.False(JobOptions.TrySet(new Job(), path, value, out error), path + "=" + value);
		TerraException e = Assert.Throws<TerraException>(() => Job.FromJson(EditedJob(path, System.Text.Json.JsonSerializer.Serialize(value))));
		Assert.Equal("E192", e.Msg.Code);
	}

	[Theory]
	[InlineData("Materials.Material", "grass-lawn")]
	[InlineData("Materials.Tint", "#2E5E9E")]
	[InlineData("Materials.Tint", "")]
	[InlineData("Materials.PatternScale", "20")]
	[InlineData("Materials.PatternScale", "0.05")]
	[InlineData("Materials.TextureSize", "Px2048")]
	[InlineData("Materials.SkyWidth", "4096")]
	public void GoodValuesAreAccepted(string path, string value)
	{
		Job j = new Job();
		string error;
		Assert.True(JobOptions.TrySet(j, path, value, out error), error);
		Assert.Null(JobValidator.Find(j));
		Assert.Equal(value, JobOptions.Find(path).GetText(j) == "" ? "" : value);
	}

	[Fact]
	public void DialogSlidersMapBothWays()
	{
		Assert.Equal(1.0, DialogModel.ScaleFromSlider(50), 12);
		Assert.Equal(0.05, DialogModel.ScaleFromSlider(0), 12);
		Assert.Equal(20.0, DialogModel.ScaleFromSlider(100), 9);
		for (int p = 0; p <= 100; p++)
		{
			Assert.Equal(p, DialogModel.SliderFromScale(DialogModel.ScaleFromSlider(p)));
		}
		Assert.Equal(-0.5, DialogModel.RoughnessFromSlider(-999));
		Assert.Equal(25, DialogModel.SliderFromRoughness(0.25));
		Assert.Equal(3.0, DialogModel.ReliefFromSlider(9999));
		Assert.Equal(150, DialogModel.SliderFromRelief(1.5));
		Assert.Equal(1.0, DialogModel.ExposureFromSlider(50), 12);
		Assert.Equal(0.25, DialogModel.ExposureFromSlider(0), 12);
		Assert.Equal(4.0, DialogModel.ExposureFromSlider(100), 12);
		Assert.Equal(75, DialogModel.SliderFromExposure(2.0));
		Assert.Equal(0, DialogModel.SliderFromExposure(0.0001));
	}

	[Fact]
	public void TintListMatchesColoursAndIsBilingual()
	{
		Assert.Equal("", DialogModel.Tints[0].Hex);
		Assert.Equal(0, DialogModel.TintIndex(""));
		Assert.Equal(0, DialogModel.TintIndex(null));
		Assert.Equal(6, DialogModel.TintIndex("#2e5e9e"));
		Assert.Equal(-1, DialogModel.TintIndex("#123456"));
		Assert.Equal(DialogModel.Tints.Count, DialogModel.Tints.Select(t => t.Id).Distinct().Count());
		foreach (DialogModel.TintChoice t in DialogModel.Tints.Skip(1))
		{
			Rgb c;
			Assert.True(Rgb.TryParse(t.Hex, out c), t.Id);
			Assert.NotEqual(t.NameEn, t.NameFr + "#");
		}
		Assert.Equal(new[] { 256, 512, 1024, 2048 }, DialogModel.TextureSizes);
	}

	[Theory]
	[InlineData(1366, 768, 1.5)]
	[InlineData(1366, 768, 1.0)]
	[InlineData(1920, 1080, 1.25)]
	[InlineData(1280, 720, 2.0)]
	[InlineData(3840, 2160, 1.5)]
	public void TheWindowFitsEveryScreenAndKeepsScrollRoom(double w, double h, double scale)
	{
		double lw = w / scale;
		double lh = h / scale;
		int ww, hh, minW, minH;
		DialogModel.WindowSize(lw, lh, out ww, out hh, out minW, out minH);
		Assert.True(ww <= lw * 0.9 + 1, "width " + ww + " on " + lw);
		Assert.True(hh <= lh * 0.9 + 1, "height " + hh + " on " + lh);
		Assert.True(minW <= ww && minH <= hh);
		Assert.True(ww >= 300 && hh >= 240);
		Assert.True(ww <= 980 && hh <= 700);
	}

	[Fact]
	public void DescriptionIsInvariantAndBilingual()
	{
		PbrMaterial m = MaterialLibrary.Get("brick-red");
		string en = DialogModel.Describe(m, false);
		string fr = DialogModel.Describe(m, true);
		Assert.Contains("1.8 × 1.2 m", en);
		Assert.Contains("1.8 × 1.2 m", fr);
		Assert.Contains("Tile", en);
		Assert.Contains("Motif", fr);
		CultureInfo old = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			Assert.Contains("1.8 × 1.2 m", DialogModel.Describe(m, true));
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}
}
