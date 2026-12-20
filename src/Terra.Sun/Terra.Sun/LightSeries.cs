using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace Terra.Sun;

/// <summary>Named moments of the day for a render series.</summary>
public enum LightMoment
{
	BlueHourDawn,
	Sunrise,
	GoldenMorning,
	MidMorning,
	SolarNoon,
	MidAfternoon,
	GoldenEvening,
	Sunset,
	BlueHourDusk,
	/// <summary>The Sun at its lowest in a polar day (the midnight sun).</summary>
	MidnightSun,
	/// <summary>A moment given as a clock time or as an equal step of the day.</summary>
	Custom,
}

/// <summary>How the pictures of a series are chosen.</summary>
public enum SeriesKind
{
	/// <summary>The story of one day: blue hour, sunrise, golden morning, mid-morning, noon, mid-afternoon, golden evening, sunset, blue hour.</summary>
	DayStory,
	/// <summary>A number of pictures evenly spread between sunrise and sunset.</summary>
	EqualSteps,
	/// <summary>One picture every so many minutes between sunrise and sunset.</summary>
	EveryMinutes,
	/// <summary>Pictures at given clock times.</summary>
	ClockTimes,
	/// <summary>One picture at solar noon on each solstice and equinox (four pictures), named for the hemisphere.</summary>
	FourSeasons,
	/// <summary>One picture at solar noon on the 21st of each month.</summary>
	TwelveMonths,
}

/// <summary>Everything needed to plan a series.</summary>
public sealed class SeriesRequest
{
	public Observer Observer { get; set; }
	public ZoneInfo Zone { get; set; }
	public SunFrame Frame { get; set; }
	public SeriesKind Kind { get; set; } = SeriesKind.DayStory;
	/// <summary>The civil date of the day-based kinds (local date).</summary>
	public DateTime Date { get; set; }
	/// <summary>The year of the year-based kinds.</summary>
	public int Year { get; set; }
	/// <summary>Number of pictures for EqualSteps.</summary>
	public int Count { get; set; } = 8;
	/// <summary>Minutes between pictures for EveryMinutes.</summary>
	public double Minutes { get; set; } = 60.0;
	/// <summary>Clock times "HH:mm" for ClockTimes.</summary>
	public IList<string> Times { get; set; } = new List<string>();
	/// <summary>Largest number of pictures a plan may contain.</summary>
	public int MaxPictures { get; set; } = 400;
}

/// <summary>One picture of a series.</summary>
public sealed class LightShot
{
	/// <summary>1-based index.</summary>
	public int Index { get; internal set; }
	public int Total { get; internal set; }
	public LightMoment Moment { get; internal set; }
	/// <summary>Resource key of the moment name (sun.moment.*), or of a season/month name.</summary>
	public string NameKey { get; internal set; }
	/// <summary>Text arguments of the name key, if any.</summary>
	public string NameArg { get; internal set; } = "";
	public double UnixSeconds { get; internal set; }
	public DateTime Utc { get; internal set; }
	public DateTime Local { get; internal set; }
	public int OffsetSeconds { get; internal set; }
	public string ZoneId { get; internal set; }
	public double Azimuth { get; internal set; }
	public double Elevation { get; internal set; }
	public double ElevationGeometric { get; internal set; }
	/// <summary>Unit vector towards the Sun in the model.</summary>
	public Vec3 Direction { get; internal set; }
	/// <summary>Direct sun strength 0 to 1 relative to the Sun at the zenith.</summary>
	public double Intensity { get; internal set; }
	public double ColorTemperatureK { get; internal set; }
	public byte R { get; internal set; }
	public byte G { get; internal set; }
	public byte B { get; internal set; }
	/// <summary>Suggested exposure value at ISO 100.</summary>
	public double SuggestedEv { get; internal set; }
	/// <summary>True when the Sun's centre is below the horizon: only skylight.</summary>
	public bool BelowHorizon { get; internal set; }
	/// <summary>Why this picture is not what the kind asked for, as a resource key; empty when it is.</summary>
	public string NoteKey { get; internal set; } = "";

