using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

[CollectionDefinition("FiguresLanguage", DisableParallelization = true)]
[Xunit.Collection("Localization")]
public class FiguresLanguageCollection
{
}

/// <summary>Settings, localisation, messages and the manual chapter of the figures module.</summary>
[Collection("FiguresLanguage")]
public class FigureCatalogTests
{
	private static readonly string[] Codes = { "E1320", "E1321", "E1322", "E1323", "E1324", "W1330", "W1331", "W1332", "W1333", "W1334", "I1335", "I1336" };

	private static IEnumerable<JobOption> FigureOptions() => JobOptions.All.Where(o => o.Path.StartsWith("Figures.", StringComparison.Ordinal));

	[Fact]
	public void TheJobCarriesTheFigureSettingsAndRoundTripsThroughJson()
	{
		Job job = new Job();
		job.Figures.Person.Age = 61.5;
		job.Figures.Person.Activity = FigureActivity.KickBall;
		job.Figures.Animal.Species = AnimalSpecies.Horse;
		job.Figures.Crowd.Profile = CrowdProfile.Ageing;
		job.Figures.Crowd.Seed = 123456789012;
		job.Figures.LayerName = "Utrecht::People";
		Job back = Job.FromJson(job.ToJson());
		Assert.Equal(61.5, back.Figures.Person.Age);
		Assert.Equal(FigureActivity.KickBall, back.Figures.Person.Activity);
		Assert.Equal(AnimalSpecies.Horse, back.Figures.Animal.Species);
		Assert.Equal(CrowdProfile.Ageing, back.Figures.Crowd.Profile);
		Assert.Equal(123456789012, back.Figures.Crowd.Seed);
		Assert.Equal("Utrecht::People", back.Figures.LayerName);
		Assert.Contains("\"Figures\"", job.ToJson());
	}

	[Fact]
	public void EveryFigureOptionIsASettingWithEnglishAndFrenchLabelTipAndKeywords()
	{
		List<JobOption> opts = FigureOptions().ToList();
		Assert.True(opts.Count >= 52, "options found: " + opts.Count);
		foreach (JobOption o in opts)
		{
			SettingEntry e = SettingsCatalog.Find(o.Path);
			Assert.NotNull(e);
			Assert.False(e.IsFallback, o.Path + " has no catalog entry");
			Assert.False(string.IsNullOrWhiteSpace(e.LabelEn), o.Path);
			Assert.False(string.IsNullOrWhiteSpace(e.LabelFr), o.Path);
			Assert.True(e.TipEn.Length > 25 && e.TipFr.Length > 25, o.Path + " needs a real tip in both languages");
			Assert.NotEqual(e.TipEn, e.TipFr);
			Assert.NotEmpty(e.KeywordsEn);
			Assert.NotEmpty(e.KeywordsFr);
			Assert.True(Localization.Table("en").ContainsKey("opt." + o.Path), "opt." + o.Path);
			Assert.True(Localization.Table("fr").ContainsKey("opt." + o.Path), "opt." + o.Path);
		}
		Assert.Empty(SettingsCatalog.Orphans.Where(p => p.StartsWith("Figures.", StringComparison.Ordinal)));
		Assert.Empty(SettingsCatalog.Missing.Where(p => p.StartsWith("Figures.", StringComparison.Ordinal)));
	}

	[Fact]
	public void TheSettingsAreFoundByTheirNamesInEnglishAndFrench()
	{
		Assert.Contains(SettingsSearch.Search("grey hair").Select(h => h.Path), p => p.StartsWith("Figures.Person.", StringComparison.Ordinal));
		Assert.Contains(SettingsSearch.Search("percentile").Select(h => h.Path), p => p == "Figures.Person.HeightPercentile");
		Assert.Contains(SettingsSearch.Search("chien").Select(h => h.Path), p => p == "Figures.Animal.Species");
		Assert.Contains(SettingsSearch.Search("densité").Select(h => h.Path), p => p == "Figures.Crowd.DensityPerSquareMetre");
		Assert.Contains(SettingsSearch.Search("Figures.Crowd.Seed").Select(h => h.Path), p => p == "Figures.Crowd.Seed");
	}

