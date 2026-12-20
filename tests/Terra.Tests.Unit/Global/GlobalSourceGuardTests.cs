using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Terra.Tests.Global;

/// <summary>
/// The rules of the repository applied to ALL of src/ (the module guards of tests/Terra.Tests.Unit/* stay and check their module's details; these check everything, including the
/// files of modules that have no guard of their own and the recovered 1.0.0 code). Every rule has a detector (Detectors.cs) and a self-test below that feeds it a bad snippet.
/// </summary>
public class GlobalSourceGuardTests
{
	internal static string Report(IEnumerable<(SrcFile File, string Problem)> problems, int max = 60)
	{
		if (Environment.GetEnvironmentVariable("TERRA_GUARD_ALL") == "1")
		{
			max = int.MaxValue;
		}
		List<string> lines = problems.Select(p => p.File.Rel + " " + p.Problem).ToList();
		string head = lines.Count + " violation(s):\n";
		return head + string.Join("\n", lines.Take(max)) + (lines.Count > max ? "\n... " + (lines.Count - max) + " more" : "");
	}

	internal static IEnumerable<(SrcFile, string)> Apply(IEnumerable<SrcFile> files, Func<SrcFile, IEnumerable<string>> detector)
	{
		foreach (SrcFile f in files)
		{
			foreach (string p in detector(f))
			{
				yield return (f, p);
			}
		}
	}

	private static Lexed L(string code) => Lexer.Lex(code);

	// ------------------------------------------------------------------------------------------------ the tree itself

	[Fact]
	public void TheGuardsSeeTheWholeTree()
	{
		Assert.True(Repo.Src.Count > 700, "files: " + Repo.Src.Count);
		foreach (string project in new[] { "Terra.Core", "Terra.Plugin", "Terra.UI", "Terra.Rhino", "Terra.Sun", "Terra.Env", "Terra.AnyPlace", "Terra.Render", "Terra.Flora", "Terra.Plants", "Terra.Materials", "Terra.Figures", "Terra.City" })
		{
			Assert.True(Repo.Project(project).Any(), project + " has no files");
		}
		Assert.Contains(Repo.Src, f => f.Project == "Terra.Intent");
		Assert.All(Repo.Projects().Where(p => p.StartsWith("Terra.", StringComparison.Ordinal)), p => Assert.True(Repo.Project(p).Any(), p));
		Assert.Equal(Layer.Rhino, Repo.Src.First(f => f.Project == "Terra.Plugin").Layer);
		Assert.Equal(Layer.Library, Repo.Src.First(f => f.Project == "Terra.Core").Layer);
		Assert.Equal(Layer.Cli, Repo.Src.First(f => f.Project == "Terra.Cli").Layer);
	}

	[Fact]
	public void TheLexerSeparatesCommentsAndStringsFromCode()
	{
		Lexed x = L("int a = 1; // note }\nstring s = \"http://x // y\"; /* block\n { */ var t = @\"a\n// not a comment\"; char c = '\"'; var u = $\"{v:F2} {w.ToString(\"G\")} //\";\n");
		Assert.Single(x.Comments.Where(c => !c.IsDoc && c.Text.Contains("note")));
		Assert.Equal(1, x.Comments.Count);
		Assert.DoesNotContain("http", x.Code);
		Assert.Contains("http://x // y", x.Literal);
		Assert.DoesNotContain("{ */", x.Code);
		Assert.Equal(x.Raw.Length, x.Code.Length);
		Assert.Equal(x.Raw.Length, x.Literal.Length);
		Assert.Contains("{v:F2}", x.Code);
		Assert.Contains("w.ToString(\"", x.Code);
		Assert.DoesNotContain("not a comment", x.Code);
	}

	// ------------------------------------------------------------------------------------------------ comments