	/// <summary>"Picture 3 of 8" in the language asked for.</summary>
	public string Counter(bool french)
	{
		return SunText.F("sun.series.picture", french, Index, Total);
	}

	/// <summary>The moment's name in the language asked for.</summary>
	public string Name(bool french)
	{
		string baseName = SunText.T(NameKey, french);
		return NameArg.Length == 0 ? baseName : baseName + " " + NameArg;
	}

	/// <summary>"Picture 3 of 8 - Sunset - 2026-06-21 21:29" in the language asked for.</summary>
	public string Caption(bool french)
	{
		return Counter(french) + " - " + Name(french) + " - " + Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
	}

	/// <summary>A file name that sorts in picture order and is valid on every file system.</summary>
	public string FileName(string extension = ".png")
	{
		string slug = new string(Name(false).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
		while (slug.Contains("--"))
		{
			slug = slug.Replace("--", "-");
		}
		slug = slug.Trim('-');
		int w = Math.Max(2, Total.ToString(CultureInfo.InvariantCulture).Length);
		return "picture-" + Index.ToString("D" + w, CultureInfo.InvariantCulture) + "-of-" + Total.ToString("D" + w, CultureInfo.InvariantCulture) + "_" + Local.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture) + "_" + slug + extension;
	}
}

/// <summary>Plans a series of renderings of one place in different natural light, for any place and date.</summary>
public static class LightSeries
{
	private sealed class Pending
	{
		public LightMoment Moment;
		public string NameKey;
		public string NameArg = "";
		public double Unix;
		public string Note = "";
	}

	private static readonly string[] MomentKeys =
	{
		"sun.moment.bluedawn", "sun.moment.sunrise", "sun.moment.goldenmorning", "sun.moment.midmorning", "sun.moment.noon",
		"sun.moment.midafternoon", "sun.moment.goldenevening", "sun.moment.sunset", "sun.moment.bluedusk", "sun.moment.midnightsun", "sun.moment.custom",
	};

	/// <summary>Elevations at which the named moments are photographed (degrees of the Sun's centre).</summary>
	public const double BlueHourElevation = -5.0, SunriseElevation = 1.0, GoldenElevation = 8.0;

	/// <summary>Plans the pictures. The list is empty only when the request asks for nothing.</summary>
	public static IReadOnlyList<LightShot> Plan(SeriesRequest r)
	{
		if (r == null || r.Observer == null || r.Zone == null) throw new ArgumentException("request");
		var list = new List<Pending>();
		switch (r.Kind)
		{
			case SeriesKind.DayStory: DayStory(r, list); break;
			case SeriesKind.EqualSteps: EqualSteps(r, list); break;
			case SeriesKind.EveryMinutes: EveryMinutes(r, list); break;
			case SeriesKind.ClockTimes: ClockTimes(r, list); break;
			case SeriesKind.FourSeasons: FourSeasons(r, list); break;
			case SeriesKind.TwelveMonths: TwelveMonths(r, list); break;
		}
		if (list.Count > r.MaxPictures)
		{
			list = list.Take(r.MaxPictures).ToList();
		}
		var shots = new List<LightShot>();
		for (int i = 0; i < list.Count; i++)
		{
			shots.Add(Make(r, list[i], i + 1, list.Count));
		}
		return shots;
	}

