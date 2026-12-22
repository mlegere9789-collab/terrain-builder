using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Sun;

namespace Terra.Intent;

/// <summary>A place named in a request, found offline: coordinates, plus codes, or a name from the built-in list of places.</summary>
public sealed class FoundPlace
{
	public string Text = "";

	public int First;

	public int Last;

	public double Latitude;

	public double Longitude;

	public string Label = "";
}

internal static class PlaceFinder
{
	private static readonly HashSet<string> Starters = new HashSet<string>(StringComparer.Ordinal)
	{
		"in", "at", "for", "to", "near", "around", "of", "from", "a", "au", "aux", "pour", "de", "d", "sur", "vers", "pres", "autour", "chez", "dans", "go", "va", "vas", "locate", "localise", "zoom", "zoome", "show", "montre", "load", "charge", "find", "trouve", "terrain", "toward", "towards", "dans", "me", "moi", "cover", "covers", "covering", "couvrent", "couvre", "couvrant", "have", "has", "ont", "existent", "exist"
	};

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>Finds a place after one of the words that introduce places, preferring the longest name.</summary>
	public static FoundPlace Find(Clause c, int from = 0)
	{
		for (int i = Math.Max(0, from); i < c.Toks.Count; i++)
		{
			Tok t = c.Toks[i];
			if (c.Consumed.Contains(i))
			{
				continue;
			}
			// coordinates with hemisphere letters: 33.0472 S, 71.6127 W (O is the French west)
			if (t.Kind == TokKind.Number && !t.Num.Ambiguous && TryHemispheres(c, i, out FoundPlace hemi))
			{
				return hemi;
			}
			// coordinates: 47.37, 8.54  or  47,37 ; 8,54
			int latNum = i;
			bool latNeg = t.Kind == TokKind.Symbol && t.Raw == "-" && i + 1 < c.Toks.Count && c.Toks[i + 1].Kind == TokKind.Number && c.Toks[i + 1].Start == t.End && (i == 0 || c.Toks[i - 1].End != t.Start);
			if (latNeg)
			{
				latNum = i + 1;
			}
			if (c.Toks[latNum].Kind == TokKind.Number && latNum + 2 < c.Toks.Count && (c.Toks[latNum + 1].IsSym(",") || c.Toks[latNum + 1].IsSym(";")) && !c.Toks[latNum].Num.Ambiguous)
			{
				// a minus sign belongs to the number (south and west are negative): -33.0472, -71.6127 (F-04)
				int lonNum = latNum + 2;
				bool lonNeg = c.Toks[lonNum].Kind == TokKind.Symbol && c.Toks[lonNum].Raw == "-" && lonNum + 1 < c.Toks.Count && c.Toks[lonNum + 1].Kind == TokKind.Number && c.Toks[lonNum + 1].Start == c.Toks[lonNum].End;
				if (lonNeg)
				{
					lonNum++;
				}
				if (c.Toks[lonNum].Kind == TokKind.Number)
				{
					double lat = (latNeg ? -1 : 1) * c.Toks[latNum].Num.Value, lon = (lonNeg ? -1 : 1) * c.Toks[lonNum].Num.Value;
					if (Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 && (c.Toks[latNum].Num.HasDecimals || c.Toks[lonNum].Num.HasDecimals))
					{
						return new FoundPlace { Text = lat.ToString("0.######", Inv) + ", " + lon.ToString("0.######", Inv), First = i, Last = lonNum, Latitude = lat, Longitude = lon, Label = lat.ToString("0.####", Inv) + ", " + lon.ToString("0.####", Inv) };
					}
				}
			}
			if (i == 0 || t.Kind != TokKind.Word || !Starters.Contains(c.Fold(i - 1)) && !(c.Toks[i - 1].IsSym(",") && false))
			{
				// a place may follow a verb or a preposition only
				if (!(i > 0 && c.Toks[i - 1].Kind == TokKind.Word && Starters.Contains(c.Fold(i - 1))))
				{
					continue;
				}
			}
			if (t.Kind == TokKind.Word && TimeOfDayWords.Contains(t.Fold))
			{
				// "at sunset" is a time, not a town of the list that happens to be called Sunset
				continue;
			}
			if (t.Kind != TokKind.Word || Clause.IsFiller(t.Fold) || Temporal.IsMonthWord(t.Fold) && !Lex.AdjSelected.Contains(t.Fold) && t.Fold != "mars" && t.Fold != "mar" || Lex.VerbStarters.Contains(t.Fold))
			{
				continue;
			}
			for (int len = Math.Min(6, c.Toks.Count - i); len >= 1; len--)
			{
				bool ok = true;
				for (int k = 0; k < len; k++)
				{
					Tok x = c.Toks[i + k];
					if (c.Consumed.Contains(i + k) || x.Kind == TokKind.Number || x.Kind == TokKind.Clock || x.Kind == TokKind.Date || (x.Kind == TokKind.Symbol && !x.IsSym(",") && !x.IsSym("'") && !x.IsSym("-")))
					{
						ok = false;
					}
					if (k == len - 1 && x.IsSym(","))
					{
						ok = false;
					}
					if (k > 0 && x.Kind == TokKind.Word && (x.Fold == "on" || x.Fold == "le" || x.Fold == "the" && false))
					{
						ok = false;
					}
				}
				if (!ok)
				{
					continue;
				}
				string text = Join(c.Toks, i, i + len - 1);
				if (PlaceParser.TryParse(text, out PlaceFix fix, out Msg error))
				{
					return new FoundPlace { Text = text, First = i, Last = i + len - 1, Latitude = fix.Lat, Longitude = fix.Lon, Label = fix.Label };
				}
			}
		}
		return null;
	}

	/// <summary>Words that name a moment of the day: never the start of a place name, whatever the list of places holds (a town called Sunrise or Sunset is typed with its state).</summary>
	private static readonly HashSet<string> TimeOfDayWords = new HashSet<string>(StringComparer.Ordinal) { "sunrise", "sunset", "sunup", "sundown", "dawn", "dusk", "noon", "midday", "midnight", "twilight", "lever", "coucher", "aube", "crepuscule", "midi", "minuit" };

	private static int Hemisphere(Tok t, bool latitude)
	{
		if (t.Kind != TokKind.Word)
		{
			return 0;
		}
		switch (t.Fold)
		{
		case "n":
		case "north":
		case "nord":
			return latitude ? 1 : 0;
		case "s":
		case "south":
		case "sud":
			return latitude ? -1 : 0;
		case "e":
		case "east":
		case "est":
			return latitude ? 0 : 1;
		case "w":
		case "west":
		case "o":
		case "ouest":
			return latitude ? 0 : -1;
		}
		return 0;
	}

	/// <summary>"33.0472 S, 71.6127 W", "35,01 N 135,77 E", "33.0472°S, 71.6127°W": degrees followed by the letter of the hemisphere.</summary>
	private static bool TryHemispheres(Clause c, int i, out FoundPlace place)
	{
		place = null;
		int k = i + 1;
		if (k < c.Toks.Count && c.Toks[k].IsSym("\u00B0"))
		{
			k++;
		}
		if (k >= c.Toks.Count || c.Toks[k].Kind != TokKind.Word)
		{
			return false;
		}
		int latSign = Hemisphere(c.Toks[k], true);
		if (latSign == 0)
		{
			return false;
		}
		k++;
		if (k < c.Toks.Count && (c.Toks[k].IsSym(",") || c.Toks[k].IsSym(";")))
		{
			k++;
		}
		if (k >= c.Toks.Count || c.Toks[k].Kind != TokKind.Number || c.Toks[k].Num.Ambiguous)
		{
			return false;
		}
		int lonNum = k;
		k++;
		if (k < c.Toks.Count && c.Toks[k].IsSym("\u00B0"))
		{
			k++;
		}
		if (k >= c.Toks.Count)
		{
			return false;
		}
		int lonSign = Hemisphere(c.Toks[k], false);
		if (lonSign == 0)
		{
			return false;
		}
		double lat = latSign * c.Toks[i].Num.Value, lon = lonSign * c.Toks[lonNum].Num.Value;
		if (Math.Abs(lat) > 90 || Math.Abs(lon) > 180)
		{
			return false;
		}
		place = new FoundPlace { Text = lat.ToString("0.######", Inv) + ", " + lon.ToString("0.######", Inv), First = i, Last = k, Latitude = lat, Longitude = lon, Label = lat.ToString("0.####", Inv) + ", " + lon.ToString("0.####", Inv) };
		return true;
	}

