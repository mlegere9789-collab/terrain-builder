using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Env;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixA;

/// <summary>AUD-3 M5, M6, M8, m1, m2, m8, m9, m10 and AUD-4 F3, F5, F11, F15, AUD-1 F-09, AUD-2 M-7: credits, notices, generated network statements, honest texts.</summary>
[Collection("NetworkGate")]
public class FixCreditNoticesAndTextTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixa-c-" + Guid.NewGuid().ToString("N"));

	public FixCreditNoticesAndTextTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private static string Repo(params string[] parts)
	{
		return Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile(parts);
	}

	// ---------------------------------------------------------------- M6 credit

	[Fact]
	public void TheCreditIsMergedFromEveryProviderAndNeverStoredInTheSetting()
	{
		string a = Path.Combine(_dir, "a.tif");
		string b = Path.Combine(_dir, "b.tif");
		new ProvenanceFile { Credit = "Credit of the DEM provider", RecordChecked = "2026-12-20 answered" }.Write(a);
		new ProvenanceFile { Credit = "Credit of the buildings provider (ODbL)", RecordChecked = "" }.Write(b);
		List<string> credits = ProvenanceFile.CreditsFor(new[] { a, b });
		Assert.Equal("Credit of the DEM provider", credits[0]);
		Assert.Equal("Credit of the buildings provider (ODbL) " + Credit.NotVerifiedText, credits[1]);
		VerifyOptions v = new VerifyOptions { Attribution = "My own line" };
		v.DerivedCredits().AddRange(credits);
		Assert.Equal("My own line; Credit of the DEM provider; Credit of the buildings provider (ODbL) (credit not verified)", v.EffectiveAttribution());
		Assert.Equal("My own line", v.Attribution); // the setting is untouched
		Assert.DoesNotContain("DerivedCredits", JsonSerializer.Serialize(v));
		// a derived credit already written by the user is not repeated
		VerifyOptions w = new VerifyOptions { Attribution = "Credit of the DEM provider" };
		w.DerivedCredits().Add("Credit of the DEM provider");
		Assert.Equal("Credit of the DEM provider", w.EffectiveAttribution());
	}

	[Fact]
	public void AJobReusedForANewPlaceDoesNotKeepTheOldPlacesCredit()
	{
		string t1 = Terra.Tests.AnyPlace.NoCountryDefaultsTests.WriteTile(_dir, "one.tif", "EPSG:2056", 2600000, 1199000);
		string t2 = Terra.Tests.AnyPlace.NoCountryDefaultsTests.WriteTile(_dir, "two.tif", "EPSG:28992", 155000, 463000);
		new ProvenanceFile { Provider = "ch", Credit = "Credit CH", RecordChecked = "2026-12-20 ok" }.Write(t1);
		new ProvenanceFile { Provider = "nl", Credit = "Credit NL", RecordChecked = "" }.Write(t2);
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, t1);
		TerraApi.SetRectangle(job, 2600010, 1199010, 2600050, 1199050);
		job.Verify.OpenReport = false;
		job.Solid.Enabled = false;
		job.AcknowledgeAllWarnings = true;
		using (PipelineRunner.Run(job))
		{
		}
		Assert.Equal("Credit CH", job.Verify.EffectiveAttribution());
		Assert.Equal("", job.Verify.Attribution);
		// the same job object, moved to another place and another data set
		job.Sources.Clear();
		TerraApi.AddSource(job, t2);
		TerraApi.SetRectangle(job, 155010, 463010, 155050, 463050);
		using (PipelineRunner.Run(job))
		{
		}
		Assert.Equal("Credit NL " + Credit.NotVerifiedText, job.Verify.EffectiveAttribution());
		// both data sets in one job: both credits, each once
		TerraApi.AddSource(job, t1);
		Assert.Equal(2, ProvenanceFile.CreditsFor(job.Sources.Select(s => s.Path)).Count);
	}

	[Fact]
	public void TheSidecarCarriesWhetherTheProviderRecordWasChecked()
	{
		Provider unchecked1 = ProviderRegistry.All.First(p => string.IsNullOrWhiteSpace(p.Checked));
		Provider checked1 = ProviderRegistry.All.First(p => !string.IsNullOrWhiteSpace(p.Checked));
		Assert.NotEmpty(unchecked1.Id);
		Assert.NotEmpty(checked1.Checked);
		ProvenanceFile pf = new ProvenanceFile { RecordChecked = checked1.Checked };
		Assert.True(pf.CreditVerified);
		Assert.False(new ProvenanceFile().CreditVerified);
	}

	// ---------------------------------------------------------------- m1 provider records

	[Fact]
	public void ProviderRecordsHaveNoPlaceholdersAndNoUnverifiedLicenceWritten_AsIfVerified()
	{
		foreach (Provider p in ProviderRegistry.All)
		{
			Assert.DoesNotContain("(year)", p.Credit);
			Assert.False(p.LicenceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase), p.Id + " licenceUrl");
			Assert.False(p.Homepage.StartsWith("http://", StringComparison.OrdinalIgnoreCase), p.Id + " homepage");
			// a licence page that is only the provider's own home page cannot be a verified licence
			if (p.LicenceUrl.TrimEnd('/') == p.Homepage.TrimEnd('/') && p.Licence.Length > 0)
			{
				Assert.StartsWith("Not verified", p.Licence);
			}
		}
		Assert.DoesNotContain("(year)", ProviderRegistry.ById("xx-sentinel2-aws").Credit);
	}

	[Fact]
	public void AProviderWhoseProductsAreChargedForIsOfferedAfterFreeOnes()
	{
		IReadOnlyList<Provider> cape = ProviderRegistry.For(-33.9249, 18.4241, ProviderKind.Dem);
		Assert.NotEmpty(cape);
		int charged = cape.ToList().FindIndex(p => ProviderRegistry.IsCharged(p) && !p.IsWorldWide);
		int free = cape.ToList().FindIndex(p => !ProviderRegistry.IsCharged(p) && !p.IsWorldWide && p.AccessKind != AccessKind.Portal);
		if (charged >= 0 && free >= 0)
		{
			Assert.True(free < charged);
		}
		Assert.True(ProviderRegistry.IsCharged(ProviderRegistry.ById("za-ngi")));
	}

	// ---------------------------------------------------------------- M8 notices

	private static string Notices()
	{
		return File.ReadAllText(Repo("docs", "THIRD-PARTY-NOTICES.md"));
	}

	[Fact]
	public void EveryEmbeddedResourceOfEveryProjectIsNamedInTheOneNoticesFile()
	{
		string n = Notices();
		string src = Repo("src");
		int checkedCount = 0;
		foreach (string proj in Directory.GetFiles(src, "*.csproj", SearchOption.AllDirectories))
		{
			foreach (Match m in Regex.Matches(File.ReadAllText(proj), "<EmbeddedResource Include=\"([^\"]+)\""))
			{
				string name = Path.GetFileName(m.Groups[1].Value.Replace('\\', '/'));
				if (Regex.IsMatch(name, "\\.Manual\\.(en|fr)\\.md$|SettingsCatalog\\.json$|^Terra\\.Strings\\.Strings\\.|RELEASE_NOTES(\\.fr)?\\.md$|^Terra\\.Manual\\.Manual\\."))
				{
					continue; // the plug-in's own text
				}
				string key = name.StartsWith("Terra.Probe.", StringComparison.Ordinal) ? name.Substring("Terra.Probe.".Length) : name;
				Assert.True(n.Contains(name) || n.Contains(key), name + " (" + Path.GetFileName(proj) + ") is not named in docs/THIRD-PARTY-NOTICES.md");
				checkedCount++;
			}
		}
		Assert.True(checkedCount >= 14, "resources seen " + checkedCount);
	}

	[Fact]
	public void TheNoticesCarryTheLicenceTextsOfWhatIsRedistributedInBinaryForm()
	{
		string n = Notices();
		Assert.Contains("Hosek", n);
		Assert.Contains("Redistributions in binary form must reproduce the above copyright notice", n);
		Assert.Contains("Apache License", n);
		Assert.Contains("Version 2.0, January 2004", n);
		Assert.Contains("LASzip", n);
		Assert.Contains("Esri", n);
		Assert.Contains("Independent JPEG Group", n);
		Assert.Contains("EPSG", n);
		Assert.Contains("RAF20", n);
		Assert.Contains("Natural Earth", n);
		Assert.Contains("Open Location Code", n);
		Assert.Contains("tzdata", n);
		Assert.Contains("Reda", n);
		Assert.DoesNotContain("E-1027", n);   // the real example left the product (fix round Y)
		Assert.Contains("GeoNames", n);
		Assert.Contains("Creative Commons Attribution 4.0", n);
		Assert.Contains("Terra.Panel.ico", n);
		Assert.Contains("copc_small.copc.laz", n);
		Assert.Matches("31e225cc754366605f69a0f0f3eea43de4299aea92f02706ee6d3b57d30c3d90", n);
		Assert.Contains("Nominatim", n);
		Assert.Contains("Open-Meteo", n);
	}

	[Fact]
	public void ThePackageShipsTheOneCompleteNoticesFileNotTheRecoveredSubset()
	{
		string script = File.ReadAllText(Repo("scripts", "package.sh"));
		Assert.Contains("--notices docs/THIRD-PARTY-NOTICES.md", script);
		Assert.DoesNotContain("--notices \"$R\"/THIRD-PARTY-NOTICES.md", script);
		Assert.DoesNotMatch("cp \"\\$R\"/README.md \"\\$R\"/THIRD-PARTY-NOTICES.md", script);
		Assert.Contains("cp docs/THIRD-PARTY-NOTICES.md \"$OUT\"/", script);
	}

	// ---------------------------------------------------------------- M5/F3/m10 generated network statements

	[Fact]
	public void TheStatementNamesEveryHostTheCodeCanContactInBothLanguages()
	{
		foreach (bool french in new[] { false, true })
		{
			string full = NetworkStatement.Full(french);
			foreach (string host in NetworkStatement.AllHosts())
			{
				Assert.Contains(host, full);
			}
			Assert.Contains(NetworkGate.IgnHost, full);
			Assert.Contains("nominatim.openstreetmap.org", full);
			Assert.Contains("api.open-meteo.com", full);
			Assert.Contains("api.anthropic.com", full);
			Assert.DoesNotContain("{0}", full);
			Assert.DoesNotContain("{1}", full);
		}
		Assert.Contains("Online data", NetworkStatement.Full(false));
		Assert.Contains("Données en ligne", NetworkStatement.Full(true));
		string shortEn = NetworkStatement.Short(false);
		string shortFr = NetworkStatement.Short(true);
		Assert.Contains("data.geopf.fr", shortEn);
		Assert.Contains("api.open-meteo.com", shortEn);
		Assert.Contains("api.anthropic.com", shortFr);
		Assert.NotEqual(shortEn, shortFr);
	}

	[Fact]
	public void EveryProviderHostOfTheRegistryIsInTheStatementAndTheCountMatches()
	{
		IReadOnlyList<string> hosts = ProviderHosts.All();
		Assert.True(hosts.Count > 15, "hosts " + hosts.Count);
		string full = NetworkStatement.Full(false);
		Assert.Contains(hosts.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " hosts", full);
		Assert.All(ProviderRegistry.All.Where(p => p.AccessKind != AccessKind.Portal), p => Assert.NotEmpty(ProviderHosts.Of(p)));
	}

	[Theory]
	[InlineData("en")]
	[InlineData("fr")]
	public void TheManualListsTheGeneratedStatementAndTheOldFalseListIsGone(string lang)
	{
		string md = Manual.Markdown(lang);
		Assert.DoesNotContain(Manual.StatementToken, md);
		Assert.DoesNotContain("The complete list of online accesses is: the IGN tile index", md);
		Assert.DoesNotContain("La liste complète des accès en ligne est : l'index", md);
		Assert.DoesNotContain("This is the only step that uses the internet", md);
		foreach (string host in new[] { "data.geopf.fr", "nominatim.openstreetmap.org", "api.open-meteo.com", "rest.isric.org", "earthquake.usgs.gov", "api.anthropic.com" })
		{
			Assert.Contains(host, md);
		}
		string raw = File.ReadAllText(Repo("src", "Terra.Core", "Terra.Manual.Manual." + lang + ".md"));
		Assert.Contains(Manual.StatementToken, raw);
	}

	[Fact]
	public void TheTipsAndConsentTextsSayWhatIsSentAndWhere()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en");
		IReadOnlyDictionary<string, string> fr = Localization.Table("fr");
		Assert.Contains("bounding box", en["place.onlinedata.tip"]);
		Assert.Contains("rectangle", fr["place.onlinedata.tip"]);
		Assert.DoesNotContain("never leave your computer", en["place.onlinedata.tip"].Replace("never your file or model", ""));
		Assert.Contains("{0}", en["place.online.tip"]);
		Assert.Contains("only the name you type", en["place.online.tip"].ToLowerInvariant().Replace("only the name you type is sent", "only the name you type"));
		Assert.Contains("{4}", en["cmd.prov.confirm"]);
		Assert.Contains("{4}", fr["cmd.prov.confirm"]);
	}

	// ---------------------------------------------------------------- F5, F15 texts

	[Fact]
	public void NoMessageOrTipQuotesARawSettingPathOrASourceTag()
	{
		Regex path = new Regex("\\b(?:Sun|Env|Texture|Materials|Place|Intent|Verify|Render|City|Figures|Flora|Plants|Surface|Solid|Style|Input|Origin|DataOps|Extras|Tin|Limits)\\.[A-Z][A-Za-z]+");
		foreach (string lang in new[] { "en", "fr" })
		{
			foreach (KeyValuePair<string, string> kv in Localization.Table(lang))
			{
				bool userText = kv.Key.StartsWith("msg.", StringComparison.Ordinal) || kv.Key.StartsWith("place.", StringComparison.Ordinal) || kv.Key.StartsWith("tip.", StringComparison.Ordinal);
				if (!userText || kv.Key.EndsWith(".en", StringComparison.Ordinal) && lang == "fr")
				{
					continue;
				}
				Assert.False(path.IsMatch(kv.Value), lang + " " + kv.Key + ": " + kv.Value);
				Assert.False(Regex.IsMatch(kv.Value, "\\[S\\d+\\]"), lang + " " + kv.Key + " has a source tag");
				Assert.False(kv.Value.Contains("plan section") || kv.Value.Contains("the plan's"), lang + " " + kv.Key);
				Assert.DoesNotContain("NurbsSurface.", kv.Value);
			}
		}
	}

	[Fact]
	public void TheNoCoordinateSystemMessageNamesAControlThatExists()
	{
		Msg m = Messages.E201("x");
		Assert.DoesNotContain("Sources", m.Fix);
		Assert.DoesNotContain("sidecar", m.Fix);
		string label = SettingsCatalog.Find("Place.Crs").LabelEn;
		Assert.Contains(label, m.Fix);
		Assert.Contains(Localization.Table("en")["place.title"], m.Fix);
	}

	[Fact]
	public void TheErrorExamplesAreNotAboutOneCountry()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			string fix = Localization.Table(lang)["msg.E343.fix"];
			Assert.DoesNotContain("1059291", fix);
			Assert.DoesNotContain("43.759875", fix);
		}
		Assert.DoesNotContain("IGN", Localization.Table("en")["msg.E175.fix"]);
		Assert.DoesNotContain("IGN", Localization.Table("fr")["msg.E175.fix"]);
	}

	// ---------------------------------------------------------------- F-09 / M-7 / m8

	[Fact]
	public void APointCloudWithoutACoordinateSystemIsNotLabelledAsFrance()
	{
		string src = File.ReadAllText(Repo("src", "Terra.Pipeline", "Terra.Pipeline", "PointCloudStage.cs"));
		Assert.DoesNotContain("\"EPSG:2154\"", src);
		Assert.DoesNotContain("\"EPSG:5720\"", src);
		string rhino = File.ReadAllText(Repo("src", "Terra.Rhino", "Terra.RhinoBuild", "RhinoBuilders.cs"));
		Assert.DoesNotContain("sourceCrs = \"EPSG:2154\"", rhino);
		Assert.Equal("", new Terra.Surface.UnderBuildingResult().Crs);
		Assert.Equal("", UnderBuildingStage.CrsName(""));
		string ann = File.ReadAllText(Repo("src", "Terra.Rhino", "Terra.RhinoBuild", "RhinoAnnotations.cs"));
		Assert.DoesNotContain("\"Lambert-93 (EPSG:2154)\"", ann);
	}

	[Fact]
	public void NoCommandOrComponentTextSaysLambert93ForEveryModel()
	{
		foreach (string rel in new[] { "Terra.Plugin/Terra.Plugin/TerrainOrigin.cs", "Terra.Plugin/Terra.Plugin/Pick.cs", "Terra.Gh/Terra.Gh/AoiComponent.cs", "Terra.Gh/Terra.Gh/SurfaceComponent.cs", "Terra.Gh/Terra.Gh/AoiFromCurveComponent.cs", "Terra.Style/Terra.Style/LayerTree.cs" })
		{
			string text = File.ReadAllText(Repo(("src/" + rel).Split('/')));
			Assert.DoesNotContain("Lambert-93 metres", text);
			Assert.DoesNotContain("(Lambert-93)", text);
			Assert.DoesNotContain("RawLambert93", text);
		}
		Assert.DoesNotContain("Lambert-93", MapText.Cursor(1, 2));
		Assert.EndsWith("(EPSG:32631)", MapText.Cursor(1, 2, "EPSG:32631"));
		Assert.DoesNotContain("country", File.ReadAllText(Repo("src", "Terra.Plugin", "Properties", "AssemblyInfo.cs")).ToLowerInvariant().Replace("// no country is declared", ""));
	}

	[Fact]
	public void TheTutorialOfferSaysBothExamplesAreInventedAndTheModuleWorksEverywhere()
	{
		Assert.DoesNotContain("France", Localization.Table("en")["tutorial.offer"]);
		Assert.DoesNotContain("France", Localization.Table("fr")["tutorial.offer"]);
		Assert.Contains("both are invented", Localization.Table("en")["tutorial.offer"]);
		Assert.Contains("any place on Earth", Localization.Table("en")["tutorial.offer"]);
	}

	// ---------------------------------------------------------------- m9 server

	[Fact]
	public void TheServerRootCoversEveryPathInsideTheJobAndFollowsLinks()
	{
		string root = Path.Combine(_dir, "root");
		string outside = Path.Combine(_dir, "outside");
		Directory.CreateDirectory(root);
		Directory.CreateDirectory(outside);
		Assert.True(ServerPaths.IsInside(root, Path.Combine(root, "a", "b.tif")));
		Assert.True(ServerPaths.IsInside(root, root));
		Assert.False(ServerPaths.IsInside(root, outside));
		Assert.False(ServerPaths.IsInside(root, Path.Combine(root, "..", "outside", "x")));
		// a folder whose name merely starts with two dots is inside
		Assert.True(ServerPaths.IsInside(root, Path.Combine(root, "..data", "x.tif")));
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = Path.Combine(root, "ok.tif") });
		Assert.Null(ServerPaths.FirstOutside(root, job));
		job.Sources.Add(new JobSource { Path = Path.Combine(outside, "secret.tif") });
		Assert.Equal(Path.Combine(outside, "secret.tif"), ServerPaths.FirstOutside(root, job));
		Job job2 = new Job();
		job2.Extras.CutFill.DesignFile = Path.Combine(outside, "design.json");
		Assert.NotNull(ServerPaths.FirstOutside(root, job2));
		Job job3 = new Job();
		job3.Texture.ImageryCacheDir = outside;
		Assert.NotNull(ServerPaths.FirstOutside(root, job3));
		if (!OperatingSystem.IsWindows())
		{
			string link = Path.Combine(root, "link");
			Directory.CreateSymbolicLink(link, outside);
			Assert.False(ServerPaths.IsInside(root, Path.Combine(link, "x.tif")));
		}
	}
}