	private static LightShot Make(SeriesRequest r, Pending p, int index, int total)
	{
		SunPosition pos = Solar.At(r.Observer, p.Unix);
		long s = (long)Math.Round(p.Unix);
		double cct = LightModel.ColorTemperatureK(pos.Elevation);
		LightModel.ColorTemperatureToSrgb(cct, out byte rr, out byte gg, out byte bb);
		return new LightShot
		{
			Index = index,
			Total = total,
			Moment = p.Moment,
			NameKey = p.NameKey,
			NameArg = p.NameArg,
			UnixSeconds = p.Unix,
			Utc = SunTime.FromUnix(s),
			Local = r.Zone.ToLocal(s),
			OffsetSeconds = r.Zone.OffsetAt(s),
			ZoneId = r.Zone.Id,
			Azimuth = pos.Azimuth,
			Elevation = pos.Elevation,
			ElevationGeometric = pos.ElevationGeometric,
			Direction = r.Frame.SunDirection(pos),
			Intensity = LightModel.DirectIntensity(pos.Elevation),
			ColorTemperatureK = cct,
			R = rr,
			G = gg,
			B = bb,
			SuggestedEv = LightModel.SuggestedEv100(pos.ElevationGeometric),
			BelowHorizon = pos.ElevationGeometric <= 0.0,
			NoteKey = p.Note,
		};
	}

	private static double? CrossAt(SeriesRequest r, long start, long end, double elevation, bool rising)
	{
		var c = SunEvents.Crossings(r.Observer, start, end, elevation);
		foreach (var x in c)
		{
			if (x.rising == rising)
			{
				return x.unix;
			}
		}
		return null;
	}

	private static void DayStory(SeriesRequest r, List<Pending> list)
	{
		r.Zone.DayRange(r.Date, out long start, out long end);
		SunDay day = SunEvents.ForRange(r.Observer, r.Zone, r.Date.Date, start, end);
		if (day.State == SunDayState.PolarDay)
		{
			// the midnight sun: the Sun never sets, so the day is told by its height instead
			var lowest = day.First(SunEventKind.SolarMidnight);
			var noon = day.First(SunEventKind.SolarNoon);
			double mid = lowest != null ? lowest.UnixSeconds : start;
			Add(list, LightMoment.MidnightSun, mid, "polarday");
			if (noon != null)
			{
				Add(list, LightMoment.MidMorning, 0.5 * (mid + noon.UnixSeconds), "polarday");
				Add(list, LightMoment.SolarNoon, noon.UnixSeconds, "polarday");
				double after = noon.UnixSeconds + (noon.UnixSeconds - mid) * 0.5;
				Add(list, LightMoment.MidAfternoon, after, "polarday");
			}
			return;
		}
		if (day.State == SunDayState.PolarNight)
		{
			var noon = day.First(SunEventKind.SolarNoon);
			if (noon != null)
			{
				Add(list, LightMoment.SolarNoon, noon.UnixSeconds, "polarnight");
			}
			return;
		}
		var blueM = CrossAt(r, start, end, BlueHourElevation, true);
		var riseM = CrossAt(r, start, end, SunriseElevation, true);
		var goldM = CrossAt(r, start, end, GoldenElevation, true);
		var goldE = CrossAt(r, start, end, GoldenElevation, false);
		var setE = CrossAt(r, start, end, SunriseElevation, false);
		var blueE = CrossAt(r, start, end, BlueHourElevation, false);
		SunEvent n = day.First(SunEventKind.SolarNoon);
		if (blueM.HasValue) Add(list, LightMoment.BlueHourDawn, blueM.Value, "");
		if (riseM.HasValue) Add(list, LightMoment.Sunrise, riseM.Value, "");
		if (goldM.HasValue) Add(list, LightMoment.GoldenMorning, goldM.Value, "");
		if (n != null)
		{
			double a = goldM ?? riseM ?? start;
			if (a < n.UnixSeconds) Add(list, LightMoment.MidMorning, 0.5 * (a + n.UnixSeconds), "");
			Add(list, LightMoment.SolarNoon, n.UnixSeconds, "");
			double b = goldE ?? setE ?? end;
			if (b > n.UnixSeconds) Add(list, LightMoment.MidAfternoon, 0.5 * (b + n.UnixSeconds), "");
		}
		if (goldE.HasValue) Add(list, LightMoment.GoldenEvening, goldE.Value, "");
		if (setE.HasValue) Add(list, LightMoment.Sunset, setE.Value, "");
		if (blueE.HasValue) Add(list, LightMoment.BlueHourDusk, blueE.Value, "");
		list.Sort((x, y) => x.Unix.CompareTo(y.Unix));
		// at high latitudes in summer the Sun may not get low enough for the blue hour or high enough for golden light: fewer pictures, never invented ones
	}

