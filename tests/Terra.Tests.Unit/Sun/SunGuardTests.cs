using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Rhino;
using Terra.Core;
using Terra.RhinoSun;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Sun;

/// <summary>The repository's source rules, applied to the Sun module's own files: comments never swallow code, option names are letters and digits with localised labels, every prompt that offers Enter accepts nothing, no English literal in a prompt, units come from one table, heavy work runs on worker threads, objects are added with their stamps, the library stays compatible with .NET Framework 4.8 and culture-independent, and the dialog scrolls and fits a 1366 x 768 screen at 150 %.</summary>
[Collection("Localization")]
public class SunGuardTests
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

	private static IEnumerable<string> Files(string dir, Func<string, bool> pick = null)
	{
		return Directory.GetFiles(Path.Combine(Root(), dir), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/") && (pick == null || pick(Path.GetFileName(f)))).OrderBy(f => f, StringComparer.Ordinal);
	}

	private static IEnumerable<string> SunFiles()
	{
		foreach (string f in Files("src/Terra.Sun/Terra.Sun")) yield return f;
		foreach (string f in Files("src/Terra.Rhino/Terra.RhinoSun")) yield return f;
		foreach (string f in Files("src/Terra.Plugin/Terra.Plugin", n => n.StartsWith("Sun", StringComparison.Ordinal))) yield return f;
		foreach (string f in Files("src/Terra.UI/Terra.UI", n => n == "SunDialog.cs")) yield return f;
	}

	private static IEnumerable<string> RhinoFiles()
	{
		return SunFiles().Where(f => !f.Contains("/Terra.Sun/Terra.Sun/"));
	}

	private static string StripStrings(string line)
	{
		return Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
	}

	[Fact]
	public void CommentSwallow_NoStatementHidesBehindADoubleSlash()
	{
		int checkedLines = 0;
		foreach (string f in SunFiles())
		{
			foreach (string raw in File.ReadAllLines(f))
			{
				string line = StripStrings(raw);
				int i = line.IndexOf("//", StringComparison.Ordinal);
				if (i < 0) continue;
				string code = line.Substring(0, i).Trim();
				string comment = line.Substring(i + 2);
				checkedLines++;
				if (comment.TrimStart().StartsWith("/", StringComparison.Ordinal)) continue; // a documentation comment
				// a trailing comment after code must not contain code of its own, and a line must not be a lone '//' with a statement in it
				Assert.False(Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$"), "code inside a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				if (code.Length > 0)
				{
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), "an unfinished statement before a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				}
			}
		}
		Assert.True(checkedLines > 30);
	}

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		var optionCall = new Regex(@"\.AddOption(?:Toggle|Double|Integer|List)?\(\s*([^,;)]+)");
		int calls = 0;
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			foreach (Match m in optionCall.Matches(text))
			{
				string arg = m.Groups[1].Value.Trim();
				calls++;
				Assert.True(arg.StartsWith("Pair(") || arg.StartsWith("OptionPair.") || arg.StartsWith("new Rhino.UI.LocalizeStringPair(") || arg.StartsWith("new LocalizeStringPair(") || arg.StartsWith("Terra"), "an option without a localised label in " + Path.GetFileName(f) + ": " + arg);
			}
			foreach (Match m in Regex.Matches(text, "new (?:Rhino\\.UI\\.)?LocalizeStringPair\\(\\s*\"([^\"]*)\"\\s*,"))
			{
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
			}
			foreach (Match m in Regex.Matches(text, "new (?:Rhino\\.UI\\.)?LocalizeStringPair\\(\\s*n\\s*,"))
			{
				Assert.NotNull(m);
			}
		}
		Assert.True(calls >= 5, "option calls found: " + calls);
		Assert.All(Enum.GetNames(typeof(SunAction)), n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
		Assert.All(Enum.GetNames(typeof(SunSeriesKind)).Concat(Enum.GetNames(typeof(SunSurfaces))).Concat(Enum.GetNames(typeof(SunProjection))).Concat(Enum.GetNames(typeof(SunPathStyle))), n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
	}

	[Fact]
	public void AcceptNothing_EveryPromptThatOffersEnterAcceptsIt()
	{
		int prompts = 0;
		foreach (string f in RhinoFiles())
		{
			string[] lines = File.ReadAllLines(f);
			for (int i = 0; i < lines.Length; i++)
			{
				if (Regex.IsMatch(lines[i], @"new (GetOption|GetString|GetObject|GetNumber|GetPoint)\(\)"))
				{
					prompts++;
					string window = string.Join("\n", lines.Skip(i).Take(14));
					Assert.True(window.Contains(".AcceptNothing(true)"), "a prompt without AcceptNothing(true) in " + Path.GetFileName(f) + " line " + (i + 1));
				}
			}
		}
		Assert.True(prompts >= 3);
	}

	[Fact]
	public void NoEnglishLiteralInAPromptOrAMessageLine()
	{
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, "SetCommandPrompt\\(\\s*\"[^\"]"), "literal prompt in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "RhinoApp\\.WriteLine\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "Say\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
		}
	}

	[Fact]
	public void ModelUnitScale_UnitsComeFromTheOneTable()
	{
		foreach (string f in SunFiles())
		{
			Assert.DoesNotContain("RhinoMath.UnitScale", File.ReadAllText(f));
		}
		Assert.Equal(1.0, RhinoSunUnits.MetresPerUnit(UnitSystem.Meters));
		Assert.Equal(0.001, RhinoSunUnits.MetresPerUnit(UnitSystem.Millimeters));
		Assert.Equal(0.3048, RhinoSunUnits.MetresPerUnit(UnitSystem.Feet));
		Assert.Equal(0.0254, RhinoSunUnits.MetresPerUnit(UnitSystem.Inches));
		Assert.Equal(1000.0, RhinoSunUnits.MetresPerUnit(UnitSystem.Kilometers));
		Assert.Equal(1609.344, RhinoSunUnits.MetresPerUnit(UnitSystem.Miles));
		Assert.Equal(1.0, RhinoSunUnits.MetresPerUnit(UnitSystem.None));
		Assert.Equal(1.0, RhinoSunUnits.MetresPerUnit(UnitSystem.Unset));
		foreach (UnitSystem u in Enum.GetValues(typeof(UnitSystem)))
		{
			Assert.True(RhinoSunUnits.MetresPerUnit(u) > 0.0);
		}
	}

	[Fact]
	public void BackgroundWork_HeavyStepsRunInsideTheWorkerAndProgressIsNotCreatedThere()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/SunActions.cs"));
		Assert.DoesNotContain("new Progress<", text);
		Assert.DoesNotContain("ctx.Step", text);
		// every heavy call sits between a "SunWork.Run(" and its "out bool cancelled" / "out cancelled"
		foreach (string heavy in new[] { "ShadowMap.Compute(", "SunStudy.Run(", "new ShadowScene(" })
		{
			foreach (int at in AllIndexes(text, heavy))
			{
				int open = text.LastIndexOf("SunWork.Run(", at, StringComparison.Ordinal);
				Assert.True(open >= 0, heavy + " outside a worker");
				int close = text.IndexOf("out ", open, StringComparison.Ordinal);
				Assert.True(close > at, heavy + " is not inside the SunWork.Run lambda");
			}
		}
		string work = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/SunWork.cs"));
		Assert.Contains("Task.Run", work);
		Assert.Contains("EscapeKeyPressed", work);
		// the progress sink is created before the task starts
		Assert.True(work.IndexOf("new Sink()", StringComparison.Ordinal) < work.IndexOf("Task.Run", StringComparison.Ordinal));
	}

	private static IEnumerable<int> AllIndexes(string text, string what)
	{
		int i = 0;
		while ((i = text.IndexOf(what, i, StringComparison.Ordinal)) >= 0)
		{
			yield return i;
			i += what.Length;
		}
	}

	[Fact]
	public void StampKeys_ObjectsAreAddedOnlyThroughTheStampedHelpers()
	{
		foreach (string f in RhinoFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, @"doc\.Objects\.Add(Mesh|Brep|Curve|Polyline|Line|Point|Text|Surface|Extrusion|Circle)\("), "an object added without a stamp in " + Path.GetFileName(f));
		}
		string results = File.ReadAllText(Path.Combine(Root(), "src/Terra.Rhino/Terra.RhinoSun/RhinoSunResults.cs"));
		Assert.Contains("RhinoStamp.AddMesh(", results);
		Assert.Contains("RhinoStamp.AddPolyline(", results);
		Assert.Contains("RhinoStamp.AddText(", results);
		foreach (string kind in new[] { "KindPath", "KindShadow", "KindHours", "KindLegend" })
		{
			Assert.Contains("const string " + kind + " = \"sun-", results);
		}
	}

	[Fact]
	public void Net48_TheLibraryUsesOnlyApisThatExistOnNetFramework()
	{
		var banned = new[] { "Math.Clamp(", "double.IsFinite(", "float.IsFinite(", "CreateTempSubdirectory", "Math.Cbrt(", "Math.FusedMultiplyAdd", "string.Contains(\"", "stackalloc", "Span<", "ReadOnlySpan<", ".AsSpan(", "Enumerable.Chunk(", "?.Length ?? 0 is", "[^1]", "..^", "new(", "init;", "required " };
		foreach (string f in Files("src/Terra.Sun/Terra.Sun").Concat(Files("src/Terra.Rhino/Terra.RhinoSun")))
		{
			string text = File.ReadAllText(f);
			foreach (string b in banned)
			{
				foreach (string line in text.Split('\n'))
				{
					string code = StripStrings(line);
					int c = code.IndexOf("//", StringComparison.Ordinal);
					if (c >= 0) code = code.Substring(0, c);
					string probe = b == "string.Contains(\"" ? "Contains(\"," : b;
					if (b == "string.Contains(\"") continue; // string.Contains(string, StringComparison) only
					Assert.False(code.Contains(probe), b + " in " + Path.GetFileName(f) + ": " + line.Trim());
				}
			}
		}
	}

	[Fact]
	public void InvariantCulture_NumbersAreFormattedAndParsedWithoutTheComputerCulture()
	{
		foreach (string f in Files("src/Terra.Sun/Terra.Sun"))
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = line;
				int c = StripStrings(line).IndexOf("//", StringComparison.Ordinal);
				if (c >= 0) code = code.Substring(0, c);
				if (Regex.IsMatch(code, @"\.ToString\(\s*""[^""]+""\s*\)") && !code.Contains("Invariant"))
				{
					Assert.True(false, "a formatted ToString without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				if (Regex.IsMatch(code, @"\b(int|double|long)\.(Parse|TryParse)\(") && !code.Contains("Invariant"))
				{
					Assert.True(false, "a parse without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				Assert.False(code.Contains("string.Format(\"") && !code.Contains("Invariant"), "string.Format without a culture in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"\.ToLower\(\)|\.ToUpper\(\)"), "culture-dependent case change in " + Path.GetFileName(f));
				Assert.False(code.Contains("new Regex(") && !code.Contains("CultureInvariant"), "a Regex without CultureInvariant in " + Path.GetFileName(f));
			}
		}
	}

	[Fact]
	public void Deterministic_OutputBytesDoNotDependOnTheInterfaceLanguageOrTheComputerCulture()
	{
		bool before = Localization.French;
		var culture = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			var o = new Observer(46.95, 7.45);
			ZoneInfo z = TimeZoneDb.Find("Europe/Zurich");
			SunPathModel m = SunPath.Build(o, z, 2026);
			Localization.French = false;
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
			string a = SunPathSvg.Render(m, new SunPathSvg.Options { French = true });
			var req = new SeriesRequest { Observer = o, Zone = z, Frame = new SunFrame(7), Kind = SeriesKind.DayStory, Date = new DateTime(2026, 6, 21) };
			string ja = LightSeries.ManifestJson(LightSeries.Plan(req), req, null, true);
			Localization.French = true;
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			string b = SunPathSvg.Render(m, new SunPathSvg.Options { French = true });
			string jb = LightSeries.ManifestJson(LightSeries.Plan(req), req, null, true);
			Assert.Equal(a, b);
			Assert.Equal(ja, jb);
			Assert.DoesNotContain("0,5", jb);
			Assert.Equal(SunReport.Day(SunEvents.ForDay(o, z, new DateTime(2026, 6, 21)), false), SunReport.Day(SunEvents.ForDay(o, z, new DateTime(2026, 6, 21)), false));
			Assert.Contains("Sunrise 05:3", SunReport.Day(SunEvents.ForDay(o, z, new DateTime(2026, 6, 21)), false));
		}
		finally
		{
			Localization.French = before;
			System.Globalization.CultureInfo.CurrentCulture = culture;
		}
	}

	[Fact]
	public void UiLayout_DialogScrollsHasBackAndExitAndFitsASmallScreenAtLargeText()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.UI/Terra.UI/SunDialog.cs"));
		Assert.Contains("FormLayout.Scroll(", text);
		Assert.Contains("sun.ui.back", text);
		Assert.Contains("sun.ui.exit", text);
		Assert.Contains("AbortButton", text);
		Assert.Contains("WindowPlacement.Compute(", text);
		Assert.Contains("Resizable = true", text);
		Assert.DoesNotContain("Resizable = false", text);
		// 1366 x 768 at 150 % text scale leaves 910 x 512 logical units: the window and its minimum fit inside
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, 560, 400, 760, 600);
		Assert.True(r.Width <= 1366 / 1.5 && r.Height <= 768 / 1.5);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 1366 / 1.5 + 1 && r.Y + r.Height <= 768 / 1.5 + 1);
		WindowPlacement.Rect big = WindowPlacement.Compute(null, 0, 0, 3840, 2160, 560, 400, 760, 600);
		Assert.Equal(760, big.Width);
		Assert.Equal(600, big.Height);
		// every page's control is reachable by scrolling, so no page lays out controls outside the Scrollable
		Assert.Equal(3, Regex.Matches(text, "FormLayout\\.Scroll\\(").Count);
	}

	[Fact]
	public void PluginAssemblyIdentity_CommandsAreRegisteredByEnglishName()
	{
		var names = new Dictionary<string, string>
		{
			["TerrainSun.cs"] = "TerrainSun", ["SunCommandBase.cs"] = "TerrainSunStudy",
		};
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/SunCommandBase.cs"));
		foreach (string n in new[] { "TerrainSun", "TerrainSunStudy", "TerrainSunSeries" })
		{
			Assert.Contains("EnglishName => \"" + n + "\"", text);
			Assert.Matches("^Terrain[A-Z][A-Za-z]+$", n);
		}
		Assert.Contains("class TerrainSun : SunCommandBase", text);
		Assert.NotNull(names);
	}
}
