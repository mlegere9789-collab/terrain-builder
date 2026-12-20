using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-4: the French output of the command line wrote "6,400 nœuds" (English thousands comma) next to "0,6 cm" (French decimal comma): "6,400" reads as 6.4. In French output every number now has the decimal comma, a
/// no-break space between thousands, and a space before its unit; the AC-6 line (closure, volume, centroid) is in French.
/// </summary>
[Collection("WorkingFolder")]
public sealed class FrenchNumbersTests
{
	private const string Nbsp = "\u00a0";

	/// <summary>Removes the tokens that legitimately hold a dot or a comma between digits: file names, hashes, versions, coordinate system codes, the JSON of --set.</summary>
	private static string WithoutMachineTokens(string text)
	{
		text = Regex.Replace(text, @"\S+\.(html|pdf|json|svg|obj|stl|step|dxf|tif|asc|terrajob|csv|las|laz|txt)\b", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\b[0-9a-f]{12,}\b\.*", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\bv?\d+\.\d+\.\d+(\.\d+)?\b", " ", RegexOptions.CultureInvariant);
		text = Regex.Replace(text, @"\b(EPSG|ESRI):\d+(\+\d+)?", " ", RegexOptions.CultureInvariant);
		return text;
	}

	private static void AssertFrenchNumbers(string what, string text)
	{
		string t = WithoutMachineTokens(text);
		foreach (string line in t.Split('\n'))
		{
			Match dot = Regex.Match(line, @"\d\.\d", RegexOptions.CultureInvariant);
			Assert.False(dot.Success, what + ": a decimal point in French output: ..." + line.Substring(Math.Max(0, dot.Index - 70), Math.Min(line.Length - Math.Max(0, dot.Index - 70), 140)).Trim());
			Match thousands = Regex.Match(line, @"(?<![\d,])\d{1,3}(,\d{3})+(?![\d,])\s*(?:sommets|faces|nœuds|points|cellules|fichiers|dossiers|mailles|triangles|arêtes|octets|Mo|Ko|m2|m3)", RegexOptions.CultureInvariant);
			Assert.False(thousands.Success, what + ": English thousands comma in French output: " + line.Trim());
			Assert.False(Regex.IsMatch(line, @"(?<![\d,])\d{1,3}(,\d{3}){2,}(?![\d,])", RegexOptions.CultureInvariant), what + ": English thousands commas in French output: " + line.Trim());
		}
	}

