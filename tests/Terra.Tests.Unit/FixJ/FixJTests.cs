using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Intent;
using Terra.Tests.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixJ;

/// <summary>
/// QC-5 M2 (several groups of people), M3 (a move is not a height) and m7 (lawn sizes, ages, materials, clock times, negation, wording).
/// Every phrase goes through <see cref="IntentEngine.Parse"/> and <see cref="IntentEngine.BuildPlan"/>, the entry points <c>terra do</c> uses.
/// </summary>
[Collection("Localization")]
public class FixJTests
{
	private static readonly IntentEngine Engine = new IntentEngine();

	private static ParseResult Parse(string ctx, string text, Lang lang = Lang.En) => Engine.Parse(text, IntentEval.Context(ctx, lang));

	private static void Right(string lang, string ctx, string text, string expected)
	{
		EvalResult r = IntentEval.Run(new EvalCase { File = "fixj", Line = 0, Lang = lang, Ctx = ctx, Text = text, Expected = expected }, Engine);
		Assert.True(r.Right, text + " -> " + r.Why);
	}

	private static string PlanText(string ctx, string text, Lang lang)
	{
		IntentContext c = IntentEval.Context(ctx, lang);
		ParseResult r = Engine.Parse(text, c);
		Assert.Equal(Decision.Act, r.Decision);
		PlanBuild b = Engine.BuildPlan(r, c);
		Assert.NotNull(b.Plan);
		return b.Plan.Preview(lang);
	}

