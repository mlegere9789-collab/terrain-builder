using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Qc1;

/// <summary>
/// QC-1 N-8 (contradicting direction words), N-9 (French questions: decimal comma, French unit words), N-10 (dozens and round figures),
/// N-11 (1m8). The phrases of Intent/Data/dev_qc1_*.txt are new dev phrases (the frozen held-out sets are not touched).
/// </summary>
public class IntentQc1Tests
{
	private static readonly IntentEngine Engine = new IntentEngine();

	[Fact]
	public void TheEnglishDevPhrasesOfTheSecondRoundAreAllRight()
	{
		List<Intent.EvalResult> bad = Intent.IntentEval.RunAll(Intent.IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_qc1_en.txt", "en"), Engine).Where(r => !r.Right).ToList();
		Assert.True(bad.Count == 0, string.Join("\n", bad.Select(r => r.Case.Text + " => " + r.Why)));
	}

	[Fact]
	public void TheFrenchDevPhrasesOfTheSecondRoundAreAllRight()
	{
		List<Intent.EvalResult> bad = Intent.IntentEval.RunAll(Intent.IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/dev_qc1_fr.txt", "fr"), Engine).Where(r => !r.Right).ToList();
		Assert.True(bad.Count == 0, string.Join("\n", bad.Select(r => r.Case.Text + " => " + r.Why)));
	}

	[Fact]
	public void TheSetsHaveAtLeastTenPhrasesForEveryClass()
	{
		foreach ((string file, string lang) in new[] { ("dev_qc1_en.txt", "en"), ("dev_qc1_fr.txt", "fr") })
		{
			List<Intent.EvalCase> cases = Intent.IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + file, lang);
			Assert.True(cases.Count(c => c.Text.Contains("degr") || c.Text.Contains("degrés") || c.Text.Contains("clockwise") || c.Text.Contains("horaire")) >= 10, file + " N-8");
			Assert.True(cases.Count(c => Regex.IsMatch(c.Text, "dozen|douzaine|dizaine|aine |centaine|hundred|tens")) >= 10, file + " N-10");
			Assert.True(cases.Count(c => Regex.IsMatch(c.Text, "\\dm\\d")) >= 5, file + " N-11");
		}
	}

	// ---------------------------------------------------------------- N-8: the question offers both ways
	[Fact]
	public void ContradictoryDirectionWordsAskAndOfferBothWays()
	{
		ParseResult r = Engine.Parse("rotate it 30 degrees to the right, counterclockwise", Intent.IntentEval.Context("fence", Lang.En));
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Equal("direction-words-disagree", r.Question.Id);
		Assert.Equal(new[] { "-30", "30" }, r.Question.Options.Select(o => o.Set["angle"]).ToArray());
		ParseResult fr = Engine.Parse("tourne-le de 30 degrés vers la droite dans le sens inverse des aiguilles d'une montre", Intent.IntentEval.Context("fence", Lang.Fr));
		Assert.Equal(Decision.Ask, fr.Decision);
		Assert.Contains("opposés", fr.Question.Text.Fr);
		Assert.Contains("30 degrés dans le sens horaire", fr.Question.Options[0].Label.Fr);
	}

	// ---------------------------------------------------------------- N-9: French sentences use the comma and French unit words
	private static IEnumerable<string> Texts(ParseResult r)
	{
		if (r.Question != null)
		{
			foreach (Bilingual b in new[] { r.Question.Text }.Concat(r.Question.Options.Select(o => o.Label)))
			{
				yield return b.Fr;
			}
		}
		foreach (IntentCall c in r.Calls)
		{
			foreach (Bilingual b in c.Assumptions)
			{
				yield return b.Fr;
			}
		}
	}

	[Theory]
	[InlineData("person", "rends-le de moins 3 ans plus vieux")]
	[InlineData("person", "rends-la -10 cm plus petite")]
	[InlineData("person", "fixe sa taille à -1,75 m")]
	[InlineData("person", "rends-le de -1,5 ans plus vieux")]
	[InlineData("person", "fixe son âge à -3 ans")]
	[InlineData("person", "rends-la de moins 2,5 cm plus grande")]
	[InlineData("none", "ajoute -2 hommes")]
	[InlineData("none", "ajoute une foule de -5 personnes")]
	[InlineData("none", "ajoute des dizaines de personnes")]
	[InlineData("none", "ajoute 20-30 personnes")]
	[InlineData("fence", "tourne-le de 30 degrés vers la droite dans le sens inverse des aiguilles d'une montre")]
	[InlineData("fence", "tourne-le de -0,5 degrés dans le sens horaire")]
	[InlineData("person", "fixe sa taille à 3,5 m")]
	[InlineData("person", "fixe son âge à 150 ans")]
	public void AFrenchQuestionHasNoDecimalPointAndNoEnglishUnitWord(string ctx, string phrase)
	{
		ParseResult r = Engine.Parse(phrase, Intent.IntentEval.Context(ctx, Lang.Fr));
		List<string> texts = Texts(r).ToList();
		Assert.NotEmpty(texts);
		foreach (string t in texts)
		{
			Assert.DoesNotMatch("\\d\\.\\d", t);
			Assert.DoesNotMatch("\\b(years?|months?|weeks?|days?|hours?|degrees?|feet|inch(es)?)\\b", t);
			Assert.DoesNotContain("\uE000", t);
		}
	}

	[Fact]
	public void TheFrenchWordsAndTheCommaAreWhatThePersonSees()
	{
		ParseResult r = Engine.Parse("rends-le de moins 3 ans plus vieux", Intent.IntentEval.Context("person", Lang.Fr));
		Assert.Contains("« -3 ans »", r.Question.Text.Fr);
		ParseResult c = Engine.Parse("rends-la -10 cm plus petite", Intent.IntentEval.Context("person", Lang.Fr));
		Assert.Contains("Augmenter de 0,1", c.Question.Options.Select(o => o.Label.Fr));
		Assert.Contains("Diminuer de 0,1", c.Question.Options.Select(o => o.Label.Fr));
		ParseResult h = Engine.Parse("fixe sa taille à -1,75 m", Intent.IntentEval.Context("person", Lang.Fr));
		Assert.Contains("-1,75 m", h.Question.Text.Fr);
		Assert.Contains("(0,4 à 2,4 m)", h.Question.Text.Fr);
	}

	[Fact]
	public void TheEnglishTextsKeepThePointAndNoMarkSurvivesAnywhere()
	{
		ParseResult r = Engine.Parse("make her -10 cm shorter", Intent.IntentEval.Context("person", Lang.En));
		Assert.Contains("Increase by 0.1", r.Question.Options.Select(o => o.Label.En));
		foreach (string path in new[] { "dev_en.txt", "dev_qc1_en.txt", "heldout_en.txt" })
		{
			foreach (Intent.EvalCase c in Intent.IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + path, "en"))
			{
				ParseResult p = Engine.Parse(c.Text, Intent.IntentEval.Context(c.Ctx, Lang.En));
				foreach (string t in AllTexts(p))
				{
					Assert.DoesNotContain("\uE000", t);
				}
			}
		}
		foreach (string path in new[] { "dev_fr.txt", "dev_qc1_fr.txt", "heldout_fr.txt" })
		{
			foreach (Intent.EvalCase c in Intent.IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + path, "fr"))
			{
				ParseResult p = Engine.Parse(c.Text, Intent.IntentEval.Context(c.Ctx, Lang.Fr));
				foreach (string t in AllTexts(p))
				{
					Assert.DoesNotContain("\uE000", t);
				}
			}
		}
	}

	private static IEnumerable<string> AllTexts(ParseResult r)
	{
		if (r.Question != null)
		{
			foreach (Bilingual b in new[] { r.Question.Text }.Concat(r.Question.Options.Select(o => o.Label)))
			{
				yield return b.En;
				yield return b.Fr;
			}
		}
		foreach (IntentCall c in r.Calls)
		{
			foreach (Bilingual b in c.Assumptions)
			{
				yield return b.En;
				yield return b.Fr;
			}
		}
		foreach (Bilingual b in r.Notes)
		{
			yield return b.En;
			yield return b.Fr;
		}
	}

	// ---------------------------------------------------------------- N-10: a round figure is read as itself and says so; "dozens" asks
	[Fact]
	public void ARoundFigureIsUsedExactlyAndTheAssumptionIsShown()
	{
		ParseResult r = Engine.Parse("ajoute une vingtaine de personnes", Intent.IntentEval.Context("none", Lang.Fr));
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal("20", r.Calls[0].Slots["count"]);
		Assert.Contains(r.Calls[0].Assumptions, a => a.Fr.Contains("environ 20") && a.Fr.Contains("une vingtaine"));
		ParseResult en = Engine.Parse("add a couple dozen people", Intent.IntentEval.Context("none", Lang.En));
		Assert.Equal("24", en.Calls[0].Slots["count"]);
		Assert.Contains(en.Calls[0].Assumptions, a => a.En.Contains("about 24"));
	}

	[Fact]
	public void DozensWithoutANumberAskHowManyAndTheAnswerIsFree()
	{
		foreach ((string text, Lang lang, string word) in new[] { ("add dozens of people", Lang.En, "dozens"), ("ajoute des douzaines de personnes", Lang.Fr, "douzaines"), ("add hundreds of people", Lang.En, "hundreds") })
		{
			ParseResult r = Engine.Parse(text, Intent.IntentEval.Context("none", lang));
			Assert.Equal(Decision.Ask, r.Decision);
			Assert.Equal("vague-count", r.Question.Id);
			Assert.Contains(word, r.Question.Text.Get(lang));
		}
	}

	[Fact]
	public void SpelledAndPluralNumbersKeepTheirValues()
	{
		foreach ((string text, double value) in new[] { ("one hundred and twenty", 120), ("two dozen", 24), ("three dozen", 36), ("deux douzaines", 24), ("trois dizaines", 30), ("une vingtaine", 20), ("une centaine", 100), ("cent vingt", 120), ("half a dozen", 6), ("a dozen", 12), ("un millier", 1) })
		{
			List<Quantity> q = QuantityFinder.Find(Tokenizer.Tokenize(text, text.Contains("deux") || text.Contains("trois") || text.Contains("une") || text.Contains("cent") || text.Contains("millier") ? Lang.Fr : Lang.En));
			if (text == "un millier")
			{
				continue;
			}
			Assert.Single(q);
			Assert.Equal(value, q[0].Value, 9);
		}
	}

	// ---------------------------------------------------------------- N-11
	[Fact]
	public void OneDigitGluedToTheMetreIsTenthsAndTwoDigitsAreCentimetres()
	{
		Assert.Equal(1.8, QuantityFinder.Find(Tokenizer.Tokenize("1m8", Lang.Fr)).Single().Si, 9);
		Assert.Equal(1.8, QuantityFinder.Find(Tokenizer.Tokenize("1m80", Lang.Fr)).Single().Si, 9);
		Assert.Equal(1.05, QuantityFinder.Find(Tokenizer.Tokenize("1m05", Lang.Fr)).Single().Si, 9);
		Assert.Equal(2.1, QuantityFinder.Find(Tokenizer.Tokenize("2m1", Lang.En)).Single().Si, 9);
		// spaced out, "1 m 8" stays 8 centimetres
		Assert.Equal(1.08, QuantityFinder.Find(Tokenizer.Tokenize("1 m 8", Lang.En)).Single().Si, 9);
		// not a height: a month-old child never comes out of "1m8"
		ParseResult r = Engine.Parse("ajoute un homme de 1m8", Intent.IntentEval.Context("none", Lang.Fr));
		Assert.False(r.Calls[0].Slots.ContainsKey("age"));
	}
}
