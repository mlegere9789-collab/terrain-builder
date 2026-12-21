using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.FixV;

/// <summary>Fix round V (QC-12): the documents that ship say what is true, point only at documents that ship, carry no record of how they were made, and agree about the licence.</summary>
public sealed class FixVDocsTests
{
	private static string Root => Terra.Tests.FixK.KTestKit.Root;

	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	/// <summary>The paths (relative to docs/) of the documents that go into the package, from docs/PACKAGE_DOCS.txt.</summary>
	private static List<string> Shipped()
	{
		return Read("docs/PACKAGE_DOCS.txt").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("ship: ", StringComparison.Ordinal)).Select(l => l.Substring(6).Trim()).ToList();
	}

	[Fact]
	public void EveryDocumentThatAShippedDocumentPointsAtShipsToo()
	{
		List<string> ship = Shipped();
		HashSet<string> shipNames = new HashSet<string>(ship.Select(s => s.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
		HashSet<string> shipFileNames = new HashSet<string>(ship.Select(s => Path.GetFileName(s)), StringComparer.OrdinalIgnoreCase);
		// every file of docs/ that exists in the repository and is not shipped: naming it in a shipped document is a dead pointer
		List<string> internalFiles = Directory.GetFiles(Path.Combine(Root, "docs"), "*", SearchOption.AllDirectories)
			.Select(f => f.Replace('\\', '/').Substring((Path.Combine(Root, "docs") + "/").Length))
			.Where(f => !shipNames.Contains(f) && f != "PACKAGE_DOCS.txt").ToList();
		List<string> bad = new List<string>();
		int scanned = 0;
		foreach (string doc in ship)
		{
			string text = Read("docs/" + doc);
			scanned++;
			// "docs/<path>" and "[text](<relative path>)" pointers
			foreach (Match m in Regex.Matches(text, "docs/([A-Za-z0-9_./-]+\\.(?:md|json|txt|html))", RegexOptions.CultureInvariant))
			{
				string target = m.Groups[1].Value;
				if (!shipNames.Contains(target) && File.Exists(Path.Combine(Root, "docs", target)))
				{
					bad.Add(doc + " -> docs/" + target);
				}
			}
			foreach (Match m in Regex.Matches(text, "\\]\\(([^)#\\s]+\\.(?:md|json|txt))(?:#[^)]*)?\\)", RegexOptions.CultureInvariant))
			{
				string target = m.Groups[1].Value;
				if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { continue; }
				string norm = Path.GetFullPath(Path.Combine(Root, "docs", Path.GetDirectoryName(doc) ?? "", target)).Replace('\\', '/');
				string rel = norm.Substring((Path.Combine(Root, "docs") + "/").Length);
				if (!shipNames.Contains(rel))
				{
					bad.Add(doc + " -> " + target);
				}
			}
			// a file name of a document that is only in the repository ("QC5_FIXI.md", "INTENT_HELDOUT.md", "traceability.json")
			foreach (string internalFile in internalFiles.Where(f => !f.Contains('/')))
			{
				string name = Path.GetFileName(internalFile);
				if (shipFileNames.Contains(name)) { continue; }
				if (name.Length >= 8 && Regex.IsMatch(text, "(?<![A-Za-z0-9_.-])" + Regex.Escape(name) + "(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant))
				{
					bad.Add(doc + " names " + name);
				}
			}
		}
		Assert.True(scanned >= 30, "documents scanned: " + scanned);
		Assert.True(bad.Count == 0, "a shipped document points at a document that is not in the package: " + string.Join("; ", bad.Distinct()));
	}

	[Fact]
	public void ShippedDocumentsCarryNoTestCountNoTestFolderAndNoRecordOfTheRoundsThatMadeThem()
	{
		string[] exempt = { "MESSAGE_CODES.md", "THIRD-PARTY-NOTICES.md", "THIRD-PARTY-NOTICES.AnyPlace.md", "PROVENANCE.md", "APP_CONTROL.md" };
		List<string> bad = new List<string>();
		foreach (string doc in Shipped())
		{
			string text = Read("docs/" + doc);
			foreach (Match m in Regex.Matches(text, "(?<![\\w-])(?:about |around )?\\d[\\d,. ]*\\s*(?:unit |automatic |automated )?(?:tests|test cases)\\b|\\btests/Terra\\.Tests|traceability_expansion|\\bFFIX[A-Z]-\\d|\\bFM\\d-xx|(?:^|[^A-Za-z])(?:fix round [A-Z]\\b|fix agent|QC-?\\d+|AUD-?\\d+|audit round)", RegexOptions.CultureInvariant | RegexOptions.Multiline))
			{
				if (exempt.Contains(doc) && !Regex.IsMatch(m.Value, "unit tests|test cases|traceability|FFIX")) { continue; }
				bad.Add(doc + ": " + m.Value.Trim());
			}
		}
		Assert.True(bad.Count == 0, "shipped documents carry test counts or the record of their making: " + string.Join("; ", bad.Distinct().Take(40)));
	}

	[Fact]
	public void TheShippedDocumentsOfThe100TreeUseExamplesOfSeveralCountries()
	{
		string locationLookup = Read("docs/recovered_1.0.0/LOCATION_LOOKUP.md");
		Assert.DoesNotContain("Roquebrune", locationLookup);
		Assert.DoesNotContain("43.759875", locationLookup);
		Assert.DoesNotContain("(recognised by range)", locationLookup);
		Assert.Contains("35.0116, 135.7681", locationLookup);
		Assert.Contains("EPSG:28992 136500 456200", locationLookup);
		string types = Read("docs/recovered_1.0.0/LIDAR_TYPES.md");
		Assert.DoesNotContain("Every row is exercised by an automated test;", types);
		Assert.DoesNotContain("| IGN MNT (GeoTIFF float32 DTM, extension-less) |", types);
		Assert.Contains("the AHN DTM of the Netherlands", types);
		string lib = Read("docs/recovered_1.0.0/CRS_LIBRARY.md");
		Assert.DoesNotContain("`docs/CRS_ACCURACY.md`", lib);
		Assert.DoesNotContain("tests/Terra.Tests.Unit", lib);
		// the examples of the place lookup are the ones the parser reads
		foreach (string s in new[] { "35.0116, 135.7681", "35,0116 ; 135,7681", "35°0'41.76\"N 135°46'5.16\"E", "35d0m41.76sN 135d46m5.16sE", "350041.76N 1354605.16E", "+35.0116+135.7681/", "EPSG:28992 136500 456200", "EPSG:28992 136 500,5 ; 456 200,25" })
		{
			Assert.True(Terra.Geodesy.LocationParser.TryParse(s, out _, out _), s);
		}
		Assert.False(Terra.Geodesy.LocationParser.TryParse("1059291.97, 6305807.22", out _, out _));
	}

	[Fact]
	public void TheReadmeAndTheStartGuideStateTheLicenceInTheSameWordsAndTheLicenceFileIsUnchanged()
	{
		string licence = Read("LICENSE");
		Assert.Contains("All rights reserved. Licence to be chosen by the owner.", licence);
		Assert.Contains("no permission is granted to copy, modify, redistribute", licence);
		string en = global::PackageDocs.Readme("1.2.0", "1.2.0", false);
		string fr = global::PackageDocs.Readme("1.2.0", "1.2.0", true);
		Assert.Contains("The licence is not chosen yet: until the owner chooses one, this copy may not be redistributed.", en);
		Assert.Contains("La licence n'est pas encore choisie : tant que le propriétaire n'en choisit pas une, cette copie ne peut pas être redistribuée.", fr);
		Assert.DoesNotContain("the owner has not chosen a licence", en);
		Assert.Contains("The licence is not chosen yet: until the owner chooses one, this copy may not be redistributed.", Read("docs/START_HERE.md"));
		Assert.Contains("La licence n'est pas encore choisie : tant que le propriétaire n'en choisit pas une, cette copie ne peut pas être redistribuée.", Read("docs/START_HERE.fr.md").Replace('\u00a0', ' '));
		string manifest = Terra.Install.TerrainManifest.For("1.2.0").ToYaml();
		Assert.Contains("the licence is not chosen yet", manifest);
		Assert.DoesNotContain("Proprietary", manifest);
		// nothing in the package grants more than the file does
		foreach (string doc in new[] { en, fr, Read("docs/START_HERE.md"), Read("docs/START_HERE.fr.md") })
		{
			Assert.DoesNotMatch("(?i)\\b(you may (copy|redistribute|share)|MIT licen[cs]e|Apache licen[cs]e 2\\.0 applies)\\b", doc);
		}
	}

	[Fact]
	public void TheFrenchGuidesUseTheNoBreakSpacesOfFrenchTypography()
	{
		// a normal space before ":" ";" "?" "!" or "»" (and after "«") lets a viewer break the line before the mark; in code spans the text is literal and is left as it is
		List<string> bad = new List<string>();
		foreach (string doc in new[] { "docs/RHINO_VERIFICATION.fr.md", "docs/START_HERE.fr.md" })
		{
			int lineNo = 0;
			foreach (string line in Read(doc).Split('\n'))
			{
				lineNo++;
				string outside = Regex.Replace(line, "`[^`]*`", "``");
				outside = Regex.Replace(outside, "https?://\\S+", "");
				foreach (Match m in Regex.Matches(outside, "(?<=[\\p{L}\\d)\\]*\"»'’.%])\\s+[:;?!»](?=\\s|$|\\)|\\*)|«\\s|[^\\u00a0\\u202f\\n]»", RegexOptions.CultureInvariant))
				{
					if (m.Value.StartsWith("\u00a0", StringComparison.Ordinal) || m.Value.StartsWith("\u202f", StringComparison.Ordinal)) { continue; }
					if (Regex.IsMatch(m.Value, "^ [:;?!»]$") || m.Value == "« " || Regex.IsMatch(m.Value, "[^\\u00a0\\u202f\\n]»"))
					{
						bad.Add(Path.GetFileName(doc) + ":" + lineNo);
						break;
					}
				}
			}
		}
		Assert.True(bad.Count == 0, "a normal space where French typography has a no-break space, in " + bad.Count + " lines, for example " + string.Join(", ", bad.Take(8)));
		string intro = Read("docs/RHINO_VERIFICATION.fr.md");
		Assert.DoesNotContain("(dans un Rhino français : *Panneaux*)", intro);
	}

	[Fact]
	public void TheTableOfEveryMessageCodeIsTheStringTableAndTheIntroPointsAtIt()
	{
		string doc = Read("docs/MESSAGE_CODES.md");
		Assert.Contains("To look a code up as you read it, use the last section", doc);
		int begin = doc.IndexOf("<!-- all-begin -->", StringComparison.Ordinal);
		int end = doc.IndexOf("<!-- all-end -->", StringComparison.Ordinal);
		Assert.True(begin > 0 && end > begin);
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		int rows = 0;
		foreach (string line in doc.Substring(begin, end - begin).Split('\n'))
		{
			Match m = Regex.Match(line, "^\\| ([EWI]\\d{3,4}) \\| (Block|Warn|Info) \\| (.*) \\| (.*) \\|$", RegexOptions.CultureInvariant);
			if (!m.Success) { continue; }
			rows++;
			string code = m.Groups[1].Value;
			Assert.Equal(en["msg." + code + ".en"].Replace("|", "\\|").Replace("\n", " "), m.Groups[3].Value);
			Assert.Equal(fr["msg." + code + ".text"].Replace("|", "\\|").Replace("\n", " "), m.Groups[4].Value);
			Assert.Equal(code[0] == 'E' ? "Block" : code[0] == 'W' ? "Warn" : "Info", m.Groups[2].Value);
		}
		Assert.True(rows >= 380, "rows: " + rows);
		// no row of the new table names a class: the texts are the ones the user reads
		Assert.DoesNotMatch("\\| `[A-Z][A-Za-z]+` \\|\\s*$", doc.Substring(begin, end - begin));
	}

	[Fact]
	public void TheRoundDocumentNamesEveryFindingAndTheTraceabilityRowsNameEveryTestOfTheRound()
	{
		string doc = Read("docs/FIXV.md");
		for (int i = 1; i <= 23; i++)
		{
			Assert.Contains("QC12-" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture), doc);
		}
		Assert.Contains("Intended differences against 1.0.0", doc);
		Assert.Contains("internal: FIXV.md", Read("docs/PACKAGE_DOCS.txt"));
		string json = Read("docs/traceability_expansion.json");
		Assert.True(Regex.Matches(json, "\"id\": \"FFIXV-\\d\\d\"").Count >= 13);
		string folder = Path.Combine(Root, "tests", "Terra.Tests.Unit", "FixV");
		int named = 0;
		foreach (string f in Directory.GetFiles(folder, "*Tests.cs"))
		{
			string text = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(text, @"\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\("))
			{
				string cn = Regex.Matches(text.Substring(0, m.Index), @"public (?:sealed )?class (\w+)").Cast<Match>().Last().Groups[1].Value;
				Assert.True(json.Contains("Terra.Tests.FixV." + cn + "." + m.Groups[1].Value + "\""), cn + "." + m.Groups[1].Value + " is not named by a row of docs/traceability_expansion.json");
				named++;
			}
		}
		Assert.True(named >= 40, "tests of the round: " + named);
	}

	[Fact]
	public void EveryHostTheGuidesNameInTheNetworkTableIsInTheStatement()
	{
		// the four places that state what goes over the network (README, START_HERE, the manual, About) are one list: the table of START_HERE names every fixed host and the counts are the registry's
		string manual = Read("src/Terra.Core/Terra.Manual.Manual.en.md");
		Assert.Contains(NetworkStatement.ManualToken, manual);
		string full = NetworkStatement.Full(false);
		foreach (string h in NetworkStatement.AllHosts().Where(h => !Terra.AnyPlace.ProviderHosts.All().Contains(h)))
		{
			Assert.Contains(h, full);
		}
		Assert.DoesNotContain("40 providers are registered on 21 hosts", global::PackageDocs.Readme("1.2.0", "1.2.0", false));
	}
}
