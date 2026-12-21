using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Intent;
using Terra.Plants;
using Terra.Render;
using Terra.Sun;
using Terra.Tests.FixG;
using Terra.Tests.FixL;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>The minor findings m1 to m11 of QC-8.</summary>
[Collection("Localization")]
public class FixRMinorTests
{
	private static IntentEngine Engine => new IntentEngine(OperationRegistry.CreateFull());

	private static PlanBuild Plan(string text, string ctxTokens, Lang lang, out ParseResult r)
	{
		IntentContext ctx = IntentEval.Context(ctxTokens, lang);
		IntentEngine e = Engine;
		r = e.Parse(text, ctx);
		return e.BuildPlan(r, ctx);
	}

	// ---------------- m1
	[Theory]
	[InlineData("en", "add a zebra next to the fountain")]
	[InlineData("en", "add a kangaroo")]
	[InlineData("en", "put a giraffe in the park")]
	[InlineData("fr", "ajoute un zèbre près de la fontaine")]
	[InlineData("fr", "ajoute un kangourou")]
	[InlineData("fr", "mets un lion dans le parc")]
	public void AnAnimalThatTheLibraryDoesNotHaveIsAnsweredWithTheListOfTheOnesItHas(string lang, string text)
	{
		Lang l = lang == "fr" ? Lang.Fr : Lang.En;
		ParseResult r = Engine.Parse(text, IntentEval.Context("none", l));
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.NotNull(r.Question);
		Assert.Equal(12, r.Question.Options.Count);
		string said = r.Question.Text.Get(l);
		Assert.Contains(l == Lang.Fr ? "chien" : "dog", said);
		Assert.Contains(l == Lang.Fr ? "goéland" : "gull", said);
	}

