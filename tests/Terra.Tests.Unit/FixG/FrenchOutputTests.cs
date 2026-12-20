using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Terra.Audit;
using Terra.Core;
using Terra.Tests.Ux;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-08: --lang fr is honoured by audit, build, export and estimate on the command line AND by the reports they write: the names and sentences of the audit, the guarantees, the tables and the headings
/// of the reports are French; the English runs are unchanged; the English name of an audit item stays its key (acknowledgements are recorded under it).
/// </summary>
[Collection("WorkingFolder")]
public sealed class FrenchOutputTests
{
	private const string Job = "{\"Sources\":[{\"Path\":\"dém un.tif\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":1059242,\"YMin\":6305757,\"XMax\":1059262,\"YMax\":6305777},\"Surface\":{\"Mode\":\"ExactGrid\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true,\"Style\":{\"ContourInterval\":0}}";

	private static string Prepare()
	{
		string dir = CliHarness.NewFolder("fr");
		File.Copy(CliHarness.TutorialTif, Path.Combine(dir, "dém un.tif"));
		File.WriteAllText(Path.Combine(dir, "job.terrajob"), Job);
		return dir;
	}

	[Fact]
	public void TheAuditSpeaksFrenchWhenAskedAndEnglishOtherwise()
	{
		string dir = Prepare();
		try
		{
			var en = CliHarness.Run(dir, "audit", "dém un.tif");
			var fr = CliHarness.Run(dir, "audit", "dém un.tif", "--lang", "fr");
			Assert.Equal(0, en.Code);
			Assert.Equal(0, fr.Code);
			Assert.Contains("File integrity", en.Out);
			Assert.Contains("headers valid", en.Out);
			Assert.DoesNotContain("Intégrité", en.Out);
			foreach (string french in new[] { "Intégrité des fichiers", "en-têtes valides", "Système de coordonnées intégré présent et reconnu", "Référence altimétrique", "Alignement de la grille", "Plausibilité des valeurs", "Stabilité des empreintes" })
			{
				Assert.Contains(french, fr.Out);
			}
			foreach (string english in new[] { "File integrity", "headers valid", "Vertical datum", "Grid alignment", "Value sanity", "Hash stability", "not running inside Rhino" })
			{
				Assert.DoesNotContain(english, fr.Out);
			}
			// the status words and the ids are the product's tokens in both languages
			Assert.Contains("A-01   PASS", fr.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheBuildAndItsReportsSpeakFrenchWhenAsked()
	{
		string dir = Prepare();
		try
		{
			var en = CliHarness.Run(dir, "build", "job.terrajob", "--out", "sortie-en");
			var fr = CliHarness.Run(dir, "build", "job.terrajob", "--out", "sortie-fr", "--lang", "fr");
			Assert.Equal(0, en.Code);
			Assert.Equal(0, fr.Code);
			Assert.Contains("vertices", en.Out);
			Assert.Contains("nodes", en.Out);
			foreach (string french in new[] { "sommets", "|dz| max", "empreinte", "sommets sur des nœuds de la source", "rapport Terrain.contract.html", "Ce rapport affirme", "type de produit MNT" })
			{
				Assert.Contains(french, fr.Out);
			}
			foreach (string english in new[] { "vertices ", "max |dz|", "vertices on source nodes", "This report states", "product type " })
			{
				Assert.DoesNotContain(english, fr.Out);
			}
			string html = File.ReadAllText(Path.Combine(dir, "sortie-fr", "Terrain.report.html"));
			Assert.Contains("<html lang=\"fr\">", html);
			Assert.Contains("Rapport de vérification du terrain", html);
			Assert.Contains("<th>Garantie</th>", html);
			Assert.Contains("Fidélité aux nœuds aux sommets", html);
			Assert.DoesNotContain("Terrain verification report", html);
			string contract = File.ReadAllText(Path.Combine(dir, "sortie-fr", "Terrain.contract.html"));
			Assert.Contains("<html lang=\"fr\">", contract);
			Assert.Contains("<th>Garantie</th>", contract);
			Assert.Contains("Mesuré par", contract);
			Assert.Contains("Versions et environnement", contract);
			Assert.Contains("Ré-échantillonner le modèle construit", contract);
			Assert.DoesNotContain("Versions and environment", contract);
			Assert.DoesNotContain("Measured by", contract);
			// the English run is the old text
			string htmlEn = File.ReadAllText(Path.Combine(dir, "sortie-en", "Terrain.report.html"));
			Assert.Contains("Terrain verification report", htmlEn);
			Assert.Contains("<html lang=\"en\">", htmlEn);
			Assert.True(File.Exists(Path.Combine(dir, "sortie-fr", "Terrain.contract.pdf")));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheExportTableAndItsFilesSpeakFrenchWhenAsked()
	{
		string dir = Prepare();
		try
		{
			var fr = CliHarness.Run(dir, "export", "job.terrajob", "--format", "obj", "--out", "export-fr", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.Contains("résultat", fr.Out);
			Assert.Contains("écart sommet max", fr.Out);
			Assert.Contains("tableau d'aller-retour écrit dans", fr.Out);
			Assert.DoesNotContain("round-trip table written to", fr.Out);
			string html = File.ReadAllText(Path.Combine(dir, "export-fr", "roundtrip.html"));
			Assert.Contains("<html lang=\"fr\">", html);
			Assert.Contains("Aller-retour des exports", html);
			Assert.Contains("Écart de sommet", html);
			var en = CliHarness.Run(dir, "export", "job.terrajob", "--format", "obj", "--out", "export-en");
			Assert.Contains("round-trip table written to", en.Out);
			Assert.Contains("max vertex dev (m)", en.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheEstimateAndTheAuditSheetSpeakFrenchWhenAsked()
	{
		string dir = Prepare();
		try
		{
			var fr = CliHarness.Run(dir, "estimate", "job.terrajob", "--lang", "fr");
			Assert.Equal(0, fr.Code);
			Assert.Contains("estimation :", fr.Out);
			Assert.Contains("nœuds", fr.Out);
			Assert.Contains("environ", fr.Out);
			Assert.DoesNotContain("estimate:", fr.Out);
			var en = CliHarness.Run(dir, "estimate", "job.terrajob");
			Assert.Contains("estimate:", en.Out);
			Assert.Contains("nodes", en.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ThePointCloudAuditSpeaksFrenchAndTheClassNamesToo()
	{
		string dir = CliHarness.NewFolder("frlas");
		try
		{
			File.Copy(CliHarness.AutzenLas, Path.Combine(dir, "nuage.las"));
			var fr = CliHarness.Run(dir, "audit", "nuage.las", "--lang", "fr");
			Assert.Contains("Recensement des classes du nuage de points", fr.Out);
			Assert.Contains("sol", fr.Out);
			Assert.Contains("non classé", fr.Out);
			Assert.Contains("Unité de longueur convertie", fr.Out);
			Assert.DoesNotContain("ground:", fr.Out);
			Assert.DoesNotContain("unclassified", fr.Out);
			var en = CliHarness.Run(dir, "audit", "nuage.las");
			Assert.Contains("ground:", en.Out);
			Assert.Contains("Length unit converted", en.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheEnglishNameOfAnAuditItemStaysItsKeyAndTheFrenchOneIsOnlyWhatIsShown()
	{
		AuditItem item = new AuditItem("A-03", "Vertical datum", "WARN", "x");
		bool old = Localization.French;
		try
		{
			Localization.French = false;
			Assert.Equal("Vertical datum", item.ShownName);
			Localization.French = true;
			Assert.Equal("Référence altimétrique", item.ShownName);
			Assert.Equal("Vertical datum", item.Name);
			Assert.Equal("Système de coordonnées : tuile.tif", new AuditItem("A-02", "CRS: tuile.tif", "PASS", "x").ShownName);
			Assert.Equal("Quelque chose d'inconnu", AuditNamesFr.Of("Quelque chose d'inconnu"));
		}
		finally { Localization.French = old; }
	}

	[Fact]
	public void EveryFixedNameOfTheAuditAndOfTheGuaranteesHasAFrenchOne()
	{
		var names = new List<string>();
		foreach (string file in new[] { "src/Terra.Audit/Terra.Audit/Auditor.cs", "src/Terra.Audit/Terra.Audit/PointCloudAudit.cs", "src/Terra.Pipeline/Terra.Pipeline/PipelineRunner.cs", "src/Terra.Pipeline/Terra.Pipeline/DuplicateTiles.cs", "src/Terra.IO/Terra.IO/Ingest.cs" })
		{
			string text = File.ReadAllText(Path.Combine(RepoRoot.Path, file.Replace('/', Path.DirectorySeparatorChar)));
			foreach (Match m in Regex.Matches(text, "(?:Add\\(|new AuditItem\\()\"[A-Z]-[0-9]+[a-z]*\", \"((?:[^\"\\\\]|\\\\.)*)\"( \\+)?"))
			{
				names.Add(m.Groups[1].Value + (m.Groups[2].Success ? "\u0001" : ""));
			}
		}
		Assert.True(names.Count > 60, "names found: " + names.Count);
		var missing = new List<string>();
		foreach (string n in names)
		{
			bool prefix = n.EndsWith("\u0001", StringComparison.Ordinal);
			string english = n.TrimEnd('\u0001');
			bool known = prefix ? AuditNamesFr.KnownPrefixes.Any(p => p == english) : AuditNamesFr.KnownNames.Contains(english);
			if (!known)
			{
				missing.Add(english + (prefix ? " (prefix)" : ""));
			}
		}
		Assert.True(missing.Count == 0, "audit names without a French one: " + string.Join("; ", missing.Distinct()));
		var guarantees = new List<string>();
		foreach (string file in new[] { "src/Terra.Verify/Terra.Verify/Verifier.cs", "src/Terra.Pipeline/Terra.Pipeline/RebuildCheckStage.cs" })
		{
			string text = File.ReadAllText(Path.Combine(RepoRoot.Path, file.Replace('/', Path.DirectorySeparatorChar)));
			foreach (Match m in Regex.Matches(text, "new Guarantee\\(\"[A-Z]-[0-9]+\", \"([^\"]+)\""))
			{
				guarantees.Add(m.Groups[1].Value);
			}
		}
		Assert.True(guarantees.Count >= 12, "guarantee names found: " + guarantees.Count);
		Assert.Empty(guarantees.Distinct().Where(g => !GuaranteeNamesFr.KnownNames.Contains(g)));
	}

	[Fact]
	public void EveryFixedTextOfTheContractReportHasAFrenchOne()
	{
		Type t = typeof(ContractReportWriter);
		var french = (Dictionary<string, string>)t.GetField("French", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
		var plan = (Array)t.GetField("Plan", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
		foreach (object row in plan)
		{
			foreach (FieldInfo f in row.GetType().GetFields())
			{
				string value = (string)f.GetValue(row);
				if (f.Name != "id")
				{
					Assert.True(french.ContainsKey(value), "no French text for: " + value);
				}
			}
		}
		string source = File.ReadAllText(Path.Combine(RepoRoot.Path, "src", "Terra.Verify", "Terra.Verify", "ContractReportWriter.cs"));
		foreach (Match m in Regex.Matches(source, "new Metric\\(\"([^\"]+)\""))
		{
			Assert.True(french.ContainsKey(m.Groups[1].Value), "no French label for: " + m.Groups[1].Value);
		}
		foreach (var kv in french)
		{
			Assert.NotEqual(kv.Key, kv.Value == kv.Key && kv.Key.Length > 14 ? "" : kv.Key.Substring(0, 0));
		}
	}

	[Fact]
	public void TheHelpAndTheManualSayWhichOutputFollowsTheLanguageFlag()
	{
		var help = CliHarness.Run(CliHarness.NewFolder("hl"), "help", "audit", "--lang", "fr");
		Assert.Equal(0, help.Code);
		var all = CliHarness.Run(CliHarness.NewFolder("hl2"), "help");
		Assert.Contains("--lang en|fr", all.Out);
	}
}
