using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

public class NumberNotationTests
{
	private static List<Quantity> Q(string text, Lang lang = Lang.En) => QuantityFinder.Find(Tokenizer.Tokenize(text, lang));

	[Theory]
	[InlineData("1,000 m", Lang.En, 1000.0)]
	[InlineData("1,234,567 m", Lang.En, 1234567.0)]
	[InlineData("1 000 m", Lang.Fr, 1000.0)]
	[InlineData("1\u00A0000 m", Lang.Fr, 1000.0)]
	[InlineData("2\u202F500 m", Lang.Fr, 2500.0)]
	[InlineData("12,5 m", Lang.Fr, 12.5)]
	[InlineData("12,5 m", Lang.En, 12.5)]
	[InlineData("12.5 m", Lang.Fr, 12.5)]
	[InlineData("0.500 m", Lang.En, 0.5)]
	[InlineData("0,500 m", Lang.Fr, 0.5)]
	[InlineData("1,234.56 m", Lang.En, 1234.56)]
	[InlineData("1.234,56 m", Lang.Fr, 1234.56)]
	[InlineData("1 234,56 m", Lang.Fr, 1234.56)]
	[InlineData("1.234.567 m", Lang.Fr, 1234567.0)]
	[InlineData("7 m", Lang.En, 7.0)]
	public void Numbers_are_read_with_the_separators_of_both_languages(string text, Lang lang, double metres)
	{
		List<Quantity> q = Q(text, lang);
		Assert.Single(q);
		Assert.False(q[0].Ambiguous);
		Assert.Equal(metres, q[0].Si, 6);
		Assert.Equal(UnitKind.Length, q[0].Kind);
	}

	[Theory]
	[InlineData("1.500 m", Lang.En, 1.5, 1500.0)]
	[InlineData("1.500 m", Lang.Fr, 1500.0, 1.5)]
	[InlineData("1,500 m", Lang.Fr, 1.5, 1500.0)]
	public void A_notation_that_can_mean_two_things_is_reported_never_guessed_silently(string text, Lang lang, double first, double second)
	{
		List<Quantity> q = Q(text, lang);
		Assert.True(q[0].Ambiguous);
		Assert.Equal(first, q[0].Si, 6);
		Assert.Equal(second, q[0].AlternativeSi, 6);
	}

	[Fact]
	public void English_thousands_with_a_comma_are_not_ambiguous()
	{
		Assert.False(Q("1,500 trees", Lang.En)[0].Ambiguous);
		Assert.Equal(1500.0, Q("1,500 trees", Lang.En)[0].Value, 6);
	}

	[Theory]
	[InlineData("twenty", 20)]
	[InlineData("twenty-five", 25)]
	[InlineData("twenty five", 25)]
	[InlineData("one hundred and twenty", 120)]
	[InlineData("two thousand five hundred", 2500)]
	[InlineData("thirteen", 13)]
	[InlineData("a dozen", 12)]
	[InlineData("a hundred", 100)]
	public void English_number_words(string text, double value)
	{
		List<Quantity> q = Q(text + " trees");
		Assert.Single(q);
		Assert.Equal(value, q[0].Value);
		Assert.True(q[0].Spelled);
	}

	[Theory]
	[InlineData("vingt", 20)]
	[InlineData("vingt-cinq", 25)]
	[InlineData("vingt et un", 21)]
	[InlineData("soixante-dix", 70)]
	[InlineData("soixante-quinze", 75)]
	[InlineData("soixante et onze", 71)]
	[InlineData("quatre-vingts", 80)]
	[InlineData("quatre-vingt-dix", 90)]
	[InlineData("quatre-vingt-douze", 92)]
	[InlineData("deux cent cinquante", 250)]
	[InlineData("mille deux cents", 1200)]
	[InlineData("une douzaine", 12)]
	[InlineData("trente", 30)]
	public void French_number_words(string text, double value)
	{
		List<Quantity> q = Q(text + " arbres", Lang.Fr);
		Assert.Single(q);
		Assert.Equal(value, q[0].Value);
	}