	public static string Join(IList<Tok> toks, int first, int last)
	{
		System.Text.StringBuilder sb = new System.Text.StringBuilder();
		for (int i = first; i <= last; i++)
		{
			if (i > first && !toks[i].IsSym(",") && !(toks[i].Joined))
			{
				sb.Append(' ');
			}
			else if (toks[i].Joined)
			{
				sb.Append('-');
			}
			sb.Append(toks[i].Raw);
		}
		return sb.ToString();
	}
}

internal static class SunReader
{
	public static readonly string[] QueryWords = { "when", "where", "what", "how", "which", "quand", "ou", "quel", "quelle", "quels", "combien", "comment", "a", "whats" };

	public static bool IsQuestion(Clause c)
	{
		if (c.Toks.Count == 0)
		{
			return false;
		}
		string first = c.Fold(0);
		return first == "when" || first == "where" || first == "what" || first == "how" || first == "which" || first == "quand" || first == "ou" || first == "quel" || first == "quelle" || first == "combien" || first == "comment" || first == "a" && c.Fold(1) == "quelle" || first == "at" && c.Fold(1) == "what" || c.Fold(0) == "tell" && false;
	}

	/// <summary>Reads the places, clocks and dates of a sun request. Returns a question when something cannot be decided.</summary>
	public sealed class Reading
	{
		public string Date = "";

		public string DateFrom = "";

		public string DateTo = "";

		public string Time = "";

		public FoundPlace Place;

		public Question Question;

		/// <summary>What was assumed (24:00 as 00:00 of the next day, the time of sunrise at the place ...), shown with the plan.</summary>
		public List<Bilingual> Notes = new List<Bilingual>();
	}

	/// <summary>"sunrise", "sunset", "solar noon" (and the French lever / coucher du soleil, midi solaire) named as a moment: "", "sunrise", "sunset" or "noon".</summary>
	public static string EventWord(Clause c)
	{
		if (c.Has("sunrise") || c.HasPhrase("lever du soleil") || c.HasPhrase("au lever") || c.HasPhrase("sun rise") || c.HasPhrase("sunup"))
		{
			return "sunrise";
		}
		if (c.Has("dawn", "daybreak", "aube") || c.HasPhrase("first light") || c.HasPhrase("premiere lumiere") || c.HasPhrase("point du jour"))
		{
			return "dawn";
		}
		if (c.Has("dusk", "nightfall", "crepuscule") || c.HasPhrase("last light") || c.HasPhrase("tombee de la nuit") || c.HasPhrase("derniere lumiere"))
		{
			return "dusk";
		}
		if (c.Has("sunset", "sundown") || c.HasPhrase("coucher du soleil") || c.HasPhrase("au coucher") || c.HasPhrase("sun set") && !c.HasPhrase("set the sun"))
		{
			return "sunset";
		}
		if (c.HasPhrase("solar noon") || c.HasPhrase("midi solaire"))
		{
			return "noon";
		}
		return "";
	}

	/// <summary>A clock time that does not exist or happens twice at the place on that day (a clock change) is said in the plan (QC-8 m6).</summary>
	internal static void ClockChangeNotes(ParseEnv env, Reading r)
	{
		if (r.Time.Length == 0 || r.Date.Length == 0)
		{
			return;
		}
		double lat = r.Place != null ? r.Place.Latitude : env.Context.Latitude;
		double lon = r.Place != null ? r.Place.Longitude : env.Context.Longitude;
		if (double.IsNaN(lat) || double.IsNaN(lon))
		{
			return;
		}
		if (!DateTime.TryParseExact(r.Date + " " + r.Time, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime local))
		{
			return;
		}
		foreach (Msg m in SunMessages.LocalTimeWarnings(TimeZoneDb.Choose(lat, lon).Zone, local))
		{
			r.Notes.Add(OpHelp.FromMsg(m));
		}
	}

	/// <summary>The English and French names of a sun event, as a noun phrase that starts a sentence.</summary>
	internal static Bilingual EventName(string ev)
	{
		switch (ev)
		{
		case "sunrise":
			return new Bilingual("Sunrise", "Le lever du soleil");
		case "sunset":
			return new Bilingual("Sunset", "Le coucher du soleil");
		case "dawn":
			return new Bilingual("Dawn (the start of civil twilight, the sun 6 degrees below the horizon)", "L'aube (début du crépuscule civil, soleil à 6 degrés sous l'horizon)");
		case "dusk":
			return new Bilingual("Dusk (the end of civil twilight, the sun 6 degrees below the horizon)", "Le crépuscule (fin du crépuscule civil, soleil à 6 degrés sous l'horizon)");
		default:
			return new Bilingual("Solar noon", "Le midi solaire");
		}
	}

