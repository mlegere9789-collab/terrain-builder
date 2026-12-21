using System;
using System.Globalization;

namespace Terra.Core;

public static class GeodesyMessages
{
	private static string F(double v, int d = 3)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	public static Msg E340(string what)
	{
		return new Msg("E340", Severity.Block, "The project origin is not valid.", what, "Choose a rounding of 1, 10, 100 or 1000 m, or give finite X and Y.");
	}

	public static Msg E341(string text)
	{
		return new Msg("E341", Severity.Block, "This coordinate system definition cannot be used.", text, "Use an EPSG code (for example EPSG:32631), WKT or a PROJ string; see terra crs find.");
	}

	public static Msg E342(string text)
	{
		return new Msg("E342", Severity.Block, "The height conversion cannot be done.", text, "Give a geoid or quasi-geoid grid file that covers the area (setting Height, Grid), choose a model listed for your place (terra grids list --lon X --lat Y), add a constant offset instead, or choose 'heights as supplied'. The world geoid EGM96 comes with Terra and serves every place (accuracy about 0.5 to 1 m).");
	}

	public static Msg E343(string text)
	{
		return new Msg("E343", Severity.Block, "The position text could not be understood.", text, "Examples: 52.0907, 5.1214 | 33°02'50\"S 71°36'46\"W | UTM 31 north 500000 5770000 | EPSG:32631 500000 5770000");
	}

	public static Msg W340(double x, double y)
	{
		double num = Math.Max(Math.Abs(x), Math.Abs(y));
		double num2 = Compat.BitIncrement(num) - num;
		double v = Compat.BitIncrement((float)num) - (float)num;
		return new Msg("W340", Severity.Warn, $"Raw map coordinates keep the model {F(num / 1000.0, 0)} km from the Rhino origin. A double keeps only {num2.ToString("0.0e+00", CultureInfo.InvariantCulture)} m resolution there, but single-precision values (meshes, display, many Rhino commands) round to {F(v)} m.", "origin 0,0; largest coordinate " + F(num, 0) + " m", "Use a local origin (the default: south-west corner rounded to 100 m); the transform is stored so the map coordinates can always be recovered.");
	}

	public static Msg W341(double distM, string what)
	{
		return new Msg("W341", Severity.Warn, $"The chosen origin is {F(distM / 1000.0, 1)} km from the area ({what}); the model sits far from the Rhino origin.", "", "Pick an origin inside or next to the area.");
	}

	/// <summary>W1260 (fix round T, QC10-04): the grid the person gave does not state its height system and the data state none either.</summary>
	public static Msg W1260(string grid)
	{
		return CatalogMessage.Make("W1260", Severity.Warn, grid);
	}

	public static Msg W342(double dzMax, string model)
	{
		return new Msg("W342", Severity.Warn, $"The {model} correction varies by {F(dzMax * 1000.0, 1)} mm across the source tiles; it is applied node by node, not as one number.", "", "Nothing to do; the report states the conversion.");
	}

	public static Msg I340(string desc)
	{
		return new Msg("I340", Severity.Info, "Origin: " + desc, "", "");
	}

	public static Msg I341(string desc)
	{
		return new Msg("I341", Severity.Info, "Heights: " + desc, "", "");
	}
}
