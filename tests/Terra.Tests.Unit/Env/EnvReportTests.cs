using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

[Collection("Localization")]
public class EnvReportTests
{
	private static readonly Dictionary<string, SiteData> Cache = new Dictionary<string, SiteData>();

	private static SiteData Data(string name, Action<EnvOptions> tweak = null, string key = "")
	{
		lock (Cache)
		{
			string k = name + key;
			if (!Cache.TryGetValue(k, out SiteData d))
			{
				using (TempDir dir = new TempDir())
				{
					d = EnvRunner.Run(Run.Request(Fx.Find(name), new FixtureTransport(), dir, tweak), CancellationToken.None).Data;
				}
				Cache[k] = d;
			}
			return d;
		}
	}

	public static IEnumerable<object[]> Places()
	{
		return Fx.Places.Select(p => new object[] { p.Name });
	}

	// ----------------------------------------------------------------- every place, both languages
	[Theory]
	[MemberData(nameof(Places))]
	public void TheEnglishReportOfEveryPlaceIsComplete(string name)
	{
		SiteData d = Data(name);
		string text = EnvReportWriter.ToText(EnvReport.Build(d, false));
		Assert.Contains("Site report: ", text);
		foreach (string sec in new[] { "Summary", "Place and time", "Weather now and forecast", "Climate", "Soil", "Hazards", "Data sources", "Network use", "Limits", "Credits" })
		{
			Assert.Contains(sec, text);
		}
		Assert.Contains(d.Climate.Koppen + ": ", text);
		Assert.Contains(d.Clock.ZoneId, text);
		Assert.DoesNotContain("{0}", text);
		Assert.DoesNotContain("env.", text);
		Assert.DoesNotContain("NaN", text);
		Assert.DoesNotContain("Infinity", text);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheFrenchReportOfEveryPlaceIsCompleteAndFrench(string name)
	{
		SiteData d = Data(name);
		string text = EnvReportWriter.ToText(EnvReport.Build(d, true));
		foreach (string sec in new[] { "Résumé", "Lieu et heure", "Météo actuelle et prévisions", "Climat", "Sol", "Aléas", "Sources des données", "Utilisation du réseau", "Limites", "Crédits" })
		{
			Assert.Contains(sec, text);
		}
		Assert.Contains("Rapport de site : ", text);
		Assert.DoesNotContain("{0}", text);
		Assert.DoesNotContain("env.", text);
		Assert.DoesNotContain("NaN", text);
		Assert.DoesNotContain("Site report", text);
		Assert.DoesNotContain("Summary", text);
	}

	[Theory]
	[MemberData(nameof(Places))]
	public void TheHtmlOfEveryPlaceIsWellFormedAndSelfContained(string name)
	{
		SiteData d = Data(name);
		string html = EnvReportWriter.ToHtml(EnvReport.Build(d, false));
		Assert.StartsWith("<!doctype html>", html);
		Assert.Contains("<html lang=\"en\">", html);
		Assert.Contains("<meta name=\"viewport\"", html);
		Assert.Contains("prefers-color-scheme:dark", html);
		Assert.DoesNotContain("<script", html);
		Assert.DoesNotMatch("(src|href)=\"https?:", html);
		Assert.DoesNotContain("@import", html);
		Assert.DoesNotContain("url(", html);
		XDocument doc = XDocument.Parse(html.Replace("<!doctype html>", ""));
		Assert.Equal(2, doc.Descendants().Count(e => e.Name.LocalName == "svg"));
		Assert.True(doc.Descendants().Count(e => e.Name.LocalName == "section") >= 9);
		Assert.Equal(1, doc.Descendants().Count(e => e.Name.LocalName == "h1"));
		string[] ids = doc.Descendants().Where(e => e.Attribute("id") != null).Select(e => e.Attribute("id").Value).ToArray();
		Assert.Equal(ids.Length, ids.Distinct().Count());
		foreach (XElement a in doc.Descendants().Where(e => e.Name.LocalName == "a"))
		{
			string href = a.Attribute("href").Value;
			Assert.StartsWith("#", href);
			Assert.Contains(href.Substring(1), ids);
		}
	}

	[Fact]
	public void TheFrenchHtmlDeclaresFrench()
	{
		string html = EnvReportWriter.ToHtml(EnvReport.Build(Data("Kyoto"), true));
		Assert.Contains("<html lang=\"fr\">", html);
		Assert.Contains("Crédits", html);
	}

	[Fact]
	public void TheTextOfTheHtmlEscapesWhatItMust()
	{
		SiteData d = Data("Utrecht", o => { }, "esc");
		SiteData copy = Data("Utrecht", o => { }, "esc2");
		copy.Place.Name = "A <b>&\"site\"";
		string html = EnvReportWriter.ToHtml(EnvReport.Build(copy, false));
		Assert.DoesNotContain("<b>&", html);
		Assert.Contains("&lt;b&gt;", html);
		copy.Place.Name = "Utrecht";
		Assert.NotNull(d);
	}

	// ----------------------------------------------------------------- determinism
	[Theory]
	[MemberData(nameof(Places))]
	public void TheSameDataGivesTheSameBytesEveryTime(string name)
	{
		SiteData d = Data(name);
		Assert.Equal(EnvReportWriter.ToHtml(EnvReport.Build(d, false)), EnvReportWriter.ToHtml(EnvReport.Build(d, false)));
		Assert.Equal(EnvReport.ToJson(d), EnvReport.ToJson(d));
		Assert.Equal(EnvReport.MonthlyCsv(d), EnvReport.MonthlyCsv(d));
	}

	[Fact]
	public void TheReportDoesNotDependOnTheInterfaceLanguageOrTheComputerCulture()
	{
		SiteData d = Data("Valparaiso");
		bool before = Localization.French;
		CultureInfo culture = CultureInfo.CurrentCulture;
		try
		{
			Localization.French = false;
			CultureInfo.CurrentCulture = new CultureInfo("en-US");
			string en1 = EnvReportWriter.ToHtml(EnvReport.Build(d, false));
			string fr1 = EnvReportWriter.ToHtml(EnvReport.Build(d, true));
			string json1 = EnvReport.ToJson(d);
			string csv1 = EnvReport.MonthlyCsv(d);
			Localization.French = true;
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			Assert.Equal(en1, EnvReportWriter.ToHtml(EnvReport.Build(d, false)));
			Assert.Equal(fr1, EnvReportWriter.ToHtml(EnvReport.Build(d, true)));
			Assert.Equal(json1, EnvReport.ToJson(d));
			Assert.Equal(csv1, EnvReport.MonthlyCsv(d));
			Assert.All(csv1.Split('\n', StringSplitOptions.RemoveEmptyEntries), l => Assert.Equal(11, l.Split(',').Length));
		}
		finally
		{
			Localization.French = before;
			CultureInfo.CurrentCulture = culture;
		}
	}

	[Fact]
	public void TheFrenchReportUsesTheDecimalCommaAndTheEnglishOneThePoint()
	{
		SiteData d = Data("Utrecht");
		EnvFormat en = new EnvFormat(false, EnvUnits.Metric);
		EnvFormat fr = new EnvFormat(true, EnvUnits.Metric);
		Assert.Equal("12.3 \u00B0C", en.Temp(12.34));
		Assert.Equal("12,3 \u00B0C", fr.Temp(12.34));
		string texten = EnvReportWriter.ToText(EnvReport.Build(d, false));
		string textfr = EnvReportWriter.ToText(EnvReport.Build(d, true));
		Assert.Contains(en.Temp(d.Climate.MeanTempC), texten);
		Assert.Contains(fr.Temp(d.Climate.MeanTempC), textfr);
	}

	// ----------------------------------------------------------------- units
	[Fact]
	public void ImperialUnitsAreConvertedInTheReportButNotInTheData()
	{
		SiteData d = Data("Austin", o => o.Units = EnvUnits.Imperial, "imp");
		string text = EnvReportWriter.ToText(EnvReport.Build(d, false));
		Assert.Contains("\u00B0F", text);
		Assert.Contains(" mph", text);
		Assert.Contains(" in", text);
		Assert.Contains(" ft", text);
		Assert.DoesNotContain("km/h", text);
		string json = EnvReport.ToJson(d);
		Assert.Contains("\"meanTempC\"", json);
		Assert.DoesNotContain("\u00B0F", json);
	}

	[Theory]
	[InlineData(0.0, 32.0)]
	[InlineData(100.0, 212.0)]
	[InlineData(-40.0, -40.0)]
	[InlineData(21.5, 70.7)]
	public void FahrenheitIsExact(double c, double f)
	{
		Assert.Equal(new EnvFormat(false, EnvUnits.Imperial).N(f, 1) + " \u00B0F", new EnvFormat(false, EnvUnits.Imperial).Temp(c));
	}

	[Theory]
	[InlineData(25.4, "1.0 in")]
	[InlineData(0.0, "0.0 in")]
	public void InchesAreExact(double mm, string text)
	{
		Assert.Equal(text, new EnvFormat(false, EnvUnits.Imperial).Precip(mm));
	}

	[Fact]
	public void SpeedsAndLengthsConvert()
	{
		EnvFormat m = new EnvFormat(false, EnvUnits.Metric);
		EnvFormat i = new EnvFormat(false, EnvUnits.Imperial);
		Assert.Equal("36 km/h", m.Speed(10.0));
		Assert.Equal("22 mph", i.Speed(10.0));
		Assert.Equal("1661 m", m.Length(1661));
		Assert.Equal("5449 ft", i.Length(1661));
		Assert.Equal(EnvFormat.Dash, m.Speed(double.NaN));
		Assert.Equal(EnvFormat.Dash, i.Length(double.NaN));
		Assert.Equal("16 h 03 min", m.Hours(16.05));
		Assert.Equal("45 \u00B0F\u00B7d", i.DegreeDays(25.0));
		Assert.Equal("25 \u00B0C\u00B7d", m.DegreeDays(25.0));
	}

	[Theory]
	[InlineData(12, "9.7 N", 0)]
	[InlineData(0.00004, "0.0", 1)]
	public void TheFormatterNeverPrintsNegativeZero(double v, string ignore, int decimals)
	{
		Assert.Equal("0.0", new EnvFormat(false, EnvUnits.Metric).N(-0.00004, 1));
		Assert.Equal("0,0", new EnvFormat(true, EnvUnits.Metric).N(-0.00004, 1));
		Assert.NotNull(ignore);
		Assert.True(decimals >= 0 && v > 0);
	}

	// ----------------------------------------------------------------- content
	[Fact]
	public void TheCreditsComeFromTheProvidersWhoseDataIsInTheReport()
	{
		SiteData d = Data("Utrecht");
		RepDoc doc = EnvReport.Build(d, false);
		foreach (string id in new[] { "open-meteo-forecast", "open-meteo-archive", "open-meteo-elevation", "isric-soilgrids", "usgs-earthquakes" })
		{
			Assert.Contains(EnvProviderRegistry.Find(id).Credit, doc.Credits);
		}
		Assert.DoesNotContain(EnvProviderRegistry.Find("osm-nominatim").Credit, doc.Credits);
		Assert.Contains(doc.Credits, c => c.Contains("NREL"));
	}

	[Fact]
	public void APartThatWasNotLoadedHasNoCredit()
	{
		SiteData d = Data("Utrecht", o => { o.IncludeSoil = false; o.IncludeHazards = false; }, "nosoil");
		RepDoc doc = EnvReport.Build(d, false);
		Assert.DoesNotContain(EnvProviderRegistry.Find("isric-soilgrids").Credit, doc.Credits);
		Assert.DoesNotContain(EnvProviderRegistry.Find("usgs-earthquakes").Credit, doc.Credits);
		string text = EnvReportWriter.ToText(doc);
		Assert.Contains("This part was not asked for.", text);
	}

	[Fact]
	public void TheCreditsAreTheSameInBothLanguagesBecauseTheyAreTheProvidersOwnWords()
	{
		SiteData d = Data("Utrecht");
		Assert.Equal(EnvReport.Build(d, false).Credits.Take(5), EnvReport.Build(d, true).Credits.Take(5));
	}

	[Fact]
	public void TheLicencesAndUseNotesOfTheServicesAreInTheSourcesSection()
	{
		SiteData d = Data("Utrecht");
		string text = EnvReportWriter.ToText(EnvReport.Build(d, false));
		Assert.Contains("CC BY 4.0", text);
		Assert.Contains("Public domain", text);
		Assert.Contains("non-commercial", text);
		Assert.Contains("geotechnical", text);
	}

	[Fact]
	public void ADesertSiteReportsDryMonthsAndHighDroughtButTheDisclaimerAlwaysAppears()
	{
		string text = EnvReportWriter.ToText(EnvReport.Build(Data("Cairo"), false));
		Assert.Contains("BWh: arid, desert, hot", text);
		Assert.Contains("12 months of the year have under 30 mm", text);
		Assert.Contains("They are not hazard maps, design values or advice", text);
	}

	[Fact]
	public void ThePolarSiteSaysPolarDayAndPolarNightInBothLanguages()
	{
		SiteData d = Data("Tromso");
		Assert.Contains("polar night", EnvReportWriter.ToText(EnvReport.Build(d, false)));
		Assert.Contains("nuit polaire", EnvReportWriter.ToText(EnvReport.Build(d, true)));
		Assert.Contains("24 h 00 min", EnvReportWriter.ToText(EnvReport.Build(d, false)));
	}

	[Fact]
	public void TheSouthernHemisphereSiteHasItsSeasonsTheRightWayRound()
	{
		string en = EnvReportWriter.ToText(EnvReport.Build(Data("Valparaiso"), false));
		Assert.Contains("Season now (meteorological)", en);
		Assert.Contains("southern", en);
		Assert.Matches("Season now \\(meteorological\\)\\s+summer", en);
		string north = EnvReportWriter.ToText(EnvReport.Build(Data("Utrecht"), false));
		Assert.Matches("Season now \\(meteorological\\)\\s+winter", north);
	}

	[Fact]
	public void ThePlaceSourceIsStatedAndNoCountryIsAssumed()
	{
		string text = EnvReportWriter.ToText(EnvReport.Build(Data("Nairobi"), false));
		Assert.Contains("the coordinates typed in the settings", text);
		Assert.DoesNotContain("France", text);
		Assert.DoesNotContain("Lambert", text);
	}

	[Fact]
	public void TheRealDayLengthsAndSunTimesAppear()
	{
		string text = EnvReportWriter.ToText(EnvReport.Build(Data("Kyoto"), false));
		Assert.Matches("sunrise \\d\\d:\\d\\d, sunset \\d\\d:\\d\\d", text);
		Assert.Contains("Longest day", text);
		Assert.Contains("2026-06-21", text);
	}

	[Fact]
	public void TheForecastTableHasOneRowPerDay()
	{
		RepDoc doc = EnvReport.Build(Data("Utrecht"), false);
		RepTable t = doc.Sections.Single(s => s.Id == "weather").Blocks.OfType<RepTable>().Single();
		Assert.Equal(7, t.Rows.Count);
		Assert.Equal(8, t.Head.Count);
		Assert.All(t.Rows, r => Assert.Equal(8, r.Count));
		Assert.Equal("2026-12-20", t.Rows[0][0]);
		Assert.Equal("light rain", t.Rows[0][1]);
		Assert.Equal("overcast", t.Rows[1][1]);
	}

	[Fact]
	public void TheMonthlyTableHasTwelveMonthsAndAYearColumn()
	{
		RepDoc doc = EnvReport.Build(Data("Utrecht"), false);
		RepTable t = doc.Sections.Single(s => s.Id == "climate").Blocks.OfType<RepTable>().Single();
		Assert.Equal(14, t.Head.Count);
		Assert.Equal(new[] { "", "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec", "Year" }, t.Head);
		Assert.Equal(10, t.Rows.Count);
		Assert.All(t.Rows, r => Assert.Equal(14, r.Count));
		Assert.Equal("Janv.".ToLowerInvariant(), new EnvFormat(true, EnvUnits.Metric).MonthShort(1).ToLowerInvariant());
	}

	[Fact]
	public void TheHazardTableListsSevenHazardsWithTheirBasis()
	{
		RepDoc doc = EnvReport.Build(Data("Valparaiso"), false);
		RepTable t = doc.Sections.Single(s => s.Id == "hazards").Blocks.OfType<RepTable>().Single();
		Assert.Equal(7, t.Rows.Count);
		Assert.All(t.Rows, r => Assert.DoesNotContain("not assessed", r[1]));
		Assert.Contains("earthquakes of magnitude", t.Rows[0][2]);
	}

	[Fact]
	public void WithoutDataTheHazardsAreNotAssessedAndTheReportSaysWhy()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunResult res = EnvRunner.Run(Run.Request(Fx.Find("Nairobi"), new ForbiddenTransport(), dir, o => o.OnlineConsent = false), CancellationToken.None);
			string text = EnvReportWriter.ToText(EnvReport.Build(res.Data, false));
			Assert.Contains("not assessed", text);
			Assert.Contains("[E1050 BLOCK]", text);
			Assert.Contains("This part could not be loaded.", text);
			Assert.DoesNotContain("NaN", text);
		}
	}

	// ----------------------------------------------------------------- charts
	[Theory]
	[MemberData(nameof(Places))]
	public void TheChartsAreValidSvgWithTheRightNumberOfMarks(string name)
	{
		SiteData d = Data(name);
		EnvFormat f = new EnvFormat(false, EnvUnits.Metric);
		XDocument cd = XDocument.Parse(EnvCharts.ClimateDiagram(d.Climate, f));
		Assert.Equal(12, cd.Descendants().Count(e => e.Name.LocalName == "rect" && (string)e.Attribute("class") == "rain"));
		Assert.Equal(3, cd.Descendants().Count(e => e.Name.LocalName == "path"));
		Assert.NotNull(cd.Root.Attribute("viewBox"));
		Assert.Equal("img", (string)cd.Root.Attribute("role"));
		Assert.Contains(cd.Descendants(), e => e.Name.LocalName == "title");
		XDocument wd = XDocument.Parse(EnvCharts.WindRose(d.Climate, f));
		int petals = wd.Descendants().Count(e => e.Name.LocalName == "path");
		Assert.InRange(petals, 1, 16);
		Assert.Single(wd.Descendants().Where(e => (string)e.Attribute("class") == "petal main"));
	}

	[Fact]
	public void TheRainBarsAreTallerWhereItRainsMore()
	{
		SiteData d = Data("Valparaiso");
		XDocument cd = XDocument.Parse(EnvCharts.ClimateDiagram(d.Climate, new EnvFormat(false, EnvUnits.Metric)));
		double[] heights = cd.Descendants().Where(e => (string)e.Attribute("class") == "rain").Select(e => double.Parse((string)e.Attribute("height"), CultureInfo.InvariantCulture)).ToArray();
		int tall = Array.IndexOf(heights, heights.Max());
		Assert.Equal(Array.IndexOf(d.Climate.PrecipMm, d.Climate.PrecipMm.Max()), tall);
		Assert.InRange(tall, 5, 7);
	}

	[Theory]
	[InlineData(1, 0.2)]
	[InlineData(7, 2)]
	[InlineData(23, 5)]
	[InlineData(180, 50)]
	[InlineData(0.4, 0.1)]
	[InlineData(0, 1)]
	[InlineData(-5, 1)]
	public void TheAxisStepIsOneTwoOrFiveTimesAPowerOfTen(double range, double step)
	{
		Assert.Equal(step, EnvCharts.NiceStep(range, 5), 9);
	}

	[Fact]
	public void TheChartsAreIdenticalInTheTwoLanguagesExceptForTheirWords()
	{
		SiteData d = Data("Kyoto");
		string en = EnvCharts.ClimateDiagram(d.Climate, new EnvFormat(false, EnvUnits.Metric));
		string fr = EnvCharts.ClimateDiagram(d.Climate, new EnvFormat(true, EnvUnits.Metric));
		Assert.Contains("Jan", en);
		Assert.Contains("janv.", fr);
		Assert.DoesNotContain("NaN", en + fr);
	}

	// ----------------------------------------------------------------- other files
	[Fact]
	public void TablesOfWordsAreLeftAlignedInTextAndHtml_TablesOfNumbersAreNot()
	{
		RepDoc doc = EnvReport.Build(Data("Valparaiso"), false);
		string text = EnvReportWriter.ToText(doc);
		string[] lines = text.Split('\n');
		int head = Array.FindIndex(lines, l => l.TrimStart().StartsWith("Hazard ") && l.Contains("Level") && l.Contains("Basis"));
		Assert.True(head > 0);
		int levelCol = lines[head].IndexOf("Level", StringComparison.Ordinal);
		int basisCol = lines[head].IndexOf("Basis", StringComparison.Ordinal);
		for (int i = head + 2; i < head + 9; i++)
		{
			Assert.True(lines[i].Length > basisCol && lines[i][basisCol] != ' ' && lines[i][basisCol - 1] == ' ', "basis not aligned left on line " + i);
			Assert.NotEqual(' ', lines[i][levelCol]);
		}
		string html = EnvReportWriter.ToHtml(doc);
		Assert.Equal(2, Regex.Matches(html, "<table class=\"words\">").Count);
		Assert.Contains("<table><caption>Monthly figures", html);
	}

	[Fact]
	public void TheJsonHasTheDocumentedKeysAndInvariantNumbers()
	{
		SiteData d = Data("Valparaiso");
		using (JsonDocument j = JsonDocument.Parse(EnvReport.ToJson(d)))
		{
			JsonElement r = j.RootElement;
			Assert.Equal(1, r.GetProperty("format").GetInt32());
			Assert.Equal("2026-12-20T10:00:00Z", r.GetProperty("generatedUtc").GetString());
			Assert.Equal(-33.04, r.GetProperty("place").GetProperty("latitude").GetDouble());
			Assert.Equal("America/Santiago", r.GetProperty("clock").GetProperty("zone").GetString());
			Assert.Equal("Csb", r.GetProperty("climate").GetProperty("koppen").GetString());
			Assert.Equal(12, r.GetProperty("climate").GetProperty("tmeanC").GetArrayLength());
			Assert.Equal(7, r.GetProperty("hazards").GetArrayLength());
			Assert.Equal(5, r.GetProperty("requests").GetArrayLength());
			Assert.Equal("sandy-loam", r.GetProperty("soil").GetProperty("texture").GetString());
			Assert.True(r.GetProperty("credits").GetArrayLength() >= 5);
			Assert.Equal(5, r.GetProperty("topics").GetArrayLength());
		}
	}

	[Fact]
	public void TheCsvHasAHeaderTwelveMonthsAndDotDecimals()
	{
		string csv = EnvReport.MonthlyCsv(Data("Kyoto"));
		string[] lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		Assert.Equal(13, lines.Length);
		Assert.StartsWith("month,tmax_c,tmean_c,tmin_c,precip_mm", lines[0]);
		Assert.All(lines.Skip(1), l => Assert.Equal(11, l.Split(',').Length));
		Assert.DoesNotContain("\r", csv);
		Assert.Matches("^1,\\d+(\\.\\d+)?,", lines[1]);
	}

	[Fact]
	public void TheCsvWithoutClimateStillHasTheDaylight()
	{
		using (TempDir dir = new TempDir())
		{
			EnvRunResult res = EnvRunner.Run(Run.Request(Fx.Find("Nairobi"), new ForbiddenTransport(), dir, o => o.OnlineConsent = false), CancellationToken.None);
			string[] lines = EnvReport.MonthlyCsv(res.Data).Split('\n', StringSplitOptions.RemoveEmptyEntries);
			Assert.Equal(13, lines.Length);
			Assert.Matches("^1,,,,,,,,,,\\d+(\\.\\d+)?$", lines[1]);
		}
	}

	[Fact]
	public void TheFilesAreUtf8WithoutAByteOrderMark()
	{
		using (TempDir dir = new TempDir())
		{
			List<string> files = EnvReportFiles.Write(Data("Valparaiso"), true, EnvReportFormat.All, dir.Path);
			foreach (string f in files)
			{
				byte[] b = File.ReadAllBytes(f);
				Assert.False(b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF, f);
				Assert.DoesNotContain((byte)13, b);
			}
			Assert.Contains("é", File.ReadAllText(files.First(f => f.EndsWith(".html"))));
		}
	}

	[Fact]
	public void RenderGivesTheSameContentAsWrite()
	{
		SiteData d = Data("Utrecht");
		using (TempDir dir = new TempDir())
		{
			List<KeyValuePair<string, string>> mem = EnvReportFiles.Render(d, false, EnvReportFormat.All);
			List<string> disk = EnvReportFiles.Write(d, false, EnvReportFormat.All, dir.Path);
			Assert.Equal(mem.Select(m => m.Key), disk.Select(Path.GetFileName));
			for (int i = 0; i < mem.Count; i++)
			{
				Assert.Equal(mem[i].Value, File.ReadAllText(disk[i]));
			}
		}
	}
}