	[Fact]
	public void CommentSwallow_NoStatementHidesBehindADoubleSlash()
	{
		var problems = Apply(Repo.Src, f => Detectors.SwallowedByComment(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
		Assert.True(Repo.Src.Sum(f => f.Text.Comments.Count) > 500, "the guard saw too few comments");
	}

	[Fact]
	public void CommentSwallow_DetectorFindsSwallowedCode()
	{
		Assert.Single(Detectors.SwallowedByComment(L("int a = 1;\n// return a + 1;\n")));
		Assert.Single(Detectors.SwallowedByComment(L("var x = Foo(a) // , b);\n")));
		Assert.Single(Detectors.SwallowedByComment(L("x = y + // z; }\n")));
		Assert.Empty(Detectors.SwallowedByComment(L("int a = 1; // fine\n/// <summary>return x;</summary>\n// an ordinary remark about returning values\n")));
		Assert.Empty(Detectors.SwallowedByComment(L("var s = \"http://x\"; // fine\nFoo(a, // second argument next\n b);\n")));
	}

	// ------------------------------------------------------------------------------------------------ stamps

	[Fact]
	public void StampKeys_EveryObjectAddedToTheDocumentCarriesTheStamp()
	{
		var problems = Apply(Repo.RhinoLayer, f => Detectors.UnstampedObjectAdds(f.Text, f.Name)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
	}

	[Fact]
	public void StampKeys_DetectorFindsAnUnstampedAdd()
	{
		Assert.Single(Detectors.UnstampedObjectAdds(L("class C { void M(RhinoDoc doc, Mesh m) { doc.Objects.AddMesh(m); } }"), "X.cs"));
		Assert.Empty(Detectors.UnstampedObjectAdds(L("class C { void M(RhinoDoc doc, Mesh m, StampInfo s) { var a = new ObjectAttributes(); RhinoStamp.Apply(a, s, \"k\"); doc.Objects.AddMesh(m, a); } }"), "X.cs"));
		Assert.Empty(Detectors.UnstampedObjectAdds(L("class C { void M(RhinoDoc doc, Brep b, RhinoObject o) { var a = o.Attributes.Duplicate(); doc.Objects.AddBrep(b, a); } }"), "X.cs"));
		Assert.Empty(Detectors.UnstampedObjectAdds(L("doc.Objects.AddMesh(m)"), "RhinoStamp.cs"));
	}

	[Fact]
	public void StampKeys_TheStampHelperWritesTheKeysEveryKindNeeds()
	{
		string text = Repo.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoStamp.cs");
		Assert.Contains("StampKeys.Complete(", text);
		Assert.Contains("\"Terra.Kind\"", text);
		foreach (string key in new[] { "Terra.JobId", "Terra.SourceHashes", "Terra.Mode", "Terra.MaxError", "Terra.Verification" })
		{
			Assert.Contains("\"" + key + "\"", Repo.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoStamp.cs") + string.Join("\n", Repo.Project("Terra.Core").Select(f => f.Text.Literal)));
		}
	}

	// ------------------------------------------------------------------------------------------------ worker threads

	[Fact]
	public void BackgroundWork_NoUiProgressOrDocumentWorkOnAWorkerThread()
	{
		var problems = Apply(Repo.Src, f => Detectors.WorkerViolations(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
		Assert.True(Repo.Src.SelectMany(f => Detectors.WorkerBodies(f.Text)).Count() >= 20, "the guard found too few worker lambdas");
	}

	[Fact]
	public void BackgroundWork_DetectorFindsUiAndProgressOnAWorker()
	{
		Assert.NotEmpty(Detectors.WorkerViolations(L("var t = Task.Run(() => { var p = new Progress<double>(v => {}); return 1; });")));
		Assert.NotEmpty(Detectors.WorkerViolations(L("var r = NativeStage.Run(\"x\", ctx => { doc.Objects.AddMesh(m); return 1; });")));
		Assert.NotEmpty(Detectors.WorkerViolations(L("EnvWork.Run((p, ct) => { RhinoApp.WriteLine(\"hi\"); return 1; }, out bool c);")));
		Assert.NotEmpty(Detectors.WorkerViolations(L("Task.Run(() => { var b = new Button(); });")));
		Assert.Empty(Detectors.WorkerViolations(L("var r = NativeStage.Run(\"x\", ctx => { ctx.Step(\"a\", 1, 2); return Heavy(copy); });")));
		Assert.Empty(Detectors.WorkerViolations(L("var p = new Progress<double>(v => {}); Task.Run(() => Heavy(p));")));
		Assert.Empty(Detectors.WorkerViolations(L("Task.Run(() => { var r = Heavy(); RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate { RhinoApp.WriteLine(r); doc.Views.Redraw(); }); });")));
	}

	// ------------------------------------------------------------------------------------------------ units

	[Fact]
	public void ModelUnitScale_NoRawUnitScaleOutsideRhinoUnits()
	{
		var problems = Apply(Repo.Src, f => Detectors.RawUnitScale(f.Text, f.Name)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
		Assert.Contains("RhinoMath.UnitScale", Repo.Read("src/Terra.Rhino/Terra.RhinoBuild/RhinoUnits.cs"));
	}

	[Fact]
	public void ModelUnitScale_DetectorFindsARawCall()
	{
		Assert.Single(Detectors.RawUnitScale(L("var k = RhinoMath.UnitScale(UnitSystem.Meters, doc.ModelUnitSystem);"), "A.cs"));
		Assert.Empty(Detectors.RawUnitScale(L("var k = RhinoUnits.UnitsPerMetre(doc, out bool a); // RhinoMath.UnitScale is in RhinoUnits\n"), "A.cs"));
		Assert.Empty(Detectors.RawUnitScale(L("var k = RhinoMath.UnitScale(a, b);"), "RhinoUnits.cs"));
	}

	// ------------------------------------------------------------------------------------------------ command line

	[Fact]
	public void OptionLabel_OptionNamesAreLettersAndDigitsAndLabelsAreLocalised()
	{
		var problems = Apply(Repo.RhinoLayer, f => Detectors.BadOptions(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
		Assert.True(Repo.RhinoLayer.Sum(f => System.Text.RegularExpressions.Regex.Matches(f.Text.Code, @"\.AddOption\w*\(", System.Text.RegularExpressions.RegexOptions.CultureInvariant).Count) > 40);
	}

	[Fact]
	public void OptionLabel_DetectorFindsBadOptions()
	{
		Assert.NotEmpty(Detectors.BadOptions(L("go.AddOption(\"Reset\");")));
		Assert.NotEmpty(Detectors.BadOptions(L("go.AddOptionToggle(\"Online\", ref t);")));
		Assert.NotEmpty(Detectors.BadOptions(L("var p = new LocalizeStringPair(\"Re set\", Loc.T(\"a\")); go.AddOption(p);")));
		Assert.NotEmpty(Detectors.BadOptions(L("var p = new LocalizeStringPair(\"Reset\", \"Reset it\"); go.AddOption(p);")));
		Assert.Empty(Detectors.BadOptions(L("go.AddOption(Pair(\"Reset\", \"x.reset\"));")));
		Assert.Empty(Detectors.BadOptions(L("var p = new LocalizeStringPair(\"Reset2\", Loc.T(\"x.reset\")); go.AddOption(p);")));
	}

	[Fact]
	public void AcceptNothing_EveryPromptThatCanBeEndedWithEnterAcceptsIt()
	{
		var problems = Apply(Repo.RhinoLayer, f => Detectors.PromptsWithoutEnter(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
		Assert.True(Repo.RhinoLayer.Sum(f => System.Text.RegularExpressions.Regex.Matches(f.Text.Code, @"new\s+Get(Option|String|Object|Number|Point|Integer)\s*\(\s*\)", System.Text.RegularExpressions.RegexOptions.CultureInvariant).Count) > 30);
	}

	[Fact]
	public void AcceptNothing_DetectorFindsAPromptWithoutIt()
	{
		Assert.Single(Detectors.PromptsWithoutEnter(L("var go = new GetOption(); go.SetCommandPrompt(Loc.T(\"a\")); go.Get();")));
		Assert.Single(Detectors.PromptsWithoutEnter(L("var go = new GetObject(); go.AcceptNothing(false); var g2 = new GetOption(); g2.AcceptNothing(true);")));
		Assert.Empty(Detectors.PromptsWithoutEnter(L("var go = new GetOption(); go.AcceptNothing(true); go.Get();")));
	}

	[Fact]
	public void NoEnglishLiteral_CommandAndDialogCodeUsesTheCatalogs()
	{
		var problems = Apply(Repo.RhinoLayer, f => Detectors.EnglishLiterals(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
	}

	[Fact]
	public void NoEnglishLiteral_DetectorFindsLiteralPromptsAndLabels()
	{
		Assert.NotEmpty(Detectors.EnglishLiterals(L("go.SetCommandPrompt(\"Pick a thing\");")));
		Assert.NotEmpty(Detectors.EnglishLiterals(L("RhinoApp.WriteLine(\"Done\");")));
		Assert.NotEmpty(Detectors.EnglishLiterals(L("var b = new Button { Text = \"Cancel\" };")));
		Assert.NotEmpty(Detectors.EnglishLiterals(L("go.AddOption(\"Reset\");")));
		Assert.Empty(Detectors.EnglishLiterals(L("go.SetCommandPrompt(Loc.T(\"a.b\")); RhinoApp.WriteLine(Loc.F(\"x\", 1)); var b = new Button { Text = Loc.T(\"ok\") }; var c = new Label { Text = \"\" };")));
		Assert.Empty(Detectors.EnglishLiterals(L("RhinoApp.WriteLine(\"\"); RhinoApp.WriteLine(\"-----\"); var l = new Label { Text = \"%\" };")));
	}

	// ------------------------------------------------------------------------------------------------ culture

	[Fact]
	public void CultureInvariant_EveryRegexIsCultureInvariant()
	{
		var problems = Apply(Repo.Src, f => Detectors.RegexWithoutInvariantCulture(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
	}

	[Fact]
	public void CultureInvariant_RegexDetector()
	{
		Assert.Single(Detectors.RegexWithoutInvariantCulture(L("var r = new Regex(\"a+\");")));
		Assert.Single(Detectors.RegexWithoutInvariantCulture(L("var r = Regex.IsMatch(s, \"a+\");")));
		Assert.Single(Detectors.RegexWithoutInvariantCulture(L("var r = new Regex(\"a+\", RegexOptions.IgnoreCase);")));
		Assert.Empty(Detectors.RegexWithoutInvariantCulture(L("var r = new Regex(\"a+\", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);")));
		Assert.Empty(Detectors.RegexWithoutInvariantCulture(L("var r = Regex.Replace(s, \"a+\", \"b\", RegexOptions.CultureInvariant);")));
		Assert.Empty(Detectors.RegexWithoutInvariantCulture(L("var r = Regex.Escape(s);")));
	}

	[Fact]
	public void CultureInvariant_NumbersDatesAndCaseAreNotFormattedWithTheComputersCulture()
	{
		var problems = Apply(Repo.Src, f => Detectors.CultureDependentFormatting(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
	}

	[Fact]
	public void CultureInvariant_InterpolatedHolesWithAFormatUseAnInvariantFormatter()
	{
		var problems = Apply(Repo.Src, f => Detectors.InterpolatedFormats(f.Text)).ToList();
		Assert.True(problems.Count == 0, Report(problems));
	}

	[Fact]
	public void CultureInvariant_FormattingDetector()
	{
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var s = x.ToString(\"F2\");")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var s = x.ToString(\"N0\");")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var s = x.ToString(\"R\");")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var v = double.Parse(text);")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("if (int.TryParse(text, out var n)) {}")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var s = string.Format(\"{0:F1}\", d);")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var s = name.ToLower();")));
		Assert.NotEmpty(Detectors.CultureDependentFormatting(L("var d = Convert.ToDouble(text);")));
		Assert.Empty(Detectors.CultureDependentFormatting(L("var s = x.ToString(\"F2\", CultureInfo.InvariantCulture); var g = id.ToString(\"N\"); var h = n.ToString(\"X6\");")));
		Assert.Empty(Detectors.CultureDependentFormatting(L("var v = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture); int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n);")));
		Assert.Empty(Detectors.CultureDependentFormatting(L("var s = string.Format(CultureInfo.InvariantCulture, \"{0:F1}\", d); var l = name.ToLowerInvariant();")));
		Assert.NotEmpty(Detectors.InterpolatedFormats(L("var s = $\"{x:F2} m\";")));
		Assert.NotEmpty(Detectors.InterpolatedFormats(L("var s = $\"at {when:yyyy-MM-dd}\";")));
		Assert.Empty(Detectors.InterpolatedFormats(L("var s = $\"{x} m {(a ? b : c)} {y.ToString(\"F2\", CultureInfo.InvariantCulture)} {id:N}\";")));
	}

	// ------------------------------------------------------------------------------------------------ places

	/// <summary>
	/// Files that may name a place or a national system, and what they may name. Each entry is either a provider record (a data source of one country, offered only where it applies),
	/// a labelled fixture / example, or the unchanged 1.0.0 French-data assistant. Everything else in src/ must be place-neutral.
	/// </summary>
	internal static readonly Dictionary<string, string[]> PlaceAllowList = PlaceAllowLists.Files;

	[Fact]
	public void NoPlace_NoCountryOrCityIsHardCodedOutsideTheLabelledRecords()
	{
		List<(SrcFile, string)> problems = new List<(SrcFile, string)>();
		foreach (SrcFile f in Repo.Src)
		{
			PlaceAllowList.TryGetValue(f.Rel, out string[] allowed);
			foreach (string p in Detectors.PlaceNames(f.Text))
			{
				string word = p.Substring(p.LastIndexOf(": ", StringComparison.Ordinal) + 2);
				if (allowed != null && allowed.Contains(word))
				{
					continue;
				}
				problems.Add((f, p));
			}
		}
		Assert.True(problems.Count == 0, Report(problems, 100));
	}

	[Fact]
	public void NoPlace_EveryAllowListEntryIsStillNeededAndNamesAnExistingFile()
	{
		List<string> stale = new List<string>();
		foreach (var kv in PlaceAllowList)
		{
			SrcFile f = Repo.Src.FirstOrDefault(s => s.Rel == kv.Key);
			Assert.True(f != null, "the allow-list names a file that does not exist: " + kv.Key);
			var words = Detectors.PlaceNames(f.Text).Select(p => p.Substring(p.LastIndexOf(": ", StringComparison.Ordinal) + 2)).Distinct().ToList();
			foreach (string w in kv.Value)
			{
				if (!words.Contains(w))
				{
					stale.Add(kv.Key + " no longer names " + w + ": remove it from the allow-list");
				}
			}
		}
		Assert.True(stale.Count == 0, string.Join("\n", stale));
	}

	[Fact]
	public void NoPlace_EveryAllowListEntryHasAClassAndAOneLineReason()
	{
		List<string> bad = new List<string>();
		foreach (PlaceAllowLists.Entry e in PlaceAllowLists.Entries)
		{
			if (!PlaceAllowLists.Classes.ContainsKey(e.Class))
			{
				bad.Add(e.File + ": unknown class " + e.Class);
			}
			if (e.Reason == null || e.Reason.Length < 25 || e.Reason.Contains("\n") || e.Reason.Contains("\r"))
			{
				bad.Add(e.File + ": the reason must be one line of at least 25 characters");
			}
			if (e.Words.Length == 0 || e.Words.Distinct().Count() != e.Words.Length)
			{
				bad.Add(e.File + ": the words are empty or repeated");
			}
		}
		Assert.Equal(PlaceAllowLists.Entries.Count, PlaceAllowLists.Entries.Select(e => e.File).Distinct().Count());
		foreach (PlaceAllowLists.ResourceEntry r in PlaceAllowLists.Resources)
		{
			if (!PlaceAllowLists.Classes.ContainsKey(r.Class) || r.Reason.Length < 25 || r.Reason.Contains("\n"))
			{
				bad.Add(r.File + ": a resource entry needs a class and a one-line reason");
			}
		}
		Assert.True(bad.Count == 0, string.Join("\n", bad));
	}

	private static int PlaceLines(string path)
	{
		string[] lines = System.IO.File.ReadAllLines(path, System.Text.Encoding.UTF8);
		System.Text.RegularExpressions.Regex rx = new System.Text.RegularExpressions.Regex("\\b(" + string.Join("|", Detectors.PlaceWords.Select(System.Text.RegularExpressions.Regex.Escape)) + ")\\b", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		return lines.Count(l => rx.IsMatch(l));
	}

	[Fact]
	public void NoPlace_TheResourceFilesAreGuardedLikeTheCode()
	{
		// string tables, catalogs, manuals, release notes, provider and place data: the number of lines that name a place or a national system is fixed per file, with the reason, so a new mention has to be read and recorded
		List<string> problems = new List<string>();
		string src = Repo.Full("src");
		List<string> files = System.IO.Directory.GetFiles(src, "*", System.IO.SearchOption.AllDirectories)
			.Where(f => !f.Contains(System.IO.Path.DirectorySeparatorChar + "obj" + System.IO.Path.DirectorySeparatorChar) && !f.Contains(System.IO.Path.DirectorySeparatorChar + "bin" + System.IO.Path.DirectorySeparatorChar))
			.Where(f => f.EndsWith(".json", StringComparison.Ordinal) || f.EndsWith(".md", StringComparison.Ordinal) || f.EndsWith(".txt", StringComparison.Ordinal) || f.EndsWith(".psv", StringComparison.Ordinal) || f.EndsWith(".csv", StringComparison.Ordinal))
			.Where(f => !f.EndsWith("project.assets.json", StringComparison.Ordinal) && !f.EndsWith(".nuget.dgspec.json", StringComparison.Ordinal))
			.ToList();
		Assert.True(files.Count > 20, "resource files seen: " + files.Count);
		foreach (string f in files)
		{
			string rel = System.IO.Path.GetRelativePath(Repo.Root, f).Replace('\\', '/');
			int n = PlaceLines(f);
			PlaceAllowLists.ResourceEntry entry = PlaceAllowLists.Resources.FirstOrDefault(r => r.File == rel);
			if (n > 0 && entry == null)
			{
				problems.Add(rel + ": " + n + " line(s) name a place or a national system and the file is not in PlaceAllowLists.Resources");
			}
			else if (entry != null && entry.Lines != n)
			{
				problems.Add(rel + ": " + n + " line(s) name a place (the list says " + entry.Lines + "): read the change and update PlaceAllowLists.Resources with its reason");
			}
		}
		foreach (PlaceAllowLists.ResourceEntry r in PlaceAllowLists.Resources)
		{
			if (!files.Any(f => System.IO.Path.GetRelativePath(Repo.Root, f).Replace('\\', '/') == r.File))
			{
				problems.Add(r.File + ": listed, but not found");
			}
		}
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	[Fact]
	public void NoPlace_DetectorFindsPlaceNames()
	{
		Assert.NotEmpty(Detectors.PlaceNames(L("var crs = \"EPSG:2154\"; // Lambert-93")));
		Assert.NotEmpty(Detectors.PlaceNames(L("string home = \"Boston\";")));
		Assert.NotEmpty(Detectors.PlaceNames(L("// the IGN tiles\nint x;")));
		Assert.Empty(Detectors.PlaceNames(L("var s = \"RIGNORE\"; // an ordinary comment about ignoring things\nvar n = Frances.Count;")));
	}
}