	/// <summary>Resolves "at sunrise" with the sun module for the place and the day (F-15). Returns a question when it cannot (no place, polar day or night, "after sunset"). <paramref name="forRender"/> words the note for a picture instead of the sun of the model.</summary>
	public static Question EventTime(Clause c, ParseEnv env, Reading r, string ev, out string time, bool forRender = false)
	{
		time = "";
		double lat = r.Place != null ? r.Place.Latitude : env.Context.Latitude;
		double lon = r.Place != null ? r.Place.Longitude : env.Context.Longitude;
		if (double.IsNaN(lat) || double.IsNaN(lon))
		{
			return Questions.Missing("which-place", "For which place? Give a city, for example Kyoto, or a latitude and longitude.", "Pour quel lieu ? Donnez une ville, par exemple Kyoto, ou une latitude et une longitude.");
		}
		if (c.Has("after", "before", "around", "apres", "avant", "vers") && !c.HasPhrase("vers le") )
		{
			return OpHelp.Choose("when-sun-offset", "At what time exactly? " + ev + " is a moment of the day that depends on the place; say \"at " + ev + "\" or give a clock time.", "À quelle heure exactement ? Le " + (ev == "sunrise" ? "lever" : ev == "sunset" ? "coucher" : "midi solaire") + " dépend du lieu ; dites « au " + (ev == "sunrise" ? "lever" : ev == "sunset" ? "coucher" : "midi solaire") + " » ou donnez une heure.");
		}
		DateTime date = r.Date.Length > 0 ? DateTime.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture) : env.Today.Date;
		Observer obs = Observer.At(lat, lon);
		ZoneChoice zc = TimeZoneDb.Choose(lat, lon);
		SunDay day = SunEvents.ForDay(obs, zc.Zone, date);
		SunEvent e = ev == "sunrise" ? day.Sunrise : ev == "sunset" ? day.Sunset : ev == "dawn" ? day.First(SunEventKind.CivilDawn) : ev == "dusk" ? day.First(SunEventKind.CivilDusk) : day.SolarNoon;
		if (e == null || ev != "noon" && (day.State == SunDayState.PolarDay || day.State == SunDayState.PolarNight))
		{
			bool night = day.State == SunDayState.PolarNight;
			Bilingual evName = EventName(ev);
			return OpHelp.Choose("no-sun-event", "On " + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " the sun " + (night ? "does not rise" : "does not set") + " at that place (polar " + (night ? "night" : "day") + "), so there is no " + ev + ". Give a clock time instead.", "Le " + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ", le soleil " + (night ? "ne se lève pas" : "ne se couche pas") + " à cet endroit (" + (night ? "nuit" : "jour") + " polaire), il n'y a donc pas de " + (ev == "sunrise" ? "lever" : ev == "sunset" ? "coucher" : ev == "dawn" ? "aube" : "crépuscule") + ". Donnez plutôt une heure.");
		}
		DateTime local = e.Local.AddSeconds(30);
		time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
		string place = r.Place != null ? r.Place.Text : (env.Context.SiteName ?? "");
		string d = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		Bilingual name = EventName(ev);
		r.Notes.Add(OpHelp.B(name.En + (place.Length > 0 ? " in " + place : "") + " on " + d + " is " + time + " local time (" + zc.Zone.Id + "); " + (forRender ? "the picture is made for that time." : "the sun is put there."), name.Fr + (place.Length > 0 ? " à " + place : "") + " le " + d + " est à " + time + " heure locale (" + zc.Zone.Id + ") ; " + (forRender ? "l'image est faite pour cette heure." : "le soleil est placé là.")));
		return null;
	}

	private static readonly HashSet<string> SizeOrLengthWords = new HashSet<string>(StringComparer.Ordinal)
	{
		"k", "p", "px", "s", "sec", "secs", "second", "seconds", "seconde", "secondes", "min", "mins", "minute", "minutes", "fps", "pixels", "pixel", "frames", "frame", "images", "image", "photogrammes"
	};

	/// <summary>A number with a unit that is a picture size or a length of time ("4k", "1080p", "10 seconds") is never a clock time (QC-8 M6).</summary>
	internal static bool IsSizeOrLength(Clause c, Quantity q)
	{
		int next = q.Last + 1;
		if (next >= c.Toks.Count)
		{
			return false;
		}
		if (c.Toks[next].Kind == TokKind.Word && SizeOrLengthWords.Contains(c.Toks[next].Fold))
		{
			return true;
		}
		return c.Toks[next].IsSym("-") && next + 1 < c.Toks.Count && c.Toks[next + 1].Kind == TokKind.Word && SizeOrLengthWords.Contains(c.Toks[next + 1].Fold);
	}

	public static Reading Read(Clause c, ParseEnv env, bool wantTime)
	{
		Reading r = new Reading();
		IntentContext ctx = env.Context;
		r.Place = PlaceFinder.Find(c);
		if (r.Place != null)
		{
			c.Consume(r.Place.First, r.Place.Last);
			if (r.Place.First > 0)
			{
				c.Consume(r.Place.First - 1, r.Place.First - 1);
			}
		}
		double lat = r.Place != null ? r.Place.Latitude : ctx.Latitude;
		double lon = r.Place != null ? r.Place.Longitude : ctx.Longitude;
		// times
		bool nextDay = false;
		List<ClockReading> clocks = c.Clocks.ToList();
		if (wantTime)
		{
			// a bare number after "to", "at", "à": a time of day without morning or evening
			foreach (Quantity q in c.Quantities)
			{
				if (q.Kind == UnitKind.None && q.IsInteger && q.Value >= 0 && q.Value <= 24 && q.First > 0 && !c.Consumed.Contains(q.First) && !IsSizeOrLength(c, q) && !clocks.Any(k => k.First <= q.First && k.Last >= q.Last) && !c.Dates.Any(d => d.First <= q.First && d.Last >= q.Last))
				{
					string p = c.Fold(q.First - 1);
					// "a" is the French "a" (at) only in a French sentence: "make a 10 second animation" has an article
					if (p == "to" || p == "at" || p == "a" && c.Lang == Lang.Fr || p == "vers" || p == "around")
					{
						clocks.Add(new ClockReading { First = q.First, Last = q.Last, NeedsMeridiem = true, Hour12 = (int)q.Value, Minute = 0 });
					}
				}
			}
		}
		if (clocks.Count > 1)
		{
			r.Question = OpHelp.Choose("which-time", "Two times were given. Which one do you want?", "Deux heures sont données. Laquelle voulez-vous ?");
			return r;
		}
		if (clocks.Count == 1)
		{
			ClockReading k = clocks[0];
			if (k.Impossible)
			{
				r.Question = Questions.Missing("impossible-time", "That time of day does not exist. Use a time from 00:00 to 23:59.", "Cette heure n'existe pas. Utilisez une heure de 00:00 à 23:59.");
				r.Question.Code = "E1105";
				return r;
			}
			if (k.NeedsMeridiem)
			{
				string t12 = k.Hour12.ToString(CultureInfo.InvariantCulture) + ":" + k.Minute.ToString("00", CultureInfo.InvariantCulture);
				r.Question = OpHelp.Choose("morning-or-evening", t12 + ": in the morning or in the evening?", t12 + " : du matin ou du soir ?",
					("am", t12 + " in the morning", t12 + " du matin", "time", ((k.Hour12 % 12) * 60 + k.Minute).ToString(CultureInfo.InvariantCulture)), ("pm", t12 + " in the evening", t12 + " du soir", "time", ((k.Hour12 % 12 + 12) * 60 + k.Minute).ToString(CultureInfo.InvariantCulture)));
				foreach (ChoiceOption o in r.Question.Options)
				{
					int mins = int.Parse(o.Set["time"], CultureInfo.InvariantCulture);
					o.Set["time"] = (mins / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (mins % 60).ToString("00", CultureInfo.InvariantCulture);
				}
				return r;
			}
			r.Time = k.Text;
			nextDay = k.NextDay;
			c.Consume(k.First, k.Last);
			if (k.First > 0 && (c.Fold(k.First - 1) == "at" || c.Fold(k.First - 1) == "to" || c.Fold(k.First - 1) == "a" || c.Fold(k.First - 1) == "vers"))
			{
				c.Consume(k.First - 1, k.First - 1);
			}
		}
		// dates
		List<DateReading> dates = c.Dates.ToList();
		List<string> resolved = new List<string>();
		foreach (DateReading d in dates)
		{
			DateTime date;
			if (d.SeasonalEvent)
			{
				if (d.Season == "?" && d.Term == null)
				{
					r.Question = Questions.Missing("which-solstice", "Which solstice or equinox? For example the June solstice, or the summer solstice.", "Quel solstice ou équinoxe ? Par exemple le solstice de juin, ou le solstice d'été.");
					return r;
				}
				SolarTerm term;
				if (d.Term.HasValue)
				{
					term = d.Term.Value;
				}
				else
				{
					if (double.IsNaN(lat))
					{
						r.Question = OpHelp.Choose("which-hemisphere", "The " + d.Season + " " + (d.Solstice ? "solstice" : "equinox") + " falls on different dates in the two halves of the Earth. Which place?", "Le " + (d.Solstice ? "solstice" : "équinoxe") + " de " + d.Season + " tombe à des dates différentes dans les deux hémisphères. Quel lieu ?",
							("north", "Northern hemisphere", "Hémisphère nord", "latitude", "45"), ("south", "Southern hemisphere", "Hémisphère sud", "latitude", "-45"));
						r.Question.FreeSlot = "place";
						return r;
					}
					term = Temporal.TermFor(d.Season, d.Solstice, lat >= 0);
				}
				int year = d.YearGiven ? d.Date.Year : env.Today.Year;
				date = Temporal.TermDate(year, term, double.IsNaN(lat) ? 0 : lat, lon);
			}
			else
			{
				if (!d.HasDate)
				{
					r.Question = Questions.Missing("impossible-date", "That date does not exist in the calendar.", "Cette date n'existe pas dans le calendrier.");
					r.Question.Code = "E1105";
					return r;
				}
				if (d.Ambiguous)
				{
					r.Question = OpHelp.Choose("which-date", "The date " + c.Toks[d.First].Raw + " can be read two ways. Which one?", "La date " + c.Toks[d.First].Raw + " peut se lire de deux façons. Laquelle ?",
						("first", d.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), d.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), "date", d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("second", d.Alternative.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), d.Alternative.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), "date", d.Alternative.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
					return r;
				}
				date = d.Date;
			}
			resolved.Add(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
			c.Consume(d.First, d.Last);
			for (int k = Math.Max(0, d.First - 3); k < d.First; k++)
			{
				string f = c.Fold(k);
				if (f == "on" || f == "the" || f == "le" || f == "la" || f == "l" || f == "of" || f == "for" || f == "pour" || f == "at" || f == "a" || f == "a" || f == "during" || f == "pendant")
				{
					c.Consume(k, k);
				}
			}
		}
		if (nextDay)
		{
			// "24:00" is the end of the day: 00:00 of the following day (F-15)
			if (resolved.Count == 0)
			{
				resolved.Add(env.Today.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
			}
			if (resolved.Count == 1)
			{
				DateTime d0 = DateTime.ParseExact(resolved[0], "yyyy-MM-dd", CultureInfo.InvariantCulture);
				string d1 = d0.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
				r.Notes.Add(OpHelp.B("24:00 is the end of " + resolved[0] + ": it was read as 00:00 on " + d1 + ".", "24:00 est la fin du " + resolved[0] + " : lu comme 00:00 le " + d1 + "."));
				resolved[0] = d1;
			}
		}
		if (resolved.Count == 1)
		{
			r.Date = resolved[0];
		}
		else if (resolved.Count == 2)
		{
			bool range = c.Has("from", "to", "until", "through", "du", "au", "jusqu", "between", "entre", "et", "and");
			if (!range)
			{
				r.Question = OpHelp.Choose("which-date", "Two dates were given. Which one do you want?", "Deux dates sont données. Laquelle voulez-vous ?");
				return r;
			}
			string a = resolved[0], b = resolved[1];
			if (string.CompareOrdinal(a, b) > 0)
			{
				string tmp = a;
				a = b;
				b = tmp;
			}
			r.DateFrom = a;
			r.DateTo = b;
			c.ConsumeWords("from", "to", "until", "through", "du", "au", "jusqu", "between", "entre", "et", "and");
		}
		else if (resolved.Count > 2)
		{
			r.Question = OpHelp.Choose("which-date", "Too many dates were given.", "Trop de dates sont données.");
		}
		return r;
	}
}

public sealed class SunSetOp : IntentOperation
{
	public override string Id => "sun.set";

	public override string Module => "Sun";

	public override Bilingual Name => new Bilingual("Put the sun at a time", "Placer le soleil à une heure");

	public override string[] ExamplesEn => new[] { "set the sun to 5.30 pm on June 21", "sun at 9 am", "set the sun to noon on March 1" };

	public override string[] ExamplesFr => new[] { "mets le soleil à 17 h 30 le 21 juin", "soleil à 9 h du matin", "place le soleil à midi le 1er mars" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("time", SlotType.Time), new SlotSpec("date", SlotType.Date), new SlotSpec("place", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("plants", "plant", "plantes", "plante", "garden", "gardens", "jardin", "jardins", "flowers", "fleurs", "shrubs", "arbustes"))
		{
			// the shade of a garden is a question for the plant tools, not a sun study
			return null;
		}
		bool sun = c.Has("sun", "soleil", "light", "lumiere");
		if (!sun || SunReader.IsQuestion(c) || c.Has("sunrise", "sunset", "rise", "rises", "lever", "coucher", "path") && !c.Has("set", "put", "mets", "place", "show", "montre"))
		{
			return null;
		}
		if (c.HasPhrase("sun hours") || c.HasPhrase("hours of sun") || c.HasPhrase("heures d ensoleillement") || c.HasPhrase("heures de soleil") || c.Has("shadow", "shadows", "ombre", "ombres", "series", "serie", "sky", "ciel", "study", "etude", "ensoleillement"))
		{
			return null;
		}
		SunReader.Reading r = SunReader.Read(c, env, true);
		IntentCall call = new IntentCall { Operation = Id };
		int verb = c.IndexOfWord("set", "put", "place", "show", "mets", "montre", "make", "move", "pose", "positionne", "fais");
		if (verb >= 0)
		{
			c.Consume(verb, verb);
		}
		c.ConsumeWords("sun", "soleil", "light", "lumiere", "at", "to", "a", "the", "le", "l", "on", "from", "vers");
		if (r.Question != null)
		{
			return Make(0.9, call, r.Question);
		}
		string moment = r.Time.Length == 0 ? SunReader.EventWord(c) : "";
		if (verb < 0 && r.Time.Length == 0 && moment.Length == 0)
		{
			// "I like the sun", "the sun is bright today": the sun is mentioned, no time and no verb: nothing is asked for
			return null;
		}
		if (moment.Length > 0)
		{
			Question eq = SunReader.EventTime(c, env, r, moment, out string evTime);
			c.ConsumeWords("sunrise", "sunset", "sundown", "sunup", "lever", "coucher", "du", "au", "solar", "solaire", "noon", "midi", "rise", "set");
			if (eq != null)
			{
				return Make(0.85, call, eq);
			}
			r.Time = evTime;
		}
		if (moment.Length == 0)
		{
			SunReader.ClockChangeNotes(env, r);
		}
		if (r.Time.Length > 0)
		{
			call.Set("time", r.Time);
		}
		if (r.Date.Length > 0)
		{
			call.Set("date", r.Date);
		}
		call.Assumptions.AddRange(r.Notes);
		if (r.DateFrom.Length > 0)
		{
			return Make(0.8, call, OpHelp.Choose("one-day", "The sun is set for one moment. Give one day, or ask for a sun study over the period.", "Le soleil se place à un seul moment. Donnez un jour, ou demandez une étude d'ensoleillement sur la période."));
		}
		if (r.Place != null)
		{
			call.Set("place", r.Place.Text);
		}
		if (call.Slots.Count == 0 || (!call.Has("time") && !call.Has("date")))
		{
			return Make(0.75, call, OpHelp.Choose("when-sun", "At what time, and on which day?", "À quelle heure, et quel jour ?"));
		}
		return Make(0.9, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		SunRequest r = SunPlans.Request(call, "set");
		string when = SunPlans.When(call, Lang.En), whenFr = SunPlans.When(call, Lang.Fr);
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Put the sun " + when + " (the Rhino sun is moved too if the setting is on).", "Placer le soleil " + whenFr + " (le soleil de Rhino est aussi déplacé si le réglage est activé)."),
			Run = host => SunPlans.Run(host, r)
		});
	}
}

