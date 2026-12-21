using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.AnyPlace;
using Terra.Core;

namespace Terra.Intent;

/// <summary>
/// What a request in words puts into the saved settings before a command or a window starts: the values of its slots (a picture size, a time of day, a place, a plant's light) become settings of the job
/// defaults or of the plant tools, checked by the same rules as the settings window (<see cref="JobOptions"/>, <see cref="OptionRanges"/>). Nothing here needs Rhino; the plug-in only loads and saves the settings.
/// </summary>
public static class IntentSettings
{
	public static readonly string[] TerrainSettingIds = { "exaggeration", "contour-interval", "accuracy", "solid", "base", "surface" };

	/// <summary>The French word of a choice slot value of the plant plan ("shade" is "ombre"): the French line of a plan named the value in English (fix round U, QC-7 m-8). A value with no entry is shown as it is.</summary>
	public static string FrChoice(string slot, string value)
	{
		string key = slot + ":" + value;
		return FrChoices.TryGetValue(key, out string fr) ? fr : value;
	}

	private static readonly Dictionary<string, string> FrChoices = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["light:shade"] = "ombre", ["light:part"] = "mi-ombre", ["light:full"] = "plein soleil",
		["moisture:dry"] = "sec", ["moisture:moderate"] = "modérée", ["moisture:wet"] = "humide",
		["soil:acid"] = "acide", ["soil:neutral"] = "neutre", ["soil:alkaline"] = "alcalin",
		["style:drifts"] = "massifs", ["style:rows"] = "rangs", ["style:grid"] = "quadrillage", ["style:scatter"] = "semis épars",
		["goal:Pollinators"] = "pollinisateurs", ["goal:Wildlife"] = "faune", ["goal:Food"] = "plantes comestibles", ["goal:LowWater"] = "peu d'eau", ["goal:Fragrance"] = "parfum", ["goal:Colour"] = "couleur", ["goal:Screening"] = "écran de verdure", ["goal:Shade"] = "ombrage",
	};

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static SettingChange J(string path, string value, string en, string fr)
	{
		return new SettingChange { Store = "job", Path = path, Value = value, Text = new Bilingual(en, fr) };
	}

	private static SettingChange P(string path, string value, string en, string fr)
	{
		return new SettingChange { Store = "plants", Path = path, Value = value, Text = new Bilingual(en, fr) };
	}

	private static string Metres(string v, bool fr)
	{
		return double.TryParse(v, NumberStyles.Float, Inv, out double d) ? OpHelp.Metres(d, fr) : v;
	}

	/// <summary>The setting of a "set ... to ..." request.</summary>
	public static IEnumerable<SettingChange> ForTerrainSet(string setting, string value)
	{
		switch (setting)
		{
		case "exaggeration":
			yield return J("Origin.Exaggeration", value, "relief exaggeration " + value + " times", "exagération du relief " + value + " fois");
			break;
		case "contour-interval":
			yield return J("Style.ContourInterval", value, "contour lines every " + Metres(value, false), "courbes de niveau tous les " + Metres(value, true));
			break;
		case "accuracy":
			yield return J("Surface.MaxError", value, "the surface may differ from the data by at most " + Metres(value, false), "la surface peut s'écarter des données de " + Metres(value, true) + " au plus");
			break;
		case "solid":
			yield return J("Solid.Enabled", value, value == "true" ? "a closed solid is made" : "only the top surface is made", value == "true" ? "un solide fermé est fabriqué" : "seule la surface du dessus est fabriquée");
			break;
		case "base":
			yield return J("Solid.Base", value, "the base is " + value, "la base est " + (value == "Flat" ? "plate" : value == "Shell" ? "en coque" : value == "Plinth" ? "en socle" : "en gradins"));
			break;
		case "base-depth":
			yield return J("Solid.BaseDepth", value, "the solid goes " + Metres(value, false) + " below the lowest point", "le solide descend de " + Metres(value, true) + " sous le point le plus bas");
			break;
		case "surface":
			yield return J("Surface.Mode", value, value == "ExactGrid" ? "the surface keeps every data point (exact grid)" : "the surface keeps only the points it needs (adaptive)", value == "ExactGrid" ? "la surface garde chaque point de données (grille exacte)" : "la surface ne garde que les points nécessaires (adaptatif)");
			break;
		}
	}

	/// <summary>The settings of "build the terrain ..." (solid, exaggeration, error, surface).</summary>
	public static IEnumerable<SettingChange> ForBuild(IDictionary<string, string> slots)
	{
		string Get(string k) => slots != null && slots.TryGetValue(k, out string v) ? v : "";
		if (Get("solid").Length > 0)
		{
			foreach (SettingChange c in ForTerrainSet("solid", Get("solid")))
			{
				yield return c;
			}
		}
		if (Get("exaggeration").Length > 0)
		{
			foreach (SettingChange c in ForTerrainSet("exaggeration", Get("exaggeration")))
			{
				yield return c;
			}
		}
		if (Get("surface").Length > 0)
		{
			foreach (SettingChange c in ForTerrainSet("surface", Get("surface") == "exact" ? "ExactGrid" : "AdaptiveTin"))
			{
				yield return c;
			}
		}
		if (Get("error").Length > 0)
		{
			foreach (SettingChange c in ForTerrainSet("accuracy", Get("error")))
			{
				yield return c;
			}
		}
		if (Get("baseDepth").Length > 0)
		{
			foreach (SettingChange c in ForTerrainSet("base-depth", Get("baseDepth")))
			{
				yield return c;
			}
		}
	}

	/// <summary>The settings that the slots of an operation of the environment, plant or render module ask for (empty for the others).</summary>
	public static List<SettingChange> ForModule(string operationId, IDictionary<string, string> slots)
	{
		List<SettingChange> list = new List<SettingChange>();
		string Get(string k) => slots != null && slots.TryGetValue(k, out string v) ? v : "";
		string module = operationId.Substring(0, operationId.IndexOf('.') < 0 ? operationId.Length : operationId.IndexOf('.'));
		string place = Get("place");
		PlaceFix fix = null;
		if (place.Length > 0)
		{
			PlaceParser.TryParse(place, out fix, out Msg _);
		}
		switch (module)
		{
		case "env":
			if (place.Length > 0)
			{
				if (fix != null)
				{
					list.Add(J("Env.PlaceMode", "Manual", "the place is typed in the settings", "le lieu est saisi dans les réglages"));
					list.Add(J("Env.Latitude", fix.Lat.ToString("0.######", Inv), "latitude " + Deg(fix.Lat, false) + " (" + place + ")", "latitude " + Deg(fix.Lat, true) + " (" + place + ")"));
					list.Add(J("Env.Longitude", fix.Lon.ToString("0.######", Inv), "longitude " + Deg(fix.Lon, false), "longitude " + Deg(fix.Lon, true)));
				}
				else
				{
					list.Add(J("Env.PlaceMode", "ByName", "the place is \"" + place + "\"", "le lieu est « " + place + " »"));
					list.Add(J("Env.PlaceName", place, "place name " + place, "nom du lieu " + place));
				}
			}
			if (Get("units").Length > 0)
			{
				list.Add(J("Env.Units", Get("units") == "imperial" ? "Imperial" : "Metric", "units " + Get("units"), "unités " + (Get("units") == "imperial" ? "impériales" : "métriques")));
			}
			if (Get("format").Length > 0)
			{
				list.Add(J("Env.ReportFormat", char.ToUpperInvariant(Get("format")[0]) + Get("format").Substring(1), "report files " + Get("format"), "fichiers du rapport " + Get("format")));
			}
			if (Get("days").Length > 0)
			{
				list.Add(J("Env.ForecastDays", Get("days"), Get("days") + " days of forecast", Get("days") + " jours de prévisions"));
			}
			break;
		case "plants":
			foreach (string key in new[] { "light", "moisture", "soil" })
			{
				if (Get(key).Length > 0)
				{
					list.Add(P("Site." + char.ToUpperInvariant(key[0]) + key.Substring(1), Get(key), key + " " + Get(key), (key == "light" ? "lumière " : key == "moisture" ? "humidité " : "sol ") + FrChoice(key, Get(key))));
				}
			}
			if (Get("style").Length > 0)
			{
				list.Add(P("Layout.Style", Get("style"), "layout " + Get("style"), "disposition " + FrChoice("style", Get("style"))));
			}
			if (Get("goal").Length > 0)
			{
				list.Add(P("Goals." + Get("goal"), "true", "goal: " + Get("goal"), "objectif : " + FrChoice("goal", Get("goal"))));
			}
			if (Get("count").Length > 0)
			{
				list.Add(P("Plants.Count", Get("count"), Get("count") + " plants", Get("count") + " plantes"));
			}
			if (fix != null)
			{
				list.Add(P("Site.Latitude", fix.Lat.ToString("0.######", Inv), "latitude " + Deg(fix.Lat, false) + " (" + place + ")", "latitude " + Deg(fix.Lat, true) + " (" + place + ")"));
				list.Add(P("Site.Longitude", fix.Lon.ToString("0.######", Inv), "longitude " + Deg(fix.Lon, false), "longitude " + Deg(fix.Lon, true)));
			}
			break;
		case "render":
			if (Get("width").Length > 0)
			{
				list.Add(J("Render.ImageWidth", Get("width"), "picture width " + Get("width") + " pixels", "largeur de l'image " + Get("width") + " pixels"));
			}
			if (Get("height").Length > 0)
			{
				list.Add(J("Render.ImageHeight", Get("height"), "picture height " + Get("height") + " pixels", "hauteur de l'image " + Get("height") + " pixels"));
			}
			if (Get("quality").Length > 0)
			{
				list.Add(J("Render.Quality", Cap(Get("quality")), "quality " + Get("quality"), "qualité " + Get("quality")));
			}
			if (Get("view").Length > 0)
			{
				list.Add(J("Render.View", Cap(Get("view")), "view " + Get("view"), "vue " + Get("view")));
			}
			if (Get("kind").Length > 0)
			{
				list.Add(J("Render.AnimationKind", Cap(Get("kind")), "animation " + Get("kind"), "animation " + Get("kind")));
			}
			if (Get("frames").Length > 0)
			{
				list.Add(J("Render.AnimationFrames", Get("frames"), Get("frames") + " frames", Get("frames") + " images"));
			}
			else if (Get("duration").Length > 0 && double.TryParse(Get("duration"), NumberStyles.Float, Inv, out double seconds))
			{
				// a length in seconds becomes pictures at the default 24 per second (QC-8 M6)
				int pictures = Math.Max(2, (int)Math.Round(seconds * ModuleReaders.DefaultFps));
				list.Add(J("Render.AnimationFrames", pictures.ToString(Inv), seconds.ToString("0.##", Inv) + " seconds (" + pictures.ToString(Inv) + " pictures at 24 per second)", seconds.ToString("0.##", Inv).Replace('.', ',') + " secondes (" + pictures.ToString(Inv) + " images à 24 par seconde)"));
			}
			if (Get("format").Length > 0)
			{
				list.Add(J("Render.ExportFormat", Cap(Get("format")), "file format " + Get("format"), "format de fichier " + Get("format")));
			}
			if (Get("mode").Length > 0)
			{
				list.Add(J("Render.LookMode", Cap(Get("mode")), "look " + Get("mode"), "aspect " + Get("mode")));
			}
			if (Get("time").Length > 0)
			{
				list.Add(J("Sun.Time", Get("time"), "time of day " + Get("time"), "heure " + Get("time")));
			}
			if (Get("date").Length > 0)
			{
				list.Add(J("Sun.Date", Get("date"), "day " + Get("date"), "jour " + Get("date")));
			}
			if (fix != null)
			{
				list.Add(J("Sun.PlaceMode", "Manual", "the place is typed in the settings", "le lieu est saisi dans les réglages"));
				list.Add(J("Sun.Latitude", fix.Lat.ToString("0.######", Inv), "latitude " + Deg(fix.Lat, false) + " (" + place + ")", "latitude " + Deg(fix.Lat, true) + " (" + place + ")"));
				list.Add(J("Sun.Longitude", fix.Lon.ToString("0.######", Inv), "longitude " + Deg(fix.Lon, false), "longitude " + Deg(fix.Lon, true)));
				list.Add(J("Sun.TimeZone", "", "the time zone follows the place", "le fuseau horaire suit le lieu"));
			}
			break;
		}
		return list;
	}

	private static string Cap(string s)
	{
		return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
	}

	private static readonly Dictionary<string, string[]> PlantChoices = new Dictionary<string, string[]>(StringComparer.Ordinal)
	{
		["Site.Light"] = new[] { "shade", "part", "full" },
		["Site.Moisture"] = new[] { "dry", "moderate", "wet" },
		["Site.Soil"] = new[] { "acid", "neutral", "alkaline" },
		["Layout.Style"] = new[] { "drifts", "rows", "grid", "scatter" }
	};

	private static readonly string[] PlantGoals = { "Pollinators", "Wildlife", "Food", "Fragrance", "Colour", "Screening", "Shade", "LowWater", "CutFlowers", "Groundcover" };

	/// <summary>Null when every change would be accepted (same rules as the settings window); else the reason in English.</summary>
	public static string Validate(IEnumerable<SettingChange> changes)
	{
		Job scratch = new Job();
		foreach (SettingChange c in changes)
		{
			if (c.Store == "plants")
			{
				string why = ValidatePlant(c);
				if (why != null)
				{
					return why;
				}
				continue;
			}
			if (!JobOptions.TrySet(scratch, c.Path, c.Value, out string error))
			{
				return error;
			}
		}
		return null;
	}

	private static string ValidatePlant(SettingChange c)
	{
		if (PlantChoices.TryGetValue(c.Path, out string[] choices))
		{
			return choices.Contains(c.Value, StringComparer.Ordinal) ? null : c.Path + " must be one of " + string.Join(", ", choices);
		}
		if (c.Path.StartsWith("Goals.", StringComparison.Ordinal))
		{
			return PlantGoals.Contains(c.Path.Substring(6), StringComparer.Ordinal) && (c.Value == "true" || c.Value == "false") ? null : "unknown goal " + c.Path;
		}
		if (!double.TryParse(c.Value, NumberStyles.Float, Inv, out double d))
		{
			return c.Path + " is not a number";
		}
		switch (c.Path)
		{
		case "Plants.Count":
			return d >= 1 && d <= 40 && Math.Abs(d - Math.Round(d)) < 1e-9 ? null : "the number of plants is from 1 to 40";
		case "Site.Latitude":
			return d >= -90 && d <= 90 ? null : "the latitude is from -90 to 90";
		case "Site.Longitude":
			return d >= -180 && d <= 180 ? null : "the longitude is from -180 to 180";
		}
		return "unknown plant setting " + c.Path;
	}

	/// <summary>The changes as one sentence for the plan ("Settings used: ...").</summary>
	public static string Describe(IEnumerable<SettingChange> changes)
	{
		return "Settings used: " + Join(changes) + ".";
	}

	public static string DescribeFr(IEnumerable<SettingChange> changes)
	{
		return "Réglages utilisés : " + JoinFr(changes) + ".";
	}

	/// <summary>The changes as a list of short phrases ("relief exaggeration 2 times; contour lines every 5 m").</summary>
	public static string Join(IEnumerable<SettingChange> changes)
	{
		return string.Join("; ", changes.Select(c => c.Text.En));
	}

	public static string JoinFr(IEnumerable<SettingChange> changes)
	{
		return string.Join(" ; ", changes.Select(c => c.Text.Fr));
	}

	private static string Deg(double v, bool fr)
	{
		string s = Math.Round(v, 4).ToString("0.####", Inv);
		return fr ? s.Replace('.', ',') : s;
	}

	/// <summary>Puts the "job" changes into a job, with the two rules of the surface that the build command also applies (an error bound needs the adaptive surface; the adaptive surface needs an error bound). Null when done; else the reason.</summary>
	public static string ApplyTo(Job job, IEnumerable<SettingChange> changes)
	{
		bool errorSet = false, modeSet = false;
		foreach (SettingChange c in changes.Where(x => x.Store == "job"))
		{
			if (!JobOptions.TrySet(job, c.Path, c.Value, out string error))
			{
				return error;
			}
			errorSet |= c.Path == "Surface.MaxError" && double.TryParse(c.Value, NumberStyles.Float, Inv, out double e) && e > 0;
			modeSet |= c.Path == "Surface.Mode";
		}
		if (errorSet && !modeSet && job.Surface.Mode == SurfaceMode.ExactGrid)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
		}
		if (job.Surface.Mode == SurfaceMode.AdaptiveTin && job.Surface.MaxError <= 0.0)
		{
			job.Surface.MaxError = 0.05;
		}
		if (job.Surface.Mode == SurfaceMode.ExactGrid && modeSet && !errorSet)
		{
			job.Surface.MaxError = 0.0;
		}
		return null;
	}

	/// <summary>Loads the settings from the host, puts the changes in and saves them (the plant settings go to their own store). Null when done; else the reason.</summary>
	public static string ApplyTo(ISettingsIntentHost host, IList<SettingChange> changes)
	{
		if (changes.Any(c => c.Store == "job"))
		{
			Job job = host.Load();
			string err = ApplyTo(job, changes);
			if (err != null)
			{
				return err;
			}
			host.Save(job);
		}
		List<KeyValuePair<string, string>> plants = changes.Where(c => c.Store == "plants").Select(c => new KeyValuePair<string, string>(c.Path, c.Value)).ToList();
		if (plants.Count > 0 && !host.SetPlants(plants, out string perr))
		{
			return perr;
		}
		return null;
	}
}
