using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Env;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixV;

/// <summary>QC12-01: the statement of everything that can use the internet is generated from ALL the hosts the code can contact, and a new host in the source that the statement does not name fails here.</summary>
public sealed class FixVNetworkStatementTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	/// <summary>
	/// Hosts that appear in the source as addresses and are NOT contacted by the plug-in: licence and terms pages shown to the reader, XML and schema namespaces, the address that a test or a manifest uses as "no address".
	/// Reviewed one by one (fix round V); a host that is contacted must not be added here: it goes into <c>NetworkStatement.FixedHosts()</c> or the provider registry.
	/// </summary>
	private static readonly string[] NotContacted =
	{
		"creativecommons.org",          // licence page named in a provider record
		"open-meteo.com",               // licence and terms pages named in a provider record
		"operations.osmfoundation.org", // terms page named in a provider record
		"www.isric.org",                // terms page
		"www.openstreetmap.org",        // licence page
		"www.usgs.gov",                 // licence page
		"example.invalid",              // the reserved name that stands for "no address" (a manifest, a command-line example)
		"schemas.microsoft.com",        // XML namespace of 3MF
		"schemas.openxmlformats.org",   // XML namespace of 3MF
		"www.georss.org",               // XML namespace of an index feed
		"www.opengis.net",              // the identifier of a coordinate system written into CityJSON, never fetched
		"www.w3.org"                    // XML namespaces
	};

	private static IEnumerable<string> SourceFiles()
	{
		string src = Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src");
		foreach (string f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
		{
			string p = f.Replace('\\', '/');
			if (p.Contains("/obj/") || p.Contains("/bin/"))
			{
				continue;
			}
			yield return f;
		}
	}

	[Fact]
	public void TheHostOfTheNationalHeightGridsIsInTheListAndInEveryGeneratedText()
	{
		Assert.Equal("cdn.proj.org", GeoidStore.Host);
		Assert.Contains(GeoidStore.Host, NetworkStatement.AllHosts());
		Assert.Contains(GeoidStore.Host, NetworkStatement.FixedHosts());
		foreach (bool fr in new[] { false, true })
		{
			Assert.Contains(GeoidStore.Host, NetworkStatement.Full(fr));
			Assert.Contains(GeoidStore.Host, NetworkStatement.Short(fr));
		}
	}

	[Fact]
	public void EveryHostLiteralOfTheSourceIsInTheStatementOrInTheReviewedListOfAddressesThatAreNotContacted()
	{
		HashSet<string> known = new HashSet<string>(NetworkStatement.AllHosts(), StringComparer.OrdinalIgnoreCase);
		foreach (string h in NotContacted)
		{
			known.Add(h);
		}
		List<string> unknown = new List<string>();
		int seen = 0;
		foreach (string f in SourceFiles())
		{
			string t = File.ReadAllText(f);
			foreach (Match m in Regex.Matches(t, "\"https?://([A-Za-z0-9._-]+)", RegexOptions.CultureInvariant))
			{
				seen++;
				if (!known.Contains(m.Groups[1].Value))
				{
					unknown.Add(m.Groups[1].Value + "  (" + Path.GetFileName(f) + ")");
				}
			}
			foreach (Match m in Regex.Matches(t, "\\bHost\\w*\\s*=\\s*\"([A-Za-z0-9._-]+\\.[A-Za-z]{2,})\"", RegexOptions.CultureInvariant))
			{
				seen++;
				if (!known.Contains(m.Groups[1].Value))
				{
					unknown.Add(m.Groups[1].Value + "  (" + Path.GetFileName(f) + ")");
				}
			}
		}
		Assert.True(seen >= 25, "host literals seen: " + seen);
		Assert.True(unknown.Count == 0, "a host of the source is not in the network statement (NetworkStatement.FixedHosts or the provider registry) and not in the reviewed list of addresses that are not contacted: " + string.Join("; ", unknown.Distinct()));
	}

	[Fact]
	public void EveryHostOfTheReviewedListIsReallyInTheSourceSoThatTheListCannotGrowStale()
	{
		string all = string.Concat(SourceFiles().Select(File.ReadAllText));
		foreach (string h in NotContacted)
		{
			Assert.True(all.Contains(h), h + " is in the reviewed list but no longer in the source");
		}
		Assert.DoesNotContain(NotContacted, h => NetworkStatement.AllHosts().Contains(h));
	}

	[Fact]
	public void EveryHttpClientCallSiteGoesThroughTheListedHelpers()
	{
		// the places that create an HTTP client: each one is a known helper whose addresses come from the statement's hosts (provider record, gate, store); a new place must be added here after it is read
		string[] reviewed =
		{
			"Terra.Env/Terra.Env/EnvClient.cs", "Terra.Core/Terra.Core/SafeHttp.cs", "Terra.Geodesy/Terra.Geodesy/HttpClientGet.cs", "Terra.Geodesy/Terra.Geodesy/GeoidStore.cs",
			"Terra.Pipeline/Terra.Pipeline/ImageryStage.cs", "Terra.Intent/Llm.cs", "Terra.AnyPlace/TileDownloader.cs", "Terra.Plugin/Terra.Plugin/TerrainDownload.cs", "Terra.Cli/PointsCli.cs", "Terra.Cli/ImageryCli.cs",
			"Terra.AnyPlace/DownloadRouting.cs", "Terra.Plugin/Terra.Plugin/TerrainProviders.cs", "Terra.Plugin/Terra.Plugin/TerrainLocate.cs", "Terra.UI/Terra.UI/PlaceBox.cs", "Terra.Cli/GeoCli.cs", "Terra.Cli/AnyPlaceCli.cs", "Terra.Cli/PlaceDownload.cs",
			"Terra.Core/Terra.Core/NetworkGate.cs"
		};
		string src = Path.Combine(Terra.Tests.FixK.KTestKit.Root, "src").Replace('\\', '/') + "/";
		List<string> extra = new List<string>();
		foreach (string f in SourceFiles())
		{
			string rel = f.Replace('\\', '/').Substring(src.Length);
			string t = File.ReadAllText(f);
			if (Regex.IsMatch(t, "new\\s+(System\\.Net\\.Http\\.)?HttpClient(Handler)?\\s*\\(|new\\s+HttpClientGet\\s*\\(|SafeHttp\\.NewClient\\s*\\(|SafeHttp\\.NewHandler\\s*\\(") && !reviewed.Contains(rel))
			{
				extra.Add(rel);
			}
		}
		Assert.True(extra.Count == 0, "a new place that creates an HTTP client: read it, make sure its host is in the statement, then add it to this list: " + string.Join(", ", extra));
	}

	[Fact]
	public void TheGeneratedReadmeNamesEveryHostInBothLanguages()
	{
		foreach (bool fr in new[] { false, true })
		{
			string readme = global::PackageDocs.Readme("1.2.0", "1.2.0", fr);
			foreach (string h in NetworkStatement.FixedHosts())
			{
				Assert.True(readme.Contains(h), "the README (" + (fr ? "fr" : "en") + ") does not name " + h);
			}
			foreach (string h in ProviderHosts.All())
			{
				Assert.True(readme.Contains(h), "the README (" + (fr ? "fr" : "en") + ") does not name the provider host " + h);
			}
		}
	}

	[Fact]
	public void StartHereNamesEveryFixedHostInBothLanguages()
	{
		foreach (string file in new[] { "docs/START_HERE.md", "docs/START_HERE.fr.md" })
		{
			string t = Read(file);
			foreach (string h in NetworkStatement.FixedHosts())
			{
				Assert.True(t.Contains(h), file + " does not name " + h);
			}
		}
	}

	[Fact]
	public void TheCountsOfTheStatementAreTheCountsOfTheRegistryAndSayWhatTheyCount()
	{
		int withHost = ProviderRegistry.All.Count(p => ProviderHosts.Of(p).Count > 0);
		Assert.True(ProviderRegistry.All.Count > withHost, "the registry has providers that are only listed");
		string en = NetworkStatement.Full(false);
		string fr = NetworkStatement.Full(true);
		Assert.Contains(ProviderRegistry.All.Count + " data providers are listed; " + withHost + " of them", en);
		Assert.Contains(ProviderRegistry.All.Count + " fournisseurs de données sont listés ; " + withHost + " d'entre eux", fr);
		Assert.Contains(GeoidCatalog.All.Count + " grids", en);
		Assert.Contains(GeoidCatalog.All.Count + " grilles", fr);
		// no shipped document states the old sentence that counted only the machine-readable ones as "registered"
		Assert.DoesNotContain("providers are registered on", en);
	}
}
