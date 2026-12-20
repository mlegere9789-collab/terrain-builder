using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Tests.Global;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// The neutrality reading of src (QC-6): docs/NEUTRALITY_REVIEW.md lists every class of occurrence and every file that keeps a place name, with its reason, and the instances that applied to any place and were fixed, each with the
/// test that fails without the fix. This test keeps the document and the guard lists in step: a file that is allowed but not in the document, or a "Found and fixed" row whose test does not exist, fails.
/// </summary>
public sealed class NeutralityReviewTests
{
	private static string Doc => KTestKit.ReadRepo("docs/NEUTRALITY_REVIEW.md");

	[Fact]
	public void TheReviewNamesEveryClassAndEveryAllowedFileWithItsReason()
	{
		string doc = Doc;
		foreach (var c in PlaceAllowLists.Classes)
		{
			Assert.Contains("### Class `" + c.Key + "`", doc);
		}
		foreach (PlaceAllowLists.Entry e in PlaceAllowLists.Entries)
		{
			Assert.True(doc.Contains("`" + e.File + "`"), "the review does not list " + e.File);
			Assert.True(doc.Contains(e.Reason), "the review does not give the reason of " + e.File);
		}
		foreach (PlaceAllowLists.ResourceEntry r in PlaceAllowLists.Resources)
		{
			Assert.True(doc.Contains("`" + r.File + "`"), "the review does not list " + r.File);
			Assert.True(doc.Contains(r.Reason), "the review does not give the reason of " + r.File);
		}
	}

	[Fact]
	public void EveryFoundAndFixedRowNamesATestThatExists()
	{
		string doc = Doc;
		int start = doc.IndexOf("## Found and fixed", StringComparison.Ordinal);
		Assert.True(start > 0);
		string table = doc.Substring(start);
		var rows = Regex.Matches(table, @"^\|\s*(\d+)\s*\|.*?\|\s*`(Terra\.Tests\.[A-Za-z0-9_.]+)`\s*\|\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant).Cast<Match>().ToList();
		Assert.True(rows.Count >= 10, "rows: " + rows.Count);
		foreach (Match m in rows)
		{
			string full = m.Groups[2].Value;
			int dot = full.LastIndexOf('.');
			Type t = typeof(NeutralityReviewTests).Assembly.GetType(full.Substring(0, dot));
			Assert.True(t != null, "the test class does not exist: " + full);
			Assert.True(t.GetMethod(full.Substring(dot + 1)) != null, "the test does not exist: " + full);
		}
	}

	[Fact]
	public void TheReviewStatesWhatWasReadAndHowManyLines()
	{
		string doc = Doc;
		Assert.Contains("## What was read", doc);
		Assert.Matches(@"\d{3} lines of C#", doc);
		Assert.Matches(@"\d{3} lines of resource files", doc);
	}
}