	// ---------------------------------------------------------------- M2
	[Theory]
	[InlineData("en", "add 3 women, 2 men and a child", "ACT figure.add_person count=3 sex=Female && figure.add_person count=2 sex=Male && figure.add_person age=8")]
	[InlineData("en", "add 2 men, 3 women", "ACT figure.add_person count=2 sex=Male && figure.add_person count=3 sex=Female")]
	[InlineData("en", "add a man, a woman and a child", "ACT figure.add_person sex=Male && figure.add_person sex=Female && figure.add_person age=8")]
	[InlineData("en", "add 3 women and 2 men", "ACT figure.add_person count=3 sex=Female && figure.add_person count=2 sex=Male")]
	[InlineData("fr", "ajoute 3 femmes, 2 hommes et un enfant", "ACT figure.add_person count=3 sex=Female && figure.add_person count=2 sex=Male && figure.add_person age=8")]
	[InlineData("fr", "ajoute 2 hommes, 3 femmes", "ACT figure.add_person count=2 sex=Male && figure.add_person count=3 sex=Female")]
	public void ManyGroupsOfPeopleKeepTheirOwnCountAndKind(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	[Fact]
	public void NoGroupOfPeopleIsMergedOrLostAndTheTotalIsKept()
	{
		ParseResult r = Parse("none", "add 3 women, 2 men and a child");
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal(3, r.Calls.Count);
		int total = r.Calls.Sum(c => c.Has("count") ? (int)c.Num("count") : 1);
		Assert.Equal(6, total);
		Assert.Equal(new[] { "Female", "Male", "" }, r.Calls.Select(c => c.Str("sex")).ToArray());
		Assert.True(r.Band >= Band.Probable);
		string plan = PlanText("none", "add 3 women, 2 men and a child", Lang.En);
		Assert.Contains("3 people (female)", plan);
		Assert.Contains("2 people (male)", plan);
		Assert.Contains("8 years old", plan);
	}

	[Fact]
	public void ADescriptionAfterACommaStaysWithItsPerson()
	{
		// the comma before "30 years old" or "5 m tall" does not start a new person
		ParseResult r = Parse("none", "add a woman, 30 years old, and a man, 1.9 m tall");
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal(2, r.Calls.Count);
		Assert.Equal("30", r.Calls[0].Str("age"));
		Assert.Equal("Female", r.Calls[0].Str("sex"));
		Assert.Equal("Male", r.Calls[1].Str("sex"));
		Assert.Equal("1.9", r.Calls[1].Str("height"));
	}

	// ---------------------------------------------------------------- M3
	[Theory]
	[InlineData("en", "tree", "move the tree 2 m to the west", "ACT geom.move dx=-2")]
	[InlineData("en", "tree", "move the tree 2 m to the left", "ACT geom.move dx=-2")]
	[InlineData("en", "tree", "move the tree 2 m to the right", "ACT geom.move dx=2")]
	[InlineData("en", "tree", "move it 2 m north", "ACT geom.move dy=2")]
	[InlineData("en", "person", "move the person 2 m north", "ACT geom.move dy=2")]
	[InlineData("en", "building", "move the building 5 m to the west", "ACT geom.move dx=-5")]
	[InlineData("fr", "tree", "déplace l'arbre de 2 m vers la gauche", "ACT geom.move dx=-2")]
	[InlineData("fr", "tree", "déplace l'arbre de 2 m vers l'est", "ACT geom.move dx=2")]
	[InlineData("fr", "person", "déplace la personne de 3 m vers le nord", "ACT geom.move dy=3")]
	public void AMoveWithADirectionPlansAMoveNeverAHeight(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
		ParseResult r = Parse(ctx, text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.DoesNotContain(r.Calls, c => c.Operation == "flora.edit_tree" || c.Operation == "figure.edit" || c.Operation == "city.edit");
	}

	[Theory]
	[InlineData("en", "move the tree 2 m")]
	[InlineData("en", "move the tree")]
	[InlineData("fr", "déplace l'arbre de 2 m")]
	public void AMoveWithoutADirectionAsksForTheDirectionAndNeverSetsTheHeight(string lang, string text)
	{
		ParseResult r = Parse("tree", text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.DoesNotContain(r.Calls, c => c.Operation == "flora.edit_tree");
		Assert.Contains(r.Trace, t => t.StartsWith("geom.move", StringComparison.Ordinal));
	}

	[Fact]
	public void LeftAndRightAreReadOnThePlanWithNorthUpAndThePlanSaysSo()
	{
		string en = PlanText("tree", "move the tree 2 m to the left", Lang.En);
		Assert.Contains("2 m west", en);
		Assert.Contains("left is west", en);
		string fr = PlanText("tree", "déplace l'arbre de 2 m vers la gauche", Lang.Fr);
		Assert.Contains("2 m vers l'ouest", fr);
		Assert.Contains("la gauche est l'ouest", fr);
	}

	[Theory]
	[InlineData("en", "tree", "make the tree 3 m taller", "ACT flora.edit_tree height.add=3")]
	[InlineData("en", "tree", "make the tree 15 m tall", "ACT flora.edit_tree height=15")]
	[InlineData("fr", "tree", "rends l'arbre 3 m plus haut", "ACT flora.edit_tree height.add=3")]
	[InlineData("en", "person", "make her 5 years older", "ACT figure.edit age.add=5")]
	public void ChangingAHeightOrAnAgeStillWorks(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	// ---------------------------------------------------------------- m7: lawn
	[Theory]
	[InlineData("en", "add a lawn of 300 square metres")]
	[InlineData("en", "add a lawn of 300 m2")]
	[InlineData("en", "add a lawn of 300 m²")]
	[InlineData("en", "add a lawn 20 m by 15 m")]
	[InlineData("en", "add a lawn 20 m x 15 m")]
	[InlineData("en", "add a lawn of 3000 square feet")]
	[InlineData("fr", "ajoute une pelouse de 300 mètres carrés")]
	[InlineData("fr", "ajoute une pelouse de 300 m2")]
	[InlineData("fr", "ajoute une pelouse de 20 m sur 15 m")]
	public void ALawnSizeIsNeverACuttingHeightAndIsSaidToBeNotApplied(string lang, string text)
	{
		Lang l = lang == "fr" ? Lang.Fr : Lang.En;
		ParseResult r = Parse("none", text, l);
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Single(r.Calls);
		Assert.Equal("flora.add_lawn", r.Calls[0].Operation);
		Assert.False(r.Calls[0].Has("mowHeight"), "the size was read as a cutting height: " + r.Calls[0]);
		Assert.Single(r.Calls[0].Assumptions);
		Assert.Contains(l == Lang.Fr ? "n'est pas appliquée" : "is not applied", r.Calls[0].Assumptions[0].Get(l));
		Assert.True(r.Band >= Band.Confident, text + " " + r.Band);
	}

	[Fact]
	public void TheAreaOfALawnIsConvertedToSquareMetres()
	{
		Assert.Contains("300 m²", Parse("none", "add a lawn of 300 square metres").Calls[0].Assumptions[0].En);
		Assert.Contains("20 m × 15 m", Parse("none", "add a lawn 20 m by 15 m").Calls[0].Assumptions[0].En);
		Assert.Contains("92,9", Parse("none", "add a lawn of 1000 sq ft", Lang.Fr).Calls[0].Assumptions[0].Fr.Replace('.', ','));
	}

	[Theory]
	[InlineData("en", "create a lawn mowed to 30 mm", "0.03")]
	[InlineData("en", "add a lawn mowed to 4 cm", "0.04")]
	[InlineData("fr", "crée une pelouse tondue à 30 mm", "0.03")]
	public void ACuttingHeightOfALawnIsStillRead(string lang, string text, string expected)
	{
		ParseResult r = Parse("none", text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal(expected, r.Calls[0].Str("mowHeight"));
	}

	[Fact]
	public void ATooLargeCuttingHeightWithACuttingWordStillAsksWithTheRange()
	{
		ParseResult r = Parse("none", "create a lawn mowed to 20 m");
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Contains("outside 10 to 150 mm", r.Question.Text.En);
	}

	// ---------------------------------------------------------------- m7: ages
	[Theory]
	[InlineData("en", "add a 30-year-old woman", "ACT figure.add_person age=30 sex=Female")]
	[InlineData("en", "add a 30 year old woman", "ACT figure.add_person age=30 sex=Female")]
	[InlineData("en", "add a 6-month-old baby", "ACT figure.add_person age=0.5")]
	[InlineData("fr", "ajoute une femme de 30 ans", "ACT figure.add_person age=30 sex=Female")]
	[InlineData("fr", "ajoute une femme de 30-ans", "ACT figure.add_person age=30 sex=Female")]
	[InlineData("fr", "ajoute un bébé de 6 mois", "ACT figure.add_person age=0.5")]
	public void AgesWrittenWithHyphensAreUnderstood(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	[Theory]
	[InlineData("add a 3-metre tall man", 3.0)]
	[InlineData("add a 1.8-m man", 1.8)]
	[InlineData("add a 20-cm tall figure", 0.2)]
	public void AHyphenBetweenANumberAndALengthUnitIsASpace(string text, double metres)
	{
		Quantity q = QuantityFinder.Find(Tokenizer.Tokenize(text, Lang.En)).First(x => x.Kind == UnitKind.Length);
		Assert.Equal(metres, q.Si, 6);
	}

	// ---------------------------------------------------------------- m7: materials and colours
	[Theory]
	[InlineData("en", "building", "make the roof terracotta", "ACT material.apply material=tile-terracotta")]
	[InlineData("fr", "building", "mets le toit en terre cuite", "ACT material.apply material=tile-terracotta")]
	[InlineData("en", "building", "paint the wall red", "ACT material.adjust tint=#B03A2E")]
	[InlineData("fr", "building", "peins le mur en rouge", "ACT material.adjust tint=#B03A2E")]
	[InlineData("en", "wall", "paint the wall red", "ACT material.adjust tint=#B03A2E")]
	[InlineData("en", "building", "make the roof red", "ACT material.adjust tint=#B03A2E")]
	[InlineData("en", "building", "make the wall blue", "ACT material.adjust tint=#2E5E9E")]
	[InlineData("fr", "building", "rends le toit rouge", "ACT material.adjust tint=#B03A2E")]
	[InlineData("fr", "building", "rends la façade blanche", "ACT material.adjust tint=#F2F2F2")]
	public void AMaterialOrAColourOnARoofOrAWallDoesNotAskForTheRoofShape(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
		ParseResult r = Parse(ctx, text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.True(r.Question == null || r.Question.Id != "which-roof");
	}

	[Theory]
	[InlineData("change the roof")]
	public void ARoofRequestWithNoMaterialStillAsksForTheShape(string text)
	{
		ParseResult r = Parse("building", text);
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("which-roof", r.Question.Id);
	}

	[Fact]
	public void ThePlanNamesTheColourNotItsHexValue()
	{
		string en = PlanText("building", "paint the wall red", Lang.En);
		Assert.Contains("tint red", en);
		Assert.DoesNotContain("#B03A2E", en);
		string fr = PlanText("building", "peins le mur en rouge", Lang.Fr);
		Assert.Contains("teinte rouge", fr);
	}

	// ---------------------------------------------------------------- m7: clock times
	[Theory]
	[InlineData("en", "show the sun at 12:00 on 21 June in Kyoto", "ACT sun.set time=12:00")]
	[InlineData("en", "show the sun at 10:30 on 21 June in Kyoto", "ACT sun.set time=10:30")]
	[InlineData("en", "show the sun at 02:00 on 21 June in Kyoto", "ACT sun.set time=02:00")]
	[InlineData("en", "show the sun at 11:45 on 21 June in Kyoto", "ACT sun.set time=11:45")]
	[InlineData("en", "show the sun at 07:30 on 21 June in Kyoto", "ACT sun.set time=07:30")]
	[InlineData("fr", "montre le soleil à 10h30 le 21 juin à Bern", "ACT sun.set time=10:30")]
	[InlineData("fr", "montre le soleil à 12h le 21 juin à Bern", "ACT sun.set time=12:00")]
	[InlineData("fr", "montre le soleil à 11h15 le 21 juin à Bern", "ACT sun.set time=11:15")]
	[InlineData("fr", "montre le soleil à 02:00 le 21 juin à Bern", "ACT sun.set time=02:00")]
	public void ATimeWrittenLikeA24HourTimeIsATimeAndIsNotAskedAbout(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	[Theory]
	[InlineData("en", "show the sun at 7 on 21 June in Kyoto")]
	[InlineData("en", "show the sun at 7:30 on 21 June in Kyoto")]
	[InlineData("en", "show the sun at 9:15 on 21 June in Kyoto")]
	[InlineData("fr", "montre le soleil à 7 heures le 21 juin à Bern")]
	[InlineData("fr", "montre le soleil à 9h30 le 21 juin à Bern")]
	public void ATrulyAmbiguousHourStillAsksMorningOrEvening(string lang, string text)
	{
		Right(lang, "none", text, "ASK sun.set");
	}

	[Theory]
	[InlineData("en", "show the sun at 10:30 pm on 21 June in Kyoto", "ACT sun.set time=22:30")]
	[InlineData("en", "show the sun at 10:30 in the evening on 21 June in Kyoto", "ACT sun.set time=22:30")]
	[InlineData("en", "show the sun at 12:30 am on 21 June in Kyoto", "ACT sun.set time=00:30")]
	[InlineData("fr", "montre le soleil à 10h30 du soir le 21 juin à Bern", "ACT sun.set time=22:30")]
	public void AnExplicitMorningOrEveningStillWinsOverTheClockStyle(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	// ---------------------------------------------------------------- m7: negation over a list
	[Theory]
	[InlineData("en", "none", "add a man with neither a hat nor glasses", "ACT figure.add_person sex=Male hat=None glasses=false")]
	[InlineData("en", "none", "add a man without a hat or glasses", "ACT figure.add_person sex=Male hat=None glasses=false")]
	[InlineData("en", "none", "add a man with no hat and no glasses", "ACT figure.add_person sex=Male hat=None glasses=false")]
	[InlineData("en", "person", "neither a hat nor glasses", "ACT figure.edit hat=None glasses=false")]
	[InlineData("en", "person", "without a hat or glasses", "ACT figure.edit hat=None glasses=false")]
	[InlineData("en", "person", "no hat and no glasses", "ACT figure.edit hat=None glasses=false")]
	[InlineData("fr", "none", "ajoute un homme sans chapeau ni lunettes", "ACT figure.add_person sex=Male hat=None glasses=false")]
	[InlineData("fr", "person", "ni chapeau ni lunettes", "ACT figure.edit hat=None glasses=false")]
	[InlineData("fr", "person", "sans chapeau ni lunettes", "ACT figure.edit hat=None glasses=false")]
	public void ANegationReachesEveryMemberOfTheList(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	[Theory]
	[InlineData("en", "none", "add a man with no hat and a red dress", "ACT figure.add_person sex=Male hat=None top=Dress topColour=Red")]
	[InlineData("en", "none", "add a woman without glasses and a backpack", "ACT figure.add_person sex=Female glasses=false backpack=false")]
	[InlineData("en", "none", "add a man with a beanie but no glasses", "ACT figure.add_person sex=Male hat=Beanie glasses=false")]
	[InlineData("fr", "none", "ajoute un homme avec un bonnet mais sans lunettes", "ACT figure.add_person sex=Male hat=Beanie glasses=false")]
	[InlineData("en", "person", "no trees please", "NOP")]
	public void ANegationDoesNotReachANewThingAddedAfterAnAndWithItsOwnArticleButSoDoesWithout(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	// ---------------------------------------------------------------- m7: the fallback question never prints internal ids
	[Theory]
	[InlineData("en", "none", "add a man flurbling zorp quux")]
	[InlineData("fr", "none", "ajoute un homme flurbant zorp quux")]
	[InlineData("en", "none", "add a lawn flurbling zorp quux")]
	public void TheQuestionAskedWhenARequestIsNotUnderstoodNeverPrintsAnOperationId(string lang, string ctx, string text)
	{
		ParseResult r = Parse(ctx, text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("confirm", r.Question.Id);
		HashSet<string> ids = new HashSet<string>(Engine.Registry.All.Select(o => o.Id), StringComparer.Ordinal);
		foreach (string id in ids)
		{
			Assert.DoesNotContain(id, r.Question.Text.En);
			Assert.DoesNotContain(id, r.Question.Text.Fr);
		}
		Assert.DoesNotMatch(new Regex(@"\b[a-z]+\.[a-z_]+\b", RegexOptions.CultureInvariant), r.Question.Text.En);
		Assert.DoesNotMatch(new Regex(@"\b[a-z]+\.[a-z_]+\b", RegexOptions.CultureInvariant), r.Question.Text.Fr);
		IntentOperation named = Engine.Registry.Find(r.Trace.First().Split(' ')[0]);
		Assert.NotNull(named);
		Assert.Contains(named.Name.En, r.Question.Text.En);
		Assert.Contains(named.Name.Fr, r.Question.Text.Fr);
	}

	// ---------------------------------------------------------------- m7: French colour agreement
	[Theory]
	[InlineData("ajoute une femme avec une veste noire", "Veste en noir")]
	[InlineData("ajoute une femme avec une robe bleue", "Robe en bleu")]
	[InlineData("ajoute un homme en pantalon gris et chemise blanche", "Pantalon en gris")]
	[InlineData("ajoute une femme avec une jupe rouge", "Jupe en rouge")]
	public void FrenchColoursAfterAGarmentAreInvariantNeverDisagreeing(string text, string expected)
	{
		string plan = PlanText("none", text, Lang.Fr);
		Assert.Contains(expected, plan);
		Assert.DoesNotMatch(new Regex(@"(Veste|Robe|Jupe|Pantalon|Chemise) (Noir|Bleu|Rouge|Gris|Blanc|Vert)\b", RegexOptions.CultureInvariant), plan);
	}

	[Fact]
	public void TheEditPlanInFrenchNamesTheClothesAndColoursInFrenchNotTheEnumNames()
	{
		string plan = PlanText("person", "donne-lui une veste verte", Lang.Fr);
		Assert.Contains("Veste", plan);
		Assert.Contains("haut en vert", plan);
		Assert.DoesNotContain("TopColour", plan);
		Assert.DoesNotContain("Green", plan);
		string en = PlanText("person", "give him a green jacket", Lang.En);
		Assert.DoesNotContain("TopColour", en);
	}

	// ---------------------------------------------------------------- m7: the quoted refusal keeps its apostrophe
	[Theory]
	[InlineData("ne rajoute pas d'arbre", "« ne rajoute pas d'arbre »")]
	[InlineData("n'ajoute pas l'arbre", "« n'ajoute pas l'arbre »")]
	public void TheQuotedRefusalKeepsTheApostropheOfTheRequest(string text, string quoted)
	{
		ParseResult r = Parse("none", text, Lang.Fr);
		Assert.Equal(Decision.Nothing, r.Decision);
		Assert.Contains(quoted, r.Notes[0].Fr);
	}

	// ---------------------------------------------------------------- m7: coordinates with the letters of the hemisphere
	[Theory]
	[InlineData("en", "go to 33.0472 S, 71.6127 W", "ACT place.locate place=-33.0472, -71.6127")]
	[InlineData("en", "go to 33.0472°S, 71.6127°W", "ACT place.locate place=-33.0472, -71.6127")]
	[InlineData("en", "go to 35.01 N, 135.77 E", "ACT place.locate place=35.01, 135.77")]
	[InlineData("en", "show the sun on 21 June at noon at 33.0472 S, 71.6127 W", "ACT sun.set time=12:00 place=-33.0472, -71.6127")]
	[InlineData("en", "show the sun on 21 June at noon at -33.0472, -71.6127", "ACT sun.set time=12:00 place=-33.0472, -71.6127")]
	[InlineData("fr", "va à 35,01 N, 135,77 E", "ACT place.locate place=35.01, 135.77")]
	[InlineData("fr", "montre le soleil le 21 juin à midi à 33,0472 S, 71,6127 O", "ACT sun.set time=12:00 place=-33.0472, -71.6127")]
	public void CoordinatesWithHemisphereLettersAreRead(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
	}

	[Theory]
	[InlineData("go to 95 N, 20 E")]
	[InlineData("go to 20 N, 200 E")]
	public void CoordinatesOutsideTheEarthAreNotMadeUp(string text)
	{
		ParseResult r = Parse("none", text);
		Assert.NotEqual(Decision.Act, r.Decision);
	}

	// ---------------------------------------------------------------- m7: where to click
	[Theory]
	[InlineData("en", "add a man near the fountain", "ACT figure.add_person sex=Male")]
	[InlineData("en", "add a woman next to the bench", "ACT figure.add_person sex=Female")]
	[InlineData("fr", "ajoute un homme près de la fontaine", "ACT figure.add_person sex=Male")]
	[InlineData("fr", "ajoute 2 chiens à côté de la porte", "ACT figure.add_animal count=2 species=Dog")]
	public void APlaceHintIsUsedUpAndTheAssumptionSaysThePlaceIsClicked(string lang, string text, string expected)
	{
		Right(lang, "none", text, expected);
		Lang l = lang == "fr" ? Lang.Fr : Lang.En;
		ParseResult r = Parse("none", text, l);
		Assert.Single(r.Calls[0].Assumptions);
		Assert.Contains(l == Lang.Fr ? "dit seulement où cliquer" : "only says where to click", r.Calls[0].Assumptions[0].Get(l));
		Assert.True(r.Band >= Band.Confident);
	}

	// ---------------------------------------------------------------- m7: what a person does not do
	[Theory]
	[InlineData("en", "a person who is not walking")]
	[InlineData("en", "add a person who is not walking")]
	[InlineData("fr", "ajoute une personne qui ne marche pas")]
	public void ANegatedActivityAsksWhatToDoInsteadAndNeverSetsTheNegatedOne(string lang, string text)
	{
		ParseResult r = Parse(lang == "en" && !text.StartsWith("add") ? "person" : "none", text, lang == "fr" ? Lang.Fr : Lang.En);
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("not-activity", r.Question.Id);
		Assert.DoesNotContain(r.Question.Options, o => o.Set.TryGetValue("activity", out string a) && a == "Walk");
		Assert.True(r.Question.Options.Count >= 3);
	}

	// ---------------------------------------------------------------- the dev sets written for this round
	[Fact]
	public void TheEnglishDevPhrasesOfThisRoundAreAllRight()
	{
		List<EvalResult> bad = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixj_en.txt", "en"), Engine).Where(r => !r.Right).ToList();
		Assert.True(bad.Count == 0, string.Join("\n", bad.Select(r => r.Case.Text + " => " + r.Why)));
	}

	[Fact]
	public void TheFrenchDevPhrasesOfThisRoundAreAllRight()
	{
		List<EvalResult> bad = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixj_fr.txt", "fr"), Engine).Where(r => !r.Right).ToList();
		Assert.True(bad.Count == 0, string.Join("\n", bad.Select(r => r.Case.Text + " => " + r.Why)));
	}

	[Fact]
	public void TheSetsHaveThirtyPhrasesEachAndRotateOverPlaces()
	{
		foreach ((string file, string lang) in new[] { ("dev_fixj_en.txt", "en"), ("dev_fixj_fr.txt", "fr") })
		{
			List<EvalCase> cases = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + file, lang);
			Assert.Equal(30, cases.Count);
			Assert.Equal(30, cases.Select(c => c.Text).Distinct().Count());
			string all = string.Join(" ", cases.Select(c => c.Text));
			Assert.True(new[] { "Hobart", "Lima", "Reykjavik" }.All(p => all.Contains(p)), file);
		}
	}

	private readonly ITestOutputHelper _out;

	public FixJTests(ITestOutputHelper output)
	{
		_out = output;
	}

	[Fact]
	public void DevReport()
	{
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixj_en.txt", "en"), Engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_fixj_fr.txt", "fr"), Engine);
		string text = IntentEval.Summary("FIXJ EN", en, true) + IntentEval.Summary("FIXJ FR", fr, true);
		string outPath = Environment.GetEnvironmentVariable("INTENT_DEV_OUT");
		if (!string.IsNullOrEmpty(outPath))
		{
			File.WriteAllText(outPath, text);
		}
		_out.WriteLine(text);
	}
}