internal static class SunPlans
{
	public static SunRequest Request(IntentCall call, string kind)
	{
		SunRequest r = new SunRequest { Kind = kind, Date = call.Str("date"), Time = call.Str("time"), FirstDate = call.Str("date.from"), LastDate = call.Str("date.to"), PlaceName = call.Str("place") };
		if (r.PlaceName.Length > 0 && PlaceParser.TryParse(r.PlaceName, out PlaceFix fix, out Msg err))
		{
			r.Latitude = fix.Lat;
			r.Longitude = fix.Lon;
		}
		if (r.FirstDate.Length > 0 && r.Date.Length == 0)
		{
			r.Date = r.FirstDate;
		}
		return r;
	}

	public static string When(IntentCall call, Lang lang)
	{
		bool fr = lang == Lang.Fr;
		string s = "";
		if (call.Has("time"))
		{
			s += (fr ? "à " : "at ") + call.Str("time");
		}
		if (call.Has("date"))
		{
			s += (s.Length > 0 ? " " : "") + (fr ? "le " : "on ") + call.Str("date");
		}
		if (call.Has("date.from"))
		{
			s += (fr ? "du " : "from ") + call.Str("date.from") + (fr ? " au " : " to ") + call.Str("date.to");
		}
		if (call.Has("place"))
		{
			s += (s.Length > 0 ? " " : "") + (fr ? "à " : "in ") + call.Str("place");
		}
		return s;
	}

