using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class Messages
{
	public const double FarFromOriginKm = 5.0;

	private static string F(double v, int d = 3)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	private static string N(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	public static Msg E101(string ev = "")
	{
		return new Msg("E101", Severity.Block, "This file is not a recognized elevation format.", ev, "Choose a GeoTIFF, ASCII grid or LAZ/COPC file.");
	}

	public static Msg E102(long expected, long found, string ev = "")
	{
		return new Msg("E102", Severity.Block, $"The file is damaged or incomplete (expected {N(expected)} bytes, found {N(found)}).", ev, "Download it again.");
	}

	public static Msg E104(string format, string ev = "")
	{
		return new Msg("E104", Severity.Block, "This file could not be read as " + format + ": it is damaged or not valid.", ev, "Check that the file opens in its original program, or export it again.");
	}

	public static Msg E201(string ev = "")
	{
		return new Msg("E201", Severity.Block, "No coordinate system found in the file.", ev, "Type the coordinate system in \"Coordinate system you name for the model\", or tick the automatic map zone in the Where? box.");
	}

	private const string E202Fix = "Use tiles that share one height system, convert the heights of the others to it in your GIS software before adding them, or build each height system in its own model.";

	/// <summary>Tiles in different height systems, the systems not named (the caller had no names to give). Fix round U: the 1.0.0 text named two French systems for every user.</summary>
	public static Msg E202(string ev = "")
	{
		return new Msg("E202", Severity.Block, "The tiles use different height systems.", ev, E202Fix);
	}

	/// <summary>
	/// Tiles in different height systems, named: <paramref name="pairs"/> are (height system, tile) for every tile that states one; the systems are listed in the order they first appear and
	/// <paramref name="describe"/> turns an identifier (an EPSG code) into the label shown (code and name). The evidence says which tiles carry each system (fix round U, QC-7 M-1).
	/// </summary>
	public static Msg E202(IEnumerable<(string system, string tile)> pairs, Func<string, string> describe = null)
	{
		List<string> order = new List<string>();
		Dictionary<string, List<string>> tiles = new Dictionary<string, List<string>>(StringComparer.Ordinal);
		foreach ((string system, string tile) in pairs)
		{
			if (!tiles.TryGetValue(system, out List<string> list))
			{
				order.Add(system);
				tiles[system] = list = new List<string>();
			}
			list.Add(tile);
		}
		if (order.Count < 2)
		{
			return E202(string.Join(", ", order));
		}
		List<string> labels = order.Select((string s) => (describe == null) ? s : describe(s)).ToList();
		string evidence = string.Join("; ", order.Select((string s, int i) => labels[i] + ": " + TileList(tiles[s])));
		if (labels.Count == 2)
		{
			return new Msg("E202", Severity.Block, "The tiles use different height systems: " + labels[0] + " and " + labels[1] + "; they cannot be mixed in one model.", evidence, E202Fix);
		}
		return new Msg("E202", Severity.Block, "The tiles use " + labels.Count.ToString(CultureInfo.InvariantCulture) + " different height systems: " + string.Join(", ", labels) + "; they cannot be mixed in one model.", evidence, E202Fix);
	}

	private static string TileList(List<string> names)
	{
		const int shown = 4;
		return (names.Count <= shown) ? string.Join(", ", names) : (string.Join(", ", names.Take(shown)) + " +" + (names.Count - shown).ToString(CultureInfo.InvariantCulture) + " more");
	}

	public static Msg E203(double x, string ev = "")
	{
		return new Msg("E203", Severity.Block, "The placement in the file, its name and its sidecar disagree by " + F(x) + " m.", ev, "Check the files; do not build until resolved.");
	}

	public static Msg E204(string ev = "")
	{
		return new Msg("E204", Severity.Block, "Raster type unclear (PixelIsArea or PixelIsPoint).", ev, "Choose one explicitly; a wrong choice shifts the model 0.25 m.");
	}

	public static Msg E205(double steps, string ev = "")
	{
		return new Msg("E205", Severity.Block, "A tile is off the common grid by " + F(steps, 6) + " steps.", ev, "Choose a resampling policy or remove the tile.");
	}

	public static Msg W301(string tile)
	{
		return new Msg("W301", Severity.Warn, "Tile " + tile + " is missing from the grid.", tile, "Areas it would cover are empty.");
	}

	public static Msg W302(long n, double pct, string tile)
	{
		return new Msg("W302", Severity.Warn, $"{N(n)} nodes have no data ({F(pct, 2)}% of tile {tile}).", tile, "Choose how to treat them (Nodata step).");
	}

	public static Msg W303(string prod = "MNS")
	{
		return new Msg("W303", Severity.Warn, "This is an " + prod + " (surface) model: buildings and trees are included.", prod, "Use an MNT for terrain.");
	}

	public static Msg W304(double a, double b)
	{
		return new Msg("W304", Severity.Warn, $"Steps differ between tiles ({F(a, 1)} m and {F(b, 1)} m).", "", "Resampling will be used and reported.");
	}

	public static Msg W305(double km)
	{
		return new Msg("W305", Severity.Warn, "The area is " + F(km, 1) + " km from the Rhino origin; precision may suffer.", "", "Use a local origin.");
	}

	public static Msg W306()
	{
		return new Msg("W306", Severity.Warn, "Earth anchor accuracy is about 8 cm beyond 1 km.", "", "Rely on the stored CRS transform.");
	}

	public static Msg W307(string from, string to)
	{
		return new Msg("W307", Severity.Warn, $"Data acquired {from} to {to}; changes since are not shown.", "", "Check recent site changes.");
	}

	public static Msg W308()
	{
		return new Msg("W308", Severity.Warn, "Smoothing is enabled; heights no longer equal the data.", "", "Disable for a verified model.");
	}

	public static Msg W309(double millions, double budgetMillions)
	{
		return new Msg("W309", Severity.Warn, $"Estimated {F(millions, 1)} million faces exceeds the budget of {F(budgetMillions, 0)} million.", "", "Increase e, reduce the area, or raise the budget.");
	}

	public static Msg E401(string ev = "")
	{
		return new Msg("E401", Severity.Block, "The solid cannot be closed over nodata.", ev, "Fill the gap or build a surface only.");
	}

	public static Msg E402(double x, double y, string ev = "")
	{
		return new Msg("E402", Severity.Block, $"Verification failed: maximum node difference {F(x, 6)} m exceeds tolerance {F(y, 6)} m.", ev, "See report; nothing is marked verified.");
	}

	public static Msg E403(double x, string ev = "")
	{
		return new Msg("E403", Severity.Block, "Export check failed: re-imported file differs by " + F(x, 6) + " m.", ev, "Choose another format or precision.");
	}

	public static Msg I501()
	{
		return new Msg("I501", Severity.Info, "Verification passed for all ten guarantees.", "", "Report saved next to the model.");
	}

	public static Msg E110(string what, string ev = "")
	{
		return new Msg("E110", Severity.Block, "Unsupported file feature: " + what + ".", ev, "Convert the file (for example to an uncompressed GeoTIFF).");
	}

	public static Msg E120(string ev)
	{
		return new Msg("E120", Severity.Block, "Mosaic tiles overlap with different values or no overlap rule was chosen.", ev, "Choose an overlap rule.");
	}

	/// <summary>The evidence of E130 for a job that has no area (in the language of the run).</summary>
	public static string NoAreaEvidence => Bi.T("no area of interest in the job", "aucune zone d'intérêt dans le job");

	/// <summary>The evidence of E101 for a job whose sources hold no elevation grid (nothing to estimate or measure; a point cloud is measured by the build itself).</summary>
	public static string NoGridEvidence => Bi.T("no elevation grid among the sources (a point cloud is measured by the build itself)", "aucune grille d'altitude parmi les sources (un nuage de points est mesuré par la construction elle-même)");

	public static Msg E130(string ev)
	{
		return new Msg("E130", Severity.Block, "The requested area is empty or outside the data.", ev, "Choose an area that intersects the tiles.");
	}

	/// <summary>The outline of a polygon area meets itself (E1155).</summary>
	public static Msg E1155(string name, double x, double y)
	{
		return new Msg("E1155", Severity.Block, "The outline of the area crosses or touches itself.", name + " near " + x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", " + y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), "Draw the outline again so that its edges do not cross or touch (no bow-tie, no figure of eight).");
	}

	public static Msg E140(long faces, long budget)
	{
		return new Msg("E140", Severity.Block, $"Estimated {N(faces)} faces exceeds the hard budget of {N(budget)}.", "", "Use an adaptive mode, raise the error bound, reduce the area or raise the budget.");
	}

	public static Msg E150(string ev)
	{
		return new Msg("E150", Severity.Block, "Adaptive reconstruction requires every node in the area to have data.", ev, "Fill nodata first or use the exact grid with voids.");
	}

	public static Msg E160(string ev)
	{
		return new Msg("E160", Severity.Block, "The area must be a single connected region to build a solid.", ev, "Choose a simple area or build a surface only.");
	}

	public static Msg E301(string ev)
	{
		return new Msg("E301", Severity.Block, "Topology check failed.", ev, "See report; nothing is marked verified.");
	}
}
