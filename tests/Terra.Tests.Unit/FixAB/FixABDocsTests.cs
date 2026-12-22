using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Xunit;

namespace Terra.Tests.FixAB;

/// <summary>Fix round AB: the documents say what the registry says (counts generated from it), the Rutland row is in the matrix, the command line lists a place's providers state first.</summary>
public sealed class FixABDocsTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	[Fact]
	public void TheAutomationDocumentCountsAutomaticAndLinkOnlyPerStateExactly()
	{
		string doc = Read("docs/PROVIDER_AUTOMATION.md");
		var regional = ProviderRegistry.All.Where(p => p.IsRegional).ToList();
		var regions = regional.Select(p => p.Region).Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
		Assert.Equal(56, regions.Count);
		foreach (string r in regions)
		{
			var own = regional.Where(p => p.Region == r).ToList();
			int auto = own.Count(p => p.AccessKind != AccessKind.Portal);
			string row = doc.Split('\n').Single(l => l.StartsWith("| " + r + " | ", StringComparison.Ordinal));
			Assert.StartsWith("| " + r + " | " + own.Count + " | " + auto + " | " + (own.Count - auto) + " |", row);
		}
		int a = regional.Count(p => p.AccessKind != AccessKind.Portal);
		Assert.Contains("**56 regions, " + regional.Count + " records, " + a + " automatic, " + (regional.Count - a) + " link-only.**", doc);
		int topicOnly = ProviderRegistry.All.Count(p => p.Kinds.Length == 0);
		Assert.Contains("**" + topicOnly + " records, all web pages**", doc);
		Assert.All(ProviderRegistry.All.Where(p => p.Kinds.Length == 0), p => Assert.Equal(AccessKind.Portal, p.AccessKind));
		// the MassGIS image index is the one state record read for real, and it is automatic
		Assert.Contains("`us-ma-massgis-ortho` | US | Imagery | index: ArcGIS feature layer used as a tile index", doc);
	}

	[Fact]
	public void TheAutomationDocumentListsEveryAddressOfTheUnitedStatesRecordsWithWhatAnswered()
	{
		string doc = Read("docs/PROVIDER_AUTOMATION.md");
		foreach (Provider p in ProviderRegistry.All.Where(p => p.Id.StartsWith("us-", StringComparison.Ordinal)))
		{
			Assert.Contains("| " + p.Homepage + " |", doc);
		}
		// no record claims a page it did not reach: those pages are in the document with the refusal (000) and the record has an empty `checked`
		foreach (Match m in Regex.Matches(doc, @"^\| 000 \| (https://[^ ]+) \|$", RegexOptions.Multiline))
		{
			foreach (Provider p in ProviderRegistry.All.Where(x => x.Homepage == m.Groups[1].Value && x.Id.StartsWith("us-", StringComparison.Ordinal) && x.Region != "" && x.AccessKind == AccessKind.Portal))
			{
				Assert.True(p.Checked.Length == 0 || p.Id == "us-ma-lidar", p.Id + " says it was checked but its page was refused");
			}
		}
	}

	[Fact]
	public void TheMatrixHasTheRutlandRowWithMassGisFirstAndTheStateTable()
	{
		var rows = PlaceMatrix.Rows();
		var rutland = rows.Single(r => r.Label.StartsWith("Rutland", StringComparison.Ordinal));
		Assert.StartsWith("us-ma-lidar", rutland.Lidar);
		Assert.StartsWith("us-ma-", rutland.Elevation);
		Assert.StartsWith("us-ma-massgis-ortho", rutland.Imagery);
		Assert.StartsWith("us-ak-", rows.Single(r => r.Label.StartsWith("Juneau", StringComparison.Ordinal)).Lidar);
		Assert.StartsWith("us-pr-gis", rows.Single(r => r.Label.StartsWith("San Juan", StringComparison.Ordinal)).Lidar);
		string md = PlaceMatrix.ToMarkdown();
		Assert.Contains("## Providers by state, district and territory", md);
		Assert.Contains("| Massachusetts (US-MA) | us-ma-gis, us-ma-lidar, us-ma-massgis-hub, us-ma-massgis-ortho |", md);
		Assert.DoesNotContain(md.Split('\n').Where(l => l.StartsWith("| United States (US) |", StringComparison.Ordinal)), l => l.Contains("us-ma-"));
	}

	[Fact]
	public void TheCommandLineListsAPlacesProvidersWithTheStateFirst()
	{
		string dir = Terra.Tests.FixG.CliHarness.NewFolder("ab");
		try
		{
			var r = Terra.Tests.FixG.CliHarness.Run(dir, "providers", "--near", "42.3704 -71.9467");
			Assert.True(r.Code == 0, r.Err);
			Assert.Contains("Region: Massachusetts (US-MA)", r.Out);
			int ma = r.Out.IndexOf("MassGIS Data: LiDAR Terrain Data", StringComparison.Ordinal);
			int ept = r.Out.IndexOf("USGS 3DEP LiDAR point clouds", StringComparison.Ordinal);
			Assert.True(ma > 0 && ept > ma, "the state's page comes before the federal one");
			Assert.Contains(", automatic]", r.Out);
			Assert.Contains("[Massachusetts, web page]", r.Out);
			Assert.Contains("FEMA National Flood Hazard Layer", r.Out);
			var fr = Terra.Tests.FixG.CliHarness.Run(dir, "providers", "--near", "42.3704 -71.9467", "--lang", "fr");
			Assert.True(fr.Code == 0, fr.Err);
			Assert.Contains("Région : Massachusetts (US-MA)", fr.Out);
			var help = Terra.Tests.FixG.CliHarness.Run(dir, "help", "providers");
			Assert.Contains("--near", help.Out);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Fact]
	public void TheRoundDocumentNamesEveryRowAndEveryRowNamesTestsThatExist()
	{
		string doc = Read("docs/FIXAB.md");
		using JsonDocument j = JsonDocument.Parse(Read("docs/traceability_expansion.json"));
		var rows = j.RootElement.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("id").GetString().StartsWith("FFIXAB-", StringComparison.Ordinal)).ToList();
		Assert.True(rows.Count >= 8, "rows: " + rows.Count);
		foreach (JsonElement r in rows)
		{
			Assert.Contains(r.GetProperty("id").GetString(), doc);
			foreach (JsonElement t in r.GetProperty("tests").EnumerateArray())
			{
				string full = t.GetString();
				int dot = full.LastIndexOf('.');
				Type type = typeof(FixABDocsTests).Assembly.GetType(full.Substring(0, dot));
				Assert.True(type != null && type.GetMethod(full.Substring(dot + 1)) != null, "no such test: " + full);
			}
		}
	}
}