	[Fact]
	public void The_article_is_not_a_number_unless_a_unit_follows()
	{
		Assert.Empty(Q("add a dog"));
		Assert.Empty(Q("ajoute un chien", Lang.Fr));
		Assert.Single(Q("make it one metre taller"));
		Assert.Equal(1.0, Q("make it one metre taller")[0].Si);
		Assert.Equal(1.0, Q("rends-le un mètre plus haut", Lang.Fr)[0].Si);
	}

	[Theory]
	[InlineData("6 ft", 1.8288)]
	[InlineData("6 feet", 1.8288)]
	[InlineData("5 ft 10 in", 1.778)]
	[InlineData("5 ft 10", 1.778)]
	[InlineData("5 feet 10 inches", 1.778)]
	[InlineData("5'10\"", 1.778)]
	[InlineData("6'2", 1.8796)]
	[InlineData("5 pieds 10 pouces", 1.778)]
	[InlineData("6 pieds", 1.8288)]
	[InlineData("1 m 80", 1.8)]
	[InlineData("180 cm", 1.8)]
	[InlineData("1800 mm", 1.8)]
	[InlineData("2 yards", 1.8288)]
	[InlineData("3 inches", 0.0762)]
	[InlineData("1 km", 1000.0)]
	[InlineData("2 mètres", 2.0)]
	public void Lengths_with_feet_and_inches_become_exact_metres(string text, double metres)
	{
		List<Quantity> q = Q(text, text.Contains("pied") || text.Contains("mètre") ? Lang.Fr : Lang.En);
		Assert.Single(q);
		Assert.Equal(UnitKind.Length, q[0].Kind);
		Assert.Equal(metres, q[0].Si, 6);
	}

	[Theory]
	[InlineData("20 percent", 20.0, UnitKind.Percent)]
	[InlineData("20%", 20.0, UnitKind.Percent)]
	[InlineData("20 %", 20.0, UnitKind.Percent)]
	[InlineData("20 per cent", 20.0, UnitKind.Percent)]
	[InlineData("20 pour cent", 20.0, UnitKind.Percent)]
	[InlineData("45 degrees", 45.0, UnitKind.Angle)]
	[InlineData("45°", 45.0, UnitKind.Angle)]
	[InlineData("45 degrés", 45.0, UnitKind.Angle)]
	[InlineData("2 years", 2.0, UnitKind.Duration)]
	[InlineData("6 months", 0.5, UnitKind.Duration)]
	[InlineData("35 ans", 35.0, UnitKind.Duration)]
	[InlineData("6 mois", 0.5, UnitKind.Duration)]
	[InlineData("70 year old", 70.0, UnitKind.Duration)]
	public void Percent_angle_and_age_units(string text, double si, UnitKind kind)
	{
		List<Quantity> q = Q(text, text.Contains("ans") || text.Contains("mois") || text.Contains("pour") || text.Contains("degrés") ? Lang.Fr : Lang.En);
		Assert.Single(q);
		Assert.Equal(kind, q[0].Kind);
		Assert.Equal(si, q[0].Si, 6);
	}

	[Fact]
	public void The_unit_conversion_factors_are_exact()
	{
		Assert.Equal(0.3048, UnitTable.MetresPerFoot);
		Assert.Equal(0.0254, UnitTable.MetresPerInch);
		Assert.Equal(0.9144, UnitTable.MetresPerYard);
	}

	[Fact]
	public void Formatting_and_parsing_never_depend_on_the_computers_culture()
	{
		CultureInfo old = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
			Assert.Equal(1234.5, Q("1,234.5 m")[0].Si, 6);
			Assert.Equal("1.5", TextTools.Num(1.5));
			IntentEngine e = new IntentEngine();
			ParseResult r = e.Parse("add a man 1.80 m tall", new IntentContext { Today = new DateTime(2026, 3, 15) });
			Assert.Equal("1.8", r.Calls[0].Slots["height"]);
		}
		finally
		{
			CultureInfo.CurrentCulture = old;
		}
	}
}

public class TimeAndDateTests
{
	private static readonly DateTime Today = new DateTime(2026, 3, 15);

	private static List<ClockReading> Clocks(string text, Lang lang = Lang.En) => Temporal.FindClocks(Tokenizer.Tokenize(text, lang), lang);

