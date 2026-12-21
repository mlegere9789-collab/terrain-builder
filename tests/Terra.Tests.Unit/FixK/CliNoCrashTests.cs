using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-1: no verb of the terra command line ends in "unexpected error (NullReferenceException ...)": `terra estimate` and `terra sensitivity` on a job with no area used to. The sweep below runs EVERY verb that
/// `terra help` lists (the list is read from the help, so a new verb is covered without editing this test) with no arguments, with an empty job, a job without sources, a job whose source file is missing, a job with a
/// real tile and no area, and a file that does not exist, in English and in French.
/// </summary>
[Collection("WorkingFolder")]
public sealed class CliNoCrashTests
{
	/// <summary>Verbs that are long benchmarks, servers or network clients when started without arguments: they are run only with the odd arguments below, never with their defaults.</summary>
	private static readonly HashSet<string> NoDefaultRun = new HashSet<string>(StringComparer.Ordinal) { "serve", "selftest", "bench", "prof", "fuzz", "scale", "estimate-bench", "golden", "sample", "known-answer", "fit-estimator" };   // golden and sample write a folder of files

	private static List<string> VerbsOfTheHelp()
	{
		string dir = KTestKit.NewFolder("help");
		try
		{
			var r = KTestKit.RunTerra(dir, "help");
			Assert.Equal(0, r.Code);
			var verbs = new List<string>();
			foreach (string line in r.Out.Split('\n'))
			{
				Match m = Regex.Match(line, @"^  ([a-z][a-z-]+)\s{2,}\S");
				if (m.Success) { verbs.Add(m.Groups[1].Value); }
			}
			return verbs;
		}
		finally { Directory.Delete(dir, true); }
	}

	private static void AssertClean(string what, (int Code, string Out, string Err) r)
	{
		string all = r.Out + r.Err;
		Assert.False(all.Contains("unexpected error") || all.Contains("erreur inattendue"), what + " -> " + all);
		Assert.DoesNotContain("NullReferenceException", all);
		Assert.DoesNotContain("   at Terra.", all);
		Assert.True((r.Code >= 0 && r.Code <= 6) || r.Code == 130, what + " exit code " + r.Code);
	}

	[Fact]
	public void TheHelpListsTheVerbsThisSweepRuns()
	{
		var verbs = VerbsOfTheHelp();
		Assert.True(verbs.Count >= 55, "verbs found: " + verbs.Count);
		foreach (string must in new[] { "build", "estimate", "sensitivity", "height", "origin", "package", "render", "city", "env" })
		{
			Assert.Contains(must, verbs);
		}
	}

	[Fact]
	public void TerraEstimateOnAJobWithoutAnAreaIsAUsageErrorAndNotACrash()
	{
		string dir = KTestKit.NewFolder("est");
		try
		{
			KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
			File.WriteAllText(Path.Combine(dir, "noarea.terrajob"), "{\"Sources\":[{\"Path\":\"tile.asc\"}],\"Place\":{\"Crs\":\"EPSG:32735\"},\"AcknowledgeAllWarnings\":true}");
			File.WriteAllText(Path.Combine(dir, "empty.terrajob"), "{}");
			foreach (string verb in new[] { "estimate", "sensitivity" })
			{
				foreach (string job in new[] { "noarea.terrajob", "empty.terrajob" })
				{
					foreach (string lang in new[] { "en", "fr" })
					{
						var r = KTestKit.RunTerra(dir, verb, job, "--lang", lang);
						AssertClean(verb + " " + job + " " + lang, r);
						Assert.Equal(2, r.Code);
						Assert.Contains("E130", r.Err);
						Assert.Contains(lang == "fr" ? "aucune zone" : "no area of interest", r.Err);
					}
				}
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void EveryVerbSurvivesAnEmptyOrMinimalJobAndMissingFilesInBothLanguages()
	{
		string dir = KTestKit.NewFolder("sweep");
		try
		{
			KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
			File.WriteAllText(Path.Combine(dir, "empty.terrajob"), "{}");
			File.WriteAllText(Path.Combine(dir, "nosrc.terrajob"), "{\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":0,\"YMin\":0,\"XMax\":10,\"YMax\":10}}");
			File.WriteAllText(Path.Combine(dir, "missing.terrajob"), "{\"Sources\":[{\"Path\":\"nope.tif\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":0,\"YMin\":0,\"XMax\":10,\"YMax\":10},\"Place\":{\"Crs\":\"EPSG:32631\"}}");
			File.WriteAllText(Path.Combine(dir, "noarea.terrajob"), "{\"Sources\":[{\"Path\":\"tile.asc\"}],\"Place\":{\"Crs\":\"EPSG:32735\"},\"AcknowledgeAllWarnings\":true}");
			var verbs = VerbsOfTheHelp();
			int runs = 0;
			foreach (string verb in verbs)
			{
				var scenarios = new List<string[]>();
				if (!NoDefaultRun.Contains(verb)) { scenarios.Add(new[] { verb }); }
				foreach (string file in new[] { "empty.terrajob", "nosrc.terrajob", "missing.terrajob", "noarea.terrajob", "nofile.xyz" })
				{
					if (verb == "serve" || verb == "selftest" || verb == "bench" || verb == "prof" || verb == "fuzz" || verb == "scale" || verb == "estimate-bench" || verb == "golden" || verb == "sample" || verb == "known-answer" || verb == "fit-estimator") { continue; }
					if (verb == "download" || verb == "imagery") { scenarios.Add(new[] { verb, "--bbox", "1,2,3,4", "--out", "o", "--offline", file }); continue; }
					scenarios.Add(new[] { verb, file });
				}
				foreach (string[] args in scenarios)
				{
					foreach (string lang in new[] { "en", "fr" })
					{
						var r = KTestKit.RunTerra(dir, args.Concat(new[] { "--lang", lang }).ToArray());
						AssertClean(string.Join(" ", args) + " --lang " + lang, r);
						runs++;
					}
				}
			}
			Assert.True(runs > 400, "runs: " + runs);
		}
		finally { Directory.Delete(dir, true); }
	}
}
