using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>
/// AUD-2 m-11: the repository's source guards used to scan only the files of their own module and the test project does not compile Terra.Plugin and Terra.Gh, so the legacy files were never checked.
/// These read every file of the Rhino layer (Terra.Plugin, Terra.Rhino, Terra.UI, Terra.Gh) as text.
/// </summary>
public class GlobalGuardTests
{
	private static string StripStrings(string line) => Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");

	[Fact]
	public void CommentSwallow_noStatementOfTheRhinoLayerHidesBehindADoubleSlash()
	{
		int checkedLines = 0;
		var bad = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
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
				if (Regex.IsMatch(comment, @"^\s*(return|var|int|double|if|for|foreach|while|throw)\b.*[;{}]\s*$")) bad.Add(SourceTree.Name(f) + ": code inside a comment: " + raw.Trim());
				else if (code.Length > 0 && !(code.EndsWith(";") || code.EndsWith("{") || code.EndsWith("}") || code.EndsWith(",") || code.EndsWith(")") || code.EndsWith(":") || code.EndsWith("]") || code.StartsWith("#")))
					bad.Add(SourceTree.Name(f) + ": an unfinished statement before a comment: " + raw.Trim());
			}
		}
		Assert.True(checkedLines > 500, "comment lines: " + checkedLines);
		Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
	}

	private static readonly Regex PromptStart = new Regex(@"new (GetOption|GetString|GetObject|GetNumber|GetPoint|GetInteger|GetColor)\(\)", RegexOptions.CultureInvariant);

	[Fact]
	public void AcceptNothing_everyPromptThatOffersEnterAcceptsNothing()
	{
		int prompts = 0, offering = 0;
		var bad = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
		{
			string[] lines = SourceTree.Code(f).Split('\n');
			for (int i = 0; i < lines.Length; i++)
			{
				if (!PromptStart.IsMatch(lines[i])) continue;
				prompts++;
				string window = string.Join("\n", lines.Skip(i).Take(16));
				Match p = Regex.Match(window, @"SetCommandPrompt\(\s*(?:Loc\.T\(\s*""([^""]+)""\s*\)|""([^""]*)"")");
				if (!p.Success) continue;
				string en = p.Groups[1].Success ? (Localization.Table("en").TryGetValue(p.Groups[1].Value, out string e) ? e : "") : p.Groups[2].Value;
				string fr = p.Groups[1].Success ? (Localization.Table("fr").TryGetValue(p.Groups[1].Value, out string r) ? r : "") : "";
				bool mentionsEnter = Regex.IsMatch(en, @"\bEnter\b") || Regex.IsMatch(fr, @"\bEntrée\b");
				if (!mentionsEnter) continue;
				offering++;
				if (!window.Contains("AcceptNothing(true)")) bad.Add(SourceTree.Name(f) + " line " + (i + 1) + ": " + en);
			}
		}
		Assert.True(prompts > 80, "prompts: " + prompts);
		Assert.True(offering > 10, "prompts that mention Enter: " + offering);
		Assert.True(bad.Count == 0, "a prompt that offers Enter does not accept it:\n" + string.Join("\n", bad));
	}

	[Fact]
	public void BackgroundWork_progressIsNeverCreatedAsAProgressOfT()
	{
		var bad = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
		{
			string code = SourceTree.Code(f);
			if (Regex.IsMatch(code, @"new Progress<")) bad.Add(SourceTree.Name(f) + ": Progress<T> captures the creating thread's context");
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
	}
}