	public static StepResult Run(IIntentHost host, SunRequest r)
	{
		ISunIntentHost h = host.Service<ISunIntentHost>();
		if (h == null)
		{
			return StepResult.Fail(OpHelp.B("This session cannot run sun studies.", "Cette session ne peut pas lancer d'études du soleil."));
		}
		return h.Run(r) ? StepResult.Done(1, OpHelp.B("Done.", "Fait.")) : StepResult.Fail(OpHelp.B("The sun step did not finish; see the messages.", "L'étape du soleil ne s'est pas terminée ; voyez les messages."));
	}
}

public sealed class SunStudyOp : IntentOperation
{
	public override string Id => "sun.study";

	public override string Module => "Sun";

	public override Bilingual Name => new Bilingual("Shadows or sun hours", "Ombres ou heures de soleil");

	public override string[] ExamplesEn => new[] { "sun hours on June 21", "shadow study for the winter solstice in Bern, Switzerland", "sun hours from June 1 to June 30" };

	public override string[] ExamplesFr => new[] { "heures d'ensoleillement le 21 juin", "étude d'ombres pour le solstice d'hiver à Berne, Suisse", "heures d'ensoleillement du 1er juin au 30 juin" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("kind", SlotType.Choice).Of("hours", "shadows"), new SlotSpec("date", SlotType.Date), new SlotSpec("date.from", SlotType.Date), new SlotSpec("date.to", SlotType.Date), new SlotSpec("place", SlotType.Text), new SlotSpec("time", SlotType.Time)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("plants", "plant", "plantes", "plante", "garden", "gardens", "jardin", "jardins", "flowers", "fleurs", "shrubs", "arbustes"))
		{
			// the shade of a garden is a question for the plant tools, not a sun study
			return null;
		}
		bool shadows = c.Has("shadow", "shadows", "ombre", "ombres");
		bool hours = c.HasPhrase("sun hours") || c.HasPhrase("hours of sun") || c.HasPhrase("heures d ensoleillement") || c.HasPhrase("heures de soleil") || c.Has("ensoleillement", "sunlight", "insolation") || c.HasPhrase("hours of sunlight") || c.HasPhrase("d heures de soleil");
		if (!shadows && !hours || SunReader.IsQuestion(c) && !(c.Has("combien", "how") && hours) || c.Has("series", "serie"))
		{
			return null;
		}
		SunReader.Reading r = SunReader.Read(c, env, false);
		IntentCall call = new IntentCall { Operation = Id };
		call.Set("kind", hours ? "hours" : "shadows");
		c.ConsumeWords("sun", "hours", "heures", "soleil", "of", "shadow", "shadows", "ombre", "ombres", "study", "etude", "ensoleillement", "sunlight", "does", "get", "facade", "the", "how", "many", "combien", "recoit", "d", "de", "for", "pour", "a", "at", "on", "make", "fais", "do", "run", "show", "montre", "faire", "lance", "start", "from", "to", "du", "au");
		if (r.Question != null)
		{
			return Make(0.9, call, r.Question);
		}
		if (r.DateFrom.Length > 0)
		{
			call.Set("date.from", r.DateFrom);
			call.Set("date.to", r.DateTo);
		}
		else if (r.Date.Length > 0)
		{
			call.Set("date", r.Date);
		}
		if (r.Time.Length > 0)
		{
			call.Set("time", r.Time);
		}
		if (r.Place != null)
		{
			call.Set("place", r.Place.Text);
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		SunRequest r = SunPlans.Request(call, call.Str("kind") == "shadows" ? "shadows" : "hours");
		string when = SunPlans.When(call, Lang.En), whenFr = SunPlans.When(call, Lang.Fr);
		bool shadows = r.Kind == "shadows";
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B((shadows ? "Cast shadows on the model " : "Measure the hours of direct sun on the model ") + (when.Length > 0 ? when : "today") + ".", (shadows ? "Projeter les ombres sur le modèle " : "Mesurer les heures de soleil direct sur le modèle ") + (whenFr.Length > 0 ? whenFr : "aujourd'hui") + "."),
			Run = host => SunPlans.Run(host, r)
		});
	}
}

public sealed class SunSeriesOp : IntentOperation
{
	public override string Id => "sun.series";

	public override string Module => "Sun";

	public override Bilingual Name => new Bilingual("A series of light pictures", "Une série d'images de lumière");

	public override string[] ExamplesEn => new[] { "make a series of pictures of the light on June 21", "light series for 21 December in Valparaiso, Chile" };

	public override string[] ExamplesFr => new[] { "fais une série d'images de la lumière le 21 juin", "série de lumière pour le 21 décembre à Valparaiso, Chili" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("date", SlotType.Date), new SlotSpec("place", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("plants", "plant", "plantes", "plante", "garden", "gardens", "jardin", "jardins", "flowers", "fleurs", "shrubs", "arbustes"))
		{
			// the shade of a garden is a question for the plant tools, not a sun study
			return null;
		}
		bool series = c.Has("series", "serie", "sequence");
		bool light = c.Has("light", "lumiere", "sun", "soleil", "pictures", "images", "photos");
		if (!series || !light || SunReader.IsQuestion(c))
		{
			return null;
		}
		SunReader.Reading r = SunReader.Read(c, env, false);
		IntentCall call = new IntentCall { Operation = Id };
		c.ConsumeWords("series", "serie", "sequence", "of", "pictures", "images", "photos", "the", "light", "lumiere", "sun", "soleil", "make", "fais", "faire", "a", "une", "un", "for", "pour", "on", "de", "d", "la", "le", "l", "des");
		if (r.Question != null)
		{
			return Make(0.9, call, r.Question);
		}
		if (r.Date.Length > 0)
		{
			call.Set("date", r.Date);
		}
		if (r.Place != null)
		{
			call.Set("place", r.Place.Text);
		}
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		SunRequest r = SunPlans.Request(call, "series");
		string when = SunPlans.When(call, Lang.En), whenFr = SunPlans.When(call, Lang.Fr);
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Make a series of pictures of the model in the light of the day " + (when.Length > 0 ? when : "today") + ".", "Faire une série d'images du modèle dans la lumière du jour " + (whenFr.Length > 0 ? whenFr : "aujourd'hui") + "."),
			Run = host => SunPlans.Run(host, r)
		});
	}
}

/// <summary>"When does the sun set in Kyoto on March 1?" The answer is computed right here with the sun module; nothing is changed in the document.</summary>
public sealed class SunQueryOp : IntentOperation
{
	public override string Id => "sun.query";

	public override string Module => "Sun";

	public override Bilingual Name => new Bilingual("Ask about the sun", "Interroger le soleil");

	public override string[] ExamplesEn => new[] { "when does the sun rise in Kyoto, Japan on March 1", "what time is sunset in Nairobi, Kenya on June 21", "where is the sun at noon on December 21 in Valparaiso, Chile" };

	public override string[] ExamplesFr => new[] { "quand le soleil se lève-t-il à Kyoto, Japon le 1er mars", "à quelle heure est le coucher du soleil à Nairobi, Kenya le 21 juin", "où est le soleil à midi le 21 décembre à Valparaiso, Chili" };

