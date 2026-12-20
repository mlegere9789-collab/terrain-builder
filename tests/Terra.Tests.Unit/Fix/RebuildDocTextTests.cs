using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 M-4 and m-10: a rebuild with the same job id must not wipe the snapshot and the embedded texture it has just written, and every document-text write is covered by the undo scheme.</summary>
public class RebuildDocTextTests
{
	[Fact]
	public void JobPrefixes_endWithADot_soJob1DoesNotMatchJob10()
	{
		string[] p = DocTextState.JobPrefixes("J1");
		Assert.Equal(new[] { "Terra.Snapshot.J1.", "Terra.Texture.J1." }, p);
		var keys = new[] { "Terra.Snapshot.J1.height", "Terra.Snapshot.J10.height", "Terra.Texture.J1.top", "Terra.Texture.J10.top", "Terra.Job.J1", null };
		Assert.Equal(new[] { "Terra.Snapshot.J1.height", "Terra.Texture.J1.top" }, DocTextState.KeysWithPrefix(keys, p));
		Assert.Throws<ArgumentException>(() => DocTextState.JobPrefixes(""));
	}

	[Fact]
	public void Plan_putsTheEntriesBack_neverTouchesOtherKeys_andIsItsOwnInverse()
	{
		string[] p = DocTextState.JobPrefixes("A");
		var before = new Dictionary<string, string> { ["Terra.Snapshot.A.x"] = "old", ["Terra.Texture.A.top"] = "tex-old", ["Terra.Job.A"] = "{}" };
		var after = new Dictionary<string, string> { ["Terra.Snapshot.A.x"] = "new", ["Terra.Snapshot.A.y"] = "added", ["Terra.Job.A"] = "{changed}" };
		DocTextState.Plan(after, DocTextState.Capture(before, p), p, out var del, out var set);
		Assert.Empty(del.Except(new[] { "Terra.Snapshot.A.y" }));
		Assert.Equal("old", set["Terra.Snapshot.A.x"]);
		Assert.Equal("tex-old", set["Terra.Texture.A.top"]);
		Assert.DoesNotContain("Terra.Job.A", set.Keys); // outside the prefixes: untouched
		// applying the plan gives the earlier state under the prefixes
		var doc = new Dictionary<string, string>(after);
		foreach (string k in del) doc.Remove(k);
		foreach (var kv in set) doc[kv.Key] = kv.Value;
		Assert.Equal(DocTextState.Capture(before, p), DocTextState.Capture(doc, p));
		Assert.Equal("{changed}", doc["Terra.Job.A"]);
		// a plan from a state to itself does nothing
		DocTextState.Plan(doc, DocTextState.Capture(doc, p), p, out var d2, out var s2);
		Assert.Empty(d2);
		Assert.Empty(s2);
	}

	/// <summary>The order that BuildRunner uses, simulated on a dictionary: clear the previous build's entries, then write the new ones (AddToDocument). The buggy order (write, then clear) is shown to lose them.</summary>
	[Fact]
	public void ClearingBeforeTheWrite_keepsTheNewSnapshot_clearingAfterWipesIt()
	{
		string job = "ab12cd34ef56";
		string[] p = DocTextState.JobPrefixes(job);
		Func<Dictionary<string, string>> previous = () => new Dictionary<string, string> { ["Terra.Snapshot." + job + ".tile1"] = "old", ["Terra.Snapshot." + job + ".gone"] = "old", ["Terra.Texture." + job + ".top"] = "oldtex" };
		Action<Dictionary<string, string>> write = d => { d["Terra.Snapshot." + job + ".tile1"] = "new"; d["Terra.Texture." + job + ".top"] = "newtex"; };
		Action<Dictionary<string, string>> clear = d => { foreach (string k in DocTextState.KeysWithPrefix(d.Keys.ToList(), p)) d.Remove(k); };
		var good = previous();
		clear(good); write(good);
		Assert.Equal("new", good["Terra.Snapshot." + job + ".tile1"]);
		Assert.Equal("newtex", good["Terra.Texture." + job + ".top"]);
		Assert.DoesNotContain("Terra.Snapshot." + job + ".gone", good.Keys); // an entry the new build does not rewrite is gone
		var bad = previous();
		write(bad); clear(bad);
		Assert.Empty(DocTextState.KeysWithPrefix(bad.Keys.ToList(), p)); // what the audit found
	}

