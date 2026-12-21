using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Terra.City;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixV;

/// <summary>QC12-07: a person with no data of their own can do the steps that name a special case, because <c>terra sample</c> writes the data, and the guides name exactly the files it writes.</summary>
[Collection("WorkingFolder")]
public sealed class FixVSampleTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	private static string Written(bool cities, out IReadOnlyList<string> files, bool french = false)
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-sample-" + (cities ? "c" : "n") + (french ? "f" : "e"));
		files = SampleKit.Write(dir, french, cities);
		return dir;
	}

	[Fact]
	public void TheKitWritesEveryFileItListsAndTheRealCopcFileIsTheEmbeddedOneAndNothingElseIsReal()
	{
		string dir = Written(true, out IReadOnlyList<string> files);
		try
		{
			IReadOnlyList<SampleItem> items = SampleKit.Items(true);
			Assert.Equal(items.Select(i => i.Path).OrderBy(p => p, StringComparer.Ordinal), files.OrderBy(p => p, StringComparer.Ordinal));
			foreach (string f in files)
			{
				Assert.True(new FileInfo(Path.Combine(dir, f)).Length > 0, f);
			}
			string copc = Path.Combine(dir, "real-lidar-france", "sample-copc.copc.laz");
			byte[] bytes = File.ReadAllBytes(copc);
			Assert.Equal(73079, bytes.Length);
			using (SHA256 sha = SHA256.Create())
			{
				Assert.Equal("31e225cc754366605f69a0f0f3eea43de4299aea92f02706ee6d3b57d30c3d90", BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
			}
			Assert.Equal(new[] { "real-lidar-france/sample-copc.copc.laz", "real-lidar-france/sample-copc.terrajob" }, items.Where(i => !i.Synthetic).Select(i => i.Path).ToArray());
			// the job beside it names the system of the data, which the file does not state
			Job job = Job.FromJson(File.ReadAllText(Path.Combine(dir, "real-lidar-france", "sample-copc.terrajob")));
			Assert.Equal("EPSG:2154", job.Place.Crs);
			Assert.Equal(copc, job.Sources[0].Path);
			// the real file is read by the point-cloud reader and has buildings in it
			using (PointCloudFile p = PointCloudFile.Open(copc))
			{
				Assert.Equal(4600L, p.PointCount);
				Assert.True(p.Census().ByClass[LasClass.Building] > 100);
			}
			// every city file is read back with its class census and the system the kit named
			foreach (string id in SampleKit.CityPlaces)
			{
				PlaceFixture place = CityFixtures.Places.First(x => x.Id == id);
				using (PointCloudFile p = PointCloudFile.Open(Path.Combine(dir, "city-lidar", id + ".las")))
				{
					Assert.True(p.PointCount > 20000, id + " " + p.PointCount);
					Assert.Contains(place.Crs.Substring(5), p.Crs ?? "");
					if (place.Classified)
					{
						Assert.True(p.Census().ByClass[LasClass.Building] > 1000, id);
					}
				}
			}
			// the same bytes every time
			string again = Written(true, out IReadOnlyList<string> files2);
			try
			{
				foreach (string f in files.Where(x => x != "old-job/old-height-mode.terrajob" && x != "real-lidar-france/sample-copc.terrajob" && x != "README.txt"))
				{
					Assert.Equal(File.ReadAllBytes(Path.Combine(dir, f)), File.ReadAllBytes(Path.Combine(again, f)));
				}
			}
			finally
			{
				Terra.Tests.FixU.FixUKit.TryDelete(again);
			}
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheTilesAreTheCasesTheStepsDescribe()
	{
		string dir = Written(false, out IReadOnlyList<string> files);
		try
		{
			string Audit(params string[] tiles)
			{
				string work = Path.Combine(dir, "work-" + Guid.NewGuid().ToString("N").Substring(0, 6));
				Directory.CreateDirectory(work);
				foreach (string t in tiles) { File.Copy(Path.Combine(dir, t), Path.Combine(work, Path.GetFileName(t))); }
				var r = Terra.Tests.FixG.CliHarness.Run(dir, "audit", work, "--out", Path.Combine(dir, "sheets"));
				return r.Out;
			}
			// CO-75 (a): a gap of one node
			string gap = Audit("tiles-with-a-gap/gap-A.tif", "tiles-with-a-gap/gap-B.tif");
			Assert.Contains("Gap between tiles gap-A.tif | gap-B.tif: 1 node(s) (1.0 m) missing between the two tiles", gap);
			Assert.Contains("1 pair(s) of tiles are cut apart by a gap of a few nodes", gap);
			// CO-75 (b): a seam with a cliff of 3 m, and the same tile without it
			string step = Audit("tiles-with-a-seam/seam-A.tif", "tiles-with-a-seam/seam-B-step-3m.tif");
			Assert.Matches("A-10\\s+WARN\\s+Seam outlier seam-A.tif\\|seam-B-step-3m.tif: seam 3\\.\\d+ m vs interior", step);
			string flat = Audit("tiles-with-a-seam/seam-A.tif", "tiles-with-a-seam/seam-B-flat.tif");
			Assert.Matches("A-10\\s+PASS", flat);
			// CO-75 (c): two coordinate systems
			string two = Audit("tiles-in-two-systems/zone31.tif", "tiles-in-two-systems/zone32.tif");
			Assert.Matches("A-02\\s+BLOCK\\s+Same CRS on every tile: tiles use EPSG:32631 and EPSG:32632", two);
			// CO-92 (b): a height system stated in the file
			string nap = Audit("heights-in-a-height-system/nap-heights.tif");
			Assert.Contains("Vertical datum identified: EPSG:5709", nap);
			// CO-91 (a): a system counted in US survey feet, converted to metres at the boundary
			string feet = Audit("area-in-feet/texas-feet.tif");
			Assert.Contains("EPSG:2277@m", feet);
			Assert.Contains("0.914 m", feet);
			// CO-92 (a) and CO-71 (a): the invented surfaces keep their buildings and their place
			string dsm = Audit("surface-with-buildings/Synthetic_UTM35S_metres.tif");
			Assert.Matches("A-02\\s+INFO\\s+CRS: Synthetic_UTM35S_metres.tif: EPSG:32735", dsm);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheOldJobNamesTheOldHeightModeAndIsReadAndMigratedAndTheSampleSurfacesLieWhereTheStepsSay()
	{
		string dir = Written(false, out IReadOnlyList<string> files);
		try
		{
			string text = File.ReadAllText(Path.Combine(dir, "old-job", "old-height-mode.terrajob"));
			Assert.Contains("\"Ign69ToEllipsoidal\"", text);
			Assert.DoesNotContain("GeoidToEllipsoidal", text);
			Job job = Job.FromJson(text);
			Assert.Equal(HeightMode.GeoidToEllipsoidal, job.Height.Mode);
			Assert.Contains("\"GeoidToEllipsoidal\"", job.ToJson());
			Assert.DoesNotContain("Ign69", job.ToJson());
			Assert.True(File.Exists(job.Sources[0].Path));
			// CO-71: the Albers surface is in Australia (the national grids of Australia are listed), the UTM 35S surface in South Africa (its small grid)
			(double lon, double lat) a = Where("EPSG:3577", 278050.0, -3602340.0);
			Assert.InRange(a.lon, 134.9, 135.1);
			Assert.InRange(a.lat, -33.1, -32.9);
			Assert.Contains(Terra.Geodesy.GeoidCatalog.At(a.lon, a.lat), g => g.File == "au_ga_AUSGeoid2020_20180201.tif");
			(double lon, double lat) b = Where("EPSG:32735", 420060.0, 7210060.0);
			Assert.Contains(Terra.Geodesy.GeoidCatalog.At(b.lon, b.lat), g => g.File == "za_cdngi_sageoid2010.tif" && g.Bytes < 400000);
			string en = Read("docs/RHINO_VERIFICATION.md");
			Assert.Contains("za_cdngi_sageoid2010.tif", en);
			Assert.Contains("0.3 MB", en);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	private static (double lon, double lat) Where(string crs, double x, double y)
	{
		Terra.Geodesy.ICrs from = Terra.Geodesy.CrsParser.Parse(crs);
		Terra.Geodesy.ICrs to = Terra.Geodesy.CrsParser.Parse("EPSG:4326");
		Terra.Geodesy.CrsTransformer t = Terra.Geodesy.CrsTransformer.Create(from, to, new Terra.Geodesy.TransformOptions());
		(double ox, double oy, double _) = t.Transform(x, y, 0.0);
		return (ox, oy);
	}

	[Fact]
	public void TheGuidesNameTheFilesOfTheKitAndOnlyTheseAndStartHereSaysSoTruthfully()
	{
		HashSet<string> items = new HashSet<string>(SampleKit.Items(true).Select(i => i.Path), StringComparer.Ordinal);
		int named = 0;
		foreach (string doc in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md", "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			foreach (Match m in Regex.Matches(Read(doc), "terra-samples/([A-Za-z0-9_./-]+?\\.(?:tif|las|laz|terrajob|txt))", RegexOptions.CultureInvariant))
			{
				named++;
				Assert.True(items.Contains(m.Groups[1].Value), doc + " names terra-samples/" + m.Groups[1].Value + ", which `terra sample` does not write");
			}
		}
		Assert.True(named >= 18, "files named: " + named);
		// every file of the kit that a step needs is named by the step it lists, in both languages
		foreach (SampleItem it in SampleKit.Items(true).Where(i => i.Steps.Length > 0 && i.Path != "README.txt" && !i.Path.StartsWith("city-lidar/", StringComparison.Ordinal)))
		{
			string stepIds = it.Steps;
			foreach (string guide in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
			{
				string text = Read(guide);
				Assert.True(text.Contains(it.Path, StringComparison.Ordinal) || text.Contains(Path.GetFileName(it.Path), StringComparison.Ordinal) || text.Contains("terra-samples/" + it.Path.Substring(0, it.Path.IndexOf('/') + 1), StringComparison.Ordinal) || it.Path.StartsWith("real-lidar-france/", StringComparison.Ordinal), guide + " does not name " + it.Path + " (" + stepIds + ")");
			}
		}
		foreach (string start in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string text = Read(start);
			Assert.Contains("terra sample terra-samples", text);
			Assert.DoesNotContain("The package contains no LAS, LAZ or COPC sample", text);
			Assert.DoesNotContain("Le paquet ne contient aucun exemple LAS, LAZ ou COPC", text);
			Assert.Contains("real-lidar-france/sample-copc.copc.laz", text);
		}
		// the README of the folder is in the language of the run and lists every file
		string dir = Written(false, out IReadOnlyList<string> files, french: true);
		try
		{
			string readme = File.ReadAllText(Path.Combine(dir, "README.txt"));
			Assert.Contains("Données d'exemple de Terrain Builder", readme);
			foreach (string f in files.Where(x => x != "README.txt"))
			{
				Assert.Contains(f, readme);
			}
			Assert.Contains("[RÉEL]", readme);
			Assert.DoesNotContain("INVENTED", readme);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void TheSampleVerbIsInTheHelpInBothLanguagesAndWritesTheKit()
	{
		string dir = Terra.Tests.FixU.FixUKit.NewDir("v-sampleverb");
		try
		{
			foreach (string lang in new[] { "en", "fr" })
			{
				var help = Terra.Tests.FixG.CliHarness.Run(dir, "help", "sample", "--lang", lang);
				Assert.Equal(0, help.Code);
				Assert.Contains("terra sample [folder] [--no-city]", help.Out);
				Assert.DoesNotContain("{cli.note", help.Out);
				Assert.Matches("(?m)^  sample\\s+\\S", Terra.Tests.FixG.CliHarness.Run(dir, "help", "--lang", lang).Out);
			}
			var run = Terra.Tests.FixG.CliHarness.Run(dir, "sample", "out", "--no-city", "--lang", "fr");
			Assert.Equal(0, run.Code);
			Assert.Contains("fichiers écrits dans", run.Out);
			Assert.True(File.Exists(Path.Combine(dir, "out", "tiles-with-a-gap", "gap-A.tif")));
			Assert.False(Directory.Exists(Path.Combine(dir, "out", "city-lidar")));
			// a name that is a file is a clean error, not an exception
			File.WriteAllText(Path.Combine(dir, "afile.txt"), "x");
			var isFile = Terra.Tests.FixG.CliHarness.Run(dir, "sample", "afile.txt", "--no-city", "--lang", "fr");
			Assert.Equal(2, isFile.Code);
			Assert.Contains("est un fichier, pas un dossier", isFile.Err);
			// an unknown option is still refused (the vocabulary was regenerated with --no-city only)
			Assert.NotEqual(0, Terra.Tests.FixG.CliHarness.Run(dir, "sample", "out", "--no-citty").Code);
		}
		finally
		{
			Terra.Tests.FixU.FixUKit.TryDelete(dir);
		}
	}
}
