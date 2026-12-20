using System;
using System.Globalization;
using Terra.Core;

namespace Terra.Render;

/// <summary>
/// Messages 1152 to 1154 of the render command line: the place of the picture was not given or not valid. The English text is also the key of the string tables (msg.E1152.en ...), where the French text is.
/// </summary>
public static class RenderInputMessages
{
	/// <summary>No place: nothing is assumed (E1152). <paramref name="why"/> says what was looked at.</summary>
	public static Msg E1152(string why)
	{
		return new Msg("E1152", Severity.Block, "The place of the picture is not known, so the sun cannot be placed.", why, "Give the place with --lat and --lon (and --tz), or with --place \"latitude, longitude\"; a city file whose coordinate system is named gives its own place.");
	}

	/// <summary>A time zone that is not an IANA name or an offset (E1153).</summary>
	public static Msg E1153(string value)
	{
		return new Msg("E1153", Severity.Block, "The time zone \"" + value + "\" is not known.", "--tz", "Use a zone name of the time zone database (Continent/City form), or an offset such as UTC+05:30; leave --tz out to take the zone of the nearest known place.");
	}

	/// <summary>A latitude or longitude outside the Earth (E1154); <paramref name="option"/> is "--lat" or "--lon".</summary>
	public static Msg E1154(string option, double value)
	{
		return new Msg("E1154", Severity.Block, "The latitude or longitude is outside the Earth.", option + " " + value.ToString("0.######", CultureInfo.InvariantCulture), "Type the latitude between -90 and 90 and the longitude between -180 and 180 in decimal degrees (south and west are negative).");
	}

	/// <summary>The picture needs more memory than can be used (E1156); <paramref name="maxWidth"/> is the widest picture of the same shape that fits.</summary>
	public static Msg E1156(string need, string have, int maxWidth)
	{
		return new Msg("E1156", Severity.Block, "The picture needs about " + need + " of memory but only about " + have + " can be used.", "--width " + maxWidth.ToString(CultureInfo.InvariantCulture), "Choose a smaller picture: the evidence gives the widest picture of this shape that fits. Nothing was started.");
	}

	/// <summary>The picture is lit by the moon but the moon is below the horizon (W1158): no light reaches the scene but the faint sky glow.</summary>
	public static Msg W1158(double elevationDegrees)
	{
		return new Msg("W1158", Severity.Warn, "The moon is " + Math.Abs(elevationDegrees).ToString("0.##", CultureInfo.InvariantCulture) + " degrees below the horizon: it gives no light and the picture is dark.", "", "Choose a time when the moon is up (its place and phase are those of that night), or light the picture with the sun.");
	}
}