	private static void Add(List<Pending> list, LightMoment m, double unix, string note)
	{
		list.Add(new Pending { Moment = m, NameKey = MomentKeys[(int)m], Unix = unix, Note = note.Length == 0 ? "" : "sun.note." + note });
	}

	private static bool DaylightWindow(SeriesRequest r, out double a, out double b, out string note)
	{
		r.Zone.DayRange(r.Date, out long start, out long end);
		SunDay day = SunEvents.ForRange(r.Observer, r.Zone, r.Date.Date, start, end);
		note = "";
		a = start;
		b = end;
		if (day.State == SunDayState.PolarNight)
		{
			note = "sun.note.polarnight";
			return false;
		}
		if (day.State == SunDayState.PolarDay)
		{
			note = "sun.note.polarday";
			return true;
		}
		var rise = day.Sunrise;
		var set = day.Sunset;
		if (rise != null && set != null && rise.UnixSeconds < set.UnixSeconds)
		{
			a = rise.UnixSeconds;
			b = set.UnixSeconds;
			return true;
		}
		// the sunny part wraps around the civil midnight: use the longest interval above the horizon
		var cr = SunEvents.Crossings(r.Observer, start, end, SunEvents.SunriseElevationDeg);
		double best = 0, cursor = start;
		bool above = Solar.At(r.Observer, start).ElevationGeometric > SunEvents.SunriseElevationDeg;
		foreach (var c in cr.Concat(new[] { ((double)end, !above) }))
		{
			if (above && c.Item1 - cursor > best)
			{
				best = c.Item1 - cursor;
				a = cursor;
				b = c.Item1;
			}
			above = c.Item2;
			cursor = c.Item1;
		}
		return best > 0;
	}

	private static void EqualSteps(SeriesRequest r, List<Pending> list)
	{
		int n = Math.Max(1, Math.Min(r.MaxPictures, r.Count));
		if (!DaylightWindow(r, out double a, out double b, out string note))
		{
			r.Zone.DayRange(r.Date, out long s, out long e);
			var noon = SunEvents.ForRange(r.Observer, r.Zone, r.Date.Date, s, e).First(SunEventKind.SolarNoon);
			Add(list, LightMoment.SolarNoon, noon != null ? noon.UnixSeconds : 0.5 * (s + e), "polarnight");
			return;
		}
		for (int k = 0; k < n; k++)
		{
			Add(list, LightMoment.Custom, a + (k + 0.5) / n * (b - a), note.Length == 0 ? "" : note.Substring(9));
		}
	}

	private static void EveryMinutes(SeriesRequest r, List<Pending> list)
	{
		double m = Math.Max(1.0, r.Minutes);
		if (!DaylightWindow(r, out double a, out double b, out string note))
		{
			return;
		}
		// start on the first multiple of the step of the local clock inside the daylight window
		double step = m * 60.0;
		int off = r.Zone.OffsetAt((long)a);
		double first = Math.Ceiling((a + off) / step) * step - off;
		for (double t = first; t <= b && list.Count < r.MaxPictures; t += step)
		{
			Add(list, LightMoment.Custom, t, note.Length == 0 ? "" : note.Substring(9));
		}
	}

