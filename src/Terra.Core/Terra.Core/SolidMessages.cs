using System.Globalization;

namespace Terra.Core;

public static class SolidMessages
{
	private static string F(double v)
	{
		return v.ToString("G6", CultureInfo.InvariantCulture);
	}

	public static Msg E780(double plinthTop, double lowest)
	{
		return new Msg("E780", Severity.Block, "The plinth is taller than the terrain edge: its top would be at or above the lowest terrain edge point.", "plinth top " + F(plinthTop) + ", lowest edge point " + F(lowest), "Choose a lower plinth height or a lower base elevation.");
	}

	public static Msg E781(string what)
	{
		return new Msg("E781", Severity.Block, "The plinth settings are not valid.", what, "Use a width of 0 to 100 m and a positive height.");
	}

	public static Msg E782(string what)
	{
		return new Msg("E782", Severity.Block, "The stepped base settings are not valid.", what, "Use a positive layer thickness and a positive minimum thickness.");
	}

	public static Msg E783(string what)
	{
		return new Msg("E783", Severity.Block, "Tile alignment keys do not fit.", what, "Use fewer or narrower keys, a smaller depth, or larger tiles.");
	}

	public static Msg E784(string what)
	{
		return new Msg("E784", Severity.Block, "The label cannot be engraved here.", what, "Use a rectangular area with a flat base, a smaller text height, or leave engraving off and engrave the polylines in Rhino.");
	}

	public static Msg E785(string what)
	{
		return new Msg("E785", Severity.Block, "The context layer sources are not usable.", what, "Give MNS (surface) or MNH tiles on the same grid as the terrain; never the MNT.");
	}

	public static Msg E786(string what)
	{
		return new Msg("E786", Severity.Block, "The cut and fill design is not valid.", what, "Give a plane, a tilted plane or a design surface that covers the area.");
	}

	public static Msg E787(string what)
	{
		return new Msg("E787", Severity.Block, "The machine profile is not valid.", what, "Choose a preset or fix the custom profile.");
	}

	public static Msg E788(string what)
	{
		return new Msg("E788", Severity.Block, "The source snapshot is damaged or does not match.", what, "Rebuild the model from the original tiles.");
	}

	public static Msg W780(string what)
	{
		return new Msg("W780", Severity.Warn, "Clean walls did not reduce this solid.", what, "Clean walls merges coplanar wall faces of straight sides on flat bases and plinths.");
	}

	public static Msg W781(string what)
	{
		return new Msg("W781", Severity.Warn, "The printer check found problems.", what, "See the printer report for each finding and its suggestion.");
	}

	public static Msg I780(string what)
	{
		return new Msg("I780", Severity.Info, "Terrain-only guarantee holds.", what, "");
	}
}
