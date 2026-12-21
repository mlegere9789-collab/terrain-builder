using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Terra.Geodesy;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>QC-1 N-6 (undo of the snapshot text of a fresh build), N-16 (the coordinate-system drop-down), N-18 (user agent), N-19 (option name collision).</summary>
public class MiscQc1Tests
{
	// ---------------------------------------------------------------- N-6
	[Fact]
	public void TheUndoOfAFreshBuildTakesTheSnapshotAndTextureOutAndKeepsEverythingElse()
	{
		string[] prefixes = DocTextState.JobPrefixes("J7");
		Dictionary<string, string> before = new Dictionary<string, string> { ["Terra.SourceCrs"] = "EPSG:32719", ["Terra.Snapshot.J70.x"] = "other job" };
		Dictionary<string, string> after = new Dictionary<string, string>(before)
		{
			["Terra.Snapshot.J7.0"] = "snapshot",
			["Terra.Snapshot.J7.1"] = "snapshot",
			["Terra.Texture.J7.top"] = "texture"
		};
		DocTextState.Plan(after, DocTextState.Capture(before, prefixes), prefixes, out List<string> toDelete, out Dictionary<string, string> toSet);
		Assert.Equal(new[] { "Terra.Snapshot.J7.0", "Terra.Snapshot.J7.1", "Terra.Texture.J7.top" }, toDelete);
		Assert.Empty(toSet);
		// and the redo puts them back
		DocTextState.Plan(before, DocTextState.Capture(after, prefixes), prefixes, out List<string> del2, out Dictionary<string, string> set2);
		Assert.Empty(del2);
		Assert.Equal(3, set2.Count);
	}

	[Fact]
	public void TheWriterOfTheSnapshotRegistersTheUndoBeforeItsFirstWriteWhateverTheBuildWas()
	{
		string src = SourceTree.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoExtrasObjects.cs");
		int reg = src.IndexOf("DocStateUndo.RememberPrefixed(doc,", StringComparison.Ordinal);
		int snap = src.IndexOf("doc.Strings.SetString(\"Terra.Snapshot.\"", StringComparison.Ordinal);
		int tex = src.IndexOf("doc.Strings.SetString(\"Terra.Texture.\"", StringComparison.Ordinal);
		Assert.True(reg > 0, "no undo registration");
		Assert.True(reg < snap && reg < tex, "the undo must be registered before the first write");
		Assert.Contains("DocTextState.JobPrefixes(jobId)", src.Substring(reg, 200));
		// the registration is not inside the "replace an earlier build" branch of BuildRunner: it is in the writer itself
		Assert.DoesNotContain("replaceJobId", src.Substring(Math.Max(0, reg - 400), 400));
		// every write of a Terra.Snapshot / Terra.Texture key in the Rhino layer is in that file or removes the text
		foreach (string f in SourceTree.RhinoLayer())
		{
			string code = SourceTree.Code(f);
			if (Regex.IsMatch(code, "Strings\\.SetString\\(\\s*\"Terra\\.(Snapshot|Texture)\\."))
			{
				Assert.EndsWith("RhinoExtrasObjects.cs", f);
			}
		}
	}

	// ---------------------------------------------------------------- N-16
	[Fact]
	public void TheDropDownSearchesTheWholeRegistryByWordsOrByCode()
	{
		IReadOnlyList<CrsListItem> byWords = CrsChoices.Search("utm zone 19s", 30);
		Assert.Contains(byWords, c => c.Id == "EPSG:32719");
		Assert.All(byWords, c => Assert.Contains("19S", c.Label, StringComparison.OrdinalIgnoreCase));
		Assert.Equal("EPSG:32719", CrsChoices.Search("32719", 10)[0].Id);
		Assert.Equal("EPSG:2277", CrsChoices.Search("EPSG:2277", 10)[0].Id);
		Assert.True(CrsChoices.Search("texas central", 30).Count >= 2);
		Assert.Empty(CrsChoices.Search("", 30));
		Assert.Empty(CrsChoices.Search("   ", 30));
		Assert.True(CrsChoices.Search("zone", 12).Count == 12, "the list is capped");
		Assert.Empty(CrsChoices.Search("zzzzqqq", 30));
		// the label is the code and the name, and the code is read back from it
		CrsListItem first = CrsChoices.Search("EPSG:32737", 5)[0];
		Assert.StartsWith("EPSG:32737  WGS 84 / UTM zone 37S", first.Label);
		Assert.Equal("EPSG:32737", CrsChoices.CodeOf(first.Label));
		Assert.Equal("EPSG:32737", CrsChoices.CodeOf("EPSG:32737"));
		Assert.Equal("UTM 19S", CrsChoices.CodeOf("UTM 19S"));
		Assert.Equal("+proj=utm +zone=19 +south", CrsChoices.CodeOf("+proj=utm +zone=19 +south"));
	}

