using System.Globalization;

namespace Terra.Core;

public static class FormatMessages
{
	private static string N(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	public static Msg E431(long faces, long limit, string format)
	{
		return new Msg("E431", Severity.Block, $"This solid has {N(faces)} faces; the built-in {format} writer is meant for small solids (up to {N(limit)} faces).", N(faces) + " faces", "Export a mesh format (OBJ, STL, PLY, 3MF), STEP or IGES instead, or reduce the face count (larger error bound e, smaller area).");
	}

	public static Msg E432(string format, string why)
	{
		return new Msg("E432", Severity.Block, "The " + format + " file could not be written: " + why, why, "Check that the model is a closed solid without zero-area faces, or choose another format.");
	}

	public static Msg E433(string format, string why)
	{
		return new Msg("E433", Severity.Block, "The re-imported " + format + " file is not valid: " + why, why, "Choose another format; nothing is marked as verified for this export.");
	}

	public static Msg E434(string format)
	{
		return new Msg("E434", Severity.Block, "Export format '" + format + "' is not known.", format, "Use obj, mtl (with obj), stl, stla, ply, 3mf, fbx, fbxa, dxf, dxfacis, step, iges, geotiff or geojson. DWG is written by Rhino's own exporter.");
	}

	public static Msg E435(string path, string why)
	{
		return new Msg("E435", Severity.Block, "The reproducibility check could not be run: " + why, path, "Check the job file and that the source tiles are still at the stored paths.");
	}

	public static Msg E440(int skipped, int total)
	{
		return new Msg("E440", Severity.Block, $"The NURBS export covers only part of the area: {skipped.ToString(CultureInfo.InvariantCulture)} of {total.ToString(CultureInfo.InvariantCulture)} blocks were left out because they contain nodata.", $"{skipped} of {total} blocks", "Fill the nodata (Nodata step) or export a mesh or solid format.");
	}

	public static Msg I511(string format, double maxDev, double tol)
	{
		return new Msg("I511", Severity.Info, $"{format}: re-imported file matches within {maxDev.ToString("G3", CultureInfo.InvariantCulture)} m (allowed {tol.ToString("G3", CultureInfo.InvariantCulture)} m).", "", "");
	}
}