	private static string Prepare(string dir)
	{
		KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
		File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText("tile.asc", "EPSG:32735", 420000.0, 7210000.0, extra: "\"Solid\":{\"Enabled\":true}"));
		return Path.Combine(dir, "j.terrajob");
	}

	[Fact]
	public void TheFrenchBuildWritesCountsWithANoBreakSpaceAndDecimalsWithAComma()
	{
		string dir = KTestKit.NewFolder("fn");
		try
		{
			Prepare(dir);
			var r = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out", "--lang", "fr");
			Assert.Equal(0, r.Code);
			string all = r.Out + r.Err;
			AssertFrenchNumbers("terra build", all);
			Assert.Contains("2" + Nbsp + "500 sommets", all);      // 50 x 50 nodes: the count, read as 2 500
			Assert.DoesNotContain("2,500", all);
			Assert.Matches(@"médiane \d+,\d\d cm", all);        // the diagonal sensitivity: decimal comma
			Assert.Matches(@"environ \d+,\d s", all);              // the time estimate
			Assert.Contains("1" + Nbsp + "000" + Nbsp + "000 nœuds", all);   // "areas up to 1 000 000 nodes" of the rebuild check
			// the English run keeps its English format
			var en = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out-en");
			Assert.Contains("2,500", en.Out);
			Assert.Matches(@"median \d+\.\d\d cm", en.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheAc6LineIsInFrenchWithTheSameFacts()
	{
		string dir = KTestKit.NewFolder("fn6");
		try
		{
			Prepare(dir);
			var fr = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			string ac6 = fr.Out.Split('\n').First(l => l.TrimStart().StartsWith("AC-6", System.StringComparison.Ordinal));
			foreach (string english in new[] { "closed=", "manifold=", "oriented=", "components=", "independent", "relative difference", "True", "False", "surface area mesh", "method:", "degenerate=", "duplicates=", "pinchVertices", "unused=", "projected area" })
			{
				Assert.DoesNotContain(english, ac6);
			}
			foreach (string french in new[] { "fermé=oui", "variété=oui", "orienté=oui", "composantes=1", "volume=", "volume indépendant", "différence relative", "méthode", "centre de volume" })
			{
				Assert.Contains(french, ac6);
			}
			var en = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out-en");
			string ac6en = en.Out.Split('\n').First(l => l.TrimStart().StartsWith("AC-6", System.StringComparison.Ordinal));
			Assert.Contains("closed=True manifold=True oriented=True components=1", ac6en);
			// the same number in both: the volume
			string volEn = Regex.Match(ac6en, @"volume=([0-9.]+)").Groups[1].Value;
			string volFr = Regex.Match(ac6, @"volume=([0-9,]+)").Groups[1].Value;
			Assert.Equal(volEn.Replace('.', ','), volFr);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheOtherFrenchCommandsKeepOneNumberFormat()
	{
		string dir = KTestKit.NewFolder("fn2");
		try
		{
			Prepare(dir);
			foreach (string[] args in new[]
			{
				new[] { "estimate", "j.terrajob" },
				new[] { "sensitivity", "j.terrajob" },
				new[] { "audit", "tile.asc", "--crs", "EPSG:32735" },
				new[] { "ingest", "tile.asc" },
				new[] { "export", "j.terrajob", "--format", "obj", "--out", "exp" },
				new[] { "report", "j.terrajob", "--out", "rep" },
			})
			{
				var r = KTestKit.RunTerra(dir, args.Concat(new[] { "--lang", "fr" }).ToArray());
				Assert.True(r.Code == 0, string.Join(" ", args) + "\n" + r.Out + r.Err);
				AssertFrenchNumbers(string.Join(" ", args), r.Out + r.Err);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ThePlaceLineAndThePointCensusUseTheFrenchFormat()
	{
		string dir = KTestKit.NewFolder("fn4");
		try
		{
			var place = KTestKit.RunTerra(dir, "place", "Utrecht, Netherlands", "--lang", "fr");
			Assert.Equal(0, place.Code);
			Assert.Contains("précision environ 1,5 km", place.Out);
			Assert.DoesNotContain("accurate to", place.Out);
			string las = Path.Combine(KTestKit.Root, "tests", "data", "autzen_trim.las");
			var points = KTestKit.RunTerra(dir, "points", las, "--crs", "EPSG:2994", "--lang", "fr");
			Assert.Matches("110" + Nbsp + "000 points sur 61" + Nbsp + "\\d{3} m2 = \\d+,\\d\\d points/m2", points.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheGuaranteesOfAPointCloudBuildAreInFrenchToo()
	{
		string dir = KTestKit.NewFolder("fn5");
		try
		{
			// a scattered point cloud (a PLY file with jittered positions, so it is not a lattice) built as a TIN of its points
			var sb = new System.Text.StringBuilder();
			var rnd = new Random(5);
			var pts = new System.Collections.Generic.List<string>();
			for (int i = 0; i < 60; i++)
			{
				for (int j = 0; j < 60; j++)
				{
					double x = 500000 + i * 2.5 + (rnd.NextDouble() * 1.8 - 0.9);
					double y = 5770000 + j * 2.5 + (rnd.NextDouble() * 1.8 - 0.9);
					double z = 100 + 5 * Math.Sin(i / 6.0) * Math.Cos(j / 7.0);
					pts.Add(x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " " + y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " " + z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
				}
			}
			sb.Append("ply\nformat ascii 1.0\nelement vertex ").Append(pts.Count).Append("\nproperty double x\nproperty double y\nproperty double z\nend_header\n").Append(string.Join("\n", pts)).Append('\n');
			File.WriteAllText(Path.Combine(dir, "pts.ply"), sb.ToString());
			File.WriteAllText(Path.Combine(dir, "pc.terrajob"), "{\"Sources\":[{\"Path\":\"pts.ply\",\"Crs\":\"EPSG:32631\"}],\"Place\":{\"Crs\":\"EPSG:32631\"},\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":500010,\"YMin\":5770010,\"XMax\":500090,\"YMax\":5770090},\"Surface\":{\"Mode\":\"PointCloudTin\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true}");
			var fr = KTestKit.RunTerra(dir, "build", "pc.terrajob", "--out", "out", "--lang", "fr");
			Assert.True(fr.Code == 0, fr.Out + fr.Err);
			var lines = fr.Out.Split('\n').Where(l => Regex.IsMatch(l, @"^\s+AC-\d+ ")).ToList();
			Assert.True(lines.Count >= 10, string.Join("\n", lines));
			string all = string.Join("\n", lines);
			foreach (string english in new[] { "vertices sit on", "max disagreement", "point clouds carry", "points of several files", "has no nodata nodes", "mode POINTTIN;", "exaggeration", "hash ", "This report states", "point classes used", "closed=", "independent volume" })
			{
				Assert.DoesNotContain(english, all);
			}
			foreach (string french in new[] { "sommets sont sur des points", "les nuages de points portent leurs coordonnées", "exagération", "empreinte", "Ce rapport affirme", "classes de points utilisées", "fermé=oui" })
			{
				Assert.Contains(french, all);
			}
			AssertFrenchNumbers("point-cloud build", all);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheFrenchReportCarriesTheDecimalCommaToo()
	{
		string dir = KTestKit.NewFolder("fn3");
		try
		{
			Prepare(dir);
			var fr = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			string html = System.Net.WebUtility.HtmlDecode(File.ReadAllText(Path.Combine(dir, "out", "Terrain.contract.html")));
			Assert.Contains("0,001", html);
			// the build log at the end of the report is the technical log of the program (key=value lines, the same in both languages); it is not read here
			string prose = Regex.Replace(Regex.Replace(Regex.Replace(html, "(?s)<style.*?</style>", " "), "(?s)<pre>.*?</pre>", " "), "<[^>]+>", " ");
			AssertFrenchNumbers("Terrain.contract.html", prose);
		}
		finally { Directory.Delete(dir, true); }
	}
}