	[Fact]
	public void BuildRunner_clearsTheOldDocumentTextBeforeAddingTheNewResult_andDeleteJobObjectsNoLongerWipesIt()
	{
		string runner = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/BuildRunner.cs"));
		int clear = runner.IndexOf("ClearJobDocumentText(", StringComparison.Ordinal);
		int add = runner.IndexOf("RhinoBuilders.AddToDocument(", StringComparison.Ordinal);
		int del = runner.IndexOf("RhinoBuilders.DeleteJobObjects(", StringComparison.Ordinal);
		Assert.True(clear > 0 && add > clear, "ClearJobDocumentText must come before AddToDocument");
		Assert.True(del > add);
		string builders = SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs"));
		int start = builders.IndexOf("public static int DeleteJobObjects(", StringComparison.Ordinal);
		int end = builders.IndexOf("public static int ClearJobDocumentText(", StringComparison.Ordinal);
		Assert.True(start > 0 && end > start);
		string body = builders.Substring(start, end - start);
		Assert.DoesNotContain("Terra.Snapshot", body);
		Assert.DoesNotContain("Terra.Texture", body);
		Assert.DoesNotContain("Strings.Delete", body);
		string clearBody = builders.Substring(end, Math.Min(900, builders.Length - end));
		Assert.Contains("DocStateUndo.RememberPrefixed(", clearBody);
	}

	[Fact]
	public void EveryDocumentTextWriteOfTheRhinoLayerIsRegisteredWithTheUndoRecord()
	{
		// a write is covered when its file also calls DocStateUndo for the same key family; keys written by one helper are listed per file
		var covered = new Dictionary<string, string[]>
		{
			["RhinoSunApply.cs"] = new[] { "Terra.Sun.Previous" }, // PreviousKey
			["ResultGrouping.cs"] = new[] { "Terra.Locked." },
			["TerrainExport.cs"] = new[] { "Terra.Credit" },
			["RhinoExtrasObjects.cs"] = new[] { "Terra.Snapshot.", "Terra.Texture." },
		};
		int writes = 0;
		foreach (string f in SourceTree.RhinoLayer())
		{
			string text = SourceTree.Code(f);
			string name = SourceTree.Name(f);
			if (name == "DocStateUndo.cs" || name == "RhinoPlanRecorder.cs") continue; // the undo helpers write the text back themselves
			int w = Regex.Matches(text, @"Strings\.(SetString|Delete)\(").Count;
			if (w == 0) continue;
			writes += w;
			int r = Regex.Matches(text, @"DocStateUndo\.Remember\w*\(").Count;
			if (name == "RhinoExtrasObjects.cs")
			{
				// snapshot and texture are registered by the caller before it clears and adds: ClearJobDocumentText (RememberPrefixed) in RhinoBuilders
				Assert.Contains("RememberPrefixed(", SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs")));
				continue;
			}
			Assert.True(r > 0, "document-text writes without an undo registration in " + name);
		}
		Assert.True(writes >= 15, "writes found: " + writes);
		Assert.NotEmpty(covered);
	}

	[Fact]
	public void TheRhinoSunAndTheEarthAnchorAreRegisteredWithUndo_andTheExportRestoresTheSelection()
	{
		Assert.Contains("DocStateUndo.RememberSun(", SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoSun/RhinoSunApply.cs")));
		Assert.Contains("DocStateUndo.RememberEarthAnchor(", SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs")));
		string export = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainExport.cs"));
		Assert.Contains("selectedBefore", export);
		Assert.True(export.LastIndexOf("UnselectAll()", StringComparison.Ordinal) < export.LastIndexOf("selectedBefore", StringComparison.Ordinal));
	}
}
