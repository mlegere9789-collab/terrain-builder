using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terra.Intent;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.Intent;

/// <summary>
/// Regression tests of the audit AUD-1 findings F-04 (signs), F-05 (left and right), F-06 (moitié moins), F-07 (1m80), F-14 (spelled numbers, half a dozen)
/// and F-15 (sunrise, 24:00, ranges). Every phrase of the audit is also in the dev sets; these tests assert the exact outcome with the reason.
/// </summary>
public class IntentFixRoundTests
{
	private static IntentEngine Engine => new IntentEngine();

	private static EvalResult Run(string lang, string ctx, string text, string expected)
	{
		return IntentEval.Run(new EvalCase { File = "fixround", Line = 0, Lang = lang, Ctx = ctx, Text = text, Expected = expected }, Engine);
	}

	private static void Right(string lang, string ctx, string text, string expected)
	{
		EvalResult r = Run(lang, ctx, text, expected);
		Assert.True(r.Right, text + " -> " + r.Why);
	}

	// ---------------- F-04: a minus sign is kept, never dropped
	[Theory]
	[InlineData("en", "fence", "rotate it -30 degrees", "ACT geom.rotate angle=-30")]
	[InlineData("en", "fence", "rotate it minus 30 degrees", "ACT geom.rotate angle=-30")]
	[InlineData("fr", "fence", "tourne-le de -30 degrés", "ACT geom.rotate angle=-30")]
	[InlineData("fr", "fence", "tourne-le de moins 30 degrés", "ACT geom.rotate angle=-30")]
	[InlineData("en", "fence", "move it -2 m north", "ACT geom.move dy=-2")]
	[InlineData("en", "person", "set his height to -1.75 m", "ASK")]
	[InlineData("en", "person", "make her -3 years older", "ASK figure.edit")]
	[InlineData("en", "person", "set her age to -3", "ASK")]
	[InlineData("en", "person", "make him -5 cm taller", "ASK figure.edit")]
	[InlineData("en", "none", "add a crowd of -5 people", "ASK")]
	[InlineData("en", "none", "add -3 men", "ASK figure.add_person")]
	[InlineData("fr", "none", "ajoute une foule de -5 personnes", "ASK")]
	public void A_minus_sign_is_kept_and_a_negative_where_a_positive_is_needed_asks(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	[Fact]
	public void The_audit_phrases_no_longer_plan_the_unsigned_value()
	{
		// before the fix every one of these planned the POSITIVE number with 0.90-0.95 confidence
		foreach ((string ctx, string text) in new[] { ("person", "set her age to -3"), ("none", "add a crowd of -5 people"), ("none", "add -3 men"), ("person", "set his height to -1.75 m") })
		{
			ParseResult r = Engine.Parse(text, IntentEval.Context(ctx, Lang.En));
			Assert.Equal(Decision.Ask, r.Decision);
			Assert.DoesNotContain(r.Calls, c => c.Slots.Values.Any(v => v == "3" || v == "5" || v == "1.75"));
		}
	}

	[Fact]
	public void The_signed_quantity_is_read_by_the_quantity_finder()
	{
		List<Tok> toks = Tokenizer.Tokenize("rotate it -30 degrees", Lang.En);
		Quantity q = QuantityFinder.Find(toks).Single();
		Assert.True(q.Negative);
		Assert.Equal(-30.0, q.Si, 9);
		// a hyphen between two numbers is a range, not a sign; a hyphen inside a word is not either
		Quantity range = QuantityFinder.Find(Tokenizer.Tokenize("add 20-30 people", Lang.En)).Single();
		Assert.True(range.IsRange);
		Assert.False(range.Negative);
		Assert.Equal(25.0, range.Value, 9);
		Assert.Equal(20.0, range.RangeLow, 9);
		Assert.Equal(30.0, range.RangeHigh, 9);
		Assert.False(QuantityFinder.Find(Tokenizer.Tokenize("a 30-degree turn", Lang.En)).First().Negative);
	}

	[Fact]
	public void Au_moins_and_deux_fois_moins_are_comparatives_not_signs()
	{
		Assert.False(QuantityFinder.Find(Tokenizer.Tokenize("ajoute au moins 3 arbres", Lang.Fr)).First().Negative);
		Right("fr", "person", "rends-le deux fois moins grand", "ACT figure.edit height.scale=0.5");
	}

	// ---------------- F-05: left and right
	[Theory]
	[InlineData("en", "turn it 30 degrees to the right", -30)]
	[InlineData("en", "rotate it 30 degrees right", -30)]
	[InlineData("en", "turn it to the right by 20 degrees", -20)]
	[InlineData("en", "turn it 30 degrees to the left", 30)]
	[InlineData("fr", "tourne-le de 30 degrés vers la droite", -30)]
	[InlineData("fr", "tourne-le de 30 degrés à droite", -30)]
	[InlineData("fr", "tourne-le de 15 degrés à gauche", 15)]
	public void Right_is_clockwise_seen_from_above_and_left_is_counter_clockwise(string lang, string text, int angle)
	{
		Right(lang, "fence", text, "ACT geom.rotate angle=" + angle);
	}

	[Theory]
	[InlineData("en", "turn it 30 degrees to my right")]
	[InlineData("en", "rotate it 30 degrees to the right of the screen")]
	[InlineData("fr", "tourne-le de 30 degrés vers ma droite")]
	[InlineData("en", "rotate it -30 degrees clockwise")]
	[InlineData("en", "rotate it -30 degrees to the left")]
	public void Left_or_right_tied_to_a_camera_or_given_with_a_sign_asks(string lang, string text)
	{
		ParseResult r = Engine.Parse(text, IntentEval.Context("fence", lang == "fr" ? Lang.Fr : Lang.En));
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.NotNull(r.Question);
		Assert.Contains(r.Question.Options, o => o.Set.ContainsKey("angle") && o.Set["angle"].StartsWith("-", StringComparison.Ordinal));
		Assert.Contains(r.Question.Options, o => o.Set.ContainsKey("angle") && !o.Set["angle"].StartsWith("-", StringComparison.Ordinal));
	}

	[Fact]
	public void The_rotation_convention_is_documented()
	{
		string doc = File.ReadAllText(IntentEval.Source("docs/INTENT.md"));
		Assert.Contains("clockwise as seen from above", doc);
		Assert.Contains("to the right", doc);
	}

	// ---------------- F-06: moitié moins
	[Theory]
	[InlineData("rends-le moitié moins grand", "height.scale=0.5")]
	[InlineData("rends-le à moitié moins vieux", "age.scale=0.5")]
	[InlineData("rends-le moitié plus grand", "height.scale=1.5")]
	[InlineData("rends-le deux fois moins grand", "height.scale=0.5")]
	[InlineData("rends-le trois fois moins grand", "height.scale=0.3333")]
	public void Moitie_moins_halves(string text, string slot)
	{
		Right("fr", "person", text, "ACT figure.edit " + slot);
	}

	// ---------------- F-07: 1m80
	[Theory]
	[InlineData("fr", "none", "ajoute un homme de 1m80", "ACT figure.add_person sex=Male height=1.8")]
	[InlineData("fr", "person", "fais-le mesurer 1m75", "ACT figure.edit height=1.75")]
	[InlineData("fr", "person", "il mesure 1m75", "ACT figure.edit height=1.75")]
	[InlineData("fr", "person", "rends-la 1m60", "ACT figure.edit height=1.6")]
	[InlineData("en", "none", "add a man 2m10", "ACT figure.add_person sex=Male height=2.1")]
	[InlineData("fr", "none", "ajoute une femme de 1m05", "ACT figure.add_person sex=Female height=1.05")]
	public void Metres_and_centimetres_written_together_are_read_as_one_length(string lang, string ctx, string text, string expected)
	{
		Right(lang, ctx, text, expected);
	}

	[Fact]
	public void A_square_metre_is_not_split_into_metres_and_centimetres()
	{
		// "50m2" stays "50 m2" (one digit), only "m" + two digits after a glued number is a length
		List<Tok> toks = Tokenizer.Tokenize("50m2", Lang.En);
		Assert.DoesNotContain(toks, t => t.Kind == TokKind.Number && t.Num.Value == 2.0);
	}

	// ---------------- F-14: numerals
	[Theory]
	[InlineData("en", "add a crowd of one hundred and twenty people", 120)]
	[InlineData("en", "add a crowd of two hundred and fifty people", 250)]
	[InlineData("en", "add a crowd of a hundred and fifty people", 150)]
	[InlineData("fr", "ajoute une foule de trois cent vingt et un personnes", 321)]
	[InlineData("fr", "ajoute une foule de vingt et une personnes", 21)]
	[InlineData("fr", "ajoute une foule de deux cent cinquante personnes", 250)]
	[InlineData("en", "add a crowd of half a dozen people", 6)]
	[InlineData("en", "add a crowd of a dozen people", 12)]
	public void A_spelled_number_with_and_is_one_number_and_half_a_dozen_is_six(string lang, string text, int count)
	{
		EvalResult r = Run(lang, "none", text, "ACT figure.add_crowd count=" + count);
		Assert.True(r.Right, text + " -> " + r.Why);
		Assert.Single(r.Parse.Calls);
	}

	[Fact]
	public void Half_a_dozen_is_six_for_people_and_trees_in_both_languages()
	{
		Right("en", "none", "add half a dozen men", "ACT figure.add_person sex=Male count=6");
		Right("fr", "none", "ajoute une demi-douzaine de personnes", "ACT figure.add_person count=6");
		Right("en", "none", "plant half a dozen ginkgos", "ACT flora.add_tree species=ginkgo-biloba count=6");
	}

	[Fact]
	public void And_between_two_requests_still_splits()
	{
		Right("en", "none", "add a woman and a man", "ACT figure.add_person sex=Female && figure.add_person sex=Male");
		Right("en", "none", "add a dog and then a cat", "ACT figure.add_animal species=Dog && figure.add_animal species=Cat");
	}

	// ---------------- F-15: sunrise, 24:00, ranges
	[Fact]
	public void At_sunrise_the_sun_module_gives_the_time_for_the_place_and_the_day()
	{
		EvalResult r = Run("en", "site", "show the sun at sunrise on 21 december", "ACT sun.set date=2026-12-21");
		Assert.True(r.Right, r.Why);
		IntentCall call = r.Parse.Calls.Single();
		Assert.True(call.Has("time"), "sunrise was dropped: " + call);
		// Bern (46.95 N, 7.45 E) on 2026-12-21: sunrise about 08:13 local time (CET), within a few minutes
		TimeSpan t = TimeSpan.Parse(call.Slots["time"]);
		Assert.InRange(t.TotalMinutes, 8 * 60 + 8, 8 * 60 + 18);
		Assert.Contains(call.Assumptions, a => a.En.Contains("Sunrise") && a.En.Contains("Bern"));
		Assert.Contains(call.Assumptions, a => a.Fr.Contains("lever du soleil"));
	}

	[Fact]
	public void The_time_of_sunset_depends_on_the_place_and_the_season()
	{
		IntentCall bern = Engine.Parse("set the sun at sunset on 21 june", IntentEval.Context("site", Lang.En)).Calls.Single();
		IntentCall bernWinter = Engine.Parse("set the sun at sunset on 21 december", IntentEval.Context("site", Lang.En)).Calls.Single();
		Assert.InRange(TimeSpan.Parse(bern.Slots["time"]).TotalMinutes, 21 * 60 + 24, 21 * 60 + 34);
		Assert.InRange(TimeSpan.Parse(bernWinter.Slots["time"]).TotalMinutes, 16 * 60 + 40, 16 * 60 + 52);
		// another place, written in the sentence, wins over the document's place
		IntentCall nairobi = Engine.Parse("set the sun at sunset on 21 june in Nairobi, Kenya", IntentEval.Context("site", Lang.En)).Calls.Single();
		Assert.InRange(TimeSpan.Parse(nairobi.Slots["time"]).TotalMinutes, 18 * 60 + 25, 18 * 60 + 40);
	}

	[Fact]
	public void Sunrise_without_a_place_or_after_sunset_asks()
	{
		Right("en", "none", "set the sun at sunrise", "ASK");
		Right("en", "site", "show the sun after sunset", "ASK");
		Right("fr", "none", "mets le soleil au lever du soleil", "ASK");
	}

	[Fact]
	public void Sunrise_where_the_sun_does_not_rise_asks_instead_of_inventing_a_time()
	{
		// Longyearbyen (78.2 N) on 21 December: polar night
		ParseResult r = Engine.Parse("set the sun at sunrise on 21 december in Longyearbyen", IntentEval.Context("none", Lang.En));
		Assert.Equal(Decision.Ask, r.Decision);
		Assert.Contains("polar", r.Question.Text.En);
	}

	[Theory]
	[InlineData("en", "set the sun at 24:00", "2026-03-16")]
	[InlineData("en", "set the sun at 24:00 on 21 june", "2026-06-22")]
	[InlineData("fr", "mets le soleil à 24 h le 21 juin", "2026-06-22")]
	[InlineData("en", "set the sun at 24:00 on 31 december", "2026-12-31")]
	public void Twenty_four_hundred_is_midnight_at_the_end_of_the_day(string lang, string text, string baseDate)
	{
		IntentCall call = Engine.Parse(text, IntentEval.Context("site", lang == "fr" ? Lang.Fr : Lang.En)).Calls.Single();
		Assert.Equal("00:00", call.Slots["time"]);
		DateTime expected = DateTime.ParseExact(baseDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
		if (text.Contains("31 december"))
		{
			expected = expected.AddDays(1);
		}
		Assert.Equal(expected.ToString("yyyy-MM-dd"), call.Slots["date"]);
		Assert.Contains(call.Assumptions, a => a.En.Contains("24:00"));
	}

	[Theory]
	[InlineData("en", "none", "add a crowd of 20-30 people", "ACT figure.add_crowd count=25")]
	[InlineData("fr", "none", "ajoute une foule de 20-30 personnes", "ACT figure.add_crowd count=25")]
	[InlineData("en", "none", "add 2-3 people", "ASK")]
	[InlineData("en", "none", "plant 2-3 trees", "ASK")]
	[InlineData("en", "person", "make him 20-30 percent taller", "ACT figure.edit height.scale=1.25")]
	public void A_range_is_read_as_its_middle_with_a_stated_assumption_or_asks_when_the_middle_is_not_whole(string lang, string ctx, string text, string expected)
	{
		EvalResult r = Run(lang, ctx, text, expected);
		Assert.True(r.Right, text + " -> " + r.Why);
		if (expected.StartsWith("ACT", StringComparison.Ordinal))
		{
			Assert.Contains(r.Parse.Calls.Single().Assumptions, a => a.En.Contains("range"));
		}
	}

	[Fact]
	public void Coordinates_keep_their_minus_signs()
	{
		Right("en", "none", "go to -33.0472, -71.6127", "ACT place.locate place=-33.0472, -71.6127");
		Right("en", "none", "zoom to -1.2864, 36.8172", "ACT place.locate place=-1.2864, 36.8172");
		Right("fr", "none", "zoome sur -33,0472 ; -71,6127", "ACT place.locate place=-33.0472, -71.6127");
	}

	// ---------------- the new held-out set (round 2): frozen, not run here
	public const string EnglishSha256 = "15c72d9f17e2d53d38e7eb9232efc33bc2d8cf2f002b19d375e1da3f711e261a";

	public const string FrenchSha256 = "6b1117caab99b3d6414d5993093c7e10639d51ae73e736d5ce22f538af9b63c5";

	private static string Hash(string rel)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return string.Concat(sha.ComputeHash(File.ReadAllBytes(IntentEval.Source(rel))).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
		}
	}

	[Fact]
	public void The_round_two_held_out_sets_are_frozen_well_formed_and_new()
	{
		Assert.Equal(EnglishSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout2_en.txt"));
		Assert.Equal(FrenchSha256, Hash("tests/Terra.Tests.Unit/Intent/Data/heldout2_fr.txt"));
		List<EvalCase> en = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout2_en.txt", "en");
		List<EvalCase> fr = IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout2_fr.txt", "fr");
		Assert.True(en.Count + fr.Count >= 100, "round two has " + (en.Count + fr.Count) + " phrases");
		Assert.True(en.Count >= 50 && fr.Count >= 50);
		foreach (EvalCase c in en.Concat(fr))
		{
			Assert.Matches("^(ACT|ASK|NOP|NA)\\b", c.Expected);
		}
		// none of the round-two phrases is a phrase of the dev sets or of round one: they are new
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string f in new[] { "dev_en.txt", "dev_fr.txt", "heldout_en.txt", "heldout_fr.txt" })
		{
			foreach (EvalCase c in IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/" + f, f.Contains("_fr") ? "fr" : "en"))
			{
				seen.Add(c.Text.Trim());
			}
		}
		foreach (EvalCase c in en.Concat(fr))
		{
			Assert.DoesNotContain(c.Text.Trim(), seen);
		}
	}

	/// <summary>The one run of round two: only when INTENT_HELDOUT2_OUT names a file; the result is recorded in docs/INTENT_HELDOUT.md. Not part of the normal run.</summary>
	[Fact]
	public void Write_round_two_report_when_asked()
	{
		string outPath = Environment.GetEnvironmentVariable("INTENT_HELDOUT2_OUT");
		if (string.IsNullOrEmpty(outPath))
		{
			return;
		}
		IntentEngine engine = new IntentEngine();
		List<EvalResult> en = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout2_en.txt", "en"), engine);
		List<EvalResult> fr = IntentEval.RunAll(IntentEval.Load("tests/Terra.Tests.Unit/Intent/Data/heldout2_fr.txt", "fr"), engine);
		File.WriteAllText(outPath, IntentEval.Summary("HELD-OUT ROUND 2 EN", en, true) + IntentEval.Summary("HELD-OUT ROUND 2 FR", fr, true));
	}
}
