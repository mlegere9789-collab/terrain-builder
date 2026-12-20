using System.Globalization;

namespace Terra.Core;

public static class PointMessages
{
	private static string F(double v, int d = 2)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	private static string N(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	public static Msg W330(double pulses, double expected, string file)
	{
		return new Msg("W330", Severity.Warn, $"The pulse density is {F(pulses)} per m2, well below the {F(expected, 0)} per m2 expected for these data.", file, "Check the tile: a low density may mean a gap in the flight, removed artefacts or a partial file.");
	}

	public static Msg E131(string classes, string file)
	{
		return new Msg("E131", Severity.Block, "The point cloud has no points of the selected classes (" + classes + ").", file, "Select other classes or choose another file.");
	}

	public static Msg W332(long n, string file)
	{
		return new Msg("W332", Severity.Warn, N(n) + " points are flagged as withheld and are ignored.", file, "Withheld points are excluded by default; change this only if you know why.");
	}

	public static Msg E133(string file, string detail)
	{
		return new Msg("E133", Severity.Block, "A point-cloud file could not be read.", file + ": " + detail, "Download it again.");
	}

	public static Msg W334(string classes)
	{
		return new Msg("W334", Severity.Warn, "The selected classes (" + classes + ") include points that are not bare earth: the terrain will contain vegetation, buildings or structures.", classes, "Use classes 2, 66 and 9 for a terrain model.");
	}

	public static Msg E135()
	{
		return new Msg("E135", Severity.Block, "The point-cloud surface needs a point-cloud file (LAS, LAZ, COPC, PLY, PCD, E57 or a text file of points).", "", "Add a point-cloud file to the sources or choose the exact grid or adaptive mode.");
	}

	public static string ClassName(int c)
	{
		if (Localization.French)
		{
			return c switch
			{
				0 => "jamais classé", 
				1 => "non classé", 
				2 => "sol", 
				3 => "végétation basse (0-50 cm)", 
				4 => "végétation moyenne (50 cm-1,5 m)", 
				5 => "végétation haute (au-dessus de 1,5 m)", 
				6 => "bâtiment", 
				7 => "point bas (bruit)", 
				8 => "point clé du modèle", 
				9 => "eau", 
				10 => "voie ferrée", 
				11 => "chaussée", 
				12 => "recouvrement", 
				13 => "câble de garde", 
				14 => "câble conducteur", 
				15 => "pylône", 
				16 => "connecteur de structure de câble", 
				17 => "tablier de pont", 
				18 => "bruit haut", 
				64 => "élément permanent hors sol", 
				66 => "points virtuels", 
				67 => "structures diverses", 
				_ => "classe " + c, 
			};
		}
		return c switch
		{
			0 => "never classified", 
			1 => "unclassified", 
			2 => "ground", 
			3 => "low vegetation (0-50 cm)", 
			4 => "medium vegetation (50 cm-1.5 m)", 
			5 => "high vegetation (above 1.5 m)", 
			6 => "building", 
			7 => "low point (noise)", 
			8 => "model key point", 
			9 => "water", 
			10 => "rail", 
			11 => "road surface", 
			12 => "overlap", 
			13 => "wire guard", 
			14 => "wire conductor", 
			15 => "transmission tower", 
			16 => "wire structure connector", 
			17 => "bridge deck", 
			18 => "high noise", 
			64 => "permanent overground feature", 
			66 => "virtual points", 
			67 => "miscellaneous structures", 
			_ => "class " + c, 
		};
	}
}