	/// <summary>Parses "HH:mm" or "H:mm" or "HH.mm" (24 hour clock) to minutes after midnight; false when invalid.</summary>
	public static bool TryParseClock(string text, out int minutes)
	{
		minutes = 0;
		if (string.IsNullOrWhiteSpace(text)) return false;
		string t = text.Trim().Replace('.', ':').Replace('h', ':').Replace('H', ':');
		if (t.EndsWith(":", StringComparison.Ordinal)) t += "00";
		string[] p = t.Split(':');
		if (p.Length < 1 || p.Length > 2) return false;
		if (!int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h)) return false;
		int mi = 0;
		if (p.Length == 2 && !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out mi)) return false;
		if (h < 0 || h > 23 || mi < 0 || mi > 59) return false;
		minutes = h * 60 + mi;
		return true;
	}

	private static void ClockTimes(SeriesRequest r, List<Pending> list)
	{
		foreach (string t in r.Times)
		{
			if (!TryParseClock(t, out int min))
			{
				continue;
			}
			DateTime local = r.Date.Date.AddMinutes(min);
			Add(list, LightMoment.Custom, r.Zone.ToUnix(local), "");
		}
		list.Sort((x, y) => x.Unix.CompareTo(y.Unix));
	}

	private static void FourSeasons(SeriesRequest r, List<Pending> list)
	{
		bool north = Seasons.IsNorthern(r.Observer.Latitude);
		foreach (SeasonEvent e in Seasons.Year(r.Year, r.Observer.Latitude))
		{
			DateTime d = r.Zone.ToLocal((long)Math.Round(e.UnixSeconds)).Date;
			r.Zone.DayRange(d, out long s, out long en);
			var noon = SunEvents.ForRange(r.Observer, r.Zone, d, s, en).First(SunEventKind.SolarNoon);
			string key = e.IsSolstice ? "sun.term." + e.BeginsSeason.ToString().ToLowerInvariant() + ".solstice" : "sun.term." + e.BeginsSeason.ToString().ToLowerInvariant() + ".equinox";
			list.Add(new Pending { Moment = LightMoment.SolarNoon, NameKey = key, Unix = noon != null ? noon.UnixSeconds : 0.5 * (s + en) });
		}
	}

	private static void TwelveMonths(SeriesRequest r, List<Pending> list)
	{
		for (int m = 1; m <= 12; m++)
		{
			DateTime d = new DateTime(r.Year, m, 21);
			r.Zone.DayRange(d, out long s, out long e);
			var noon = SunEvents.ForRange(r.Observer, r.Zone, d, s, e).First(SunEventKind.SolarNoon);
			list.Add(new Pending { Moment = LightMoment.SolarNoon, NameKey = "sun.month." + m.ToString(CultureInfo.InvariantCulture), Unix = noon != null ? noon.UnixSeconds : 0.5 * (s + e) });
		}
	}

	/// <summary>The manifest of a series as JSON (stable key order, invariant numbers): what was planned and which image file belongs to each picture.</summary>
	public static string ManifestJson(IReadOnlyList<LightShot> shots, SeriesRequest r, IReadOnlyList<string> files, bool french)
	{
		var sb = new StringBuilder();
		sb.Append("{\n");
		sb.Append("  \"kind\": \"" + r.Kind + "\",\n");
		sb.Append("  \"latitude\": " + D(r.Observer.Latitude) + ",\n  \"longitude\": " + D(r.Observer.Longitude) + ",\n");
		sb.Append("  \"zone\": \"" + Esc(r.Zone.Id) + "\",\n");
		sb.Append("  \"northAngleDeg\": " + D(r.Frame.NorthAngleDeg) + ",\n");
		sb.Append("  \"pictures\": [\n");
		for (int i = 0; i < shots.Count; i++)
		{
			LightShot s = shots[i];
			string file = files != null && i < files.Count ? files[i] : s.FileName();
			sb.Append("    { \"index\": " + s.Index + ", \"of\": " + s.Total + ", \"caption\": \"" + Esc(s.Caption(french)) + "\", \"moment\": \"" + s.Moment + "\"");
			sb.Append(", \"localTime\": \"" + s.Local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "\", \"utcOffsetSeconds\": " + s.OffsetSeconds + ", \"utc\": \"" + s.Utc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) + "\"");
			sb.Append(", \"azimuth\": " + D(s.Azimuth) + ", \"elevation\": " + D(s.Elevation) + ", \"intensity\": " + D(s.Intensity) + ", \"colorTemperatureK\": " + D(s.ColorTemperatureK));
			sb.Append(", \"color\": \"#" + s.R.ToString("x2", CultureInfo.InvariantCulture) + s.G.ToString("x2", CultureInfo.InvariantCulture) + s.B.ToString("x2", CultureInfo.InvariantCulture) + "\", \"suggestedEv100\": " + D(s.SuggestedEv));
			sb.Append(", \"belowHorizon\": " + (s.BelowHorizon ? "true" : "false") + ", \"file\": \"" + Esc(file) + "\" }" + (i + 1 < shots.Count ? "," : "") + "\n");
		}
		sb.Append("  ]\n}\n");
		return sb.ToString();
	}

	/// <summary>The series as CSV, one row per picture, with a header in the language asked for.</summary>
	public static string ManifestCsv(IReadOnlyList<LightShot> shots, bool french)
	{
		var sb = new StringBuilder();
		sb.Append(SunText.T("sun.csv.header", french) + "\n");
		foreach (LightShot s in shots)
		{
			sb.Append(string.Join(",", new[]
			{
				s.Index.ToString(CultureInfo.InvariantCulture), s.Total.ToString(CultureInfo.InvariantCulture), Q(s.Name(french)), s.Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
				s.ZoneId, D(s.Azimuth), D(s.Elevation), D(s.Intensity), D(s.ColorTemperatureK), D(s.SuggestedEv), Q(s.FileName()),
			}) + "\n");
		}
		return sb.ToString();
	}

	/// <summary>A self-contained HTML contact sheet that lists the pictures with their captions. Image paths are relative.</summary>
	public static string ContactSheetHtml(IReadOnlyList<LightShot> shots, bool french, string title)
	{
		var sb = new StringBuilder();
		sb.Append("<!doctype html>\n<html lang=\"" + (french ? "fr" : "en") + "\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>" + WebUtility.HtmlEncode(title) + "</title>\n");
		sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:16px;background:#fff;color:#1b2a41}@media (prefers-color-scheme: dark){body{background:#14181f;color:#e6ebf2}}h1{font-size:1.3em}.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:12px}figure{margin:0;border:1px solid #c5ccd8;border-radius:6px;padding:8px}img{width:100%;height:auto;display:block}figcaption{font-size:.85em;margin-top:6px}.sw{display:inline-block;width:12px;height:12px;border-radius:50%;margin-right:6px;vertical-align:middle;border:1px solid #888}</style></head><body>\n");
		sb.Append("<h1>" + WebUtility.HtmlEncode(title) + "</h1>\n<div class=\"grid\">\n");
		foreach (LightShot s in shots)
		{
			string c = "#" + s.R.ToString("x2", CultureInfo.InvariantCulture) + s.G.ToString("x2", CultureInfo.InvariantCulture) + s.B.ToString("x2", CultureInfo.InvariantCulture);
			sb.Append("<figure><img src=\"" + WebUtility.HtmlEncode(s.FileName()) + "\" alt=\"" + WebUtility.HtmlEncode(s.Caption(french)) + "\"><figcaption><strong>" + WebUtility.HtmlEncode(s.Counter(french)) + "</strong> - " + WebUtility.HtmlEncode(s.Name(french)) + "<br>" + s.Local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " (" + WebUtility.HtmlEncode(s.ZoneId) + ")<br>" + SunText.F("sun.series.sky", french, N1(s.Azimuth), N1(s.Elevation)) + "<br><span class=\"sw\" style=\"background:" + c + "\"></span>" + N0(s.ColorTemperatureK) + " K</figcaption></figure>\n");
		}
		sb.Append("</div></body></html>\n");
		return sb.ToString();
	}

	private static string D(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
	private static string N1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
	private static string N0(double v) => v.ToString("0", CultureInfo.InvariantCulture);
	private static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
	private static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
}
