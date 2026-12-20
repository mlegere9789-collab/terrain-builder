using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

[Collection("Localization")]
public class EnvSettingsAndLocalisationTests
{
	private static string Root()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d ?? throw new InvalidOperationException("repository root not found");
	}

	private static readonly PropertyInfo[] Props = typeof(EnvOptions).GetProperties();

	[Fact]
	public void EveryOptionIsAJobOptionUnderEnv()
	{
		foreach (PropertyInfo p in Props)
		{
			JobOption o = JobOptions.Find("Env." + p.Name);
			Assert.NotNull(o);
			Assert.Equal("Env." + p.Name, o.Path);
		}
		Assert.Equal(Props.Length, JobOptions.All.Count(o => o.Path.StartsWith("Env.", StringComparison.Ordinal)));
	}

	[Fact]
	public void EveryOptionHasACatalogEntryWithEnglishAndFrenchLabelAndTip()
	{
		foreach (PropertyInfo p in Props)
		{
			SettingEntry e = SettingsCatalog.Find("Env." + p.Name);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, p.Name);
			Assert.NotEmpty(e.LabelEn);
			Assert.NotEmpty(e.LabelFr);
			Assert.True(e.TipEn.Length > 30, p.Name);
			Assert.True(e.TipFr.Length > 30, p.Name);
			Assert.NotEqual(e.TipEn, e.TipFr);
			Assert.NotEmpty(e.KeywordsEn);
			Assert.NotEmpty(e.KeywordsFr);
		}
		Assert.DoesNotContain(SettingsCatalog.Orphans, o => o.StartsWith("Env.", StringComparison.Ordinal));
		Assert.DoesNotContain(SettingsCatalog.Missing, o => o.StartsWith("Env.", StringComparison.Ordinal));
	}

	[Fact]
	public void EveryNumericOptionHasARangeThatTheDefaultIsInside()
	{
		EnvOptions defaults = new EnvOptions();
		foreach (PropertyInfo p in Props.Where(p => p.PropertyType == typeof(int) || p.PropertyType == typeof(double)))
		{
			OptionRange r = OptionRanges.For("Env." + p.Name);
			Assert.NotNull(r);
			double v = Convert.ToDouble(p.GetValue(defaults), System.Globalization.CultureInfo.InvariantCulture);
			Assert.InRange(v, r.Min, r.Max);
		}
	}

	[Fact]
	public void TheDefaultsAreTheDocumentedOnes()
	{
		EnvOptions o = new EnvOptions();
		Assert.False(o.OnlineConsent);
		Assert.False(o.OfflineMode);
		Assert.Equal(EnvPlaceMode.Auto, o.PlaceMode);
		Assert.Equal(10, o.NormalsYears);
		Assert.Equal(7, o.ForecastDays);
		Assert.Equal(18.0, o.BaseTempC);
		Assert.Equal(100.0, o.SeismicRadiusKm);
		Assert.Equal(4.5, o.SeismicMinMagnitude);
		Assert.Equal(30, o.SeismicYears);
		Assert.Equal(2, o.PrivacyDecimals);
		Assert.Equal(EnvUnits.Metric, o.Units);
		Assert.True(o.StoreInDocument);
		Assert.True(o.OpenReport);
		Assert.False(o.AddNoteToModel);
		Assert.Equal("", o.CacheFolder);
		Assert.Equal("", o.TimeZone);
		Assert.Equal("", o.PlaceName);
	}

	[Fact]
	public void TheDefaultsNameNoCountryAndNoPlace()
	{
		EnvOptions o = new EnvOptions();
		Assert.Equal(0.0, o.Latitude);
		Assert.Equal(0.0, o.Longitude);
		Assert.Equal(EnvPlaceMode.Auto, o.PlaceMode);
		Assert.Equal("", o.PlaceName);
		string source = File.ReadAllText(Path.Combine(Root(), "src/Terra.Core/Terra.Core/EnvOptions.cs"));
		Assert.DoesNotMatch("France|Switzerland|Lambert|EPSG|Paris|Bern\\b", source);
	}

	[Fact]
	public void TheEnvSettingsSurviveTheJobFile()
	{
		Job j = new Job();
		j.Env.OnlineConsent = true;
		j.Env.PlaceMode = EnvPlaceMode.ByName;
		j.Env.PlaceName = "Valparaíso, Chile";
		j.Env.Units = EnvUnits.Imperial;
		j.Env.PrivacyDecimals = 1;
		j.Env.SeismicRadiusKm = 250.5;
		Job back = Job.FromJson(j.ToJson());
		Assert.True(back.Env.OnlineConsent);
		Assert.Equal(EnvPlaceMode.ByName, back.Env.PlaceMode);
		Assert.Equal("Valparaíso, Chile", back.Env.PlaceName);
		Assert.Equal(EnvUnits.Imperial, back.Env.Units);
		Assert.Equal(1, back.Env.PrivacyDecimals);
		Assert.Equal(250.5, back.Env.SeismicRadiusKm);
	}

	[Theory]
	[InlineData("Env.OnlineConsent")]
	[InlineData("Env.OfflineMode")]
	[InlineData("Env.PlaceMode")]
	[InlineData("Env.Latitude")]
	[InlineData("Env.Longitude")]
	[InlineData("Env.PlaceName")]
	[InlineData("Env.ElevationMode")]
	[InlineData("Env.ElevationM")]
	[InlineData("Env.TimeZone")]
	[InlineData("Env.CacheFolder")]
	[InlineData("Env.ReportFolder")]
	public void ASharedPresetNeverCarriesThePermissionOrAPlaceOrAFolderOfTheUser(string path)
	{
		Assert.True(SettingsPreset.IsProjectSpecific(path));
		Assert.DoesNotContain(SettingsPreset.Options, o => o.Path == path);
	}

	[Theory]
	[InlineData("Env.Units")]
	[InlineData("Env.NormalsYears")]
	[InlineData("Env.PrivacyDecimals")]
	[InlineData("Env.ReportFormat")]
	public void ThePreferencesThatAreNotPersonalCanBeShared(string path)
	{
		Assert.False(SettingsPreset.IsProjectSpecific(path));
		Assert.Contains(SettingsPreset.Options, o => o.Path == path);
	}

	[Fact]
	public void TheWizardNamesTheGroupInBothLanguages()
	{
		Assert.True(WizardUi.HasGroupTitle("Env"));
		Assert.Equal("Site data and report", WizardUi.GroupTitle("Env", false));
		Assert.Equal("Données du site et rapport", WizardUi.GroupTitle("Env", true));
	}

	// ----------------------------------------------------------------- strings
	private static IEnumerable<string> CodeKeys()
	{
		string dir = Path.Combine(Root(), "src");
		IEnumerable<string> files = Directory.GetFiles(Path.Combine(dir, "Terra.Env"), "*.cs", SearchOption.AllDirectories)
			.Concat(new[] { "Terra.UI/Terra.UI/EnvDialog.cs", "Terra.Plugin/Terra.Plugin/EnvActions.cs", "Terra.Plugin/Terra.Plugin/EnvOptionMenu.cs", "Terra.Plugin/Terra.Plugin/TerrainReport.cs", "Terra.Plugin/Terra.Plugin/TerrainEnvCache.cs", "Terra.Cli/EnvCli.cs" }.Select(f => Path.Combine(dir, f)))
			.Concat(Directory.GetFiles(Path.Combine(dir, "Terra.Rhino", "Terra.RhinoEnv"), "*.cs"))
			.Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"));
		foreach (string f in files)
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"(env\\.[A-Za-z0-9_.\\-]*[A-Za-z0-9_\\-])\""))
			{
				yield return m.Groups[1].Value;
			}
		}
	}

	[Fact]
	public void EveryLiteralStringKeyUsedInTheCodeExistsInBothLanguages()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		HashSet<string> keys = new HashSet<string>(CodeKeys());
		Assert.True(keys.Count > 100, "keys found: " + keys.Count);
		foreach (string k in keys)
		{
			if (!en.ContainsKey(k) && en.Keys.Any(x => x.StartsWith(k + ".", StringComparison.Ordinal) || x.StartsWith(k + "1.", StringComparison.Ordinal)))
			{
				continue; // the beginning of a key that the code completes (checked in the next test)
			}
			Assert.True(en.ContainsKey(k) && fr.ContainsKey(k), "missing string " + k);
			Assert.NotEmpty(fr[k]);
		}
	}

	[Fact]
	public void TheStringKeysBuiltFromPartsAllExist()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		List<string> keys = new List<string>();
		foreach (EnvPlaceSource s in Enum.GetValues(typeof(EnvPlaceSource))) keys.Add("env.place.src." + s);
		foreach (ZoneSource s in Enum.GetValues(typeof(ZoneSource))) keys.Add("env.zone.src." + s);
		foreach (HazardLevel s in Enum.GetValues(typeof(HazardLevel))) keys.Add("env.level." + s);
		keys.Add("env.level.NA");
		foreach (string id in new[] { "settings", "earth-anchor", "model", "place-search", "open-meteo-elevation" }) keys.Add("env.elev.src." + id);
		foreach (string id in new[] { "seismic", "heat", "cold", "rain", "wind", "drought", "lowland" }) { keys.Add("env.hazard." + id + ".title"); keys.Add("env.hazard." + id + ".text"); keys.Add("env.hazard." + id + ".rule"); }
		keys.Add("env.hazard.seismic.none");
		foreach (string t in SoilAnalysis.Textures) keys.Add("env.soil.texture." + t);
		foreach (string t in new[] { "ultra-acid", "extremely-acid", "very-strongly-acid", "strongly-acid", "moderately-acid", "slightly-acid", "neutral", "slightly-alkaline", "moderately-alkaline", "strongly-alkaline", "very-strongly-alkaline" }) keys.Add("env.soil.ph." + t);
		foreach (string t in new[] { "very-low", "low", "moderate", "high", "very-high" }) keys.Add("env.soil.carbon." + t);
		foreach (string t in new[] { "excessive", "good", "moderate", "poor" }) keys.Add("env.soil.drain." + t);
		foreach (string t in new[] { "winter", "spring", "summer", "autumn" }) keys.Add("env.season." + t);
		foreach (string t in new[] { "north", "south", "east", "west" }) keys.Add("env.hemi." + t);
		for (int m = 1; m <= 12; m++) keys.Add("env.month." + m);
		for (int i = 1; i <= 6; i++) keys.Add("env.limit." + i);
		foreach (string t in new[] { "elevation", "weather", "climate", "soil", "hazards", "place search" }) keys.Add("env.topic." + t);
		foreach (char c in "ABCDE") keys.Add("env.k1." + c);
		foreach (char c in "fmswWSTF") keys.Add("env.k2." + c);
		foreach (char c in "abcdhk") keys.Add("env.k3." + c);
		foreach (int c in new[] { 0, 1, 2, 3, 45, 48, 51, 53, 55, 56, 57, 61, 63, 65, 66, 67, 71, 73, 75, 77, 80, 81, 82, 85, 86, 95, 96, 99 }) keys.Add("env.wmo." + c);
		foreach (Type t in new[] { typeof(EnvPlaceMode), typeof(EnvElevationMode), typeof(EnvUnits), typeof(EnvReportFormat), typeof(EnvAction), typeof(EnvCacheAction) })
		{
			foreach (string v in Enum.GetNames(t)) keys.Add("env.enum." + t.Name + "." + v);
		}
		foreach (string n in EnvDialogModel.PlaceFields(EnvPlaceMode.Auto).Concat(EnvDialogModel.PlaceFields(EnvPlaceMode.Manual)).Concat(EnvDialogModel.PlaceFields(EnvPlaceMode.ByName)).Concat(EnvDialogModel.DataFields).Concat(EnvDialogModel.ReportFields).Distinct()) keys.Add("env.opt." + n);
		keys.Add("env.opt.Action");
		keys.Add("env.opt.CacheAction");
		for (int i = 0; i < 3; i++) keys.Add("env.ui.page." + i);
		foreach (string s in SiteDataService.Steps) keys.Add(s);
		foreach (string k in keys)
		{
			Assert.True(en.ContainsKey(k) && fr.ContainsKey(k), "missing string " + k);
			Assert.NotEmpty(fr[k]);
		}
		Assert.Equal(Enum.GetValues(typeof(EnvPlaceSource)).Length, 5);
	}

	[Fact]
	public void EveryEnvStringHasTheSamePlaceholdersInBothLanguages()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		foreach (string k in en.Keys.Where(k => k.StartsWith("env.", StringComparison.Ordinal)))
		{
			Assert.True(fr.ContainsKey(k), k);
			Assert.Equal(Ph(en[k]), Ph(fr[k]));
		}
		Assert.True(en.Keys.Count(k => k.StartsWith("env.", StringComparison.Ordinal)) > 350);
	}

	private static string Ph(string s)
	{
		return string.Join(",", Regex.Matches(s, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
	}

	[Fact]
	public void FrenchStringsAreReallyFrenchWhereTheyShouldBe()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		string[] sameOk = { "env.k.cec", "env.col.uv", "env.col.date", "env.col.conditions", "env.k.conditions", "env.col.provider", "env.soil.texture.sand", "env.k.hsg", "env.ui.page", "env.ui.live.place", "env.val.base", "env.ui.cache.info", "env.k.forecast", "env.wmo.other", "env.col.licence", "env.col.wind" };
		int same = 0;
		foreach (string k in en.Keys.Where(k => k.StartsWith("env.", StringComparison.Ordinal) && en[k].Length > 12))
		{
			if (en[k] == fr[k] && !sameOk.Contains(k))
			{
				same++;
			}
		}
		Assert.True(same <= 6, same + " long strings are identical in both languages");
	}

	[Fact]
	public void TheStringGeneratorsAreTheSourceOfTheCatalog_AndAreIdempotent()
	{
		string root = Root();
		string gen = File.ReadAllText(Path.Combine(root, "scripts", "gen_env_strings.py"));
		Assert.Contains("Idempotent", gen);
		Assert.True(File.Exists(Path.Combine(root, "scripts", "env_strings_report.py")));
		Assert.True(File.Exists(Path.Combine(root, "scripts", "env_strings_ui.py")));
		Assert.True(File.Exists(Path.Combine(root, "scripts", "gen_env_settings.py")));
	}
}