	private static List<DateReading> Dates(string text, Lang lang = Lang.En) => Temporal.FindDates(Tokenizer.Tokenize(text, lang), Today, lang);

	[Theory]
	[InlineData("5.30 pm", 17 * 60 + 30)]
	[InlineData("5:30pm", 17 * 60 + 30)]
	[InlineData("5:30 PM", 17 * 60 + 30)]
	[InlineData("5 pm", 17 * 60)]
	[InlineData("5pm", 17 * 60)]
	[InlineData("12 pm", 12 * 60)]
	[InlineData("12 am", 0)]
	[InlineData("12:15 am", 15)]
	[InlineData("9 am", 9 * 60)]
	[InlineData("17:30", 17 * 60 + 30)]
	[InlineData("00:00", 0)]
	[InlineData("noon", 12 * 60)]
	[InlineData("midnight", 0)]
	[InlineData("5 o'clock in the evening", 17 * 60)]
	[InlineData("7 in the morning", 7 * 60)]
	[InlineData("3 in the afternoon", 15 * 60)]
	[InlineData("half past 4 in the afternoon", 16 * 60 + 30)]
	[InlineData("quarter to 6 pm", 17 * 60 + 45)]
	[InlineData("quarter past 7 in the evening", 19 * 60 + 15)]
	[InlineData("6.30 p.m.", 18 * 60 + 30)]
	public void English_times(string text, int minutes)
	{
		string t = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d)\s*([ap])\.\s?m\.?", m => m.Groups[1].Value + "m", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		List<ClockReading> c = Clocks("at " + t);
		Assert.Single(c);
		Assert.False(c[0].NeedsMeridiem);
		Assert.False(c[0].Impossible);
		Assert.Equal(minutes, c[0].Minutes);
	}

	[Theory]
	[InlineData("17h30", 17 * 60 + 30)]
	[InlineData("17 h 30", 17 * 60 + 30)]
	[InlineData("17 heures", 17 * 60)]
	[InlineData("9 h du matin", 9 * 60)]
	[InlineData("5 heures du soir", 17 * 60)]
	[InlineData("4 heures et demie de l'après-midi", 16 * 60 + 30)]
	[InlineData("6 heures moins le quart du soir", 17 * 60 + 45)]
	[InlineData("7 heures et quart du soir", 19 * 60 + 15)]
	[InlineData("midi", 12 * 60)]
	[InlineData("midi et demi", 12 * 60 + 30)]
	[InlineData("minuit", 0)]
	[InlineData("14 h 45", 14 * 60 + 45)]
	public void French_times(string text, int minutes)
	{
		List<ClockReading> c = Clocks("à " + text, Lang.Fr);
		Assert.Single(c);
		Assert.False(c[0].NeedsMeridiem);
		Assert.Equal(minutes, c[0].Minutes);
	}

	[Theory]
	[InlineData("at 5.30", 5, 30)]
	[InlineData("at 5:30", 5, 30)]
	[InlineData("at 9 o'clock", 9, 0)]
	public void A_time_without_morning_or_evening_asks(string text, int h12, int minute)
	{
		List<ClockReading> c = Clocks(text);
		Assert.Single(c);
		Assert.True(c[0].NeedsMeridiem);
		Assert.Equal(h12, c[0].Hour12);
		Assert.Equal(minute, c[0].Minute);
	}

	[Fact]
	public void French_hours_without_a_marker_ask_too()
	{
		Assert.True(Clocks("à 9 h", Lang.Fr)[0].NeedsMeridiem);
		Assert.True(Clocks("à 5 heures", Lang.Fr)[0].NeedsMeridiem);
		Assert.False(Clocks("à 13 h", Lang.Fr)[0].NeedsMeridiem);
	}

	[Theory]
	[InlineData("25:70")]
	[InlineData("24:30")]
	[InlineData("9:99 am")]
	public void Impossible_times_are_flagged(string text)
	{
		List<ClockReading> c = Clocks("at " + text);
		Assert.Single(c);
		Assert.True(c[0].Impossible);
	}

	[Theory]
	[InlineData("June 21", 2026, 6, 21)]
	[InlineData("21 June", 2026, 6, 21)]
	[InlineData("the 3rd of April", 2026, 4, 3)]
	[InlineData("March 3rd, 2027", 2027, 3, 3)]
	[InlineData("2026-07-04", 2026, 7, 4)]
	[InlineData("21/06/2026", 2026, 6, 21)]
	[InlineData("12/25/2026", 2026, 12, 25)]
	[InlineData("tomorrow", 2026, 3, 16)]
	[InlineData("today", 2026, 3, 15)]
	[InlineData("yesterday", 2026, 3, 14)]
	public void English_dates(string text, int y, int m, int d)
	{
		List<DateReading> r = Dates("on " + text);
		Assert.Single(r);
		Assert.True(r[0].HasDate);
		Assert.False(r[0].Ambiguous);
		Assert.Equal(new DateTime(y, m, d), r[0].Date);
	}

	[Theory]
	[InlineData("le 21 juin", 2026, 6, 21)]
	[InlineData("1er mars", 2026, 3, 1)]
	[InlineData("le 3 avril 2027", 2027, 4, 3)]
	[InlineData("le 25/12/2026", 2026, 12, 25)]
	[InlineData("le 03/04/2026", 2026, 4, 3)]
	[InlineData("demain", 2026, 3, 16)]
	[InlineData("après-demain", 2026, 3, 17)]
	[InlineData("hier", 2026, 3, 14)]
	[InlineData("aujourd'hui", 2026, 3, 15)]
	public void French_dates(string text, int y, int m, int d)
	{
		List<DateReading> r = Dates(text, Lang.Fr);
		Assert.Single(r);
		Assert.Equal(new DateTime(y, m, d), r[0].Date);
		Assert.False(r[0].Ambiguous);
	}

	[Fact]
	public void An_English_date_that_could_be_day_first_or_month_first_is_ambiguous()
	{
		DateReading r = Dates("03/04/2026")[0];
		Assert.True(r.Ambiguous);
		Assert.Equal(new DateTime(2026, 3, 4), r.Date);
		Assert.Equal(new DateTime(2026, 4, 3), r.Alternative);
		Assert.False(Dates("13/04/2026")[0].Ambiguous);
		Assert.False(Dates("05/05/2026")[0].Ambiguous);
	}

	[Fact]
	public void The_32nd_of_a_month_is_not_a_date()
	{
		Assert.Empty(Dates("on June 32"));
		Assert.False(Dates("on February 30").Single().HasDate);
	}

	[Fact]
	public void Solstices_follow_the_hemisphere_and_the_local_date()
	{
		List<DateReading> r = Dates("the summer solstice");
		Assert.True(r[0].SeasonalEvent);
		Assert.Equal("summer", r[0].Season);
		Assert.Equal(SolarTermOf("june"), Temporal.TermFor("summer", true, true));
		Assert.Equal(SolarTermOf("december"), Temporal.TermFor("summer", true, false));
		Assert.Equal(SolarTermOf("december"), Temporal.TermFor("winter", true, true));
		Assert.Equal(SolarTermOf("march"), Temporal.TermFor("spring", false, true));
		Assert.Equal(SolarTermOf("september"), Temporal.TermFor("spring", false, false));
		// the instant is the same everywhere; the calendar date depends on the zone: Kyoto is already on 22 December
		Assert.Equal(new DateTime(2026, 12, 21), Temporal.TermDate(2026, Terra.Sun.SolarTerm.DecemberSolstice, 46.95, 7.45));
		Assert.Equal(new DateTime(2026, 12, 22), Temporal.TermDate(2026, Terra.Sun.SolarTerm.DecemberSolstice, 35.01, 135.77));
		Assert.Equal(new DateTime(2026, 6, 21), Temporal.TermDate(2026, Terra.Sun.SolarTerm.JuneSolstice, -33.05, -71.6));
	}

	private static Terra.Sun.SolarTerm SolarTermOf(string month)
	{
		switch (month)
		{
		case "march":
			return Terra.Sun.SolarTerm.MarchEquinox;
		case "june":
			return Terra.Sun.SolarTerm.JuneSolstice;
		case "september":
			return Terra.Sun.SolarTerm.SeptemberEquinox;
		default:
			return Terra.Sun.SolarTerm.DecemberSolstice;
		}
	}
}

