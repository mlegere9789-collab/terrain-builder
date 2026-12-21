using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>The documents of fix round S: the verification steps in both languages, the round document that names every finding, the differential notes and the references written by PROJ.</summary>
public sealed class FixSDocsTests
{
	private static string Read(string rel) => File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, rel.Replace('/', Path.DirectorySeparatorChar))).Replace('\u00a0', ' ')   // the French guides use no-break spaces before : ; ? ! (fix round V); these tests look for the words, not for the kind of space;

	[Theory]
	[InlineData("docs/RHINO_VERIFICATION.md", "Do and expect", "Send back")]
	[InlineData("docs/RHINO_VERIFICATION.fr.md", "Faire et attendre", "Renvoyer")]
	public void TheVerificationStepsOfThisRoundAreCo90ToCo92InBothLanguages(string rel, string doWord, string sendWord)
	{
		string doc = Read(rel);
		foreach (int n in new[] { 90, 91, 92 })
		{
			Match m = Regex.Match(doc, @"^### CO-" + n + @"\. .+$", RegexOptions.Multiline);
			Assert.True(m.Success, "CO-" + n + " in " + rel);
			int start = m.Index;
			int next = doc.IndexOf("\n### ", start + 5, StringComparison.Ordinal);
			string body = next < 0 ? doc.Substring(start) : doc.Substring(start, next - start);
			string colon = rel.EndsWith(".fr.md", StringComparison.Ordinal) ? " :**" : ":**";
			Assert.Contains("**" + doWord + colon, body);
			Assert.Contains("**" + sendWord + colon, body);
		}
		// they come after CO-86 and nothing was inserted before
		Assert.True(doc.IndexOf("### CO-90.", StringComparison.Ordinal) > doc.IndexOf("### CO-86.", StringComparison.Ordinal));
	}

	[Fact]
	public void TheRoundDocumentNamesEveryFindingAndTheDifferentialNotesListWhatChanges()
	{
		string round = Read("docs/FIXS.md");
		foreach (string id in new[] { "B-1", "B-2", "M-1", "M-2", "M-3", "M-4", "m-1", "m-2", "m-3", "m-4", "m-5", "m-6", "m-7", "m-8" })
		{
			Assert.Matches(@"\b" + Regex.Escape(id) + @"\b", round);
		}
		Assert.DoesNotContain("known but unfixed", round, StringComparison.OrdinalIgnoreCase);
		string diffs = Read("tests/Terra.Tests.Differential/IntentionalDiffs.md");
		Assert.Contains("## Fix round S", diffs);
		Assert.Contains("HeightMode", diffs);
		Assert.Contains("0.3048006096012192", diffs);
	}

	[Fact]
	public void TheReferencesWrittenByPROJAreInTheTestOutputAndSaySoAndTheGeneratorsAreInTheRepository()
	{
		foreach (string f in new[] { "fixs_vertical_pipeline_proj_reference.csv", "wkt_dialects_proj.json.gz", "matrix/sites.json", "copc_zero_bounds.copc.laz" })
		{
			Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "FixS", "Data", f.Replace('/', Path.DirectorySeparatorChar))), f);
		}
		foreach (string g in new[] { "gen_fixs_vertical_reference.py", "gen_fixs_wkt_dialects.py", "gen_fixs_esri_names.py", "gen_fixs_matrix.py", "gen_fixs_copc.py" })
		{
			Assert.True(File.Exists(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, "tools", "CrsRef", g)), g);
		}
		Assert.StartsWith("# PROJ 9.8.1", File.ReadLines(Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "fixs_vertical_pipeline_proj_reference.csv")).First());
	}
}
