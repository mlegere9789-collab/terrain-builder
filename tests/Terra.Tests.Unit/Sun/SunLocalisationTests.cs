using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

/// <summary>Every message code and every string key of the Sun module has an English and a French text; no placeholder is lost in translation; the sources use no key that is missing.</summary>
[Collection("Localization")]
public class SunLocalisationTests
{
	private static string RepoRoot()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d ?? throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
	}

	private static readonly Msg[] AllMessages =
	{
		SunMessages.W1100("Europe/Zurich", 12.4), SunMessages.W1101("UTC+02:00"), SunMessages.I1102("2026-06-21"), SunMessages.I1103("2026-12-21"), SunMessages.E1104(),
		SunMessages.E1105("Sun.Date", "21 Smarch"), SunMessages.W1106(), SunMessages.W1107(310.0, 20.0, 120.0), SunMessages.E1108(9999), SunMessages.E1109(),
	};

	[Fact]
	public void TheWholeStringTableIsCompleteInBothLanguages()
	{
		Assert.True(Localization.Complete);
		foreach (var kv in Localization.Table("en"))
		{
			Assert.True(Localization.Table("fr").ContainsKey(kv.Key), kv.Key);
		}
	}

	[Fact]
	public void EveryMessageHasFrenchTextWithTheArgumentsKept()
	{
		Assert.Equal(10, AllMessages.Length);
		Assert.Equal(AllMessages.Select(m => m.Code).Distinct().Count(), AllMessages.Length);
		bool before = Localization.French;
		try
		{
			foreach (Msg m in AllMessages)
			{
				Localization.French = false;
				string en = m.ToString();
				Localization.French = true;
				string fr = m.ToString();
				Assert.NotEqual(en, fr);
				Assert.StartsWith("[" + m.Code + " ", en);
				Assert.StartsWith("[" + m.Code + " ", fr);
				Assert.DoesNotContain("{0}", fr);
				Assert.DoesNotContain("{1}", fr);
				Assert.DoesNotContain("{2}", fr);
				// the French text is genuinely French, not the English one
				Assert.DoesNotMatch(@"\b(The|is not|Choose|Set|Use|Check)\b", fr.Replace("Sun.", "").Replace("Manual", "").Replace("Earth", ""));
			}
			Localization.French = true;
			Assert.Contains("Europe/Zurich", SunMessages.W1100("Europe/Zurich", 12.4).ToString());
			Assert.Contains("12", SunMessages.W1100("Europe/Zurich", 12.4).ToString());
			Assert.Contains("AVERTISSEMENT", SunMessages.W1100("Europe/Zurich", 12.4).ToString());
			Assert.Contains("BLOCAGE", SunMessages.E1104().ToString());
			Assert.Contains("Jour polaire", SunMessages.I1102("2026-06-21").ToString());
			Assert.Contains("« 21 Smarch »", SunMessages.E1105("Sun.Date", "21 Smarch").ToString());
			Assert.Contains("310", SunMessages.W1107(310.0, 20.0, 120.0).ToString());
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void SeveritiesAndCodesFollowTheLetter()
	{
		foreach (Msg m in AllMessages)
		{
			Severity expected = m.Code[0] == 'E' ? Severity.Block : (m.Code[0] == 'W' ? Severity.Warn : Severity.Info);
			Assert.Equal(expected, m.Severity);
			int n = int.Parse(m.Code.Substring(1));
			Assert.InRange(n, 1100, 1109);
		}
	}

	[Fact]
	public void LiteralKeysUsedInSourcesAllExist()
	{
		string root = RepoRoot();
		var rx = new Regex("\"(sun\\.[A-Za-z0-9_.]*)\"");
		var files = new List<string>();
		foreach (string dir in new[] { "src/Terra.Sun/Terra.Sun", "src/Terra.Rhino/Terra.RhinoSun", "src/Terra.Plugin/Terra.Plugin", "src/Terra.UI/Terra.UI" })
		{
			foreach (string f in Directory.GetFiles(Path.Combine(root, dir), "*.cs"))
			{
				string name = Path.GetFileName(f);
				if (dir.Contains("Plugin") && !name.StartsWith("Sun", StringComparison.Ordinal) && name != "SunCommandBase.cs")
				{
					continue;
				}
				if (dir.Contains("UI") && name != "SunDialog.cs")
				{
					continue;
				}
				files.Add(f);
			}
		}
		Assert.True(files.Count >= 20, files.Count.ToString());
		IReadOnlyDictionary<string, string> en = Localization.Table("en"), fr = Localization.Table("fr");
		int checkedKeys = 0;
		var prefixes = new List<string>();
		foreach (string f in files)
		{
			string text = File.ReadAllText(f);
			foreach (Match m in rx.Matches(text))
			{
				string key = m.Groups[1].Value;
				// a key followed by "+" is a prefix completed at run time: checked by the dynamic tests below
				int end = m.Index + m.Length;
				string after = text.Substring(end, Math.Min(8, text.Length - end)).TrimStart();
				if (after.StartsWith("+", StringComparison.Ordinal) || key.EndsWith(".", StringComparison.Ordinal))
				{
					prefixes.Add(key);
					continue;
				}
				// keys of the form sun.opt. + name etc. are not complete literals
				if (key == "sun.note." || key == "sun.moment." || key == "sun.term.")
				{
					continue;
				}
				Assert.True(en.ContainsKey(key), "missing English text for " + key + " in " + Path.GetFileName(f));
				Assert.True(fr.ContainsKey(key) && fr[key].Length > 0, "missing French text for " + key + " in " + Path.GetFileName(f));
				checkedKeys++;
			}
		}
		Assert.True(checkedKeys >= 60, "keys checked: " + checkedKeys);
		Assert.NotEmpty(prefixes);
	}

	[Fact]
	public void DynamicKeysExistForEveryValue()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en"), fr = Localization.Table("fr");
		var keys = new List<string>();
		keys.AddRange(Enumerable.Range(1, 12).Select(m => "sun.month." + m));
		keys.AddRange(new[] { "N", "E", "S", "W" }.Select(d => "sun.dir." + d));
		keys.AddRange(new[] { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" }.Select(d => "sun.compass." + d));
		keys.AddRange(Enum.GetNames(typeof(SunEventKind)).Select(k => "sun.event." + k.ToLowerInvariant()));
		keys.AddRange(Enum.GetNames(typeof(SunAction)).Select(a => "sun.ui.action." + a.ToLowerInvariant()));
		keys.AddRange(Enum.GetNames(typeof(SunAction)).Select(a => "sun.ui.run." + a.ToLowerInvariant()));
		keys.AddRange(Enumerable.Range(0, 3).Select(p => "sun.ui.page." + p));
		keys.AddRange(new[] { "sun.proj.stereo", "sun.proj.ortho", "sun.proj.equi", "sun.note.polarday", "sun.note.polarnight" });
		keys.AddRange(new[] { "spring.equinox", "summer.solstice", "autumn.equinox", "winter.solstice" }.Select(t => "sun.term." + t));
		foreach (string p in typeof(SunOptions).GetProperties().Select(p => p.Name).Concat(new[] { "Action" }))
		{
			keys.Add("sun.opt." + p);
		}
		foreach (LightMoment m in Enum.GetValues(typeof(LightMoment)))
		{
			var shot = LightSeries.Plan(new SeriesRequest { Observer = new Observer(0, 0), Zone = TimeZoneDb.Find("UTC"), Frame = new SunFrame(0), Kind = SeriesKind.DayStory, Date = new DateTime(2026, 3, 20) });
			Assert.NotEmpty(shot);
		}
		keys.AddRange(new[] { "bluedawn", "sunrise", "goldenmorning", "midmorning", "noon", "midafternoon", "goldenevening", "sunset", "bluedusk", "midnightsun", "custom" }.Select(k => "sun.moment." + k));
		foreach (string k in keys.Distinct())
		{
			Assert.True(en.ContainsKey(k) && en[k].Length > 0, "English " + k);
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, "French " + k);
		}
		// translations differ except for words that are the same in both languages
		var same = keys.Distinct().Where(k => en[k] == fr[k]).ToList();
		Assert.True(same.Count < 45, string.Join(",", same));
		Assert.All(Enumerable.Range(1, 12), m => Assert.NotEqual(SunText.Month(m, false), SunText.Month(m, true)));
	}

	[Fact]
	public void FormatKeysTakeTheArgumentsTheCodePasses()
	{
		// every {n} placeholder in a format string has a matching argument at run time
		Assert.Equal("Picture 3 of 8", SunText.F("sun.series.picture", false, 3, 8));
		Assert.Equal("Image 3 sur 8", SunText.F("sun.series.picture", true, 3, 8));
		foreach (var kv in Localization.Table("en").Where(k => k.Key.StartsWith("sun.", StringComparison.Ordinal) && k.Value.Contains("{")))
		{
			string fr = Localization.Table("fr")[kv.Key];
			var a = Regex.Matches(kv.Value, "\\{(\\d)\\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
			var b = Regex.Matches(fr, "\\{(\\d)\\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
			Assert.True(a.SequenceEqual(b), "placeholders of " + kv.Key);
		}
	}
}
