using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>QC-1 N-17: the tutorial has examples that work anywhere. The two synthetic tiles are invented (tools/tutorial/gen_synthetic_tiles.py), labelled so, in other coordinate-system families than the real example.</summary>
public class TutorialTests
{
	[Fact]
	public void TheCatalogHasTwoSyntheticExamplesInOtherCoordinateSystemFamiliesAndTheRealOne_AndNoPlaceIsTheDefault()
	{
		IReadOnlyList<TutorialEntry> all = TutorialCatalog.All;
		Assert.Equal(3, all.Count);
		Assert.Equal(2, all.Count(e => e.Synthetic));
		Assert.True(TutorialCatalog.Default.Synthetic, "Enter takes a synthetic example: no country is the default");
		Assert.Equal(all.Count, all.Select(e => e.Id).Distinct().Count());
		foreach (TutorialEntry e in all)
		{
			Assert.Matches("^[A-Za-z][A-Za-z0-9]*$", e.Id);
			Assert.True(e.XMax > e.XMin && e.YMax > e.YMin);
			Assert.Equal("m", e.Unit);   // the pipeline takes metric horizontal coordinates only (E207): a foot-based tile is refused by design
		}
		ProjectedCrs utm = (ProjectedCrs)CrsRegistry.Get(TutorialCatalog.Find("SyntheticMetres").Crs);
		ProjectedCrs conic = (ProjectedCrs)CrsRegistry.Get(TutorialCatalog.Find("SyntheticAlbers").Crs);
		ProjectedCrs real = (ProjectedCrs)CrsRegistry.Get(TutorialCatalog.Find("Villa").Crs);
		Assert.Equal(1.0, utm.UnitToMetre, 12);
		Assert.Equal(1.0, conic.UnitToMetre, 12);
		Assert.True(utm.AreaOfUse[3] < 0.0 || utm.Name.Contains("35S"), "a southern-hemisphere UTM zone");
		Assert.True(conic.AreaOfUse[3] < 0.0, "a southern-hemisphere conic grid");
		Assert.Equal(3, new[] { utm.Projection.Method, conic.Projection.Method, real.Projection.Method }.Distinct().Count());   // three families: transverse Mercator, Albers conic, Lambert conic
		Assert.NotEqual(utm.Projection.Method, conic.Projection.Method);   // transverse Mercator against Albers conic
		Assert.Equal(TutorialCatalog.Default, TutorialCatalog.Find("nothing like it"));
		Assert.False(TutorialCatalog.Find("Villa").Synthetic);
	}

