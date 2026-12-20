using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Ux;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>
/// QC-4 M-3: the residual literal-English guard watched prompts and messages only. English still reached a French user through helpers that build a sentence and return it, through
/// <c>ToString()</c> overrides, through default parameters and through the names the plug-in stores ("Area 2", "Zone 3"). This sweep reads EVERY string literal of the Rhino layer
/// (Terra.Plugin, Terra.Rhino, Terra.UI) and fails on English prose that is not in the string table, with a short list of contexts that are not for the person's eyes (log lines, exception text,
/// layer and document-text keys, file filters, date formats), each stated here with its reason.
/// </summary>
[Collection("Localization")]
public sealed class LiteralEnglishSweepTests
{
	private static readonly string[] Projects = { "Terra.Plugin", "Terra.Rhino", "Terra.UI" };

	/// <summary>Files whose text is not part of the product's user interface: the builder's own diagnostic (TerrainSelfTest writes a technical report for the builders, not for the person).</summary>
	private static readonly string[] DiagnosticFiles = { "SelfTest.cs", "SelfTestReport.cs", "TerrainSpike.cs", "TerrainBenchmark.cs" };

	private static readonly HashSet<string> NotEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"html", "pdf", "json", "csv", "dxf", "svg", "obj", "stl", "step", "png", "txt", "xml", "iges", "ply", "fbx", "las", "laz", "copc", "tiff", "jpeg", "ign", "esc", "terrain", "builder", "rhino", "brep", "mesh", "rhp", "yak",
		"terra", "tin", "nurbs", "gltf", "glb", "usd", "dwg", "xyz", "lod", "epsg", "crs", "sha", "utc", "shapefile", "geojson", "min", "max"
	};

	/// <summary>The words (three letters or more) of a literal that are English prose: not a format name, not an identifier. Holes of interpolated strings are not part of the text.</summary>
	internal static List<string> ProseWords(string literal)
	{
		string text = literal;
		string previous;
		do
		{
			previous = text;
			text = Regex.Replace(text, @"\{[^{}]*\}", " ");
		}
		while (text != previous);
		var words = new List<string>();
		foreach (Match m in Regex.Matches(text, @"[A-Za-z]{3,}", RegexOptions.CultureInvariant))
		{
			if (!NotEnglish.Contains(m.Value)) words.Add(m.Value);
		}
		return words;
	}

	/// <summary>True when the literal is a sentence or a label that a person would read: an English word with a space in the text (also a trailing one, as in "Area " + n), or an English word followed by punctuation that ends a sentence or introduces a value.</summary>
	internal static bool IsProse(string literal)
	{
		if (literal.Length < 3) return false;
		if (Regex.IsMatch(literal, @"^[A-Za-z0-9_.\-:/\\*|#@%$]*$")) return false; // an identifier, a key, a path, a format name
		if (Regex.IsMatch(literal, @"^[yMdHhmsfz:\- /.,T]+$")) return false;        // a date or time format
		if (literal.Contains("|*.")) return false;                                    // a file filter
		if (literal.Contains("::") || literal.StartsWith("Terrain Builder ", StringComparison.Ordinal) || literal.StartsWith("Terra.", StringComparison.Ordinal)) return false; // layer and document-text keys, looked up by later commands
		var words = ProseWords(literal);
		if (words.Count == 0) return false;
		string stripped = Regex.Replace(literal, @"\{[^{}]*\}", " ");
		return stripped.Contains(' ') || Regex.IsMatch(stripped, @"[.:!?)]\s*$");
	}

	/// <summary>
	/// The names of the things Terrain Builder creates IN THE MODEL: objects, layers, materials, blocks, exported scene names and file names. They are English in every language on purpose (the manual says so under
	/// "Names in the model"): scripts, Grasshopper and a model shared between a French and an English Rhino find the same names, and later commands look several of them up. What the plug-in SAYS
	/// (windows, command line, drawing text, stored job names) is never in this list.
	/// </summary>
	private static readonly string[] ModelNameStems =
	{
		"terrain-", "Terrain section ", "Terrain profile", "Terrain figure ", "Terrain photo ", "Terrain Flora - ", "Terra sky ", "Contour label ", "Contour ", "Footprint ", "Spot ", "Probe ",
		"Shadow", "shadow ", "Sun hours ", "hours ", "legend ", "path ", " NURBS patch (", "patch ", "Source credit", " TerrainSection", " exporter", "Site data", "Rhino model", "neutral grey", "rhino material",
		" (2D: distance, height)", " translated)", " WATER", "{value"
	};

	/// <summary>Values stored as data (stamp values compared by later checks) and Rhino command macros, which are not text for the person.</summary>
	private static readonly string[] DataValues = { "FAILED VERIFICATION", "UNVERIFIED", "VERIFIED" };

	private static bool IsModelNameOrData(string body)
	{
		return ModelNameStems.Any(stem => body.StartsWith(stem, StringComparison.Ordinal)) || DataValues.Contains(body) || body.StartsWith("_", StringComparison.Ordinal) || body.StartsWith("!", StringComparison.Ordinal) || Regex.IsMatch(body, @"^[A-Za-z0-9_.]+$");
	}

	private static readonly Regex NameAssignment = new Regex(@"\b(?:problem|error|reason|note|notes|message|msg|label|title|text|detail|hint|status|summary|prompt)\s*(?:=|:)\s*\$?""((?:[^""\\]|\\.)*)""", RegexOptions.CultureInvariant);

	internal static IEnumerable<(string File, int Line, string Literal, string Why)> Hits()
	{
		foreach (string project in Projects)
		{
			string dir = Path.Combine(RepoRoot.Path, "src", project);
			foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
			{
				string sep = Path.DirectorySeparatorChar.ToString();
				if (f.Contains(sep + "obj" + sep) || f.Contains(sep + "bin" + sep) || DiagnosticFiles.Contains(Path.GetFileName(f))) continue;
				string s = LiteralEnglishGuardTests.StripComments(File.ReadAllText(f));
				int i = 0;
				while (i < s.Length)
				{
					if (!LiteralEnglishGuardTests.StringStart(s, i))
					{
						if (s[i] == '\'')
						{
							int j = i + 1;
							while (j < s.Length && s[j] != '\'') j += s[j] == '\\' ? 2 : 1;
							i = j + 1;
							continue;
						}
						i++;
						continue;
					}
					int end = LiteralEnglishGuardTests.StringEnd(s, i);
					string raw = s.Substring(i, end - i);
					int q = raw.IndexOf('"');
					string body = raw.Length > q + 1 ? raw.Substring(q + 1, Math.Max(0, raw.Length - q - 2)) : "";
					int lineStart = s.LastIndexOf('\n', Math.Max(0, i - 1)) + 1;
					int lineEnd = s.IndexOf('\n', i);
					string line = s.Substring(lineStart, (lineEnd < 0 ? s.Length : lineEnd) - lineStart);
					int lineNo = s.Take(i).Count(c => c == '\n') + 1;
					i = end;
					if (IsExemptLine(line) || IsModelNameOrData(body)) continue;
					bool prose = IsProse(body);
					bool assignedWord = !prose && ProseWords(body).Count > 0 && NameAssignment.Matches(line).Cast<Match>().Any(m => m.Groups[1].Value == body);
					if (prose || assignedWord)
					{
						yield return (Path.GetRelativePath(RepoRoot.Path, f).Replace('\\', '/'), lineNo, body, prose ? "prose" : "assigned to a message variable");
					}
				}
			}
		}
	}

	/// <summary>Lines that are not for the person's eyes: the log, exception text (the plug-in's catch blocks print the localised message of the catalog), debug traces, and the keys that store things in the document.</summary>
	private static bool IsExemptLine(string line)
	{
		return line.Contains("TerraPlugin.Log(") || line.Contains(".Log(") || Regex.IsMatch(line, @"(^|\s)Log\(") || line.Contains("throw new ") || line.Contains("Debug.") || line.Contains("Trace.")
			|| line.Contains("DocStateUndo.Remember(") || line.Contains("SetUserString(") || line.Contains("GetUserString(") || line.Contains("Strings.SetString(") || line.Contains("Strings.GetValue(")
			|| line.Contains("[Guid(") || line.Contains("Assembly") || line.Contains(".Step(\"") || line.Contains("Lang.Fr ?") || line.Contains("Process.Start") || line.Contains("Console.");
	}

	[Fact]
	public void NoStringLiteralOfTheRhinoLayerIsEnglishProseOutsideTheStringTable()
	{
		var hits = Hits().ToList();
		Assert.True(hits.Count == 0, hits.Count + " English literal(s) in the Rhino layer; put them in the string table (EN+FR) and use Localization.T/F:\n" + string.Join("\n", hits.Take(60).Select(h => h.File + ":" + h.Line + " [" + h.Why + "] \"" + (h.Literal.Length > 90 ? h.Literal.Substring(0, 90) + "..." : h.Literal) + "\"")));
	}

	/// <summary>Every English text that the audit found (QC-4 M-3), as it stood before the fix, is caught by the rules above.</summary>
	[Theory]
	[InlineData("Choose an area to see the estimate.")]
	[InlineData("Estimate: ")]
	[InlineData("Refined estimate (measured on a pilot): {buildEstimate}")]
	[InlineData("no sources chosen")]
	[InlineData("reading the tiles...")]
	[InlineData("the audit blocks these files")]
	[InlineData("Choose an area first.")]
	[InlineData("The curve is not closed. Pick a closed curve (or close it first).")]
	[InlineData("The curve is not planar. Pick a planar closed curve (it is used as seen from above).")]
	[InlineData("The surface has no closed outline (all edges must join into a loop).")]
	[InlineData("{st} {(int)(f * 100.0)}%{value4} (Esc cancels)")]
	[InlineData(", about {Math.Max(1, (int)Math.Round(totalSeconds * (1.0 - f) / f))} s left")]
	[InlineData("NURBS patches")]
	[InlineData("The document is not saved yet: the photo texture was written to the temporary folder.")]
	[InlineData("Choose elevation tiles, a folder, or a ZIP of tiles (type is detected from content, not the extension)")]
	[InlineData("Settings group (Enter when done)")]
	[InlineData("altitudes ")]
	[InlineData(", {datum.Offset:+0.###;-0.###} m offset")]
	[InlineData("ellipsoidal heights (RGF93, converted from IGN69)")]
	[InlineData("Area ")]
	[InlineData("Zone ")]
	[InlineData("Redetail ")]
	[InlineData("Section ")]
	[InlineData("curve {i + 1}")]
	[InlineData("{nodes:N0} nodes, {(Exact ? \"\" : \"about \")}{TotalFaces:N0} faces ({Vertices:N0} vertices), about {MemoryMB:F0} MB, about {Seconds:F1} s [{Basis}]")]
	public void EveryTextTheAuditFoundWouldHaveBeenCaught(string literal)
	{
		Assert.True(IsProse(literal), "not caught: " + literal);
	}

	[Theory]
	[InlineData("problem = \"closed\";", "closed")]
	[InlineData("string problem = \"closed\";", "closed")]
	[InlineData("error = \"failed\";", "failed")]
	public void AWordAssignedToAMessageVariableIsCaughtToo(string line, string literal)
	{
		Assert.Single(NameAssignment.Matches(line).Cast<Match>().Where(m => m.Groups[1].Value == literal));
	}

	[Fact]
	public void TheGuardDoesNotFlagKeysFormatsOrLogLines()
	{
		Assert.False(IsProse("Terra.JobId"));
		Assert.False(IsProse("wizard.session.noarea"));
		Assert.False(IsProse("yyyy-MM-dd HH:mm"));
		Assert.False(IsProse("LAS, LAZ|*.las;*.laz|*|*.*"));
		Assert.False(IsProse("Terrain::Spot heights"));
		Assert.False(IsProse("Terrain Builder stored job"));
		Assert.False(IsProse("html"));
		Assert.False(IsProse("{0}:{1}"));
	}

	[Fact]
	public void TheJobSettingsMenuHasLocalisedNamesAndChoices()
	{
		string src = File.ReadAllText(Path.Combine(RepoRoot.Path, "src/Terra.Plugin/Terra.Plugin/JobOptionPrompt.cs"));
		// no option is added by a bare name any more, and the choices of a list carry their words
		Assert.DoesNotMatch(@"\.AddOption(?:Toggle|List|Integer|Double)?\(\s*SafeName\(", src);
		Assert.DoesNotMatch(@"\(IEnumerable<string>\)\s*\w+\.Choices", src);
		Assert.Contains("ChoiceLabels.Text(", src);
		Assert.Contains("WizardUi.GroupTitle(", src);
		Assert.Contains("cmd.jop.groups", src);
	}

	[Fact]
	public void TheStoredNamesAreBuiltFromTheStringTable()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (string k in new[] { "name.area", "name.zone", "name.redetail", "name.section", "name.curve", "rhino.aoi.circle", "rhino.aoi.curve" })
		{
			Assert.True(en.ContainsKey(k) && fr.ContainsKey(k), k);
		}
		// "Area n" and "Zone n" stay different words in French: an extra area is "Zone n", a detail zone is "Zone de détail n"
		Assert.NotEqual(fr["name.area"], fr["name.zone"]);
		foreach (string f in new[] { "Terrain.cs", "TerrainBuild.cs", "TerrainRedetail.cs", "Pick.cs" })
		{
			string src = File.ReadAllText(Path.Combine(RepoRoot.Path, "src/Terra.Plugin/Terra.Plugin", f));
			Assert.DoesNotMatch("\"(Area|Zone|Redetail|Section|curve) \"\\s*\\+", src);
		}
	}
}
