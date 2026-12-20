using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Render;
using Xunit;

namespace Terra.Tests.RenderTests;

/// <summary>Every message code and every string key of the Render module has an English and a French text with the same placeholders; the sources use no key that is missing; the command line speaks both languages.</summary>
[Collection("Localization")]
public class RenderLocalisationTests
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

	private static readonly Msg[] AllMessages =
	{
		RenderMessages.E1080(), RenderMessages.E1081("the camera and its target are at the same place"), RenderMessages.E1082("fbx", "format", "gltf, glb"), RenderMessages.E1083("a.glb", "an index is outside the vertices"), RenderMessages.E1084("size 5 x 5"),
		RenderMessages.W1085(1200000, 400000), RenderMessages.W1086(), RenderMessages.W1087(-8.2), RenderMessages.W1088(3), RenderMessages.I1089(1280, 720, 48, 12.3),
		RenderMessages.I1090(4, 120000, 9), RenderMessages.W1091(), RenderMessages.I1092(), RenderMessages.W1093(45), RenderMessages.E1094("access denied"),
		RenderMessages.I1095(24, "frames"), RenderMessages.I1096(63), RenderMessages.W1097(7), RenderMessages.W1098(14.5), RenderMessages.E1099(80),
	};

	[Fact]
	public void TheWholeStringTableIsCompleteInBothLanguages()
	{
		Assert.True(Localization.Complete);
	}

	[Fact]
	public void EveryCodeOf1080To1099IsUsedOnceAndHasATemplate()
	{
		Assert.Equal(20, AllMessages.Length);
		Assert.Equal(20, RenderMessages.Templates.Count);
		Assert.Equal(AllMessages.Select(m => m.Code).OrderBy(x => x), RenderMessages.Templates.Select(t => t.Code).OrderBy(x => x));
		Assert.All(RenderMessages.Templates, t =>
		{
			int n = int.Parse(t.Code.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
			Assert.InRange(n, 1080, 1099);
		});
		Assert.Equal(RenderMessages.Templates.Count, RenderMessages.Templates.Select(t => t.Code).Distinct().Count());
		Assert.Throws<ArgumentException>(() => RenderMessages.Make("E1000", ""));
	}

	[Fact]
	public void EveryMessageHasFrenchTextWithTheArgumentsKept()
	{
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
				Assert.DoesNotMatch(@"\{\d\}", fr);
				Assert.DoesNotMatch(@"\{\d\}", en);
				Assert.DoesNotMatch(@"\b(The scene|There is nothing|The sun is|The file|The camera|are out of range)\b", fr);
			}
			Localization.French = true;
			Assert.Contains("1 200 000".Replace(" ", ""), RenderMessages.W1085(1200000, 400000).ToString().Replace(" ", ""));
			Assert.Contains("AVERTISSEMENT", RenderMessages.W1087(-8.2).ToString());
			Assert.Contains("BLOCAGE", RenderMessages.E1080().ToString());
			Assert.Contains("« fbx »", RenderMessages.E1082("fbx", "format", "gltf, glb").ToString());
			Assert.Contains("8.2", RenderMessages.W1087(-8.2).ToString());
			Assert.Contains("63", RenderMessages.I1096(63).ToString());
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void TheEnglishTextsInTheTablesAreTheTemplatesOfTheCode()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en"), fr = Localization.Table("fr");
		foreach ((string code, Severity sev, string text, string fix) t in RenderMessages.Templates)
		{
			Assert.Equal(t.text, en["msg." + t.code + ".en"]);
			Assert.Equal(t.text, en["msg." + t.code + ".text"]);
			Assert.Equal(t.text, fr["msg." + t.code + ".en"]);
			Assert.Equal(t.fix, en["msg." + t.code + ".fixen"]);
			Assert.Equal(t.fix, en["msg." + t.code + ".fix"]);
			Assert.Equal(t.fix, fr["msg." + t.code + ".fixen"]);
			// same placeholders in French
			Func<string, string> holes = s => string.Join(",", Regex.Matches(s, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
			Assert.Equal(holes(t.text), holes(fr["msg." + t.code + ".text"]));
			Assert.Equal(holes(t.fix), holes(fr["msg." + t.code + ".fix"]));
			Assert.Equal(t.fix.Length == 0, fr["msg." + t.code + ".fix"].Length == 0);
			Assert.NotEqual(t.text, fr["msg." + t.code + ".text"]);
			// the severity letter matches the code
			Assert.Equal(t.sev == Severity.Block ? 'E' : (t.sev == Severity.Warn ? 'W' : 'I'), t.code[0]);
		}
	}

	[Fact]
	public void EverySourceKeyExistsInBothLanguagesAndEveryRenderKeyIsUsed()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en"), fr = Localization.Table("fr");
		List<string> sources = new List<string>();
		foreach (string dir in new[] { "src/Terra.Render", "src/Terra.Rhino/Terra.RhinoRender", "src/Terra.UI/Terra.UI", "src/Terra.Plugin/Terra.Plugin" })
		{
			foreach (string f in Directory.GetFiles(Path.Combine(Root(), dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")))
			{
				string n = Path.GetFileName(f);
				bool mine = dir == "src/Terra.Render" || dir == "src/Terra.Rhino/Terra.RhinoRender" || n.StartsWith("Render", StringComparison.Ordinal);
				if (mine)
				{
					sources.Add(File.ReadAllText(f));
				}
			}
		}
		string all = string.Join("\n", sources);
		HashSet<string> used = new HashSet<string>();
		foreach (Match m in Regex.Matches(all, "\"(render\\.[A-Za-z0-9_.]+)\""))
		{
			used.Add(m.Groups[1].Value);
		}
		Assert.True(used.Count > 40, "keys in the sources: " + used.Count);
		foreach (string k in used)
		{
			if (k.EndsWith(".", StringComparison.Ordinal))
			{
				// a prefix completed at run time: at least one key with it exists
				Assert.Contains(en.Keys, x => x.StartsWith(k, StringComparison.Ordinal));
				continue;
			}
			Assert.True(en.ContainsKey(k), "missing English text for " + k);
			Assert.True(fr.ContainsKey(k) && fr[k].Length > 0, "missing French text for " + k);
		}
		// dynamic keys: enum labels, option labels, views, formats, kinds, presets, times, run buttons
		foreach (Type t in new[] { typeof(RenderQuality), typeof(RenderView), typeof(RenderAnimation), typeof(RenderExportFormat), typeof(RenderLookMode), typeof(RenderAction) })
		{
			foreach (string v in Enum.GetNames(t))
			{
				Assert.True(en.ContainsKey("render.enum." + t.Name + "." + v) && fr["render.enum." + t.Name + "." + v].Length > 0, t.Name + "." + v);
				Assert.NotEqual(en["render.enum." + t.Name + "." + v], fr["render.enum." + t.Name + "." + v]);
			}
		}
		foreach (var p in typeof(RenderOptions).GetProperties())
		{
			Assert.True(en.ContainsKey("render.opt." + p.Name) && fr.ContainsKey("render.opt." + p.Name), p.Name);
		}
		foreach (string a in Enum.GetNames(typeof(RenderAction)))
		{
			Assert.True(en.ContainsKey("render.ui.run." + a.ToLowerInvariant()), a);
			Assert.True(en.ContainsKey("render.ui.action." + a.ToLowerInvariant()), a);
		}
		foreach (string k in new[] { "seconds", "minutes", "hours" })
		{
			Assert.Contains("{0}", en["render.time." + k]);
			Assert.Contains("{0}", fr["render.time." + k]);
		}
		foreach (QualityPreset p in Enum.GetValues(typeof(QualityPreset)))
		{
			Assert.True(en.ContainsKey("render.preset." + p));
		}
		foreach (ViewKind v in Enum.GetValues(typeof(ViewKind)))
		{
			Assert.True(en.ContainsKey("render.view." + v));
		}
		foreach (string f in SceneExporter.Formats)
		{
			Assert.True(en.ContainsKey("render.format." + f));
		}
		foreach (AnimationKind k in Enum.GetValues(typeof(AnimationKind)))
		{
			Assert.True(en.ContainsKey("render.kind." + k));
		}
		// the English and French of the same key are never identical except for names
		List<string> same = en.Keys.Where(k => k.StartsWith("render.", StringComparison.Ordinal) && en[k] == fr[k] && en[k].Length > 12).ToList();
		Assert.True(same.Count == 0, "untranslated: " + string.Join(", ", same));
	}

	[Fact]
	public void TheCommandLineModesListsEverythingInBothLanguages()
	{
		RenderEstimator.SetCalibrationForTests(250000.0);
		try
		{
			StringWriter o = new StringWriter(), e = new StringWriter();
			Assert.Equal(0, RenderCommandLine.Run(new[] { "render", "modes" }, o, e));
			string en = o.ToString();
			foreach (string w in new[] { "draft", "good", "best", "aerial", "top", "street", "panorama", "gltf", "glb", "usda", "usdz", "turntable", "year", "day", "Estimated time", "Quality levels" })
			{
				Assert.Contains(w, en);
			}
			StringWriter of = new StringWriter();
			Assert.Equal(0, RenderCommandLine.Run(new[] { "render", "modes", "--lang", "fr" }, of, e));
			string fr = of.ToString();
			Assert.Contains("Durée estimée", fr);
			Assert.Contains("Niveaux de qualité", fr);
			Assert.Contains("environ", fr);
			Assert.DoesNotContain("render.", fr);
			Assert.DoesNotContain("render.", en);
			Assert.False(Localization.French, "the language is put back");
		}
		finally
		{
			RenderEstimator.SetCalibrationForTests(0.0);
		}
	}
}