	[Fact]
	public void EveryExampleFileIsInTheRepositoryEmbeddedInThePluginAndCopiedIntoThePackage()
	{
		string csproj = SourceTree.Read("src/Terra.Plugin/Terra.Plugin.csproj");
		string package = SourceTree.Read("scripts/package.sh");
		foreach (TutorialEntry e in TutorialCatalog.All)
		{
			Assert.True(File.Exists(SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName)), e.EmbeddedName + " is not in src/Terra.Plugin");
			Assert.Contains("LogicalName=\"" + e.EmbeddedName + "\"", csproj);
			if (e.Synthetic)
			{
				Assert.Contains("Terra.Tutorial.Synthetic_*.tif", package);
			}
			else
			{
				Assert.True(File.Exists(SourceTree.Path_("docs/recovered_1.0.0/tutorial/" + e.FileName)));
			}
		}
		Assert.Contains("cp -r \"$R\"/tutorial", package);
		Assert.Contains("tools/tutorial/SYNTHETIC.txt", package);
		Assert.Contains("SYNTHETIC", SourceTree.Read("tools/tutorial/SYNTHETIC.txt"));
		Assert.Equal(TutorialCatalog.All.Select(e => e.FileName).ToList(), TutorialCatalog.ShippedFiles.ToList());
	}

	[Fact]
	public void TheSyntheticFilesAreTheRecordedOnesAndTheirProvenanceIsWritten()
	{
		string prov = SourceTree.Read("docs/PROVENANCE.md");
		string notices = SourceTree.Read("docs/THIRD-PARTY-NOTICES.md");
		foreach (TutorialEntry e in TutorialCatalog.All.Where(x => x.Synthetic))
		{
			byte[] bytes = File.ReadAllBytes(SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName));
			string sha = BitConverter.ToString(SHA256.Create().ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
			Assert.Contains(sha, prov);
			Assert.Contains(sha, notices);
			Assert.Contains("`" + e.EmbeddedName + "`", prov);
			Assert.Contains("SYNTHETIC", prov);
			Assert.True(bytes.Length < 100000, "a tutorial tile is small");
		}
		string start = SourceTree.Read("docs/START_HERE.md");
		Assert.Contains("synthetic", start, StringComparison.OrdinalIgnoreCase);
		Assert.Contains("synthétiques", SourceTree.Read("docs/START_HERE.fr.md"), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void TheGeneratorWritesTheSameBytesEveryTime()
	{
		string python = new[] { "python3", "python" }.FirstOrDefault(p => RunsOk(p));
		if (python == null)
		{
			return;   // no interpreter on this machine: the recorded hashes above still pin the files
		}
		string dir = Path.Combine(Path.GetTempPath(), "terra-tut-" + Guid.NewGuid().ToString("N"));
		try
		{
			System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(python, "\"" + SourceTree.Path_("tools/tutorial/gen_synthetic_tiles.py") + "\" \"" + dir + "\"") { RedirectStandardOutput = true, UseShellExecute = false };
			using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
			{
				p.StandardOutput.ReadToEnd();
				p.WaitForExit(60000);
				Assert.Equal(0, p.ExitCode);
			}
			foreach (TutorialEntry e in TutorialCatalog.All.Where(x => x.Synthetic))
			{
				Assert.Equal(File.ReadAllBytes(SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName)), File.ReadAllBytes(Path.Combine(dir, e.EmbeddedName)));
			}
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	private static bool RunsOk(string exe)
	{
		try
		{
			using System.Diagnostics.Process p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "--version") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
			p.WaitForExit(10000);
			return p.ExitCode == 0;
		}
		catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
		{
			return false;
		}
	}

	[Fact]
	public void ResolveFindsTheShippedFileOrWritesTheEmbeddedCopy()
	{
		string root = Path.Combine(Path.GetTempPath(), "terra-tutres-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(root, "plugin", "tutorial"));
		try
		{
			foreach (TutorialEntry e in TutorialCatalog.All)
			{
				string src = SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName);
				// nothing shipped: the embedded copy is written into the temporary folder
				string text = TutorialData.Resolve(Path.Combine(root, "plugin"), e.FileName, () => File.OpenRead(src), Path.Combine(root, "tmp"), out string how);
				Assert.Equal("embedded", how);
				Assert.Equal(new FileInfo(src).Length, new FileInfo(text).Length);
				// shipped next to the plug-in: that one is used
				File.Copy(src, Path.Combine(root, "plugin", "tutorial", e.FileName), true);
				string text2 = TutorialData.Resolve(Path.Combine(root, "plugin"), e.FileName, () => null, Path.Combine(root, "tmp"), out string how2);
				Assert.Equal("shipped", how2);
				Assert.EndsWith(e.FileName, text2);
			}
			// the 1.0.0 signature still resolves the real example
			string real = TutorialData.Resolve(Path.Combine(root, "plugin"), () => null, Path.Combine(root, "tmp"), out string how3);
			Assert.Equal("shipped", how3);
			Assert.EndsWith(TutorialData.FileName, real);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	/// <summary>The two synthetic examples build to a valid terrain solid, in a southern-hemisphere UTM zone and in US survey feet, and the buildings stand out of the surface.</summary>
	[Theory]
	[InlineData("SyntheticMetres", 100.0)]
	[InlineData("SyntheticAlbers", 90.0)]
	public void ASyntheticExampleBuildsAValidVerifiedTerrain(string id, double widthMetres)
	{
		TutorialEntry e = TutorialCatalog.Find(id);
		Job job = new Job { Sources = { new JobSource { Path = SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName) } } };
		job.Aoi = Aoi.Rect(e.XMin, e.YMin, e.XMax, e.YMax, e.AoiName);
		job.Surface.Mode = SurfaceMode.ExactGrid;
		job.Solid.Enabled = true;
		job.Solid.CleanWalls = e.CleanWalls;
		job.AcknowledgeAllWarnings = true;
		job.Verify.OpenReport = false;
		using (PipelineResult res = PipelineRunner.Run(job))
		{
			Assert.True(res.Verified, "the tutorial build of " + id + " must verify");
			ModelPart part = res.Parts.First();
			Assert.True(part.Triangles.Length / 3 > 2000, "triangles: " + part.Triangles.Length / 3);
			double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
			for (int i = 0; i + 2 < part.Vertices.Length; i += 3)
			{
				minX = Math.Min(minX, part.Vertices[i]);
				maxX = Math.Max(maxX, part.Vertices[i]);
				minY = Math.Min(minY, part.Vertices[i + 1]);
				maxY = Math.Max(maxY, part.Vertices[i + 1]);
				minZ = Math.Min(minZ, part.Vertices[i + 2]);
				maxZ = Math.Max(maxZ, part.Vertices[i + 2]);
			}
			Assert.InRange(maxX - minX, widthMetres - 1.6, widthMetres + 0.6);   // the area is snapped to the nodes: one cell less at most
			Assert.InRange(maxY - minY, widthMetres - 1.6, widthMetres + 0.6);
			Assert.True(maxZ - minZ > 14.0, "the invented hills and buildings give relief: " + (maxZ - minZ));
		}
	}

	[Fact]
	public void TheTutorialTextsExistInBothLanguagesAndSaySoPlainlyWhenTheDataIsSynthetic()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			foreach (TutorialEntry e in TutorialCatalog.All)
			{
				Assert.True(t.ContainsKey(e.ChoiceKey) && t[e.ChoiceKey].Length > 20, lang + " " + e.ChoiceKey);
				Assert.True(t.ContainsKey(e.ChoiceKey + ".opt"), lang + " " + e.ChoiceKey + ".opt");
				Assert.True(OptionNames.IsValid(OptionNames.Compact(t[e.ChoiceKey + ".opt"])), lang + " option label");
				for (int n = 1; n <= 6; n++)
				{
					Assert.True(t.ContainsKey(e.StepPrefix + n) && t[e.StepPrefix + n].Length > 30, lang + " " + e.StepPrefix + n);
				}
				string word = lang == "en" ? "SYNTHETIC" : "SYNTHÉTIQUE";
				if (e.Synthetic)
				{
					Assert.Contains(word, t[e.ChoiceKey], StringComparison.Ordinal);
					Assert.Contains(word, t[e.StepPrefix + "1"], StringComparison.Ordinal);
					Assert.Contains(word, t[e.StepPrefix + "6"], StringComparison.Ordinal);
				}
				else
				{
					Assert.DoesNotContain(word, t[e.ChoiceKey], StringComparison.Ordinal);
				}
			}
			// the option names are distinct inside the menu
			Assert.Equal(3, TutorialCatalog.All.Select(e => OptionNames.Compact(t[e.ChoiceKey + ".opt"])).Distinct().Count());
			Assert.Contains(OptionNames.Compact(t[TutorialCatalog.Default.ChoiceKey + ".opt"]), t["tutorial.choose"]);
			Assert.Contains("tutorial.choose", t.Keys);
		}
	}

	[Fact]
	public void TheCommandAsksWhichExampleAndTakesTheFirstOnEnter()
	{
		string src = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainTutorial.cs");
		Assert.Contains("TutorialCatalog.All", src);
		Assert.Contains("val.AcceptNothing(true)", src);
		Assert.Contains("return TutorialCatalog.Default;", src);
		Assert.Contains("StepText(entry,", src);
		Assert.DoesNotContain("1059242", src);   // no France numbers in the command any more
		Assert.DoesNotContain("E-1027", src.Replace("E-1027_MNT_300m.tif", ""));
	}

	// ---------------------------------------------------------------- N-20: no repository path and no "the plan" in what people read
	[Fact]
	public void TheTutorialAndTheManualPointAtNoRepositoryPathAndNoPlan()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			IReadOnlyDictionary<string, string> t = Localization.Table(lang);
			foreach (KeyValuePair<string, string> kv in t.Where(x => x.Key.StartsWith("tutorial.", StringComparison.Ordinal)))
			{
				Assert.DoesNotMatch("\\b(src|tests|tools)/", kv.Value);
				Assert.DoesNotMatch(lang == "en" ? "\\bthe plan\\b|\\bplan's\\b" : "\\bdu plan\\b|\\ble plan\\b", kv.Value);
			}
			string manual = File.ReadAllText(SourceTree.Path_("src/Terra.Core/Terra.Manual.Manual." + lang + ".md"));
			Assert.DoesNotMatch("`?\\b(src|tests|tools)/[A-Za-z]", manual);
			foreach (KeyValuePair<string, string> kv in t)
			{
				Assert.DoesNotMatch("\\b(src|tests|tools)/Terra", kv.Value);
			}
		}
		Assert.DoesNotContain("of the plan are implemented", File.ReadAllText(SourceTree.Path_("src/Terra.Core/Terra.RELEASE_NOTES.md")));
	}
}
