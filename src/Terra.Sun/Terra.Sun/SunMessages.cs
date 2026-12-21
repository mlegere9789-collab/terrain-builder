using System;
using System.Globalization;
using Terra.Core;

namespace Terra.Sun;

/// <summary>Messages 1100 to 1109 (sun and shadow). Texts live in the shared string tables (msg.Exxxx.*) with their French translation.</summary>
public static class SunMessages
{
	private static string F(double v, int d = 1) => v.ToString("F" + d, CultureInfo.InvariantCulture);
	private static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

	public static Msg W1100(string zone, double km)
	{
		return new Msg("W1100", Severity.Warn, "The time zone was taken as " + zone + " from the place (" + F(km, 0) + " km from its reference place).", "", "Check it in TerrainSun, or set \"Time zone\".");
	}

	/// <summary>The zone comes from the legal zone boundaries but a zone with another clock lies within <paramref name="borderKm"/> km (QC-8 M2).</summary>
	public static Msg W1220(string zone, double borderKm)
	{
		return new Msg("W1220", Severity.Warn, "The time zone was taken as " + zone + " from the zone boundaries, but a zone with another clock lies within " + F(borderKm, 0) + " km, so it may be wrong.", "", "Check it in TerrainSun, or set \"Time zone\".");
	}

	/// <summary>The wall-clock time does not exist in the zone (the clocks jump forward) and the moment just after the jump is used (QC-8 m6).</summary>
	public static Msg W1223(string local, string zone, string used)
	{
		return new Msg("W1223", Severity.Warn, "The local time " + local + " does not exist in " + zone + " that day (the clocks go forward); " + used + " is used.", "", "Give a time before or after the clock change.");
	}

	/// <summary>The wall-clock time happens twice (the clocks go back) and the first one (summer time) is used (QC-8 m6).</summary>
	public static Msg W1224(string local, string zone)
	{
		return new Msg("W1224", Severity.Warn, "The local time " + local + " happens twice in " + zone + " that day (the clocks go back); the first one, before the change, is used.", "", "Give a time before or after the clock change if you mean the second one.");
	}

	/// <summary>The warnings for a wall-clock time at a zone: a time in the gap or in the overlap of a clock change (empty for an ordinary time).</summary>
	public static System.Collections.Generic.List<Msg> LocalTimeWarnings(ZoneInfo zone, DateTime local)
	{
		System.Collections.Generic.List<Msg> list = new System.Collections.Generic.List<Msg>();
		if (zone == null)
		{
			return list;
		}
		LocalTimeKind kind = zone.Classify(local, out long[] _);
		string text = local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		if (kind == LocalTimeKind.Gap)
		{
			list.Add(W1223(text, zone.Id, zone.ToLocal(zone.ToUnix(local)).ToString("HH:mm", CultureInfo.InvariantCulture)));
		}
		else if (kind == LocalTimeKind.Ambiguous)
		{
			list.Add(W1224(text, zone.Id));
		}
		return list;
	}

	public static Msg W1101(string offset)
	{
		return new Msg("W1101", Severity.Warn, "No time zone is known for this place; the clock used is " + offset + " (the whole-hour zone of the longitude, or the zone of the station at the pole).", "", "Set \"Time zone\" to your zone, for example Europe/Zurich.");
	}

	public static Msg I1102(string date)
	{
		return new Msg("I1102", Severity.Info, "Polar day: the sun does not set on " + date + ".", "", "");
	}

	public static Msg I1103(string date)
	{
		return new Msg("I1103", Severity.Info, "Polar night: the sun does not rise on " + date + ".", "", "");
	}

	public static Msg E1104()
	{
		return new Msg("E1104", Severity.Block, "The place of the model is not known.", "", "Set \"Place of the sun study\" to Manual and enter the latitude and longitude, or set the Earth anchor point of the Rhino file.");
	}

	/// <summary>A date or time typed in a setting could not be read. <paramref name="setting"/> names the setting (Sun.Date, Sun.Time, Sun.FirstDate, Sun.LastDate, Sun.SeriesTimes).</summary>
	public static Msg E1105(string setting, string value)
	{
		return new Msg("E1105", Severity.Block, "The date or time \"" + value + "\" is not valid.", setting, "Use year-month-day such as 2026-06-21, and HH:mm on a 24 hour clock such as 15:30.");
	}

	public static Msg W1106()
	{
		return new Msg("W1106", Severity.Warn, "North is not set in the document, so the model +Y axis is taken as north.", "", "Set the Earth anchor point of the Rhino file, or set \"Direction of north\" to Manual with the angle.");
	}

	public static Msg W1107(double millions, double stepMinutes, double limitMillions)
	{
		return new Msg("W1107", Severity.Warn, "The study would shoot " + F(millions, 0) + " million rays; the step was made " + F(stepMinutes, 0) + " minutes to stay within " + F(limitMillions, 0) + " million.", "", "Choose fewer days, a larger \"Minutes between sun positions\" or \"Distance between measuring points\", or a smaller selection.");
	}

	public static Msg E1108(int year)
	{
		return new Msg("E1108", Severity.Block, "The year " + year.ToString(CultureInfo.InvariantCulture) + " is outside the years 1 to 6000 for which the sun position method is valid.", "", "Choose a date between the year 1 and the year 6000.");
	}

	public static Msg E1109()
	{
		return new Msg("E1109", Severity.Block, "There is nothing to cast shadows: no meshes or surfaces were found.", "", "Select the objects, or make sure they are visible.");
	}
}
