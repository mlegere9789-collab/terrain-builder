using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>
/// F6: the command and dialog code of the Rhino layer (Terra.Plugin, Terra.Rhino, Terra.UI, Terra.Gh) says nothing in English by itself: every prompt, every line written to the command line
/// and every option name goes through the string table (English and French) or CmdOpt, option names are letters and digits with localised labels, and a new literal English prompt fails here.
/// </summary>
[Collection("Localization")]
public sealed class LiteralEnglishGuardTests
{
	private static readonly string[] Projects = { "Terra.Plugin", "Terra.Rhino", "Terra.UI", "Terra.Gh" };

	private static IEnumerable<string> Files()
	{
		string src = Path.Combine(RepoRoot.Path, "src");
		foreach (string p in Projects)
		{
			foreach (string f in Directory.GetFiles(Path.Combine(src, p), "*.cs", SearchOption.AllDirectories))
			{
				string sep = Path.DirectorySeparatorChar.ToString();
				if (f.Contains(sep + "obj" + sep) || f.Contains(sep + "bin" + sep))
				{
					continue;
				}
				yield return f;
			}
		}
	}

	private sealed record Call(string File, int Line, string Method, string Args);

	/// <summary>The source with comments blanked out (strings kept, same length so offsets agree).</summary>
	internal static string StripComments(string s)
	{
		StringBuilder sb = new StringBuilder(s.Length);
		int i = 0;
		while (i < s.Length)
		{
			char c = s[i];
			if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
			{
				int j = s.IndexOf('\n', i);
				if (j < 0) j = s.Length;
				sb.Append(' ', j - i);
				i = j;
			}
			else if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
			{
				int j = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
				j = j < 0 ? s.Length : j + 2;
				for (int k = i; k < j; k++) sb.Append(s[k] == '\n' ? '\n' : ' ');
				i = j;
			}
			else if (StringStart(s, i))
			{
				int j = StringEnd(s, i);
				sb.Append(s, i, j - i);
				i = j;
			}
			else if (c == '\'')
			{
				int j = i + 1;
				while (j < s.Length && s[j] != '\'') j += s[j] == '\\' ? 2 : 1;
				j = Math.Min(s.Length, j + 1);
				sb.Append(s, i, j - i);
				i = j;
			}
			else
			{
				sb.Append(c);
				i++;
			}
		}
		return sb.ToString();
	}

	private static bool StringStart(string s, int i)
	{
		if (s[i] == '"') return true;
		if (s[i] == '$' && i + 1 < s.Length && (s[i + 1] == '"' || (s[i + 1] == '@' && i + 2 < s.Length && s[i + 2] == '"'))) return true;
		if (s[i] == '@' && i + 1 < s.Length && (s[i + 1] == '"' || (s[i + 1] == '$' && i + 2 < s.Length && s[i + 2] == '"'))) return true;
		return false;
	}

	private static int StringEnd(string s, int i)
	{
		bool interp = false, verbatim = false;
		int j = i;
		while (s[j] != '"')
		{
			if (s[j] == '$') interp = true;
			if (s[j] == '@') verbatim = true;
			j++;
		}
		j++;
		while (j < s.Length)
		{
			char c = s[j];
			if (interp && c == '{')
			{
				if (j + 1 < s.Length && s[j + 1] == '{') { j += 2; continue; }
				j = HoleEnd(s, j + 1);
				continue;
			}
			if (interp && c == '}' && j + 1 < s.Length && s[j + 1] == '}') { j += 2; continue; }
			if (!verbatim && c == '\\') { j += 2; continue; }
			if (c == '"')
			{
				if (verbatim && j + 1 < s.Length && s[j + 1] == '"') { j += 2; continue; }
				return j + 1;
			}
			j++;
		}
		return s.Length;
	}

	private static int HoleEnd(string s, int j)
	{
		int depth = 0;
		while (j < s.Length)
		{
			char c = s[j];
			if (StringStart(s, j)) { j = StringEnd(s, j); continue; }
			if (c == '\'') { j++; while (j < s.Length && s[j] != '\'') j += s[j] == '\\' ? 2 : 1; j++; continue; }
			if (c == '(' || c == '[' || c == '{') depth++;
			else if (c == ')' || c == ']') depth--;
			else if (c == '}')
			{
				if (depth == 0) return j + 1;
				depth--;
			}
			j++;
		}
		return s.Length;
	}

