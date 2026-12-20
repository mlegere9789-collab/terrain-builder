using System.Globalization;

namespace Terra.Core;

public static class PolicyMessages
{
	private static string F(double v, int d = 3)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	public static Msg E206(string products, string ev = "")
	{
		return new Msg("E206", Severity.Block, "Tiles of different products (" + products + ") cannot be mixed in one terrain.", ev, "Use tiles of one product only (the bare-earth MNT for terrain), or build each product separately.");
	}

	public static Msg E207(string crs, string ev = "")
	{
		return new Msg("E207", Severity.Block, "The coordinate system " + crs + " is not a plane in metres, so the node grid, areas and volumes cannot be trusted.", ev, "Re-project the data to a projected metric system such as UTM or your national grid.");
	}

	public static Msg E051(int n, string list)
	{
		return new Msg("E051", Severity.Block, $"{n} warning(s) stop the build because Treat WARN as is set to Block: {list}", "", "Fix the cause of each warning, or set Treat WARN as to Needs acknowledgement.");
	}

	public static Msg E302(string ev)
	{
		return new Msg("E302", Severity.Block, "The terrain is not ground only: the source includes buildings, vegetation or heights above ground.", ev, "Use the bare-earth MNT, or select only the ground classes 2, 66 and 9; nothing is marked verified.");
	}

	/// <summary>The data are in a coordinate system the library knows; the model is built in it (no country is preferred).</summary>
	public static Msg I1120(string crs, string ev = "")
	{
		return new Msg("I1120", Severity.Info, "The data are in " + crs + "; the model is built in that system.", ev, "Give the area, photos and boundaries in the same system, and check the Earth anchor.");
	}

	public static Msg W381(string tile, double percent)
	{
		return new Msg("W381", Severity.Warn, $"Tile {tile} is missing and covers {F(percent, 1)}% of your area, which will be empty there.", tile, "Add the missing tile or move the area away from it.");
	}

	public static Msg E208(string ev)
	{
		return new Msg("E208", Severity.Block, "Snap to nodes is off, but the area edge has no valid elevation data around it to interpolate from.", ev, "Switch Snap to nodes on, or move the area edge onto valid data.");
	}

	public static Msg W383(string shape)
	{
		return new Msg("W383", Severity.Warn, "Snap to nodes is off, but a " + shape + " area always follows the node grid.", shape, "Use a rectangle to put the edge exactly on the drawn line.");
	}

	public static Msg W384(string chosen)
	{
		return new Msg("W384", Severity.Warn, "Print scale " + chosen + " was given together with a model scale; the model scale was kept.", chosen, "Set either the print scale or the model scale, not both.");
	}
}
