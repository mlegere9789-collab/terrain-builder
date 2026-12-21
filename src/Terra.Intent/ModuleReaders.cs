using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

/// <summary>
/// The values that a request for a site report, a plant suggestion, a garden or a picture carries: the place, the time, the size, the quality, the light of the garden ... They are read from the clause into the slots of the call,
/// and <see cref="IntentSettings.ForModule"/> turns them into the settings the window opens with; they are never dropped.
/// </summary>
internal static class ModuleReaders
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static IReadOnlyList<SlotSpec> SlotsOf(string id)
	{
		switch (id)
		{
		case "env.report":
		case "env.weather":
		case "env.soil":
		case "env.hazards":
			return new[]
			{
				new SlotSpec("place", SlotType.Text), new SlotSpec("units", SlotType.Choice).Of("metric", "imperial"), new SlotSpec("format", SlotType.Choice).Of("html", "text", "json", "all"), new SlotSpec("days", SlotType.Integer).Range(1, 16)
			};
		case "plants.suggest":
		case "plants.garden":
			return new[]
			{
				new SlotSpec("light", SlotType.Choice).Of("shade", "part", "full"), new SlotSpec("moisture", SlotType.Choice).Of("dry", "moderate", "wet"), new SlotSpec("soil", SlotType.Choice).Of("acid", "neutral", "alkaline"),
				new SlotSpec("style", SlotType.Choice).Of("drifts", "rows", "grid", "scatter"), new SlotSpec("goal", SlotType.Choice).Of("Pollinators", "Wildlife", "Food", "LowWater", "Fragrance", "Colour", "Screening", "Shade"),
				new SlotSpec("count", SlotType.Integer).Range(1, 40), new SlotSpec("place", SlotType.Text)
			};
		case "render.image":
			return Render(new[] { new SlotSpec("width", SlotType.Integer).Range(16, 16384).In("px"), new SlotSpec("height", SlotType.Integer).Range(16, 16384).In("px"), new SlotSpec("quality", SlotType.Choice).Of("draft", "good", "best"), new SlotSpec("view", SlotType.Choice).Of("current", "aerial", "top", "street", "panorama") });
		case "render.animation":
			return Render(new[] { new SlotSpec("kind", SlotType.Choice).Of("turntable", "year", "day"), new SlotSpec("frames", SlotType.Integer).Range(2, 1000), new SlotSpec("duration", SlotType.Number).Range(0.25, MaxDurationSeconds).In("s"), new SlotSpec("quality", SlotType.Choice).Of("draft", "good", "best"), new SlotSpec("width", SlotType.Integer).Range(16, 16384).In("px") });
		case "render.export":
			return new[] { new SlotSpec("format", SlotType.Choice).Of("gltf", "glb", "usdz", "usda"), new SlotSpec("time", SlotType.Time), new SlotSpec("date", SlotType.Date), new SlotSpec("place", SlotType.Text) };
		case "render.look":
			return new[] { new SlotSpec("mode", SlotType.Choice).Of("rendered", "raytraced"), new SlotSpec("time", SlotType.Time), new SlotSpec("date", SlotType.Date), new SlotSpec("place", SlotType.Text) };
		}
		return new SlotSpec[0];
	}

	/// <summary>The longest animation that can be asked for in seconds: the 1000 pictures of the frames slot at the default of 24 pictures per second.</summary>
	public const double MaxDurationSeconds = 41.0;

	/// <summary>Pictures per second that "a 10 second animation" is worked out with (the default of the render settings).</summary>
	public const double DefaultFps = 24.0;

	private static SlotSpec[] Render(SlotSpec[] own)
	{
		return own.Concat(new[] { new SlotSpec("time", SlotType.Time), new SlotSpec("date", SlotType.Date), new SlotSpec("place", SlotType.Text) }).ToArray();
	}

	/// <summary>Reads the slots of an operation from the clause. Returns a question when a value cannot be decided (a time without morning or evening, two times).</summary>
	public static Question Read(string id, Clause c, ParseEnv env, IntentCall call)
	{
		string module = id.Substring(0, id.IndexOf('.'));
		switch (module)
		{
		case "env":
			return Env(c, env, call);
		case "plants":
			return Plants(c, env, call);
		default:
			return RenderRead(id, c, env, call);
		}
	}

	private static void Place(Clause c, ParseEnv env, IntentCall call, bool withTime, out Question question)
	{
		SunReader.Reading r = SunReader.Read(c, env, withTime);
		question = r.Question;
		if (r.Place != null)
		{
			call.Set("place", r.Place.Text);
		}
		if (withTime)
		{
			if (r.Question != null)
			{
				return;
			}
			// QC-8 M5: "at sunset", "at dawn", "in the morning", "in winter" are carried into the plan, never dropped
			bool fromTo = r.Time.Length == 0 && call.Operation == "render.animation" && (c.Has("sunrise", "lever") && c.Has("sunset", "coucher"));
			if (fromTo)
			{
				// "animate the sun from sunrise to sunset": the animation of a day, which runs between the two
				if (!call.Has("kind"))
				{
					call.Set("kind", "day");
				}
				ConsumeEventWords(c);
				r.Notes.Add(OpHelp.B("An animation of a day runs from sunrise to sunset.", "Une animation d'une journée va du lever au coucher du soleil."));
			}
			else if (r.Time.Length == 0)
			{
				string moment = SunReader.EventWord(c);
				if (moment.Length > 0)
				{
					Question eq = SunReader.EventTime(c, env, r, moment, out string evTime, true);
					if (eq != null)
					{
						question = eq;
						return;
					}
					r.Time = evTime;
					ConsumeEventWords(c);
				}
				else
				{
					ReadDayPart(c, r);
				}
			}
			if (r.Date.Length == 0 && r.DateFrom.Length == 0)
			{
				ReadSeason(c, env, r);
			}
			SunReader.ClockChangeNotes(env, r);
			if (r.Time.Length > 0)
			{
				call.Set("time", r.Time);
			}
			if (r.Date.Length > 0)
			{
				call.Set("date", r.Date);
			}
			call.Assumptions.AddRange(r.Notes);
		}
	}

	private static void ConsumeEventWords(Clause c)
	{
		c.ConsumeWords("sunrise", "sunset", "sundown", "sunup", "dawn", "daybreak", "dusk", "nightfall", "lever", "coucher", "du", "au", "soleil", "aube", "crepuscule", "l", "at", "in", "en", "a", "la", "le", "the", "sun", "rise", "set", "first", "last", "light", "tombee", "de", "nuit", "premiere", "derniere", "lumiere", "point", "jour", "from", "to", "path", "course", "depuis");
	}

	/// <summary>"in the morning", "this afternoon", "le soir": a time of the day without a clock time becomes a stated default (09:00, 15:00, 19:00) that the plan names as an assumption (QC-8 M5).</summary>
	private static void ReadDayPart(Clause c, SunReader.Reading r)
	{
		string part = c.Has("morning", "matin", "matinee") || c.HasPhrase("early morning") ? "morning"
			: c.Has("afternoon") || c.HasPhrase("apres midi") ? "afternoon"
			: c.Has("evening", "soir", "soiree") ? "evening" : "";
		if (part.Length == 0)
		{
			return;
		}
		string time = part == "morning" ? "09:00" : part == "afternoon" ? "15:00" : "19:00";
		r.Time = time;
		if (part == "afternoon")
		{
			c.ConsumeWords("afternoon", "apres", "midi", "l", "in", "the", "this", "cet", "dans", "en", "a", "au");
		}
		else
		{
			c.ConsumeWords("morning", "matin", "matinee", "evening", "soir", "soiree", "early", "in", "the", "this", "ce", "le", "la", "au", "en", "dans", "a", "l", "cet", "cette");
		}
		r.Notes.Add(OpHelp.B("\"" + (part == "morning" ? "In the morning" : part == "afternoon" ? "In the afternoon" : "In the evening") + "\" was taken as " + time + " (say a clock time, or \"at sunrise\" / \"at sunset\", for another).", "\"" + (part == "morning" ? "Le matin" : part == "afternoon" ? "L'après-midi" : "Le soir") + "\" a été pris pour " + time + " (donnez une heure, ou « au lever » / « au coucher du soleil », pour une autre)."));
	}

	/// <summary>"in winter", "en été": the day of the solstice (summer, winter) or equinox (spring, autumn) of the year, in the hemisphere of the place (QC-8 M5).</summary>
	private static void ReadSeason(Clause c, ParseEnv env, SunReader.Reading r)
	{
		string season = "";
		int at = -1;
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Word && !c.Consumed.Contains(i))
			{
				string s = Temporal.SeasonOf(c.Toks[i].Fold);
				if (s.Length > 0 && !(c.Toks[i].Fold == "fall" && !(i > 0 && (c.Fold(i - 1) == "in" || c.Fold(i - 1) == "the"))))
				{
					season = s;
					at = i;
					break;
				}
			}
		}
		if (season.Length == 0)
		{
			return;
		}
		double lat = r.Place != null ? r.Place.Latitude : env.Context.Latitude;
		double lon = r.Place != null ? r.Place.Longitude : env.Context.Longitude;
		if (double.IsNaN(lat))
		{
			return;
		}
		bool solstice = season == "summer" || season == "winter";
		Terra.Sun.SolarTerm term = Temporal.TermFor(season, solstice, lat >= 0);
		DateTime date = Temporal.TermDate(env.Today.Year, term, lat, lon);
		r.Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		c.Consume(at, at);
		if (at > 0 && (c.Fold(at - 1) == "in" || c.Fold(at - 1) == "en" || c.Fold(at - 1) == "au" || c.Fold(at - 1) == "the" || c.Fold(at - 1) == "durant" || c.Fold(at - 1) == "during" || c.Fold(at - 1) == "pendant"))
		{
			c.Consume(at - 1, at - 1);
		}
		string nameEn = season, nameFr = season == "summer" ? "l'été" : season == "winter" ? "l'hiver" : season == "spring" ? "le printemps" : "l'automne";
		string termEn = solstice ? "solstice" : "equinox", termFr = solstice ? "solstice" : "équinoxe";
		r.Notes.Add(OpHelp.B("\"" + char.ToUpperInvariant(nameEn[0]) + nameEn.Substring(1) + "\" was taken as the " + (lat >= 0 ? "northern" : "southern") + " hemisphere " + season + " " + termEn + ", " + r.Date + " (say a date for another day).", "« " + nameFr + " » a été pris pour le " + termFr + " " + (season == "summer" ? "d'été" : season == "winter" ? "d'hiver" : season == "spring" ? "de printemps" : "d'automne") + " de l'hémisphère " + (lat >= 0 ? "nord" : "sud") + ", le " + r.Date + " (donnez une date pour un autre jour)."));
	}

	private static Question Env(Clause c, ParseEnv env, IntentCall call)
	{
		Place(c, env, call, false, out Question q);
		if (q != null)
		{
			return q;
		}
		if (c.Has("imperial", "imperiales", "imperial", "imperiaux", "fahrenheit") || c.HasPhrase("us units") || c.HasPhrase("unites us"))
		{
			call.Set("units", "imperial");
			c.ConsumeWords("imperial", "imperiales", "imperiaux", "fahrenheit", "units", "unites", "us", "en", "in");
		}
		else if (c.Has("metric", "metrique", "metriques", "celsius"))
		{
			call.Set("units", "metric");
			c.ConsumeWords("metric", "metrique", "metriques", "celsius", "units", "unites", "en", "in");
		}
		string format = c.Has("json") ? "json" : c.Has("html") || c.HasPhrase("web page") || c.HasPhrase("page web") ? "html" : c.Has("text", "texte", "txt") && !c.Has("context") ? "text" : null;
		if (format != null)
		{
			call.Set("format", format);
			c.ConsumeWords("json", "html", "web", "page", "text", "texte", "txt", "as", "en", "au", "format");
		}
		Quantity days = c.Quantities.FirstOrDefault(x => x.Kind == UnitKind.Duration && (x.UnitText.StartsWith("day", StringComparison.OrdinalIgnoreCase) || x.UnitText.StartsWith("jour", StringComparison.OrdinalIgnoreCase)) && !x.Negative);
		if (days != null && days.Value >= 1 && days.Value <= 16 && Math.Abs(days.Value - Math.Round(days.Value)) < 1e-9)
		{
			call.Set("days", days.Value);
			c.Consume(days.First, days.Last);
			c.ConsumeWords("next", "prochains", "prochaines", "coming", "forecast", "forecasts", "prevision", "previsions", "for", "sur", "pour", "the", "les", "des");
		}
		return null;
	}

	private static Question Plants(Clause c, ParseEnv env, IntentCall call)
	{
		if (c.HasPhrase("part shade") || c.HasPhrase("partial shade") || c.HasPhrase("mi ombre") || c.HasPhrase("partial sun") || c.HasPhrase("half shade") || c.HasPhrase("demi ombre"))
		{
			call.Set("light", "part");
			c.ConsumeWords("part", "partial", "half", "shade", "mi", "ombre", "demi", "sun");
		}
		else if (c.Has("shade", "shady", "ombre", "ombrage", "ombrages", "ombragee", "ombrageux") || c.HasPhrase("a l ombre") || c.HasPhrase("in the shade"))
		{
			call.Set("light", "shade");
			c.ConsumeWords("shade", "shady", "ombre", "ombrage", "ombrages", "ombragee", "ombrageux", "in", "the", "a");
		}
		else if (c.HasPhrase("full sun") || c.HasPhrase("plein soleil") || c.Has("sunny", "ensoleille", "ensoleillee"))
		{
			call.Set("light", "full");
			c.ConsumeWords("full", "sun", "plein", "soleil", "sunny", "ensoleille", "ensoleillee");
		}
		if (c.Has("dry", "sec", "seche", "arid", "aride", "drought", "secheresse") || c.HasPhrase("low water"))
		{
			call.Set("moisture", "dry");
			c.ConsumeWords("dry", "sec", "seche", "arid", "aride", "drought", "secheresse");
		}
		else if (c.Has("wet", "damp", "boggy", "humide", "marshy", "marecageux", "detrempe"))
		{
			call.Set("moisture", "wet");
			c.ConsumeWords("wet", "damp", "boggy", "humide", "marshy", "marecageux", "detrempe");
		}
		if (c.Has("acid", "acidic", "acide"))
		{
			call.Set("soil", "acid");
			c.ConsumeWords("acid", "acidic", "acide");
		}
		else if (c.Has("alkaline", "alkalin", "alcalin", "alcaline", "chalky", "chalk", "calcareous", "limestone", "calcaire", "crayeux"))
		{
			call.Set("soil", "alkaline");
			c.ConsumeWords("alkaline", "alkalin", "alcalin", "alcaline", "chalky", "chalk", "calcareous", "limestone", "calcaire", "crayeux");
		}
		if (c.Has("rows", "row", "rangees", "rangee", "lignes") || c.HasPhrase("in a row"))
		{
			call.Set("style", "rows");
			c.ConsumeWords("rows", "row", "rangees", "rangee", "lignes", "in", "en", "a");
		}
		else if (c.Has("drifts", "drift", "masses", "touffes", "bouquets"))
		{
			call.Set("style", "drifts");
			c.ConsumeWords("drifts", "drift", "masses", "touffes", "bouquets", "in", "en");
		}
		else if (c.Has("grid", "grille", "quadrillage", "checkerboard"))
		{
			call.Set("style", "grid");
			c.ConsumeWords("grid", "grille", "quadrillage", "checkerboard", "in", "en");
		}
		else if (c.Has("scatter", "scattered", "random", "randomly", "naturalistic", "dispersees", "aleatoire", "naturaliste"))
		{
			call.Set("style", "scatter");
			c.ConsumeWords("scatter", "scattered", "random", "randomly", "naturalistic", "dispersees", "aleatoire", "naturaliste");
		}
		string goal = c.Has("pollinators", "pollinator", "pollinisateurs", "pollinisateur", "bees", "abeilles", "butterflies", "papillons", "pollinating") ? "Pollinators"
			: c.Has("wildlife", "faune", "birds", "oiseaux") ? "Wildlife"
			: c.Has("edible", "food", "vegetables", "comestibles", "comestible", "potager", "legumes", "fruits") ? "Food"
			: c.HasPhrase("low water") || c.HasPhrase("drought tolerant") || c.HasPhrase("xeriscape") || c.HasPhrase("economes en eau") || c.HasPhrase("peu d eau") ? "LowWater"
			: c.Has("fragrant", "fragrance", "parfumees", "parfum", "scented") ? "Fragrance" : null;
		if (goal != null)
		{
			call.Set("goal", goal);
			c.ConsumeWords("pollinators", "pollinator", "pollinisateurs", "pollinisateur", "bees", "abeilles", "butterflies", "papillons", "pollinating", "wildlife", "faune", "birds", "oiseaux", "edible", "food", "vegetables", "comestibles", "comestible", "potager", "legumes", "fruits", "fragrant", "fragrance", "parfumees", "parfum", "scented", "low", "water", "drought", "tolerant", "xeriscape", "economes", "eau", "peu", "d", "for", "pour", "attract", "attirer");
		}
		for (int i = 0; i + 1 < c.Toks.Count; i++)
		{
			if (c.Toks[i].Kind == TokKind.Number && !c.Toks[i].Num.HasDecimals && !c.Consumed.Contains(i) && (c.Fold(i + 1) == "plants" || c.Fold(i + 1) == "plantes" || c.Fold(i + 1) == "species" || c.Fold(i + 1) == "especes" || c.Fold(i + 1) == "varieties" || c.Fold(i + 1) == "varietes"))
			{
				double n = c.Toks[i].Num.Value;
				if (n >= 1 && n <= 40 && Math.Abs(n - Math.Round(n)) < 1e-9)
				{
					call.Set("count", n);
					c.Consume(i, i + 1);
				}
				break;
			}
		}
		Place(c, env, call, false, out Question q);
		return q;
	}

	private static Question RenderRead(string id, Clause c, ParseEnv env, IntentCall call)
	{
		// the size of the picture
		if (id == "render.image" || id == "render.animation")
		{
			ReadSize(c, call);
			string quality = c.Has("draft", "rough", "quick", "fast", "brouillon", "rapide", "esquisse") ? "draft"
				: c.Has("best", "final", "finale", "highest", "maximum", "maximal", "excellent", "excellente", "meilleure", "meilleur", "finest") || c.HasPhrase("high quality") || c.HasPhrase("haute qualite") ? "best"
				: c.Has("good", "standard", "normal", "bon", "bonne", "normale", "moyenne", "medium") ? "good" : null;
			if (quality != null)
			{
				call.Set("quality", quality);
				c.ConsumeWords("draft", "rough", "quick", "fast", "brouillon", "rapide", "esquisse", "best", "final", "finale", "highest", "maximum", "maximal", "excellent", "excellente", "meilleure", "meilleur", "finest", "high", "haute", "good", "standard", "normal", "bon", "bonne", "normale", "moyenne", "medium", "quality", "qualite", "picture", "pictures", "image", "images", "version", "mode");
			}
		}
		if (id == "render.image")
		{
			string view = c.Has("aerial", "drone", "aerienne", "aerien") || c.HasPhrase("bird s eye") || c.HasPhrase("birds eye") || c.HasPhrase("vue d en haut") || c.HasPhrase("from above") || c.HasPhrase("d en haut") || c.HasPhrase("vu d en haut") || c.HasPhrase("vue de haut") ? "aerial"
				: c.Has("overhead", "zenithal", "plan") || c.HasPhrase("top view") || c.HasPhrase("from the top") || c.HasPhrase("straight down") || c.HasPhrase("a la verticale") || c.HasPhrase("vue de dessus") || c.HasPhrase("de dessus") ? "top"
				: c.Has("street", "rue") || c.HasPhrase("eye level") || c.HasPhrase("ground level") || c.HasPhrase("hauteur d yeux") || c.HasPhrase("hauteur des yeux") || c.HasPhrase("niveau de la rue") ? "street"
				: c.Has("panorama", "panoramic", "panoramique", "360") ? "panorama"
				: c.HasPhrase("current view") || c.HasPhrase("vue actuelle") || c.HasPhrase("this view") || c.HasPhrase("cette vue") ? "current" : null;
			if (view != null)
			{
				call.Set("view", view);
				c.ConsumeWords("aerial", "drone", "aerienne", "aerien", "bird", "birds", "s", "eye", "above", "haut", "vu", "overhead", "zenithal", "plan", "top", "view", "vue", "from", "the", "straight", "down", "a", "la", "verticale", "de", "dessus", "street", "rue", "level", "ground", "niveau", "hauteur", "d", "yeux", "des", "panorama", "panoramic", "panoramique", "360", "current", "actuelle", "this", "cette", "en", "at", "au", "depuis", "viewpoint");
			}
		}
		if (id == "render.animation")
		{
			string kind = c.Has("turntable", "spin", "orbit", "rotation", "rotating", "tournante", "tour") || c.HasPhrase("en rotation") || c.HasPhrase("all around") ? "turntable"
				: c.Has("seasons", "season", "year", "saisons", "saison", "annee", "yearly") ? "year"
				: c.Has("day", "journee", "daylight", "jour") && !c.Has("per", "par") ? "day" : null;
			if (kind != null)
			{
				call.Set("kind", kind);
				c.ConsumeWords("turntable", "spin", "orbit", "rotation", "rotating", "tournante", "tour", "en", "all", "around", "seasons", "season", "year", "saisons", "saison", "annee", "yearly", "day", "journee", "daylight", "jour", "of", "the", "des", "de", "la", "d", "une", "a", "an");
			}
			Question durationQuestion = ReadDuration(c, call);
			if (durationQuestion != null)
			{
				return durationQuestion;
			}
			for (int i = 0; i + 1 < c.Toks.Count; i++)
			{
				if (c.Toks[i].Kind == TokKind.Number && !c.Toks[i].Num.HasDecimals && !c.Consumed.Contains(i) && (c.Fold(i + 1) == "frames" || c.Fold(i + 1) == "frame" || c.Fold(i + 1) == "images" || c.Fold(i + 1) == "image" || c.Fold(i + 1) == "pictures" || c.Fold(i + 1) == "photogrammes"))
				{
					double n = c.Toks[i].Num.Value;
					if (n >= 2 && n <= 1000)
					{
						call.Set("frames", n);
						c.Consume(i, i + 1);
					}
					break;
				}
			}
		}
		if (id == "render.export")
		{
			string format = TerrainReader.Format(c, out int _, out int _);
			string sceneFormat = null;
			for (int i = 0; i < c.Toks.Count; i++)
			{
				string w = c.Toks[i].Kind == TokKind.Word ? c.Toks[i].Fold : "";
				if (w == "gltf" || w == "glb" || w == "usdz" || w == "usda")
				{
					sceneFormat = w;
					c.Consume(i, i);
				}
				else if (w == "usd")
				{
					sceneFormat = "usda";
					c.Consume(i, i);
				}
			}
			if (sceneFormat != null)
			{
				call.Set("format", sceneFormat);
			}
			else if (format != null)
			{
				call.Set("format", format == "obj" ? "gltf" : format);
			}
		}
		if (id == "render.look")
		{
			if (c.Has("raytraced", "raytracing", "pathtraced", "raytrace") || c.HasPhrase("ray traced") || c.HasPhrase("ray tracing") || c.HasPhrase("path traced") || c.HasPhrase("lancer de rayons") || c.HasPhrase("lancer de rayon") || c.HasPhrase("trace de rayons"))
			{
				call.Set("mode", "raytraced");
				c.ConsumeWords("raytraced", "raytracing", "pathtraced", "raytrace", "ray", "traced", "tracing", "path", "lancer", "de", "rayons", "rayon", "trace", "en", "mode");
			}
			else if (c.Has("rendered"))
			{
				call.Set("mode", "rendered");
				c.ConsumeWords("rendered", "mode");
			}
		}
		Place(c, env, call, true, out Question q);
		return q;
	}

	/// <summary>
	/// "a 10 second animation", "10-second", "10 s", "une animation de 10 secondes", "a 2 minute film", "half a minute": the length of an animation (QC-8 M6: it was read as 10 o'clock).
	/// Returns a question when the length is out of reach (more than 41 seconds at 24 pictures per second, or less than a quarter of a second).
	/// </summary>
	private static Question ReadDuration(Clause c, IntentCall call)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Consumed.Contains(i))
			{
				continue;
			}
			double seconds = -1.0;
			int last = i;
			if (c.Toks[i].Kind == TokKind.Number)
			{
				int j = i + 1;
				if (j < c.Toks.Count && c.Toks[j].IsSym("-"))
				{
					j++;
				}
				if (j < c.Toks.Count && c.Toks[j].Kind == TokKind.Word)
				{
					string u = c.Toks[j].Fold;
					double mult = u == "second" || u == "seconds" || u == "seconde" || u == "secondes" || u == "sec" || u == "secs" || u == "s" ? 1.0 : u == "minute" || u == "minutes" || u == "min" || u == "mins" || u == "mn" ? 60.0 : 0.0;
					if (mult > 0.0)
					{
						seconds = c.Toks[i].Num.Value * mult;
						last = j;
					}
				}
			}
			else if (c.Toks[i].Kind == TokKind.Word && (c.Fold(i) == "half" || c.Fold(i) == "demi" || c.Fold(i) == "demie") && i + 1 < c.Toks.Count)
			{
				int j = i + 1;
				if (c.Fold(j) == "a" || c.Fold(j) == "une" || c.Fold(j) == "un")
				{
					j++;
				}
				if (j < c.Toks.Count && (c.Fold(j) == "minute" || c.Fold(j) == "minutes"))
				{
					seconds = 30.0;
					last = j;
				}
			}
			if (seconds < 0.0)
			{
				continue;
			}
			c.Consume(i, last);
			c.ConsumeWords("long", "longue", "de", "d", "of", "a", "an", "une", "un", "film", "video", "clip");
			if (seconds < 0.25 || seconds > MaxDurationSeconds)
			{
				Question q = OpHelp.Choose("animation-length", "An animation can last from a quarter of a second to " + OpHelp.Format(MaxDurationSeconds, 0) + " seconds (" + OpHelp.Format(Math.Floor(MaxDurationSeconds * DefaultFps), 0) + " pictures at " + OpHelp.Format(DefaultFps, 0) + " per second); " + OpHelp.Format(seconds) + " seconds is out of that range. How long should it be?", "Une animation dure de un quart de seconde à " + OpHelp.Format(MaxDurationSeconds, 0) + " secondes (" + OpHelp.Format(Math.Floor(MaxDurationSeconds * DefaultFps), 0) + " images à " + OpHelp.Format(DefaultFps, 0) + " par seconde) ; " + OpHelp.Format(seconds) + " secondes sortent de cette plage. Quelle durée voulez-vous ?");
				q.FreeSlot = "duration";
				return q;
			}
			call.Set("duration", seconds);
			return null;
		}
		return null;
	}

	private static void ReadSize(Clause c, IntentCall call)
	{
		for (int i = 0; i < c.Toks.Count; i++)
		{
			if (c.Consumed.Contains(i))
			{
				continue;
			}
			// 1920 x 1080, 1920 by 1080, 1920 par 1080
			if (c.Toks[i].Kind == TokKind.Number && i + 2 < c.Toks.Count && (c.Fold(i + 1) == "x" || c.Fold(i + 1) == "by" || c.Fold(i + 1) == "par" || c.Toks[i + 1].IsSym("\u00D7")) && c.Toks[i + 2].Kind == TokKind.Number)
			{
				double w = c.Toks[i].Num.Value, h = c.Toks[i + 2].Num.Value;
				if (w >= 16 && w <= 16384 && h >= 16 && h <= 16384 && !c.Toks[i].Num.HasDecimals && !c.Toks[i + 2].Num.HasDecimals)
				{
					call.Set("width", w);
					call.Set("height", h);
					c.Consume(i, i + 2);
					c.ConsumeWords("pixels", "pixel", "px", "resolution", "size", "taille", "en", "at", "a");
					return;
				}
			}
			string glued = TerrainReader.Glued(c, i, out int end);
			double width = 0;
			switch (glued)
			{
			case "4k": case "uhd": case "2160p": width = 3840; break;
			case "8k": width = 7680; break;
			case "2k": case "1440p": width = 2560; break;
			case "1080p": case "fhd": width = 1920; break;
			case "720p": width = 1280; break;
			}
			if (width > 0)
			{
				call.Set("width", width);
				c.Consume(i, end);
				c.ConsumeWords("in", "en", "at", "a", "resolution", "size", "taille");
				return;
			}
			if ((glued == "full" || glued == "plein") && (c.Fold(i + 1) == "hd" || c.Fold(i + 1) == "definition"))
			{
				call.Set("width", 1920);
				c.Consume(i, i + 1);
				c.ConsumeWords("in", "en", "at", "a", "resolution", "size", "taille");
				return;
			}
			// "3000 pixels wide", "large de 3000 pixels", "width 3000"
			if (c.Toks[i].Kind == TokKind.Number && !c.Toks[i].Num.HasDecimals && i + 1 < c.Toks.Count && (c.Fold(i + 1) == "pixels" || c.Fold(i + 1) == "pixel" || c.Fold(i + 1) == "px"))
			{
				double v = c.Toks[i].Num.Value;
				if (v >= 16 && v <= 16384)
				{
					bool tall = c.Has("high", "tall", "haute", "haut", "hauteur", "height");
					call.Set(tall ? "height" : "width", v);
					c.Consume(i, i + 1);
					c.ConsumeWords("wide", "width", "large", "larges", "largeur", "de", "high", "tall", "haute", "haut", "hauteur", "height");
					return;
				}
			}
		}
	}
}
