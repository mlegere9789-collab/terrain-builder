using System.Globalization;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Messages of the figures module (codes 1300 to 1329; the French text is in the string catalog).</summary>
public static class FigureMessages
{
	private static string F(double v, int d = 2) => v.ToString("F" + d.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

	public static Msg E1320(string setting, string value)
	{
		return new Msg("E1320", Severity.Block, "The figure setting " + setting + " has a value that cannot be used.", setting + " = " + value, "Choose a value inside the range shown in the setting's tip.");
	}

	public static Msg E1321(string text, string kind)
	{
		return new Msg("E1321", Severity.Block, "'" + text + "' is not a name that figures understand.", kind, "Use one of the names offered in the list.");
	}

	public static Msg E1322(int points)
	{
		return new Msg("E1322", Severity.Block, "The crowd area needs a closed outline with at least three corners.", points.ToString(CultureInfo.InvariantCulture) + " corners", "Pick a closed curve or draw a polygon.");
	}

	public static Msg E1323()
	{
		return new Msg("E1323", Severity.Block, "The selected object is not a Terrain Builder figure.", "", "Select a figure made with TerrainFigure.");
	}

	public static Msg E1324(string detail)
	{
		return new Msg("E1324", Severity.Block, "The figure stored in this object cannot be read.", detail, "Make the figure again with TerrainFigure.");
	}

	public static Msg W1330(string setting, double was, double now)
	{
		return new Msg("W1330", Severity.Warn, "The setting " + setting + " was outside its range and was changed to " + F(now) + ".", setting + " " + F(was) + " to " + F(now), "Type a value inside the range to avoid this note.");
	}

	public static Msg W1331(string what, string instead)
	{
		return new Msg("W1331", Severity.Warn, what + " is not possible for this figure, so " + instead + " is shown.", what, "Choose another activity or pose for this age or species.");
	}

	public static Msg W1332(int placed, int wanted, double spacing)
	{
		return new Msg("W1332", Severity.Warn, "Only " + placed.ToString(CultureInfo.InvariantCulture) + " of " + wanted.ToString(CultureInfo.InvariantCulture) + " people fit in the area at a spacing of " + F(spacing) + " m.", placed + " of " + wanted, "Make the area larger, ask for fewer people or allow a smaller spacing.");
	}

	public static Msg W1333(double heightCm, double percentile)
	{
		return new Msg("W1333", Severity.Warn, "This height is far outside the usual range for this age (" + F(percentile, 2) + " percent).", F(heightCm, 1) + " cm", "Check the age and height; the figure is drawn as asked.");
	}

	public static Msg I1335(int triangles, int parts)
	{
		return new Msg("I1335", Severity.Info, "Figure built: " + triangles.ToString("N0", CultureInfo.InvariantCulture) + " triangles in " + parts.ToString(CultureInfo.InvariantCulture) + " parts.", "", "");
	}

	public static Msg I1336(int people, int variants)
	{
		return new Msg("I1336", Severity.Info, people.ToString("N0", CultureInfo.InvariantCulture) + " people placed using " + variants.ToString(CultureInfo.InvariantCulture) + " different figures.", "", "");
	}

	public static Msg W1334(int hiddenByTerrain)
	{
		return new Msg("W1334", Severity.Warn, hiddenByTerrain.ToString(CultureInfo.InvariantCulture) + " figures could not be put on the terrain and stay at height zero.", "", "Check that the terrain model is in the document and covers the area.");
	}
}