	[Fact]
	public void TheCommandLineSaysWhenItDidNotUnderstandInsteadOfPrintingNothing()
	{
		string dir = FixLKit.NewFolder("fixr-m1");
		try
		{
			var r = FixLKit.Run(dir, "do", "blorpt flimm zazzle");
			Assert.NotEqual(0, r.Code);
			Assert.Contains("I did not understand", r.Out);
			var fr = FixLKit.Run(dir, "do", "blorpt flimm zazzle", "--lang", "fr");
			Assert.Contains("Je n'ai pas compris", fr.Out);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	// ---------------- m2
	[Fact]
	public void TheVerbUseIsNeverTakenForTheNameOfAMaterial()
	{
		foreach ((string lang, string text) in new[] { ("en", "use weathered cedar wood for the wall"), ("fr", "utilise du cèdre patiné pour le mur") })
		{
			Lang l = lang == "fr" ? Lang.Fr : Lang.En;
			ParseResult r = Engine.Parse(text, IntentEval.Context("wall", l));
			string said = r.Question != null ? r.Question.Text.Get(l) : "";
			Assert.DoesNotContain("\"use\"", said);
			Assert.DoesNotContain("« utilise »", said);
		}
	}

	[Fact]
	public void CorrugatedSteelPaintedBlackIsCorrugatedSteelTintedBlackNotAQuestionAboutCorrugated()
	{
		ParseResult r = Engine.Parse("make the roof corrugated steel painted black", IntentEval.Context("roof", Lang.En));
		Assert.Equal(Decision.Act, r.Decision);
		IntentCall call = r.Calls.Single();
		Assert.Equal("material.apply", call.Operation);
		Assert.Equal("steel-corrugated", call.Slots["material"]);
		Assert.True(call.Slots.ContainsKey("tint"));
		ParseResult fr = Engine.Parse("mets de la tôle ondulée peinte en noir sur le toit", IntentEval.Context("roof", Lang.Fr));
		Assert.Equal(Decision.Act, fr.Decision);
		Assert.Equal("steel-corrugated", fr.Calls.Single().Slots["material"]);
	}

	// ---------------- m3
	[Fact]
	public void AFrenchPlanSaysTheRoofTheSeasonAndTheWarningInFrench()
	{
		PlanBuild roof = Plan("donne un toit plat au bâtiment", "building", Lang.Fr, out ParseResult r1);
		Assert.NotNull(roof.Plan);
		string t1 = roof.Plan.Preview(Lang.Fr);
		Assert.Contains("plat", t1);
		Assert.DoesNotContain("Flat", t1);
		PlanBuild season = Plan("montre l'arbre en hiver", "tree", Lang.Fr, out ParseResult r2);
		Assert.NotNull(season.Plan);
		string t2 = season.Plan.Preview(Lang.Fr);
		Assert.Contains("hiver", t2);
		Assert.DoesNotContain("winter", t2);
		PlanBuild small = Plan("rends-le deux fois plus petit", "person", Lang.Fr, out ParseResult r3);
		Assert.NotNull(small.Plan);
		string t3 = small.Plan.Preview(Lang.Fr);
		Assert.DoesNotContain("This height", t3);
		Assert.Contains("plage", t3);
	}

	[Fact]
	public void TheCommandLineAcceptsNoSelectionAndAnswersAWrongOneInTheLanguageOfTheRun()
	{
		string dir = FixLKit.NewFolder("fixr-m3");
		try
		{
			var none = FixLKit.Run(dir, "do", "add a dog", "--select", "none");
			Assert.Equal(0, none.Code);
			var bad = FixLKit.Run(dir, "do", "ajoute un chien", "--select", "banana", "--lang", "fr");
			Assert.NotEqual(0, bad.Code);
			string text = bad.Out + bad.Err;
			Assert.DoesNotContain("unknown selection", text);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	// ---------------- m4 and m5
	[Fact]
	public void PlantsThatTieAtTheTopScoreAreOrderedNativeFirstThenByTheirValueForPollinatorsAndWildlife()
	{
		SiteBrief utrecht = new SiteBrief { Climate = new KoppenPresetClimate("Cfb", 52.09, 5.12), Region = "EUR" };
		List<PlantFit> ranked = PlantAdvisor.Rank(utrecht);
		List<PlantFit> top = ranked.Where(f => !f.Excluded).Take(10).ToList();
		Assert.All(top, f => Assert.Equal(NativeStatus.Native, PlantAdvisor.StatusIn(f.Species, "EUR")));
		SiteBrief nairobi = new SiteBrief { Climate = new KoppenPresetClimate("Cwb", -1.29, 36.82), Region = "AFE" };
		List<PlantFit> african = PlantAdvisor.Rank(nairobi).Where(f => !f.Excluded).Take(10).ToList();
		Assert.NotEqual(top.Select(f => f.Species.Id), african.Select(f => f.Species.Id));
		Assert.All(african, f => Assert.Equal(NativeStatus.Native, PlantAdvisor.StatusIn(f.Species, "AFE")));
	}

	[Theory]
	[InlineData(64.15, -21.94, "BOR")]
	[InlineData(62.01, -6.77, "BOR")]
	[InlineData(64.18, -51.72, "BOR")]
	[InlineData(52.09, 5.12, "EUR")]
	[InlineData(46.95, 7.45, "EUR")]
	public void IcelandTheFaroesAndGreenlandAreNotEuropeForPlants(double lat, double lon, string region)
	{
		Assert.Equal(region, PlantRegions.Of(lat, lon));
	}

	[Fact]
	public void SilverFirIsNotShownAsNativeInIceland()
	{
		PlantSpecies fir = PlantLibrary.Get("abies-alba");
		Assert.Equal(NativeStatus.Native, PlantAdvisor.StatusIn(fir, "EUR"));
		Assert.NotEqual(NativeStatus.Native, PlantAdvisor.StatusIn(fir, PlantRegions.Of(64.15, -21.94)));
	}

	// ---------------- m6
	[Fact]
	public void ALocalTimeThatDoesNotExistOrHappensTwiceIsSaidInTheRenderAndInThePlan()
	{
		ZoneInfo amsterdam = TimeZoneDb.Find("Europe/Amsterdam");
		Assert.Equal("W1223", SunMessages.LocalTimeWarnings(amsterdam, new DateTime(2026, 3, 29, 2, 30, 0)).Single().Code);
		Assert.Equal("W1224", SunMessages.LocalTimeWarnings(amsterdam, new DateTime(2026, 10, 25, 2, 30, 0)).Single().Code);
		Assert.Empty(SunMessages.LocalTimeWarnings(amsterdam, new DateTime(2026, 6, 1, 12, 0, 0)));
		SunPlacing gap = SunPlacing.Compute(new PlaceRequest { Latitude = 52.09, Longitude = 5.12, Local = new DateTime(2026, 3, 29, 2, 30, 0) });
		Assert.Contains(gap.Messages, m => m.Code == "W1223");
		SunPlacing twice = SunPlacing.Compute(new PlaceRequest { Latitude = 52.09, Longitude = 5.12, Local = new DateTime(2026, 10, 25, 2, 30, 0) });
		Assert.Contains(twice.Messages, m => m.Code == "W1224");
		SunPlacing ordinary = SunPlacing.Compute(new PlaceRequest { Latitude = 52.09, Longitude = 5.12, Local = new DateTime(2026, 6, 1, 14, 0, 0) });
		Assert.DoesNotContain(ordinary.Messages, m => m.Code == "W1223" || m.Code == "W1224");
		ParseResult r = Engine.Parse("set the sun to 2:30 am on 2026-03-29", IntentEval.Context("at=52.09;5.12;Utrecht", Lang.En));
		Assert.Contains(r.Calls.Single().Assumptions, a => a.En.Contains("does not exist"));
	}

	// ---------------- m7
	[Theory]
	[InlineData("--turbidity", "100")]
	[InlineData("--cloud", "5")]
	[InlineData("--exposure", "50")]
	[InlineData("--elev", "99999")]
	[InlineData("--north", "400")]
	[InlineData("--aspect", "0")]
	public void ARenderOptionOutsideItsRangeIsRefusedWithItsRange(string option, string value)
	{
		string dir = FixLKit.NewFolder("fixr-m7");
		try
		{
			var r = FixLKit.Run(dir, "render", "image", "--demo", option, value, "--out", "x.png");
			Assert.NotEqual(0, r.Code);
			string text = r.Out + r.Err;
			Assert.Contains("E1225", text);
			Assert.Contains(option, text);
			Assert.DoesNotContain("-2147483648", text);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	[Fact]
	public void TheLodFlagTakesAnOptionalZeroOrOffAndNoLongerAnswersUnknownOption()
	{
		string dir = FixLKit.NewFolder("fixr-m7b");
		try
		{
			var r = FixLKit.Run(dir, "render", "image", "--demo", "--lod", "0", "--turbidity", "100", "--out", "x.png");
			string text = r.Out + r.Err;
			Assert.DoesNotContain("Unknown option", text);
			Assert.Contains("E1225", text);
		}
		finally
		{
			FixLKit.Delete(dir);
		}
	}

	// ---------------- m9, m10, m11
	[Fact]
	public void TheLiveWindowDisposesTheBitmapItReplacesAndTheOneItEndsWith()
	{
		string text = File.ReadAllText(Path.Combine(Root(), "src", "Terra.UI", "Terra.UI", "LiveRenderWindow.cs"));
		Assert.Contains("old?.Dispose();", text);
		Assert.Contains("_shown?.Dispose();", text);
	}

	[Fact]
	public void ThePolesHaveAClockThatIsSaidNotToBeALegalZone()
	{
		ZoneChoice south = TimeZoneDb.Choose(-90.0, 0.0);
		Assert.Equal("Pacific/Auckland", south.Zone.Id);
		Assert.False(south.Confident);
		ZoneChoice north = TimeZoneDb.Choose(90.0, 40.0);
		Assert.Equal("UTC+00:00", north.Zone.Id);
		Assert.False(north.Confident);
		SunSite s = SunSiteResolver.Resolve(new SiteInputs { Options = new SunOptions { PlaceMode = SunPlaceMode.Manual, Latitude = -90.0, Longitude = 0.0 } });
		Assert.Contains(s.Messages, m => m.Code == "W1101");
	}

	[Fact]
	public void AProgressiveScheduleWithAPassSizeOfZeroOrLessStillEnds()
	{
		foreach (int pass in new[] { 0, -5, 1, 16 })
		{
			int[] plan = null;
			System.Threading.Tasks.Task t = System.Threading.Tasks.Task.Run(() => plan = ProgressivePlan.Schedule(37, pass));
			Assert.True(t.Wait(5000), "Schedule(37, " + pass + ") did not end");
			Assert.Equal(37, plan.Sum());
			Assert.All(plan, p => Assert.True(p >= 1));
		}
	}

	private static string Root()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d;
	}
}