public class RelativeQuantityTests
{
	private static List<RelativeChange> R(string text, Lang lang = Lang.En)
	{
		List<Tok> t = Tokenizer.Tokenize(text, lang);
		return RelativeFinder.Find(t, QuantityFinder.Find(t));
	}

	[Theory]
	[InlineData("2 years older", Dim.Age, RelMode.Add, 2.0)]
	[InlineData("5 years younger", Dim.Age, RelMode.Add, -5.0)]
	[InlineData("20 percent taller", Dim.Height, RelMode.Scale, 1.2)]
	[InlineData("20 percent shorter", Dim.Height, RelMode.Scale, 0.8)]
	[InlineData("10 cm shorter", Dim.Height, RelMode.Add, -0.1)]
	[InlineData("2 inches taller", Dim.Height, RelMode.Add, 0.0508)]
	[InlineData("older by 4 years", Dim.Age, RelMode.Add, 4.0)]
	[InlineData("taller by 5 cm", Dim.Height, RelMode.Add, 0.05)]
	[InlineData("twice as old", Dim.Age, RelMode.Scale, 2.0)]
	[InlineData("half as tall", Dim.Height, RelMode.Scale, 0.5)]
	[InlineData("three times as tall", Dim.Height, RelMode.Scale, 3.0)]
	[InlineData("twice the height", Dim.Height, RelMode.Scale, 2.0)]
	[InlineData("50 percent bigger", Dim.Size, RelMode.Scale, 1.5)]
	[InlineData("20 percent smaller", Dim.Size, RelMode.Scale, 0.8)]
	[InlineData("lower by 2 m", Dim.Height, RelMode.Add, -2.0)]
	public void English_relative_quantities(string text, Dim dim, RelMode mode, double value)
	{
		List<RelativeChange> r = R(text);
		Assert.Single(r);
		Assert.Equal(dim, r[0].Dim);
		Assert.Equal(mode, r[0].Mode);
		Assert.Equal(value, r[0].Value, 6);
		Assert.False(r[0].NeedsValue);
		Assert.False(r[0].UnitMismatch);
	}

