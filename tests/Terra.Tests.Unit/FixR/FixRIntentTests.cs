using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Intent;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>QC-8 M4 (counts), M5 (sunset, dawn and the other time words of a render), M6 ("4k" and "10 second" are not clock times).</summary>
[Collection("Localization")]
public class FixRIntentTests
{
	private static EvalResult Run(string lang, string ctx, string text, string expected)
	{
		return IntentEval.Run(new EvalCase { File = "fixr", Line = 0, Lang = lang, Ctx = ctx, Text = text, Expected = expected }, new IntentEngine(OperationRegistry.CreateFull()));
	}

	private static void Right(string lang, string ctx, string text, string expected)
	{
		EvalResult r = Run(lang, ctx, text, expected);
		Assert.True(r.Right, text + " -> " + r.Why);
	}

	// ---------------- M4: a count that is zero, vague or a word for two
	[Theory]
	[InlineData("en", "none", "add 0 dogs", "ASK figure.add_animal")]
	[InlineData("en", "none", "add zero dogs", "ASK figure.add_animal")]
	[InlineData("en", "none", "add 0 people", "ASK")]
	[InlineData("en", "none", "add zero people", "ASK")]
	[InlineData("fr", "none", "ajoute 0 personne", "ASK")]
	[InlineData("fr", "none", "ajoute zéro chien", "ASK figure.add_animal")]
	[InlineData("en", "none", "add 0 trees", "ASK")]
	[InlineData("en", "none", "add a flock of sheep", "ASK figure.add_animal")]
	[InlineData("fr", "none", "ajoute un troupeau de vaches", "ASK figure.add_animal")]
	[InlineData("en", "none", "add some people", "ASK")]
	[InlineData("en", "none", "add several dogs", "ASK figure.add_animal")]
	[InlineData("en", "none", "add a few ducks", "ASK figure.add_animal")]
	[InlineData("fr", "none", "ajoute quelques canards", "ASK figure.add_animal")]
	[InlineData("fr", "none", "ajoute plusieurs personnes", "ASK")]
	[InlineData("en", "none", "add a million people", "ASK")]
	[InlineData("fr", "none", "ajoute un million de personnes", "ASK")]
	[InlineData("en", "none", "add 100000 people", "ASK")]
	public void ZeroAndVagueCountsAskHowManyInsteadOfPlanningOne(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse(text, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.DoesNotContain(r.Calls, c => c.Slots.ContainsKey("count") && c.Slots["count"] == "1");
	}

	[Theory]
	[InlineData("en", "none", "add a couple of people", "ACT figure.add_person count=2")]
	[InlineData("en", "none", "add a pair of dogs", "ACT figure.add_animal species=Dog count=2")]
	[InlineData("en", "none", "add a couple of ducks", "ACT figure.add_animal species=Duck count=2")]
	[InlineData("fr", "none", "ajoute un couple de canards", "ACT figure.add_animal species=Duck count=2")]
	[InlineData("fr", "none", "ajoute une paire de chiens", "ACT figure.add_animal species=Dog count=2")]
	[InlineData("en", "none", "add 3 dogs", "ACT figure.add_animal species=Dog count=3")]
	[InlineData("en", "none", "add two cats", "ACT figure.add_animal species=Cat count=2")]
	[InlineData("en", "none", "add a dog", "ACT figure.add_animal species=Dog")]
	[InlineData("en", "none", "add one dog", "ACT figure.add_animal species=Dog")]
	[InlineData("fr", "none", "ajoute trois personnes", "ACT figure.add_person count=3")]
	public void ACoupleAndAPairAreTwoAndWrittenNumbersAreKept(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	[Fact]
	public void ADogPlanIsNeverShownAsOneWhenTheWordsSaidNoneOrManyAndAConfidentBandIsNeverWrongOnCounts()
	{
		foreach (string t in new[] { "add 0 dogs", "add a flock of sheep", "add some people", "add 0 people" })
		{
			ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse(t, IntentEval.Context("none", Lang.En));
			Assert.False(r.Decision == Decision.Act && r.Band == Band.Confident, t);
		}
	}

	[Theory]
	[InlineData("en", "undo the last two things", "ACT meta.undo count=2")]
	[InlineData("en", "undo the last 3 changes", "ACT meta.undo count=3")]
	[InlineData("fr", "annule les deux dernières actions", "ACT meta.undo count=2")]
	[InlineData("fr", "annule les 3 derniers changements", "ACT meta.undo count=3")]
	[InlineData("en", "undo", "ACT meta.undo")]
	[InlineData("en", "undo that", "ACT meta.undo")]
	[InlineData("en", "undo the last 500 things", "ASK")]
	[InlineData("en", "undo the last 0 things", "ASK")]
	public void UndoTakesTheNumberOfStepsItWasGiven(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	[Fact]
	public void UndoOfTwoStepsTakesBackTwoPlansInTheSession()
	{
		FakeHost host = new FakeHost();
		IntentContext ctx = IntentEval.Context("none", Lang.En);
		IntentSession s = new IntentSession(new IntentEngine(OperationRegistry.CreateFull()), host, () => ctx);
		Assert.Equal(ViewKind.PlanReady, s.Submit("add a dog").Kind);
		Assert.Equal(ViewKind.Applied, s.Confirm().Kind);
		Assert.Equal(ViewKind.PlanReady, s.Submit("add a cat").Kind);
		Assert.Equal(ViewKind.Applied, s.Confirm().Kind);
		Assert.Equal(ViewKind.PlanReady, s.Submit("add a duck").Kind);
		Assert.Equal(ViewKind.Applied, s.Confirm().Kind);
		SessionView v = s.Submit("undo the last two things");
		Assert.Equal(ViewKind.Undone, v.Kind);
		Assert.Equal(2, host.Undone);
		// the first plan is still applied: one more undo takes back exactly it
		Assert.Equal(ViewKind.Undone, s.Submit("undo").Kind);
		Assert.Equal(3, host.Undone);
		Assert.Equal(ViewKind.Info, s.Submit("undo").Kind);
	}

	// ---------------- M5: the time words of a render
	[Theory]
	[InlineData("en", "site", "render at sunset", "ACT render.image time=~18:35")]
	[InlineData("en", "site", "make a render at sunset", "ACT render.image time=~18:35")]
	[InlineData("en", "site", "render at sunrise", "ACT render.image time=~06:43")]
	[InlineData("en", "site", "render at dawn", "ACT render.image time=~06:13")]
	[InlineData("en", "site", "render at dusk", "ACT render.image time=~19:05")]
	[InlineData("en", "site", "render in the morning", "ACT render.image time=09:00")]
	[InlineData("en", "site", "render in the afternoon", "ACT render.image time=15:00")]
	[InlineData("en", "site", "render in the evening", "ACT render.image time=19:00")]
	[InlineData("en", "site", "render at sunrise on 21 June", "ACT render.image date=2026-06-21 time=~05:35")]
	[InlineData("en", "site", "render at sunset on 21 June", "ACT render.image date=2026-06-21 time=~21:28")]
	[InlineData("en", "site", "render in winter", "ACT render.image date=2026-12-21")]
	[InlineData("en", "site", "render in summer", "ACT render.image date=2026-06-21")]
	[InlineData("en", "siteS", "render in winter", "ACT render.image date=2026-06-21")]
	[InlineData("en", "siteS", "render in summer", "ACT render.image date=2026-12-21")]
	[InlineData("en", "siteS", "render at sunset", "ACT render.image time=~20:03")]
	[InlineData("fr", "site", "fais un rendu au coucher du soleil", "ACT render.image time=~18:35")]
	[InlineData("fr", "site", "fais un rendu au lever du soleil", "ACT render.image time=~06:43")]
	[InlineData("fr", "site", "fais un rendu à l'aube", "ACT render.image time=~06:13")]
	[InlineData("fr", "site", "fais un rendu au crépuscule", "ACT render.image time=~19:05")]
	[InlineData("fr", "site", "fais un rendu le matin", "ACT render.image time=09:00")]
	[InlineData("fr", "site", "fais un rendu en hiver", "ACT render.image date=2026-12-21")]
	[InlineData("en", "site", "make an animation of the day at sunset", "ACT render.animation time=~18:35 kind=day")]
	[InlineData("en", "site", "put the sun at sunset", "ACT sun.set time=~18:35")]
	[InlineData("en", "site", "render at noon", "ACT render.image time=12:00")]
	[InlineData("en", "site", "render at 5 pm", "ACT render.image time=17:00")]
	public void ATimeWordOfARenderIsCarriedIntoThePlanForThePlaceAndTheDate(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse(text, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
		Assert.Equal(Decision.Act, r.Decision);
	}

	[Fact]
	public void ASunsetRenderWithoutAPlaceAsksWhichPlaceInsteadOfDroppingTheWord()
	{
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse("render at sunset", IntentEval.Context("none", Lang.En));
		Assert.Equal(Decision.Ask, r.Decision);
	}

	[Fact]
	public void TheTimeThatWasAssumedIsStatedInThePlan()
	{
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse("render in the morning", IntentEval.Context("site", Lang.En));
		Assert.Contains(r.Calls.Single().Assumptions, a => a.En.Contains("09:00"));
		ParseResult s = new IntentEngine(OperationRegistry.CreateFull()).Parse("render at sunset", IntentEval.Context("site", Lang.En));
		Assert.Contains(s.Calls.Single().Assumptions, a => a.En.Contains("Sunset") && a.Fr.Contains("coucher"));
	}

	// ---------------- M6: "4k" and "10 second" are a size and a length, never a clock time
	[Theory]
	[InlineData("en", "none", "render at 4k", "ACT render.image width=3840")]
	[InlineData("en", "none", "render in 4K", "ACT render.image width=3840")]
	[InlineData("en", "none", "render at 8k", "ACT render.image width=7680")]
	[InlineData("en", "none", "render at 4k with the best quality", "ACT render.image width=3840 quality=best")]
	[InlineData("en", "site", "render at 4k at 5 pm", "ACT render.image width=3840 time=17:00")]
	[InlineData("fr", "none", "fais un rendu en 4k", "ACT render.image width=3840")]
	[InlineData("en", "none", "render at 1080p", "ACT render.image width=1920")]
	[InlineData("en", "none", "make a 10 second animation", "ACT render.animation duration=10")]
	[InlineData("en", "none", "make a 10-second turntable animation", "ACT render.animation duration=10 kind=turntable")]
	[InlineData("en", "none", "make an animation of 10 seconds", "ACT render.animation duration=10")]
	[InlineData("en", "none", "make a 5 s turntable", "ACT render.animation duration=5 kind=turntable")]
	[InlineData("fr", "none", "fais une animation de 10 secondes", "ACT render.animation duration=10")]
	[InlineData("fr", "none", "fais une animation de 10 secondes du soleil au cours de la journée", "ACT render.animation duration=10 kind=day")]
	[InlineData("en", "none", "make a 10 second animation of the sun moving over the day", "ACT render.animation duration=10 kind=day")]
	[InlineData("en", "none", "make a half minute animation", "ACT render.animation duration=30")]
	[InlineData("en", "none", "make a 2 minute animation", "ASK render.animation")]
	[InlineData("en", "none", "make a 10 second animation at 5 pm", "ACT render.animation duration=10 time=17:00")]
	public void ASizeWithAUnitAndALengthAreReadAsSuchAndNeverAsAnHour(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse(text, IntentEval.Context(ctx, lang == "fr" ? Lang.Fr : Lang.En));
		Assert.DoesNotContain("morning or in the evening", r.Describe());
	}

	[Fact]
	public void ATenSecondAnimationBecomesTheFrameCountOfTheDefaultFrameRate()
	{
		ParseResult r = new IntentEngine(OperationRegistry.CreateFull()).Parse("make a 10 second animation", IntentEval.Context("none", Lang.En));
		IntentCall call = r.Calls.Single();
		Assert.Equal("10", call.Slots["duration"]);
		List<SettingChange> changes = IntentSettings.ForModule("render.animation", call.Slots);
		SettingChange frames = changes.Single(c => c.Path == "Render.AnimationFrames");
		Assert.Equal("240", frames.Value);
	}
}