	[Theory]
	[InlineData("EPSG:32719", true)]    // Valparaiso
	[InlineData("EPSG:32737", true)]    // Nairobi
	[InlineData("EPSG:28992", true)]    // Utrecht
	[InlineData("EPSG:2056", true)]     // Bern
	[InlineData("EPSG:2277", true)]     // Austin, feet
	[InlineData("EPSG:32719  WGS 84 / UTM zone 19S", true)]   // a line of the list
	[InlineData("UTM 54N", true)]                              // Kyoto, a name
	[InlineData("+proj=utm +zone=19 +south +datum=WGS84", true)]
	[InlineData("EPSG:99999", false)]
	[InlineData("banana", false)]
	[InlineData("EPSG:27701", true)]                            // WGS 84 / Equi7 Africa: was "valid but not implemented yet" until fix round Q
	[InlineData("+proj=nothing", false)]
	[InlineData("PROJCS[\"broken\"", false)]
	public void WhatIsTypedInTheDropDownIsCheckedBeforeItIsAccepted(string typed, bool acceptable)
	{
		CrsCheck c = CrsChoices.Check(typed);
		Assert.Equal(acceptable, c.Acceptable);
		if (acceptable)
		{
			Assert.Equal(CrsCheckKind.Valid, c.Kind);
			Assert.NotEqual("", c.Name);
		}
		else
		{
			Assert.NotEqual("", c.Message);
		}
	}

	[Fact]
	public void NothingTypedMeansTheFilesOwnSystemAndTheFormerlyNotImplementedSystemsAreValid()
	{
		CrsCheck empty = CrsChoices.Check("  ");
		Assert.Equal(CrsCheckKind.Empty, empty.Kind);
		Assert.True(empty.Acceptable);
		CrsCheck ni = CrsChoices.Check("EPSG:27701");
		Assert.Equal(CrsCheckKind.Valid, ni.Kind);   // implemented in fix round Q: nothing is "not implemented" any more
		Assert.Equal("EPSG:27701", ni.Id);
		Assert.Equal(CrsCheckKind.Unknown, CrsChoices.Check("EPSG:99999").Kind);
		Assert.Equal(CrsCheckKind.Unreadable, CrsChoices.Check("+proj=nothing").Kind);
	}

	[Fact]
	public void ThePlaceCrsSettingUsesTheDropDownRowAndItsTextsExistInBothLanguages()
	{
		string wizard = SourceTree.Read("src/Terra.UI/Terra.UI/TerrainWizard.cs");
		Assert.Contains("item.Path == \"Place.Crs\"", wizard);
		Assert.Contains("new CrsRow(item)", wizard);
		string row = SourceTree.Read("src/Terra.UI/Terra.UI/CrsRow.cs");
		Assert.Contains("ComboBox", row);
		Assert.Contains("CrsChoices.Search(", row);
		Assert.Contains("CrsChoices.Check(", row);
		Assert.Contains("AutoComplete = true", row);
		Assert.DoesNotMatch("\"[A-Z][a-z]+ [a-z]+ [a-z]+[^\"]*\"", SourceTree.Code(SourceTree.Path_("src/Terra.UI/Terra.UI/CrsRow.cs")));   // every sentence goes through Loc
		foreach (string key in new[] { "crs.row.hint", "crs.row.files", "crs.row.unknown", "crs.row.notimpl", "crs.row.unreadable", "crs.row.valid" })
		{
			string en = Localization.Table("en")[key];
			string fr = Localization.Table("fr")[key];
			Assert.NotEqual(en, fr);
			Assert.Equal(Regex.Matches(en, "\\{\\d\\}").Count, Regex.Matches(fr, "\\{\\d\\}").Count);
			Assert.Contains(key, row);
		}
		string catalog = File.ReadAllText(SourceTree.Path_("src/Terra.Core/Terra.SettingsCatalog.json"));
		Assert.Contains("Pick a system from the drop-down list", catalog);
		Assert.Contains("liste déroulante", catalog);
	}

	// ---------------------------------------------------------------- N-18
	[Fact]
	public void NoUserAgentPromisesAContactThatTheProductDoesNotPrint()
	{
		Assert.DoesNotContain("about box", new Terra.IO.Download.IgnImageryOptions().UserAgent, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("contact", new Terra.IO.Download.IgnImageryOptions().UserAgent, StringComparison.OrdinalIgnoreCase);
		foreach (string f in Directory.GetFiles(SourceTree.Path_("src"), "*.cs", SearchOption.AllDirectories).Where(p => !p.Contains("/obj/") && !p.Contains("/bin/")))
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, "UserAgent\\s*\\{[^}]*\\}\\s*=\\s*([^;]+);"))
			{
				Assert.False(Regex.IsMatch(m.Groups[1].Value, "contact|about box", RegexOptions.IgnoreCase), f + ": " + m.Groups[1].Value);
			}
		}
	}

	// ---------------------------------------------------------------- N-19
	[Fact]
	public void NoTwoOptionsOfTheCityCommandsShareANameInEitherLanguage()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			List<string> labels = CityCommandOptions.AllLists().SelectMany(l => l).Select(o => OptionNames.Compact(t[o.LabelKey])).ToList();
			List<string> dup = labels.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
			// Yes/No style repeats are the same option in two lists of the same menu only when the lists are never shown together: every list is checked on its own below
			Assert.True(dup.Count == 0, lang + ": " + string.Join(", ", dup));
		}
		Assert.NotEqual(Localization.Table("en")["city.opt.shed"], Localization.Table("en")["city.opt.shedkind"]);
		Assert.NotEqual(Localization.Table("fr")["city.opt.shed"], Localization.Table("fr")["city.opt.shedkind"]);
	}
}