	[Theory]
	[InlineData("2 ans plus vieux", Dim.Age, RelMode.Add, 2.0)]
	[InlineData("5 ans plus jeune", Dim.Age, RelMode.Add, -5.0)]
	[InlineData("20 % plus grand", Dim.Size, RelMode.Scale, 1.2)]
	[InlineData("20 % plus petit", Dim.Size, RelMode.Scale, 0.8)]
	[InlineData("10 cm plus petit", Dim.Size, RelMode.Add, -0.1)]
	[InlineData("plus âgé de 4 ans", Dim.Age, RelMode.Add, 4.0)]
	[InlineData("plus grande de 5 cm", Dim.Size, RelMode.Add, 0.05)]
	[InlineData("deux fois plus âgé", Dim.Age, RelMode.Scale, 2.0)]
	[InlineData("deux fois moins grand", Dim.Size, RelMode.Scale, 0.5)]
	[InlineData("2 ans de plus", Dim.Age, RelMode.Add, 2.0)]
	[InlineData("vieillis de 3 ans", Dim.Age, RelMode.Add, 3.0)]
	[InlineData("baisse de 2 m", Dim.Height, RelMode.Add, -2.0)]
	public void French_relative_quantities(string text, Dim dim, RelMode mode, double value)
	{
		List<RelativeChange> r = R(text, Lang.Fr);
		Assert.Single(r);
		Assert.Equal(dim, r[0].Dim);
		Assert.Equal(mode, r[0].Mode);
		Assert.Equal(value, r[0].Value, 6);
	}

	[Fact]
	public void A_comparative_without_an_amount_needs_one()
	{
		Assert.True(R("older")[0].NeedsValue);
		Assert.True(R("plus grand", Lang.Fr)[0].NeedsValue);
	}

