using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Rhino;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

/// <summary>The repository's source rules, applied to the site data module's own files (the guard of another module is never applied to these and these never read another module's rows): comments never swallow code, option names are letters and digits with localised labels, every prompt that offers Enter accepts nothing, no English literal in a prompt, units come from one table, heavy work runs on worker threads, objects are added with their stamps, the library stays compatible with .NET Framework 4.8 and culture-independent, the dialog scrolls and fits a 1366 x 768 screen at 150 %, and above all: every network call goes through the one consent gate.</summary>
[Xunit.Collection("Localization")]
public class EnvGuardTests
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

	private static IEnumerable<string> LibraryFiles()
	{
		return Files("src/Terra.Env/Terra.Env");
	}

	private static IEnumerable<string> ShellFiles()
	{
		foreach (string f in Files("src/Terra.Rhino/Terra.RhinoEnv")) yield return f;
		foreach (string f in Files("src/Terra.Plugin/Terra.Plugin", n => n.StartsWith("Env", StringComparison.Ordinal) || n == "TerrainReport.cs" || n == "TerrainEnvCache.cs")) yield return f;
		foreach (string f in Files("src/Terra.UI/Terra.UI", n => n == "EnvDialog.cs")) yield return f;
	}

	private static IEnumerable<string> AllFiles()
	{
		foreach (string f in LibraryFiles()) yield return f;
		foreach (string f in ShellFiles()) yield return f;
		yield return Path.Combine(Root(), "src/Terra.Cli/EnvCli.cs");
	}

	private static string StripStrings(string line)
	{
		return Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
	}

	private static string CodeOf(string line)
	{
		string s = StripStrings(line);
		int c = s.IndexOf("//", StringComparison.Ordinal);
		return c >= 0 ? s.Substring(0, c) : s;
	}

	[Fact]
	public void TheModuleHasTheFilesTheGuardsLookAt()
	{
		Assert.True(LibraryFiles().Count() >= 15);
		Assert.True(ShellFiles().Count() >= 8);
	}

	[Fact]
	public void CommentSwallow_NoStatementHidesBehindADoubleSlash()
	{
		int checkedLines = 0;
		foreach (string f in AllFiles())
		{
			foreach (string raw in File.ReadAllLines(f))
			{
				string line = StripStrings(raw);
				int i = line.IndexOf("//", StringComparison.Ordinal);
				if (i < 0) continue;
				string code = line.Substring(0, i).Trim();
				string comment = line.Substring(i + 2);
				checkedLines++;
				if (comment.TrimStart().StartsWith("/", StringComparison.Ordinal)) continue;
				Assert.False(Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$"), "code inside a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				if (code.Length > 0)
				{
					Assert.True(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":"), "an unfinished statement before a comment in " + Path.GetFileName(f) + ": " + raw.Trim());
				}
			}
		}
		Assert.True(checkedLines > 10);
	}

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		Regex optionCall = new Regex(@"\.AddOption(?:Toggle|Double|Integer|List)?\(\s*([^,;)]+)");
		int calls = 0;
		foreach (string f in ShellFiles())
		{
			string text = File.ReadAllText(f);
			foreach (Match m in optionCall.Matches(text))
			{
				string arg = m.Groups[1].Value.Trim();
				calls++;
				Assert.True(arg.StartsWith("Pair(") || arg.StartsWith("OptionPair.") || arg.StartsWith("new Rhino.UI.LocalizeStringPair(") || arg.StartsWith("new LocalizeStringPair("), "an option without a localised label in " + Path.GetFileName(f) + ": " + arg);
			}
			foreach (Match m in Regex.Matches(text, "new (?:Rhino\\.UI\\.)?LocalizeStringPair\\(\\s*\"([^\"]*)\"\\s*,"))
			{
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", m.Groups[1].Value);
			}
		}
		Assert.True(calls >= 5, "option calls found: " + calls);
		foreach (Type t in new[] { typeof(EnvAction), typeof(EnvCacheAction), typeof(EnvPlaceMode), typeof(EnvElevationMode), typeof(EnvUnits), typeof(EnvReportFormat) })
		{
			Assert.All(Enum.GetNames(t), n => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", n));
		}
		Assert.All(typeof(EnvOptions).GetProperties(), p => Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", p.Name));
	}

	[Fact]
	public void AcceptNothing_EveryPromptThatOffersEnterAcceptsIt()
	{
		int prompts = 0;
		foreach (string f in ShellFiles())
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
		foreach (string f in ShellFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, "SetCommandPrompt\\(\\s*\"[^\"]"), "literal prompt in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "RhinoApp\\.WriteLine\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "Say\\(\\s*\"[A-Za-z]"), "literal command-line text in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "Text = \"[A-Za-z]"), "literal text of a control in " + Path.GetFileName(f));
			Assert.False(Regex.IsMatch(text, "ShowMessage\\(\\s*\"[A-Za-z]"), "literal message box in " + Path.GetFileName(f));
		}
	}

	[Fact]
	public void ModelUnitScale_UnitsComeFromTheOneTable()
	{
		foreach (string f in AllFiles())
		{
			Assert.DoesNotContain("RhinoMath.UnitScale", File.ReadAllText(f));
		}
		string store = File.ReadAllText(Path.Combine(Root(), "src/Terra.Rhino/Terra.RhinoEnv/RhinoEnvStore.cs"));
		Assert.Contains("RhinoUnits.UnitsPerMetre(doc", store);
		Assert.Contains("4.0 * unitsPerMetre", store);
		// the library knows no model unit at all
		foreach (string f in LibraryFiles())
		{
			Assert.DoesNotContain("UnitSystem", File.ReadAllText(f));
		}
	}

	[Fact]
	public void BackgroundWork_TheLoadingRunsInsideTheWorkerAndProgressIsNotCreatedThere()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/EnvActions.cs"));
		Assert.DoesNotContain("new Progress<", text);
		Assert.DoesNotContain("ctx.Step", text);
		foreach (string heavy in new[] { "EnvRunner.Run(", "SiteDataService.Load(" })
		{
			foreach (int at in AllIndexes(text, heavy))
			{
				int open = text.LastIndexOf("EnvWork.Run(", at, StringComparison.Ordinal);
				Assert.True(open >= 0, heavy + " outside a worker");
				int close = text.IndexOf("out ", open, StringComparison.Ordinal);
				Assert.True(close > at, heavy + " is not inside the EnvWork.Run lambda");
			}
		}
		Assert.Contains("EnvWork.Run(", text);
		string work = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/EnvWork.cs"));
		Assert.Contains("Task.Run", work);
		Assert.Contains("EscapeKeyPressed", work);
		Assert.True(work.IndexOf("new Sink()", StringComparison.Ordinal) < work.IndexOf("Task.Run", StringComparison.Ordinal));
		Assert.DoesNotContain("new Progress<", work);
		Assert.DoesNotContain("doc.", work);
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
		foreach (string f in ShellFiles())
		{
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text, @"doc\.Objects\.Add(Mesh|Brep|Curve|Polyline|Line|Point|Text|Surface|Extrusion|Circle)\("), "an object added without a stamp in " + Path.GetFileName(f));
		}
		string store = File.ReadAllText(Path.Combine(Root(), "src/Terra.Rhino/Terra.RhinoEnv/RhinoEnvStore.cs"));
		Assert.Contains("RhinoStamp.AddText(", store);
		Assert.Contains("public const string KindNote = \"env-note\"", store);
		Assert.Contains("DocStateUndo.Remember(", store);
	}

	[Fact]
	public void Net48_TheLibraryUsesOnlyApisThatExistOnNetFramework()
	{
		string[] banned = { "Math.Clamp(", "double.IsFinite(", "float.IsFinite(", "CreateTempSubdirectory", "Math.Cbrt(", "Math.FusedMultiplyAdd", "stackalloc", "Span<", "ReadOnlySpan<", ".AsSpan(", "Enumerable.Chunk(", "[^1]", "..^", "init;", "required ", "string.Join(',' ", "TakeLast(", "SkipLast(", "ToHashSet(", "TryAdd(", ".Append(Environment" };
		foreach (string f in LibraryFiles().Concat(Files("src/Terra.Rhino/Terra.RhinoEnv")))
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = CodeOf(line);
				foreach (string b in banned)
				{
					Assert.False(code.Contains(b), b + " in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				Assert.False(Regex.IsMatch(code, @"\bnew\(\)"), "target-typed new in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"\.Contains\(\s*'"), "string.Contains(char) is not in net48: " + Path.GetFileName(f) + ": " + line.Trim());
				Assert.False(Regex.IsMatch(code, @"\.Split\(\s*'[^']'\s*,\s*(StringSplitOptions|[A-Za-z]+\.)"), "Split(char, options) is not in net48: " + Path.GetFileName(f) + ": " + line.Trim());
			}
		}
	}

	[Fact]
	public void InvariantCulture_NumbersAreFormattedAndParsedWithoutTheComputerCulture()
	{
		foreach (string f in LibraryFiles())
		{
			foreach (string line in File.ReadAllLines(f))
			{
				string code = CodeOf(line);
				string whole = StripStrings(line);
				if (Regex.IsMatch(line.Split(new[] { "//" }, StringSplitOptions.None)[0], @"\.ToString\(\s*""[^""]+""\s*\)"))
				{
					Assert.Fail("a formatted ToString without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				if (Regex.IsMatch(code, @"\b(int|double|long)\.(Parse|TryParse)\(") && !line.Contains("Invariant"))
				{
					Assert.Fail("a parse without a culture in " + Path.GetFileName(f) + ": " + line.Trim());
				}
				Assert.False(code.Contains("string.Format(") && !line.Contains("Invariant"), "string.Format without a culture in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"\.ToLower\(\)|\.ToUpper\(\)"), "culture-dependent case change in " + Path.GetFileName(f));
				Assert.False(code.Contains("new Regex(") && !line.Contains("CultureInvariant"), "a Regex without CultureInvariant in " + Path.GetFileName(f));
				Assert.False(Regex.IsMatch(code, @"Regex\.(IsMatch|Match|Replace|Split)\(") && !line.Contains("CultureInvariant") && Regex.IsMatch(whole, @"Regex\.(IsMatch|Match|Replace|Split)\([^;]*\)\s*;?$") && !line.Contains("RegexOptions"), "a Regex call without CultureInvariant in " + Path.GetFileName(f) + ": " + line.Trim());
				Assert.False(code.Contains("DateTime.Now") || code.Contains("DateTime.Today"), "the local clock in " + Path.GetFileName(f));
			}
		}
	}

	[Fact]
	public void TheLibraryReadsTheClockOnlyWhereItIsInjected()
	{
		foreach (string f in LibraryFiles())
		{
			string name = Path.GetFileName(f);
			string text = File.ReadAllText(f);
			int n = Regex.Matches(text, "DateTime\\.UtcNow").Count;
			if (name == "EnvClient.cs" || name == "EnvRunner.cs")
			{
				Assert.True(n <= 2, name + " reads the clock " + n + " times");
			}
			else
			{
				Assert.Equal(0, n);
			}
		}
	}

	// ------------------------------------------------------------------------ the consent gate
	[Fact]
	public void EveryNetworkCallGoesThroughTheOneGate()
	{
		string[] net = { "HttpClient", "WebClient", "WebRequest", "HttpWebRequest", "TcpClient", "Socket(", "FtpWebRequest", "Dns.", "Ping(", "HttpBlobGet", "HttpClientGet", "NominatimGeocoder", "PlaceResolver", "TileDownloader", "Process.Start" };
		Dictionary<string, string[]> allowed = new Dictionary<string, string[]>
		{
			["EnvClient.cs"] = new[] { "HttpClient", "HttpBlobGet" },
			["EnvService.cs"] = new[] { "PlaceResolver" },
			["Ui.cs"] = new string[0],
		};
		foreach (string f in AllFiles())
		{
			string name = Path.GetFileName(f);
			foreach (string line in File.ReadAllLines(f))
			{
				string code = CodeOf(line);
				foreach (string n in net)
				{
					if (Regex.IsMatch(code, @"(?<![A-Za-z])" + Regex.Escape(n)))
					{
						Assert.True(allowed.TryGetValue(name, out string[] ok) && ok.Any(o => n.Contains(o) || o.Contains(n)), n + " outside the gate in " + name + ": " + line.Trim());
					}
				}
			}
		}
	}

	[Fact]
	public void TheTransportIsCalledOnlyByTheClientAndTheDefaultTransportIsCreatedOnlyByTheRunner()
	{
		foreach (string f in AllFiles())
		{
			string name = Path.GetFileName(f);
			string text = string.Join("\n", File.ReadAllLines(f).Select(CodeOf));
			if (name != "EnvClient.cs")
			{
				Assert.False(Regex.IsMatch(text, @"[Tt]ransport\.Get\("), "the transport is called in " + name);
				Assert.False(text.Contains("_o.Transport"), "the transport is reached in " + name);
			}
			if (name != "EnvRunner.cs" && name != "EnvClient.cs")
			{
				Assert.False(text.Contains("new HttpEnvTransport("), "a real transport is created in " + name);
			}
		}
		string client = File.ReadAllText(Path.Combine(Root(), "src/Terra.Env/Terra.Env/EnvClient.cs"));
		int gate = client.IndexOf("EnvConsent.Decide(_o.OnlineConsent, _o.OfflineMode)", StringComparison.Ordinal);
		int call = client.IndexOf("_o.Transport.Get(", StringComparison.Ordinal);
		int registry = client.IndexOf("EnvProviderRegistry.Owner(uri)", StringComparison.Ordinal);
		Assert.True(registry > 0 && gate > registry && call > gate, "the transport call must come after the registry check and the consent decision");
		Assert.Equal(1, Regex.Matches(client, @"_o\.Transport\.Get\(").Count);
	}

	[Fact]
	public void TheRegistryIsTheOnlyPlaceThatNamesAHost()
	{
		foreach (string f in AllFiles())
		{
			string name = Path.GetFileName(f);
			if (name == "EnvProviders.cs" || name == "EnvApis.cs")
			{
				continue;
			}
			string text = File.ReadAllText(f);
			Assert.False(Regex.IsMatch(text.Replace("http://www.w3.org/2000/svg", ""), "\"https?://"), "an address is written in " + name);
		}
		string apis = File.ReadAllText(Path.Combine(Root(), "src/Terra.Env/Terra.Env/EnvApis.cs"));
		foreach (Match m in Regex.Matches(apis, "\"(https://[a-z0-9.\\-]+)/"))
		{
			string host = m.Groups[1].Value;
			string path = host.Contains("archive-api") ? "v1/archive" : (host.Contains("isric") ? "soilgrids/v2.0/x" : (host.Contains("usgs") ? "fdsnws/event/1/x" : "v1/forecast"));
			string probe = host + "/" + path;
			Assert.True(EnvProviderRegistry.Owner(new Uri(probe)) != null, "an address that the registry does not own: " + host);
		}
	}

	[Fact]
	public void NothingInTheModuleNamesACountry()
	{
		foreach (string f in AllFiles())
		{
			string text = File.ReadAllText(f);
			Assert.DoesNotMatch("Lambert|IGN\\b|swisstopo|EPSG:2154|EPSG:2056|Switzerland|\"France\"|Deutschland", text);
		}
		string strings = string.Join("\n", Localization.Table("en").Where(kv => kv.Key.StartsWith("env.", StringComparison.Ordinal)).Select(kv => kv.Value));
		Assert.DoesNotMatch("Lambert|swisstopo|IGN\\b", strings);
	}

	[Fact]
	public void UiLayout_DialogScrollsHasBackAndExitAndFitsASmallScreenAtLargeText()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src/Terra.UI/Terra.UI/EnvDialog.cs"));
		Assert.Contains("FormLayout.Scroll(", text);
		Assert.Contains("env.ui.back", text);
		Assert.Contains("env.ui.exit", text);
		Assert.Contains("AbortButton", text);
		Assert.Contains("DefaultButton", text);
		Assert.Contains("WindowPlacement.Compute(", text);
		Assert.Contains("Resizable = true", text);
		Assert.DoesNotContain("Resizable = false", text);
		Assert.Equal(3, Regex.Matches(text, "FormLayout\\.Scroll\\(").Count);
		Assert.Contains("SettingsPanel(", text);
		WindowPlacement.Rect r = WindowPlacement.Compute(null, 0, 0, 1366 / 1.5, 768 / 1.5, 560, 400, 780, 640);
		Assert.True(r.Width <= 1366 / 1.5 && r.Height <= 768 / 1.5);
		Assert.True(r.MinWidth <= r.Width && r.MinHeight <= r.Height);
		Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 1366 / 1.5 + 1 && r.Y + r.Height <= 768 / 1.5 + 1);
		WindowPlacement.Rect big = WindowPlacement.Compute(null, 0, 0, 3840, 2160, 560, 400, 780, 640);
		Assert.Equal(780, big.Width);
		Assert.Equal(640, big.Height);
	}

	[Fact]
	public void PluginAssemblyIdentity_CommandsAreRegisteredByEnglishName()
	{
		foreach (string n in new[] { "TerrainReport", "TerrainEnvCache" })
		{
			string src = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/" + n + ".cs"));
			Assert.Contains("class " + n + " : TerraCommand", src);
			Assert.Contains("EnglishName => \"" + n + "\"", src);
			Assert.Matches("^Terrain[A-Z][A-Za-z]+$", n);
			Assert.Contains(n, Manual.Topics.Keys);
		}
		Assert.Equal("env-report", Manual.Topics["TerrainReport"]);
		Assert.Equal("env-cache", Manual.Topics["TerrainEnvCache"]);
	}

	[Fact]
	public void TheTerrainReportCommandStillOpensTheBuildReportThroughTheSameCode()
	{
		string actions = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/EnvActions.cs"));
		Assert.Contains("terrain-report-", actions);
		Assert.Contains("BuildRunner.LastReport", actions);
		Assert.Contains("panel.report", actions);
		string cmd = File.ReadAllText(Path.Combine(Root(), "src/Terra.Plugin/Terra.Plugin/TerrainReport.cs"));
		Assert.Contains("EnvAction.BuildReport", cmd);
		Assert.Contains("SaveDefaults", cmd);
	}

	[Fact]
	public void TheCliHasTheEnvCommandAndTheReportAlias()
	{
		string cli = File.ReadAllText(Path.Combine(Root(), "src/Terra.Cli/Cli.cs"));
		Assert.Contains("case \"env\":", cli);
		Assert.Contains("EnvCli.Run(a)", cli);
		Assert.Contains("\"--site\"", cli);
		string src = File.ReadAllText(Path.Combine(Root(), "src/Terra.Cli/EnvCli.cs"));
		foreach (string o in new[] { "--lat", "--lon", "--place", "--elevation", "--zone", "--online", "--offline", "--refresh", "--cache", "--topics", "--years", "--forecast-days", "--base-temp", "--decimals", "--units", "--format", "--out", "--french", "providers", "cache", "--clear" })
		{
			Assert.Contains("\"" + o + "\"", src);
			Assert.Contains(o, Manual.Markdown("en"));
			Assert.Contains(o, Manual.Markdown("fr"));
		}
	}
}
