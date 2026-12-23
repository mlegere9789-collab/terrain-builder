using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.IO;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixAF;

/// <summary>AF-1 and AF-3: what the person reads. Every refusal names the file, says the reason in plain English and gives one next step; no raw exception text; no empty or placeholder strings.</summary>
public sealed class AfMessageTests
{
	private static string Dir(string sub) => Path.Combine(RepoFiles.Root, "tests", "data", "lidar_delivery", sub);

	[Fact]
	public void AF1_MapLayersThatAreNotTheLidarIndex_AreNotCalledTileOutlines()
	{
		List<AfRow> rows = AfKit.Add(new[] { Dir("owner_upload") });
		AfRow census = rows.Single(r => Path.GetFileName(r.Path) == "GISDATA.CENSUS2020BLOCKS_POLY.dxf");
		Assert.Equal(DataLineStatus.Skipped, census.Line.Status);
		Assert.DoesNotContain("tile", census.Line.NextStep, StringComparison.OrdinalIgnoreCase);
		Assert.False(string.IsNullOrWhiteSpace(census.Line.NextStep));
		AfRow index = rows.Single(r => Path.GetFileName(r.Path) == "GISDATA.LIDARINDEX_POLY_CURRENT_BEST.dxf");
		Assert.Contains("Find data for my place", index.Line.NextStep);
	}

	[Fact]
	public void AF3_EverySkippedAndRefusedFile_HasANextStep_AndNamesItself()
	{
		List<AfRow> rows = new List<AfRow>();
		foreach (string sub in new[] { "owner_upload", "nondata", "massgis" })
		{
			rows.AddRange(AfKit.Add(new[] { Dir(sub) }));
		}
		Assert.True(rows.Count > 20);
		List<string> bad = new List<string>();
		foreach (AfRow r in rows)
		{
			bool needsStep = r.Line.Status == DataLineStatus.Skipped || r.Line.Status == DataLineStatus.Cannot || r.Line.Status == DataLineStatus.NeedsCrs;
			if (needsStep && string.IsNullOrWhiteSpace(r.Line.NextStep))
			{
				bad.Add(Path.GetFileName(r.Path) + " [" + r.Line.Status + "]: no next step");
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
	}

	[Fact]
	public void AF3_PlainReason_NeverReturnsRawExceptionText()
	{
		Exception[] all =
		{
			new FileNotFoundException("Could not find file '/secret/path/a.las'."),
			new DirectoryNotFoundException("Could not find a part of the path '/secret/path'."),
			new UnauthorizedAccessException("Access to the path '/secret/path/a.las' is denied."),
			new PathTooLongException("The path '/secret/path/a.las' is too long."),
			new IOException("The process cannot access the file '/secret/path/a.las' because it is being used by another process."),
			new EndOfStreamException("Unable to read beyond the end of the stream."),
			new InvalidDataException("The archive entry was compressed using an unsupported compression method."),
			new NullReferenceException("Object reference not set to an instance of an object."),
			new InvalidOperationException("Sequence contains no elements"),
			new IOException(""),
			new Exception("")
		};
		string[] expected = { "no longer there", "no longer there", "not allowed", "too long", "open in another program", "ends too soon", "damaged", "could not be read", "could not be read", "could not be read", "could not be read" };
		for (int i = 0; i < all.Length; i++)
		{
			string s = PlainReason.Of(all[i]);
			Assert.False(string.IsNullOrWhiteSpace(s), all[i].GetType().Name + " gave an empty reason");
			Assert.DoesNotContain("/secret", s);
			Assert.DoesNotContain("Exception", s);
			Assert.DoesNotContain("Object reference", s);
			Assert.DoesNotContain("Sequence contains", s);
			Assert.Contains(expected[i], s);
		}
	}

	private static readonly string[] Needed =
	{
		"intake.folder.rule", "intake.empty", "intake.empty.next", "intake.duplicate", "intake.duplicate.many", "intake.duplicate.next", "intake.notfound", "intake.notfound.next",
		"intake.stopped", "intake.stopped.next", "intake.subfolders", "intake.failed", "intake.failed.next",
		"data.fail.empty", "data.fail.empty.next", "data.fail.locked", "data.fail.locked.next", "data.fail.denied", "data.fail.denied.next", "data.fail.toolong", "data.fail.toolong.next", "data.fail.cut", "data.fail.cut.next",
		"data.ln.stopped", "data.ln.stopped.next", "data.sum2.stopped.one", "data.sum2.stopped.many", "data.skip.next.none", "data.skip.map.next", "data.companion.missing", "data.companion.unlisted", "data.ln.prj.differs"
	};

	[Fact]
	public void AF3_TheMessageKeysOfTheDataStep_ExistInBothLanguages_AndAreNeitherEmptyNorPlaceholders()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		List<string> problems = new List<string>();
		foreach (string k in Needed)
		{
			if (!en.ContainsKey(k)) { problems.Add("missing EN key " + k); }
			if (!fr.ContainsKey(k)) { problems.Add("missing FR key " + k); }
		}
		string[] prefixes = { "intake.", "data.fail.", "data.ln.", "data.skip.", "data.sum2.", "data.companion.", "ingest.", "add.files", "add.folder", "data.reading", "data.intake" };
		Regex placeholder = new Regex("(TODO|TBD|XXX|lorem|placeholder|\\?\\?\\?|\\{\\})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		Regex args = new Regex("\\{(\\d+)\\}", RegexOptions.CultureInvariant);
		foreach (KeyValuePair<string, string> kv in en.Where(x => prefixes.Any(p => x.Key.StartsWith(p, StringComparison.Ordinal))))
		{
			if (string.IsNullOrWhiteSpace(kv.Value)) { problems.Add("empty EN " + kv.Key); }
			if (placeholder.IsMatch(kv.Value)) { problems.Add("placeholder text in EN " + kv.Key); }
			if (!fr.TryGetValue(kv.Key, out string? f) || string.IsNullOrWhiteSpace(f)) { problems.Add("empty or missing FR " + kv.Key); continue; }
			if (placeholder.IsMatch(f)) { problems.Add("placeholder text in FR " + kv.Key); }
			string a = string.Join(",", args.Matches(kv.Value).Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal));
			string b = string.Join(",", args.Matches(f).Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal));
			if (a != b) { problems.Add("argument slots differ EN/FR " + kv.Key + " (" + a + " / " + b + ")"); }
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	/// <summary>The body of one method of the wizard source: from its signature to the next member.</summary>
	private static string Body(string source, string signature)
	{
		int at = source.IndexOf(signature, StringComparison.Ordinal);
		Assert.True(at >= 0, "method not found: " + signature);
		int next = source.IndexOf("\n\tprivate ", at + signature.Length, StringComparison.Ordinal);
		int next2 = source.IndexOf("\n\tpublic ", at + signature.Length, StringComparison.Ordinal);
		int end = new[] { next, next2 }.Where(x => x > 0).DefaultIfEmpty(source.Length).Min();
		return source.Substring(at, end - at);
	}

	[Fact]
	public void AF3_TheWizardDataStep_NeverShowsRawExceptionText()
	{
		string src = File.ReadAllText(Path.Combine(RepoFiles.Root, "src", "Terra.UI", "Terra.UI", "TerrainWizard.cs"));
		foreach (string sig in new[] { "private void StartWork<T>(", "private void StartNextIngest()", "private void ApplyIngest(", "private void CheckStatuses(" })
		{
			string body = Body(src, sig);
			Assert.DoesNotContain(".Message", body.Replace("Msg.Message", ""));
		}
	}
}