	[Fact]
	public void A_unit_that_does_not_fit_the_word_is_flagged()
	{
		Assert.True(R("2 years taller")[0].UnitMismatch);
		Assert.True(R("5 cm older")[0].UnitMismatch);
		Assert.True(R("20 taller")[0].UnitMissing);
	}

	[Fact]
	public void The_absolute_form_is_not_taken_for_a_relative_one()
	{
		Assert.Empty(R("set the height to 25 m"));
		Assert.Empty(R("raise the height to 25 m"));
		Assert.Empty(R("make it 1.8 m tall"));
	}
}

public class NegationTests
{
	private static ParseResult P(string text, string ctx = "none") => new IntentEngine().Parse(text, IntentEval.Context(ctx, TextTools.Detect(text, Lang.En)));

	[Theory]
	[InlineData("don't add a dog")]
	[InlineData("do not add a dog")]
	[InlineData("never add a dog")]
	[InlineData("please do not add a dog")]
	[InlineData("I don't want a dog")]
	[InlineData("I would rather not have a dog")]
	[InlineData("stop adding dogs")]
	[InlineData("no dogs please")]
	[InlineData("n'ajoute pas de chien")]
	[InlineData("ne plante jamais d'arbres")]
	[InlineData("je ne veux pas de chien")]
	[InlineData("pas de chien s'il te plait")]
	[InlineData("arrête d'ajouter des chiens")]
	[InlineData("je préfère ne pas avoir de chien")]
	[InlineData("sans rien ajouter")]
	public void A_refusal_is_never_carried_out_as_if_it_were_a_request(string text)
	{
		ParseResult r = P(text);
		Assert.Equal(Decision.Nothing, r.Decision);
		Assert.Empty(r.Calls);
	}

	[Theory]
	[InlineData("stop the irrigation", "lawn")]
	[InlineData("arrête l'arrosage", "lawn")]
	[InlineData("n'importe quel chien", "none")]
	public void Words_that_look_like_a_refusal_but_are_not_are_not_treated_as_one(string text, string ctx)
	{
		Assert.False(Negation.IsProhibition(IntentParser.BuildClause(Tokenizer.Tokenize(text, TextTools.Detect(text, Lang.En)), Lang.En, new IntentContext(), 0), out int cue));
	}

	[Theory]
	[InlineData("add a man without a hat", "hat", "None")]
	[InlineData("add a woman with no glasses", "glasses", "false")]
	[InlineData("ajoute un homme sans chapeau", "hat", "None")]
	[InlineData("ajoute une femme sans lunettes", "glasses", "false")]
	public void Without_and_sans_before_an_accessory_set_it_off(string text, string slot, string value)
	{
		ParseResult r = P(text);
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Equal(value, r.Calls[0].Slots[slot]);
	}

	[Fact]
	public void An_exclusion_removes_a_choice_without_cancelling_the_request()
	{
		ParseResult r = P("add a dog, not a cat");
		Assert.Equal("Dog", r.Calls.Single().Slots["species"]);
		ParseResult tree = P("plant a tree but not an oak");
		Assert.Equal(Decision.Ask, tree.Decision);
		Assert.Equal("which-species", tree.Question.Id);
	}

	[Fact]
	public void A_negated_clause_beside_a_real_one_leaves_the_real_one()
	{
		ParseResult r = P("don't make her older, make her taller by 5 cm", "person");
		Assert.Equal(Decision.Act, r.Decision);
		Assert.Single(r.Calls);
		Assert.True(r.Calls[0].Slots.ContainsKey("height.add"));
		Assert.False(r.Calls[0].Slots.ContainsKey("age.add"));
		Assert.NotEmpty(r.Notes);
	}

	[Fact]
	public void A_negation_the_operation_did_not_use_prevents_a_confident_answer()
	{
		ParseResult r = P("make the wall red brick not concrete", "wall");
		Assert.NotEqual(Band.Confident, r.Band);
	}

	[Fact]
	public void Never_mind_is_not_a_refusal_it_is_the_cancel_request()
	{
		ParseResult r = P("never mind");
		Assert.Equal("meta.cancel", r.Calls.Single().Operation);
	}
}
