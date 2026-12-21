using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
	/// <summary>The tiles are in different coordinate systems (fix round Q; before, the audit said E201, whose text is the one for a file with no system). Two systems are named in the sentence; more are listed.</summary>
	public static Msg E1210(IReadOnlyList<string> systems)
	{
		const string fix = "Reproject the tiles to one coordinate system (for example the UTM zone of the place) before adding them, or build each coordinate system in its own model.";
		if (systems.Count == 2)
		{
			return new Msg("E1210", Severity.Block, "The tiles use different coordinate systems: " + systems[0] + " and " + systems[1] + "; reproject them to one system.", systems[0] + " vs " + systems[1], fix);
		}
		return new Msg("E1210", Severity.Block, "The tiles use " + systems.Count.ToString(CultureInfo.InvariantCulture) + " different coordinate systems: " + string.Join(", ", systems) + "; reproject them to one system.", string.Join(" vs ", systems), fix);
	}

	/// <summary>No climate class can be told for the site: none was given and the world map has no land at the place (or no longitude is known). Nothing is guessed from the latitude (fix round Q).</summary>
	public static Msg E1211(string place)
	{
		return new Msg("E1211", Severity.Block, "The climate of the site is not known.", place, "Name the climate class of the site (a Koppen class such as Cfb), or give the latitude and the longitude of a place on land: the climate is read from a world map by where the place is, and it is never guessed from the latitude.");
	}

	/// <summary>Two data tiles are cut apart by a strip of missing nodes (fix round Q: audit A-08).</summary>
	public static Msg W1212(string a, string b, int nodes, double metres)
	{
		return new Msg("W1212", Severity.Warn, "Tiles " + a + " and " + b + " leave a gap of " + nodes.ToString(CultureInfo.InvariantCulture) + " node(s) (" + F(metres, 1) + " m) between them.", a + " | " + b, "Add the data that fills the strip, or choose an area on one side of it; a solid cannot be closed over a gap and a surface keeps the void.");
	}
}