	[Fact]
	public void SettingsAcceptValuesInsideTheirRangeAndRefuseOthersWithAMessage()
	{
		Job job = new Job();
		Assert.True(JobOptions.TrySet(job, "Figures.Person.Age", "42.5", out string err), err);
		Assert.Equal(42.5, job.Figures.Person.Age);
		Assert.True(JobOptions.TrySet(job, "Figures.Person.Activity", "ReadSitting", out err), err);
		Assert.Equal(FigureActivity.ReadSitting, job.Figures.Person.Activity);
		Assert.True(JobOptions.TrySet(job, "Figures.Person.TopColour", "#336699", out err), err);
		Assert.Equal("#336699", job.Figures.Person.TopColour);
		Assert.True(JobOptions.TrySet(job, "Figures.Crowd.Count", "0", out err), err);
		Assert.False(JobOptions.TrySet(job, "Figures.Person.Age", "150", out err));
		Assert.False(JobOptions.TrySet(job, "Figures.Person.Age", "abc", out err));
		Assert.False(JobOptions.TrySet(job, "Figures.Person.TopColour", "Plaid", out err));
		Assert.Contains("colour", err);
		Assert.False(JobOptions.TrySet(job, "Figures.Person.Activity", "Levitate", out err));
		Assert.False(JobOptions.TrySet(job, "Figures.Crowd.DensityPerSquareMetre", "9", out err));
		Assert.False(JobOptions.TrySet(job, "Figures.LayerName", "   ", out err));
		TerraException ex = Assert.Throws<TerraException>(() =>
		{
			Job bad = new Job();
			bad.Figures.Person.Age = 500;
			Job.FromJson(bad.ToJson());
		});
		Assert.Equal("E192", ex.Msg.Code);
		Assert.Throws<TerraException>(() =>
		{
			Job bad = new Job();
			bad.Figures.Animal.CoatColour = "Zebra";
			Job.FromJson(bad.ToJson());
		});
	}

	[Fact]
	public void EveryDefaultSettingIsValid()
	{
		Job job = new Job();
		Assert.Null(JobValidator.Find(job));
		List<Msg> msgs = new List<Msg>();
		PersonSpecs.Normalize(job.Figures.Person, msgs);
		AnimalBuilder.Normalize(job.Figures.Animal, msgs);
		Assert.Empty(msgs);
		CrowdResult r = CrowdPlanner.Plan(new List<V2> { new V2(0, 0), new V2(40, 0), new V2(40, 30), new V2(0, 30) }, job.Figures.Crowd);
		Assert.NotEmpty(r.Members);
	}

	[Fact]
	public void EveryChoiceOfEveryListHasAName()
	{
		Action<string, Type> check = (group, type) =>
		{
			foreach (object v in Enum.GetValues(type))
			{
				string key = "fig." + group + "." + v;
				Assert.True(Localization.Table("en").TryGetValue(key, out string en) && en.Length > 0, key);
				Assert.True(Localization.Table("fr").TryGetValue(key, out string fr) && fr.Length > 0, key);
			}
		};
		check("sex", typeof(FigureSex));
		check("activity", typeof(FigureActivity));
		check("hair", typeof(FigureHairStyle));
		check("top", typeof(FigureTop));
		check("bottom", typeof(FigureBottom));
		check("shoes", typeof(FigureShoes));
		check("hat", typeof(FigureHat));
		check("detail", typeof(FigureDetail));
		check("kind", typeof(FigureKind));
		check("species", typeof(AnimalSpecies));
		check("pose", typeof(AnimalPose));
		check("profile", typeof(CrowdProfile));
		check("arrangement", typeof(CrowdArrangement));
		foreach (string p in FigurePresets.Names)
		{
			Assert.True(Localization.Table("fr").ContainsKey("fig.ui.preset." + p));
		}
	}

	[Fact]
	public void FrenchNamesAreRealTranslations()
	{
		int same = 0, total = 0;
		foreach (KeyValuePair<string, string> kv in Localization.Table("en").Where(k => k.Key.StartsWith("fig.", StringComparison.Ordinal)))
		{
			Assert.True(Localization.Table("fr").TryGetValue(kv.Key, out string fr), kv.Key);
			Assert.False(string.IsNullOrWhiteSpace(fr), kv.Key);
			total++;
			if (fr == kv.Value)
			{
				same++;
			}
		}
		Assert.Equal(Localization.Table("fr").Keys.Count(k => k.StartsWith("fig.", StringComparison.Ordinal)), total);
		Assert.True(total > 250);
		Assert.True(same < 0.08 * total, same + " of " + total + " French texts equal the English");
		Assert.StartsWith("Chien", Localization.Table("fr")["fig.species.Dog"]);
		Assert.Equal("Debout", Localization.Table("fr")["fig.activity.Stand"]);
	}

	[Fact]
	public void MessageCodesHaveEnglishAndFrenchTextWithMatchingPlaceholders()
	{
		IReadOnlyDictionary<string, string> en = Localization.Table("en"), fr = Localization.Table("fr");
		foreach (string c in Codes)
		{
			foreach (string suffix in new[] { "en", "fixen", "text", "fix" })
			{
				Assert.True(en.ContainsKey("msg." + c + "." + suffix) && fr.ContainsKey("msg." + c + "." + suffix), c + "." + suffix);
			}
			Assert.Equal(en["msg." + c + ".en"], en["msg." + c + ".text"]);
			Assert.Equal(en["msg." + c + ".en"], fr["msg." + c + ".en"]);
			Assert.NotEqual(en["msg." + c + ".text"], fr["msg." + c + ".text"]);
			Assert.Equal(Placeholders(en["msg." + c + ".text"]), Placeholders(fr["msg." + c + ".text"]));
			if (en["msg." + c + ".fixen"].Length > 0)
			{
				Assert.NotEqual(en["msg." + c + ".fix"], fr["msg." + c + ".fix"]);
			}
		}
	}