	public override IReadOnlyList<SlotSpec> Slots => new[]
	{
		new SlotSpec("what", SlotType.Choice).Of("position", "sunrise", "sunset", "noon", "daylength", "shadow"), new SlotSpec("date", SlotType.Date), new SlotSpec("time", SlotType.Time), new SlotSpec("place", SlotType.Text)
	};

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		if (c.Has("plants", "plant", "plantes", "plante", "garden", "gardens", "jardin", "jardins", "flowers", "fleurs", "shrubs", "arbustes"))
		{
			// the shade of a garden is a question for the plant tools, not a sun study
			return null;
		}
		string what = null;
		if (c.Has("sunrise", "lever") && !c.Has("sky", "ciel") || c.HasPhrase("sun rise") || c.HasPhrase("sun rises") || c.HasPhrase("soleil se leve") || c.HasPhrase("soleil se lever") || c.HasPhrase("sun come up"))
		{
			what = "sunrise";
		}
		else if (c.Has("sunset", "coucher") && !c.Has("sky", "ciel") || c.HasPhrase("sun set") || c.HasPhrase("sun sets") || c.HasPhrase("soleil se couche") || c.HasPhrase("sun go down"))
		{
			what = "sunset";
		}
		else if (c.HasPhrase("solar noon") || c.HasPhrase("midi solaire"))
		{
			what = "noon";
		}
		else if (c.HasPhrase("day length") || c.HasPhrase("length of the day") || c.HasPhrase("duree du jour") || c.HasPhrase("longueur du jour") || c.HasPhrase("how long is the day") || c.HasPhrase("combien dure le jour") || (c.HasPhrase("daylight hours") || c.HasPhrase("hours of daylight") || c.HasPhrase("heures de jour") || c.HasPhrase("heures de clarte") || c.HasPhrase("heures de lumiere du jour") || c.HasPhrase("duree du jour")) && SunReader.IsQuestion(c))
		{
			what = "daylength";
		}
		else if ((c.Has("shadow", "shadows", "ombre", "ombres") && (c.HasPhrase("how long") || c.HasPhrase("length of") || c.HasPhrase("longueur") || c.HasPhrase("shadow length") || c.HasPhrase("how far")) || c.HasPhrase("shadow length") || c.HasPhrase("longueur de l ombre") || c.HasPhrase("longueur des ombres")) && !c.Has("study", "etude", "series", "serie", "hours", "heures"))
		{
			what = "shadow";
		}
		else if ((c.HasPhrase("where is the sun") || c.HasPhrase("ou est le soleil") || c.HasPhrase("position of the sun") || c.HasPhrase("position du soleil") || c.HasPhrase("sun position")) && true)
		{
			what = "position";
		}
		bool question = SunReader.IsQuestion(c);
		if (what == null || !question && !(what == "position"))
		{
			return null;
		}
		if (c.Has("sky", "ciel") || (c.Has("set", "mets", "place", "put") && !question))
		{
			return null;
		}
		SunReader.Reading r = SunReader.Read(c, env, what == "position" || what == "shadow");
		IntentCall call = new IntentCall { Operation = Id };
		call.Set("what", what);
		if (what == "shadow" && r.Date.Length == 0 && r.Question == null)
		{
			// "at 5 pm in August": a month without a day is its middle (QC-8: the shadow question was not understood at all)
			for (int i = 0; i < c.Toks.Count; i++)
			{
				int month = c.Toks[i].Kind == TokKind.Word ? Temporal.MonthOf(c.Toks[i].Fold) : 0;
				if (month > 0 && !c.Consumed.Contains(i))
				{
					r.Date = new DateTime(env.Today.Year, month, 15).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
					r.Notes.Add(OpHelp.B("A month without a day was taken as its middle, " + r.Date + ".", "Un mois sans jour a été pris pour son milieu, le " + r.Date + "."));
					c.Consume(i, i);
					if (i > 0 && (c.Fold(i - 1) == "in" || c.Fold(i - 1) == "en" || c.Fold(i - 1) == "au" || c.Fold(i - 1) == "during"))
					{
						c.Consume(i - 1, i - 1);
					}
					break;
				}
			}
		}
		call.Assumptions.AddRange(r.Notes);
		c.ConsumeWords("when", "where", "what", "how", "quand", "ou", "quel", "quelle", "a", "does", "do", "is", "the", "sun", "soleil", "rise", "rises", "set", "sets", "sunrise", "sunset", "time", "long", "day", "of", "solar", "noon", "length", "at", "on", "in", "se", "leve", "couche", "t", "il", "est", "est", "heure", "lever", "coucher", "du", "midi", "solaire", "duree", "jour", "le", "la", "l", "combien", "dure", "longueur", "position", "go", "come", "up", "down", "daylight", "hours", "est-il", "de", "shadow", "shadows", "ombre", "ombres", "longueur", "des", "length", "are", "far", "heures", "clarte", "many", "much", "est-ce");
		if (r.Question != null)
		{
			return Make(0.9, call, r.Question);
		}
		if (r.Date.Length > 0)
		{
			call.Set("date", r.Date);
		}
		if (r.Time.Length > 0)
		{
			call.Set("time", r.Time);
		}
		else if (what == "position" || what == "shadow")
		{
			return Make(0.85, call, OpHelp.Choose("when-sun", "At what time?", "À quelle heure ?"));
		}
		if (r.Place != null)
		{
			call.Set("place", r.Place.Text);
		}
		else if (!env.Context.HasSite)
		{
			return Make(0.9, call, Questions.Missing("which-place", "For which place? Give a city, for example Kyoto, or a latitude and longitude.", "Pour quel lieu ? Donnez une ville, par exemple Kyoto, ou une latitude et une longitude."));
		}
		return Make(0.93, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		double lat = ctx.Latitude, lon = ctx.Longitude;
		string label = ctx.SiteName;
		if (call.Has("place"))
		{
			if (!PlaceParser.TryParse(call.Str("place"), out PlaceFix fix, out Msg err))
			{
				return PlanPart.Fail(OpHelp.FromMsg(err));
			}
			lat = fix.Lat;
			lon = fix.Lon;
			label = fix.Label;
		}
		if (double.IsNaN(lat) || double.IsNaN(lon))
		{
			return PlanPart.Fail(OpHelp.B("The place of the document is not known.", "Le lieu du document n'est pas connu."));
		}
		DateTime date = call.Has("date") ? DateTime.ParseExact(call.Str("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture) : ctx.Today.Date;
		string what = call.Str("what");
		string time = call.Str("time");
		Bilingual answer = SunAnswer.Compute(lat, lon, label, date, what, time);
		return PlanPart.Of(new PlanStep
		{
			Operation = Id,
			ReadOnly = true,
			Text = OpHelp.B("Work out the answer (nothing in the document changes).", "Calculer la réponse (rien ne change dans le document)."),
			Run = host => StepResult.Done(0, answer)
		});
	}
}

/// <summary>Sun facts for a place and a day, computed with the sun module.</summary>
public static class SunAnswer
{
	public static Bilingual Compute(double lat, double lon, string label, DateTime date, string what, string time)
	{
		Observer obs = Observer.At(lat, lon);
		ZoneChoice zc = TimeZoneDb.Choose(lat, lon);
		ZoneInfo zone = zc.Zone;
		SunDay day = SunEvents.ForDay(obs, zone, date);
		string place = label.Length > 0 ? label : lat.ToString("0.###", CultureInfo.InvariantCulture) + ", " + lon.ToString("0.###", CultureInfo.InvariantCulture);
		string d = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		bool boundary = zc.Kind == ZoneChoiceKind.Boundary;
		string zoneNote = " (" + zone.Id + (zc.Confident ? "" : boundary ? "; a zone with another clock lies within " + zc.BorderKm.ToString("0", CultureInfo.InvariantCulture) + " km, check it" : "; zone chosen from the nearest place, check it near a border") + ")";
		string zoneNoteFr = " (" + zone.Id + (zc.Confident ? "" : boundary ? " ; un fuseau avec une autre heure se trouve à moins de " + zc.BorderKm.ToString("0", CultureInfo.InvariantCulture) + " km, à vérifier" : " ; fuseau choisi d'après le lieu le plus proche, à vérifier près d'une frontière") + ")";
		if (what == "shadow")
		{
			DateTime at = date.Date.Add(TimeSpan.Parse(time, CultureInfo.InvariantCulture));
			SunPosition sp = Solar.AtLocal(obs, zone, at);
			if (sp.Elevation <= 0.5)
			{
				return new Bilingual("In " + place + " on " + d + " at " + time + " the sun is at " + sp.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° (not above the horizon), so there is no useful shadow" + zoneNote + ".", "À " + place + " le " + d + " à " + time + ", le soleil est à " + sp.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° (pas au-dessus de l'horizon), il n'y a donc pas d'ombre utile" + zoneNoteFr + ".");
			}
			double per = 1.0 / Math.Tan(sp.Elevation * Math.PI / 180.0);
			double dir = (sp.Azimuth + 180.0) % 360.0;
			string f1 = per.ToString("0.0", CultureInfo.InvariantCulture), f2 = (1.75 * per).ToString("0.0", CultureInfo.InvariantCulture), f3 = (10.0 * per).ToString("0.0", CultureInfo.InvariantCulture);
			return new Bilingual("In " + place + " on " + d + " at " + time + " the sun is " + sp.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° high: every metre of height casts " + f1 + " m of shadow (a 1.75 m person " + f2 + " m, a 10 m building " + f3 + " m), pointing to azimuth " + dir.ToString("0", CultureInfo.InvariantCulture) + "° (clockwise from true north)" + zoneNote + ".",
				"À " + place + " le " + d + " à " + time + ", le soleil est à " + sp.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° : chaque mètre de hauteur donne " + f1 + " m d'ombre (une personne de 1,75 m " + f2 + " m, un bâtiment de 10 m " + f3 + " m), orientée à l'azimut " + dir.ToString("0", CultureInfo.InvariantCulture) + "° (dans le sens horaire depuis le nord vrai)" + zoneNoteFr + ".");
		}
		if (what == "position")
		{
			DateTime local = date.Date.Add(TimeSpan.Parse(time, CultureInfo.InvariantCulture));
			SunPosition p = Solar.AtLocal(obs, zone, local);
			string up = p.Elevation > 0 ? "" : " (below the horizon)";
			string upFr = p.Elevation > 0 ? "" : " (sous l'horizon)";
			return new Bilingual("In " + place + " on " + d + " at " + time + " the sun is " + p.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° above the horizon, azimuth " + p.Azimuth.ToString("0.0", CultureInfo.InvariantCulture) + "° (clockwise from true north)" + up + zoneNote + ".",
				"À " + place + " le " + d + " à " + time + ", le soleil est à " + p.Elevation.ToString("0.0", CultureInfo.InvariantCulture) + "° au-dessus de l'horizon, azimut " + p.Azimuth.ToString("0.0", CultureInfo.InvariantCulture) + "° (dans le sens horaire depuis le nord vrai)" + upFr + zoneNoteFr + ".");
		}
		if (day.State == SunDayState.PolarDay)
		{
			return new Bilingual("In " + place + " on " + d + " the sun does not set (polar day).", "À " + place + " le " + d + ", le soleil ne se couche pas (jour polaire).");
		}
		if (day.State == SunDayState.PolarNight)
		{
			return new Bilingual("In " + place + " on " + d + " the sun does not rise (polar night).", "À " + place + " le " + d + ", le soleil ne se lève pas (nuit polaire).");
		}
		switch (what)
		{
		case "sunrise":
			{
				SunEvent e = day.Sunrise;
				string t = e == null ? "-" : e.Local.ToString("HH:mm", CultureInfo.InvariantCulture);
				return new Bilingual("Sunrise in " + place + " on " + d + ": " + t + zoneNote + ".", "Lever du soleil à " + place + " le " + d + " : " + t + zoneNoteFr + ".");
			}
		case "sunset":
			{
				SunEvent e = day.Sunset;
				string t = e == null ? "-" : e.Local.ToString("HH:mm", CultureInfo.InvariantCulture);
				return new Bilingual("Sunset in " + place + " on " + d + ": " + t + zoneNote + ".", "Coucher du soleil à " + place + " le " + d + " : " + t + zoneNoteFr + ".");
			}
		case "noon":
			{
				SunEvent e = day.SolarNoon;
				string t = e == null ? "-" : e.Local.ToString("HH:mm", CultureInfo.InvariantCulture);
				return new Bilingual("Solar noon in " + place + " on " + d + ": " + t + zoneNote + ".", "Midi solaire à " + place + " le " + d + " : " + t + zoneNoteFr + ".");
			}
		default:
			{
				int minutes = (int)Math.Round(day.DaylightHours * 60);
				string t = (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h " + (minutes % 60).ToString("00", CultureInfo.InvariantCulture) + " min";
				return new Bilingual("The day in " + place + " on " + d + " lasts " + t + " between sunrise and sunset.", "Le jour à " + place + " le " + d + " dure " + t + " entre le lever et le coucher du soleil.");
			}
		}
	}
}

public sealed class PlaceLocateOp : IntentOperation
{
	public override string Id => "place.locate";

	public override string Module => "AnyPlace";

	public override Bilingual Name => new Bilingual("Go to a place", "Aller à un lieu");

	public override string[] ExamplesEn => new[] { "go to Kyoto, Japan", "locate Valparaiso, Chile", "zoom to 47.37, 8.54" };

	public override string[] ExamplesFr => new[] { "va à Kyoto, Japon", "localise Valparaiso, Chili", "zoome sur 47,37 ; 8,54" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("place", SlotType.Text) };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool verb = c.Has("go", "goto", "locate", "zoom", "va", "vas", "aller", "localise", "localiser", "zoome", "load", "charge", "charger", "navigate", "center", "centre", "centrer", "fly") || c.HasPhrase("show me") || c.HasPhrase("montre moi") || c.HasPhrase("take me") || c.HasPhrase("bring me") || c.Has("emmene", "emmenez", "amene", "amenez", "conduis", "conduisez") && c.Has("moi");
		if (!verb || c.Has("data", "donnees", "providers", "fournisseurs", "fournisseur", "provider", "lidar", "dem", "imagery"))
		{
			return null;
		}
		if (c.Has("sun", "soleil", "tree", "arbre", "lawn", "pelouse", "material", "materiau") || c.Has("render", "rendre", "export", "exporte"))
		{
			return null;
		}
		int verbIdx = c.IndexOfWord("go", "goto", "locate", "zoom", "va", "vas", "aller", "localise", "localiser", "zoome", "load", "charge", "charger", "navigate", "center", "centre", "centrer", "fly", "show", "montre", "take", "emmene");
		if (verbIdx > 1 && (c.Fold(verbIdx) == "va" || c.Fold(verbIdx) == "vas" || c.Fold(verbIdx) == "aller"))
		{
			// "il va pleuvoir": the verb of a sentence about something else
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		FoundPlace p = PlaceFinder.Find(c, Math.Max(0, verbIdx));
		if (verbIdx >= 0)
		{
			c.Consume(verbIdx, verbIdx);
		}
		c.ConsumeWords("to", "a", "au", "sur", "the", "le", "la", "l", "terrain", "of", "de", "d", "me", "moi", "for", "pour", "vers", "in");
		if (p == null)
		{
			bool hasName = c.Toks.Skip(Math.Max(0, verbIdx + 1)).Any(t => t.Kind == TokKind.Word && !Clause.IsFiller(t.Fold) && !c.Consumed.Contains(t.Index) && !Lex.VerbStarters.Contains(t.Fold));
			if (!hasName)
			{
				return Make(0.85, call, Questions.Missing("which-place", "Where to? Give a city, for example Kyoto, or a latitude and longitude.", "Où aller ? Donnez une ville, par exemple Kyoto, ou une latitude et une longitude."));
			}
			// the name is not in the built-in list: the plan will say that it needs the online search
			int first = c.Toks.Skip(verbIdx + 1).Where(t => t.Kind == TokKind.Word && !Clause.IsFiller(t.Fold) && !c.Consumed.Contains(t.Index)).Select(t => t.Index).DefaultIfEmpty(-1).First();
			if (first < 0)
			{
				return Make(0.85, call, Questions.Missing("which-place", "Where to?", "Où aller ?"));
			}
			int last = first;
			while (last + 1 < c.Toks.Count && (c.Toks[last + 1].Kind == TokKind.Word && !Clause.IsFiller(c.Fold(last + 1)) || c.Toks[last + 1].IsSym(",")))
			{
				last++;
			}
			bool introduced = first > 0 && (c.Fold(first - 1) == "to" || c.Fold(first - 1) == "a" || c.Fold(first - 1) == "au" || c.Fold(first - 1) == "sur" || c.Fold(first - 1) == "vers" || c.Fold(first - 1) == "in" || c.Fold(first - 1) == "dans" || c.Fold(first - 1) == "for" || c.Fold(first - 1) == "pour");
			bool capital = char.IsUpper(c.Toks[first].Raw[0]);
			if (!introduced && !capital)
			{
				return null;
			}
			string text = PlaceFinder.Join(c.Toks, first, last);
			call.Set("place", text);
			c.Consume(first, last);
			OpMatch m = Make(0.9, call);
			m.Flags.Add("guessed");
			return m;
		}
		c.Consume(p.First, p.Last);
		call.Set("place", p.Text);
		return Make(0.93, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		string text = call.Str("place");
		if (!PlaceParser.TryParse(text, out PlaceFix fix, out Msg err))
		{
			return PlanPart.Fail(OpHelp.B("The place \"" + text + "\" is not in the built-in list of places. Switch on the online place search in the settings, or give coordinates.", "Le lieu « " + text + " » ne figure pas dans la liste intégrée. Activez la recherche de lieux en ligne dans les réglages, ou donnez des coordonnées."));
		}
		PlanPart part = PlanPart.Of(new PlanStep
		{
			Operation = Id,
			Text = OpHelp.B("Go to " + fix.Label + " (" + fix.Lat.ToString("0.####", CultureInfo.InvariantCulture) + ", " + fix.Lon.ToString("0.####", CultureInfo.InvariantCulture) + "). The model is not rebuilt; use TerrainLocate to get data for it.", "Aller à " + fix.Label + " (" + fix.Lat.ToString("0.####", CultureInfo.InvariantCulture) + ", " + fix.Lon.ToString("0.####", CultureInfo.InvariantCulture) + "). Le modèle n'est pas reconstruit ; utilisez TerrainLocate pour obtenir des données."),
			ReadOnly = false,
			Run = host =>
			{
				IPlaceIntentHost h = host.Service<IPlaceIntentHost>();
				if (h == null)
				{
					return StepResult.Fail(OpHelp.B("This session cannot move to a place.", "Cette session ne peut pas aller à un lieu."));
				}
				return h.Locate(fix.Lat, fix.Lon, fix.Label) ? StepResult.Done(1, OpHelp.B("Now at " + fix.Label + ".", "Maintenant à " + fix.Label + ".")) : StepResult.Fail(OpHelp.B("The place could not be set.", "Le lieu n'a pas pu être réglé."));
			}
		});
		return part;
	}
}

public sealed class PlaceProvidersOp : IntentOperation
{
	public override string Id => "place.providers";

	public override string Module => "AnyPlace";

	public override Bilingual Name => new Bilingual("Which data exist for a place", "Quelles données existent pour un lieu");

	public override string[] ExamplesEn => new[] { "what data is available for Nairobi, Kenya", "which lidar providers cover Austin, TX" };

	public override string[] ExamplesFr => new[] { "quelles données existent pour Nairobi, Kenya", "quels fournisseurs lidar couvrent Austin, TX" };

	public override IReadOnlyList<SlotSpec> Slots => new[] { new SlotSpec("place", SlotType.Text), new SlotSpec("what", SlotType.Choice).Of("lidar", "dem", "imagery", "buildings") };

	public override OpMatch Match(Clause c, ParseEnv env)
	{
		bool data = c.Has("data", "donnees", "providers", "provider", "fournisseurs", "fournisseur", "lidar", "dem", "imagery", "imagerie", "sources");
		bool q = SunReader.IsQuestion(c) || c.Has("which", "what", "quelles", "quels", "quelle", "quel", "list", "liste", "show", "montre", "any");
		if (!data || !q || c.Has("sun", "soleil", "tree", "arbre", "export", "exporte"))
		{
			return null;
		}
		IntentCall call = new IntentCall { Operation = Id };
		FoundPlace p = PlaceFinder.Find(c);
		if (c.Has("lidar"))
		{
			call.Set("what", "lidar");
		}
		else if (c.Has("dem", "mnt", "elevation"))
		{
			call.Set("what", "dem");
		}
		else if (c.Has("imagery", "imagerie", "orthophoto"))
		{
			call.Set("what", "imagery");
		}
		c.ConsumeWords("what", "which", "quelles", "quels", "quelle", "quel", "data", "donnees", "is", "are", "available", "exist", "existent", "for", "pour", "providers", "provider", "fournisseurs", "fournisseur", "lidar", "dem", "imagery", "cover", "couvrent", "the", "any", "sources", "list", "liste", "show", "montre", "do", "does", "there", "a", "d", "de", "en");
		if (p == null)
		{
			return Make(0.85, call, Questions.Missing("which-place", "For which place? Give a city, for example Nairobi, or a latitude and longitude.", "Pour quel lieu ? Donnez une ville, par exemple Nairobi, ou une latitude et une longitude."));
		}
		c.Consume(p.First, p.Last);
		call.Set("place", p.Text);
		return Make(0.92, call);
	}

	public override PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		if (!PlaceParser.TryParse(call.Str("place"), out PlaceFix fix, out Msg err))
		{
			return PlanPart.Fail(OpHelp.FromMsg(err));
		}
		string kind = call.Str("what");
		ProviderKind[] kinds = kind == "lidar" ? new[] { ProviderKind.Lidar } : kind == "dem" ? new[] { ProviderKind.Dem } : kind == "imagery" ? new[] { ProviderKind.Imagery } : kind == "buildings" ? new[] { ProviderKind.Buildings } : new[] { ProviderKind.Lidar, ProviderKind.Dem, ProviderKind.Imagery, ProviderKind.Buildings };
		List<string> en = new List<string>(), fr = new List<string>();
		foreach (ProviderKind k in kinds)
		{
			IReadOnlyList<Provider> list = ProviderRegistry.For(fix.Lat, fix.Lon, k);
			string label = k == ProviderKind.Lidar ? "LiDAR" : k == ProviderKind.Dem ? "elevation" : k == ProviderKind.Imagery ? "imagery" : "buildings";
			string labelFr = k == ProviderKind.Lidar ? "LiDAR" : k == ProviderKind.Dem ? "altitude" : k == ProviderKind.Imagery ? "imagerie" : "bâtiments";
			if (list.Count > 0)
			{
				en.Add(label + ": " + string.Join(", ", list.Take(4).Select(p => p.Name)));
				fr.Add(labelFr + " : " + string.Join(", ", list.Take(4).Select(p => string.IsNullOrEmpty(p.NameFr) ? p.Name : p.NameFr)));
			}
		}
		string textEn = en.Count == 0 ? "No data provider is listed for " + fix.Label + "." : "Listed for " + fix.Label + " - " + string.Join("; ", en) + ".";
		string textFr = fr.Count == 0 ? "Aucun fournisseur de données n'est listé pour " + fix.Label + "." : "Listés pour " + fix.Label + " - " + string.Join(" ; ", fr) + ".";
		return PlanPart.Of(new PlanStep { Operation = Id, ReadOnly = true, Text = OpHelp.B("Look up the data providers listed for the place (nothing is downloaded).", "Chercher les fournisseurs de données listés pour le lieu (rien n'est téléchargé)."), Run = host => StepResult.Done(0, OpHelp.B(textEn, textFr)) });
	}
}
