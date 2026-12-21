using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>Fix round O: the documents say what is true, name every provider and every verification step, and stay inside the allocated numbers.</summary>
public sealed class FixODocsTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	[Fact]
	public void TheProviderDocumentNamesEveryProviderOnceAndSaysWhatWasNeverContacted()
	{
		string doc = Read("docs/PROVIDER_AUTOMATION.md");
		using JsonDocument j = JsonDocument.Parse(Read("src/Terra.AnyPlace/Data/providers.json"));
		var providers = j.RootElement.GetProperty("providers").EnumerateArray().ToList();
		foreach (JsonElement p in providers)
		{
			string id = p.GetProperty("id").GetString();
			Assert.Equal(1, Regex.Matches(doc, "\\| `" + Regex.Escape(id) + "` \\|").Count);
		}
		int portal = providers.Count(p => p.GetProperty("access").GetString() == "Portal");
		Assert.Contains("**" + providers.Count + " providers: " + (providers.Count - portal) + " automatic, " + portal + " link-only.**", doc);
		Assert.Contains("never contacted", doc);
		Assert.Contains("none of those addresses could be tested", doc);
		Assert.Contains("service.pdok.nl", doc);
		// the automatic rows that say they were checked carry a date
		foreach (Match m in Regex.Matches(doc, "answered when checked: ([^|]*)"))
		{
			Assert.Matches("20[0-9]{2}-[0-9]{2}-[0-9]{2}", m.Groups[1].Value);
		}
	}

	[Fact]
	public void TheVerificationStepsOfThisRoundAreCo67ToCo72AndTheirTextsAreInTheDocument()
	{
		string ver = Read("docs/RHINO_VERIFICATION.md");
		for (int n = 67; n <= 72; n++)
		{
			Assert.Matches("### CO-" + n + "\\. ", ver);
		}
		foreach (string must in new[] { "TerrainRenderLive", "TerrainRealistic", "Fetch site data automatically", "terra grids", "TerrainHeights", "cdn.proj.org" })
		{
			Assert.Contains(must, ver);
		}
	}

	[Fact]
	public void TheNewMessageCodesStayInsideTheAllocatedRangeAndAreListed()
	{
		string codes = Read("docs/MESSAGE_CODES.md");
		foreach (string c in new[] { "I1190", "W1191", "W1192" })
		{
			int n = int.Parse(c.Substring(1));
			Assert.InRange(n, 1190, 1209);
			Assert.Matches("\\| " + c + " \\| " + (c[0] == 'W' ? "Warn" : "Info") + " \\|", codes);
		}
		Assert.Contains("1190-1209", codes);
	}

	[Fact]
	public void TheHeightDocumentSaysWhatEgm96CanDoAndWhatItCannotAndNamesTheCatalogueCountries()
	{
		string doc = Read("docs/HEIGHT_GRIDS.md");
		Assert.Contains("terra grids get", doc);
		Assert.Contains("163 grids of 31 countries", doc);
		Assert.Contains("approximation", doc);
		Assert.Contains("never offered", doc);
		foreach (string country in new[] { "Canada", "Japan", "South Africa", "the United States", "the United Kingdom", "Australia" })
		{
			Assert.Contains(country, doc);
		}
		Assert.Contains("Chile, Brazil, Kenya", doc);
		string render = Read("docs/RENDER.md");
		Assert.Contains("It is not a real-time engine like Enscape", render);
		Assert.Contains("Measured", render);
	}
}
