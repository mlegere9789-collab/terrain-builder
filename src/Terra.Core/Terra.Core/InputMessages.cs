namespace Terra.Core;

public static class InputMessages
{
	public static Msg W800(string crs, string file)
	{
		return new Msg("W800", Severity.Warn, "The file has no coordinate system; the job's " + crs + " is used.", file, "Check that it is the system of the data, or set the coordinate system of the source.");
	}

	/// <summary>A point file states no coordinate system and none was named: nothing is assumed (E1151).</summary>
	public static Msg E1151(string files)
	{
		return new Msg("E1151", Severity.Block, "A point file states no coordinate system and none was given.", files, "Name the coordinate system with --crs EPSG:n (the system the coordinates are in); nothing is assumed.");
	}

	public static Msg W801(int cls, string file)
	{
		return new Msg("W801", Severity.Warn, $"The point cloud carries no classification; every point is treated as class {cls}.", file, "Use a file with a ground classification, or make sure these points are bare earth.");
	}

	public static Msg E802(string detail, string file)
	{
		return new Msg("E802", Severity.Block, "The text file has no usable x, y and z columns.", file + ": " + detail, "Name the columns in \"Columns of text point files\", for example x,y,z,intensity,class.");
	}

	public static Msg W804(string from, string to, string file)
	{
		return new Msg("W804", Severity.Warn, $"The raster was re-gridded from {from} to {to}; heights at the new nodes are interpolated.", file, "Use a raster in a metric system to keep the source nodes.");
	}

	public static Msg E805(string file)
	{
		return new Msg("E805", Severity.Block, "The file does not say where this elevation tile lies.", file, "Set \"SRTM tile west longitude\" and \"SRTM tile south latitude\", or give the file its usual name such as N45E006.hgt.");
	}
}