	private static string ArgsOf(string s, int open)
	{
		int depth = 0, j = open;
		while (j < s.Length)
		{
			char c = s[j];
			if (StringStart(s, j)) { j = StringEnd(s, j); continue; }
			if (c == '\'') { j++; while (j < s.Length && s[j] != '\'') j += s[j] == '\\' ? 2 : 1; j++; continue; }
			if (c == '(' || c == '[' || c == '{') depth++;
			else if (c == ')' || c == ']' || c == '}')
			{
				depth--;
				if (depth == 0) return s.Substring(open + 1, j - open - 1);
			}
			j++;
		}
		return s.Substring(open + 1);
	}

	private static readonly Regex CallStart = new Regex(@"(?:\.SetCommandPrompt|RhinoApp\.WriteLine|RhinoApp\.Write|\.AddOption(?:Toggle|List|Integer|Double|Color)?|Dialogs\.ShowMessage|Dialogs\.ShowMessageBox)\(", RegexOptions.CultureInvariant);

	private static List<Call> Calls()
	{
		List<Call> list = new List<Call>();
		foreach (string f in Files())
		{
			string raw = File.ReadAllText(f);
			string s = StripComments(raw);
			foreach (Match m in CallStart.Matches(s))
			{
				int open = m.Index + m.Length - 1;
				int line = s.Take(m.Index).Count(ch => ch == '\n') + 1;
				list.Add(new Call(Path.GetRelativePath(RepoRoot.Path, f).Replace('\\', '/'), line, m.Value.TrimEnd('('), ArgsOf(s, open)));
			}
		}
		return list;
	}

	private static readonly Regex LocCall = new Regex(@"\b(?:Terra\.Core\.)?(?:Loc|Localization)\.[TF]\(\s*""([^""]*)""(?=\s*[,)])", RegexOptions.CultureInvariant);

	private static readonly Regex Literal = new Regex(@"\$?@?""((?:[^""\\]|\\.)*)""", RegexOptions.CultureInvariant);