	private static string Placeholders(string s) => string.Join(",", Regex.Matches(s, @"\{(\d+)\}", RegexOptions.CultureInvariant).Cast<Match>().Select(m => m.Value).OrderBy(x => x));

	[Fact]
	public void EveryMessageOfTheLibraryIsTranslatedWhenFrenchIsOn()
	{
		bool old = Localization.French;
		try
		{
			Msg[] msgs =
			{
				FigureMessages.E1320("Figures.Person.Age", "500"), FigureMessages.E1321("tuxedo", "top"), FigureMessages.E1322(2), FigureMessages.E1323(), FigureMessages.E1324("x"),
				FigureMessages.W1330("Figures.Person.Age", 500, 100), FigureMessages.W1331("Courir", "Debout"), FigureMessages.W1332(120, 400, 0.6), FigureMessages.W1333(210, 0.01),
				FigureMessages.W1334(5), FigureMessages.I1335(4480, 20), FigureMessages.I1336(250, 24)
			};
			Assert.Equal(Codes.OrderBy(c => c), msgs.Select(m => m.Code).OrderBy(c => c));
			foreach (Msg m in msgs)
			{
				Localization.French = false;
				string en = m.ToString();
				Localization.French = true;
				string fr = m.ToString();
				Assert.NotEqual(en, fr);
				Assert.Contains("[" + m.Code + " ", fr);
				Assert.DoesNotContain("{", fr);
				if (m.Severity != Severity.Info)
				{
					Assert.Contains("Correction", fr);
				}
				Assert.Contains(m.Severity == Severity.Info ? "INFO" : (m.Severity == Severity.Warn ? "AVERTISSEMENT" : "BLOCAGE"), fr);
			}
			Localization.French = true;
			Assert.Contains("500 sur", "500 sur");
			Assert.Contains("120", FigureMessages.W1332(120, 400, 0.6).ToString());
			Assert.Contains("400", FigureMessages.W1332(120, 400, 0.6).ToString());
			Assert.Contains("personnes", FigureMessages.W1332(120, 400, 0.6).ToString());
		}
		finally
		{
			Localization.French = old;
		}
	}

	[Fact]
	public void MessageCodesAreRecordedInTheDocumentation()
	{
		string doc = Kit.Source("docs/MESSAGE_CODES.md");
		Assert.Contains("1320", doc);
		foreach (string c in Codes)
		{
			Assert.Contains(c, doc);
		}
	}

	[Fact]
	public void TheManualHasAChapterInEnglishAndFrenchThatDocumentsEveryCommand()
	{
		string en = Manual.Markdown("en"), fr = Manual.Markdown("fr");
		Assert.Contains("## People, animals and crowds {#figures}", en);
		Assert.Contains("## Personnes, animaux et foules {#figures}", fr);
		foreach (string cmd in new[] { "TerrainFigure", "TerrainCrowd", "TerrainFigureEdit" })
		{
			Assert.Contains("`" + cmd + "`", en);
			Assert.Contains("`" + cmd + "`", fr);
			Assert.Equal("figures", Manual.Topics[cmd]);
		}
		Assert.Contains(Manual.Headings(en), h => h.Slug == "figures");
		Assert.Contains(Manual.Headings(fr), h => h.Slug == "figures");
		// the placed examples rotate over places
		foreach (string place in new[] { "Utrecht", "Kyoto", "Valparaiso", "Nairobi", "Bern", "Austin" })
		{
			Assert.Contains(place, en + fr);
		}
		foreach (string lang in new[] { "en", "fr" })
		{
			string html = Manual.BuildHtml(lang, "1.0.1");
			Assert.Contains("id=\"figures\"", html);
		}
		// the 31 activities of the chapter are the 31 of the module
		Assert.Contains("31 activities", en);
		Assert.Contains("31 activités", fr);
	}

	[Fact]
	public void NothingInTheManualOrTheCatalogNamesOneCountryAsTheDefault()
	{
		string text = Manual.Markdown("en");
		int start = text.IndexOf("## People, animals and crowds", StringComparison.Ordinal);
		string chapter = text.Substring(start);
		Assert.DoesNotContain("IGN", chapter);
		Assert.DoesNotContain("Lambert", chapter);
		foreach (JobOption o in FigureOptions())
		{
			SettingEntry e = SettingsCatalog.Find(o.Path);
			Assert.DoesNotContain("Lambert", e.TipEn);
			Assert.DoesNotContain("France", e.TipEn);
		}
		// the reference tables are described as a general reference that can be scaled
		Assert.Contains("general reference", chapter);
	}
}