	/// <summary>Strings that are not English words: formats, file extensions, language codes, unit symbols. A literal is English text when it still has a word of three letters after these and the interpolation holes are taken out.</summary>
	private static readonly HashSet<string> NotEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "html", "pdf", "json", "csv", "dxf", "svg", "obj", "stl", "step", "png", "txt", "xml", "iges", "ply", "fbx", "terrajob", "terrapreset" };

	private static List<string> EnglishLiterals(string args)
	{
		string stripped = LocCall.Replace(args, "Loc.T(\"\"");
		stripped = Regex.Replace(stripped, @"CmdOpt\.Pair\(""[A-Za-z][A-Za-z0-9]*""\)", "CmdOpt.Pair()");
		// the English name of an option (letters and digits) given together with its localised label
		stripped = Regex.Replace(stripped, @"LocalizeStringPair\(\s*""[A-Za-z][A-Za-z0-9]*""\s*,", "LocalizeStringPair(NAME,");
		stripped = Regex.Replace(stripped, @"\bPair\(\s*""[A-Za-z][A-Za-z0-9]*""\s*,\s*""[A-Za-z0-9.]+""\s*\)", "Pair()");
		List<string> found = new List<string>();
		foreach (Match m in Literal.Matches(stripped))
		{
			string body = Regex.Replace(m.Groups[1].Value, @"\{[^{}]*\}", "");
			if (Regex.IsMatch(body, @"^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)+$")) continue; // a string table key given to a helper
			foreach (Match w in Regex.Matches(body, @"[A-Za-z]{3,}"))
			{
				if (!NotEnglish.Contains(w.Value))
				{
					found.Add(m.Groups[1].Value);
					break;
				}
			}
		}
		return found;
	}

	[Fact]
	public void NoPromptMessageOrOptionOfTheRhinoLayerIsLiteralEnglish()
	{
		var calls = Calls();
		Assert.True(calls.Count > 400, "calls found: " + calls.Count);
		var bad = new List<string>();
		foreach (Call c in calls)
		{
			foreach (string lit in EnglishLiterals(c.Args))
			{
				bad.Add(c.File + ":" + c.Line + " " + c.Method + "(... \"" + (lit.Length > 70 ? lit.Substring(0, 70) + "..." : lit) + "\" ...)");
			}
		}
		Assert.True(bad.Count == 0, bad.Count + " literal English prompt(s), message(s) or option(s) in the Rhino layer; put them in the string table (Terra.Strings.Strings.en.json and .fr.json) and use Loc.T/Loc.F, or CmdOpt.Pair for an option:\n" + string.Join("\n", bad.Take(40)));
	}

	[Fact]
	public void OptionNamesAreLettersAndDigitsAndEveryLabelIsLocalisedWithoutAccents()
	{
		int names = 0;
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		foreach (Call c in Calls().Where(c => c.Method.Contains("AddOption")))
		{
			foreach (Match m in Regex.Matches(c.Args, @"CmdOpt\.Pair\(""([^""]*)""\)"))
			{
				names++;
				string name = m.Groups[1].Value;
				Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", name);
				Assert.True(en.ContainsKey("cmd.opt." + name), c.File + ": no English label for the option " + name);
				Assert.True(fr.ContainsKey("cmd.opt." + name), c.File + ": no French label for the option " + name);
				Assert.Matches("^[A-Za-z0-9]+$", fr["cmd.opt." + name]);
				Assert.Matches("^[A-Za-z0-9]+$", en["cmd.opt." + name]);
			}
			// no option is added by a raw name any more
			Assert.DoesNotMatch(@"^\s*""", c.Args);
		}
		Assert.True(names >= 70, "options found: " + names);
	}

	[Fact]
	public void EveryStringKeyUsedByTheRhinoLayerExistsInBothLanguagesWithTheSamePlaceholders()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		int keys = 0;
		var problems = new List<string>();
		foreach (string f in Files())
		{
			string s = StripComments(File.ReadAllText(f));
			foreach (Match m in LocCall.Matches(s))
			{
				string key = m.Groups[1].Value;
				if (key.Length == 0) continue;
				keys++;
				if (!en.ContainsKey(key)) { problems.Add(Path.GetFileName(f) + ": missing English " + key); continue; }
				if (!fr.ContainsKey(key) || fr[key].Length == 0) { problems.Add(Path.GetFileName(f) + ": missing French " + key); continue; }
				var pe = Regex.Matches(en[key], @"\{(\d+)").Select(x => x.Groups[1].Value).Distinct().OrderBy(x => x).ToList();
				var pf = Regex.Matches(fr[key], @"\{(\d+)").Select(x => x.Groups[1].Value).Distinct().OrderBy(x => x).ToList();
				if (!pe.SequenceEqual(pf)) problems.Add(key + ": placeholders differ");
			}
		}
		Assert.True(keys > 600, "keys used: " + keys);
		Assert.True(problems.Count == 0, string.Join("\n", problems.Take(30)));
	}

	[Fact]
	public void TheMovedCommandTextsAreTranslatedNotCopied()
	{
		var en = Localization.Table("en");
		var fr = Localization.Table("fr");
		int checkedKeys = 0;
		foreach (string key in en.Keys.Where(k => k.StartsWith("cmd.", StringComparison.Ordinal) && !k.StartsWith("cmd.opt.", StringComparison.Ordinal)))
		{
			if (en[key].Count(char.IsLetter) < 25) continue;
			checkedKeys++;
			Assert.NotEqual(en[key], fr[key]);
		}
		Assert.True(checkedKeys > 100, "long command texts: " + checkedKeys);
		// the internal ids and source names of 1.0.0 are no longer shown to the user
		foreach (string key in en.Keys.Where(k => k.StartsWith("cmd.", StringComparison.Ordinal)))
		{
			Assert.DoesNotContain("(F-10)", en[key]);
			Assert.DoesNotContain("AdaptiveTin", en[key]);
			Assert.DoesNotContain("plan items", en[key]);
			Assert.DoesNotContain("audit item A-17", en[key]);
		}
	}

	[Fact]
	public void FrenchPanelMnemonicsAreAsciiLetters()
	{
		foreach (var kv in Localization.Table("fr").Where(k => k.Key.StartsWith("panel.a.", StringComparison.Ordinal)))
		{
			int i = kv.Value.IndexOf('&');
			if (i >= 0 && i + 1 < kv.Value.Length)
			{
				Assert.True(kv.Value[i + 1] < 128, kv.Key + ": the mnemonic of " + kv.Value + " is not an ASCII letter");
			}
		}
	}
}
