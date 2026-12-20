using System.Globalization;

namespace Terra.Core;

public static class ShellMessages
{
	private static string F(double v)
	{
		return v.ToString("G6", CultureInfo.InvariantCulture);
	}

	public static Msg E231(double mm, double scale, double metres)
	{
		return new Msg("E231", Severity.Block, "The printed shell thickness does not give a thickness between 0.1 and 500 m at this print scale.", $"{F(mm)} mm at 1:{F(scale)} = {F(metres)} m", "Choose a printed thickness (or print scale) that gives 0.1 to 500 m of terrain.");
	}

	public static Msg E232(double thickness)
	{
		return new Msg("E232", Severity.Block, "The shell is thicker than the terrain can be offset: its bottom would fold over itself.", "thickness " + F(thickness) + " m", "Use a smaller shell thickness, or the vertical offset (\"How the hollow follows the terrain\" = Vertical).");
	}

	public static Msg E233(int overlap, int block)
	{
		return new Msg("E233", Severity.Block, "The NURBS patch overlap must be smaller than the patch size.", $"overlap {overlap}, patch size {block}", "Use an overlap of 1 (the shared edge row and column) up to 8 nodes, and at most the patch size minus 2.");
	}

	public static Msg W396(long faces, long megabytes)
	{
		return new Msg("W396", Severity.Warn, "The contours were extracted from the model's own mesh, not from the exact grid, because the exact grid of this area would not fit the memory budget.", faces.ToString("N0", CultureInfo.InvariantCulture) + " faces, about " + megabytes.ToString("N0", CultureInfo.InvariantCulture) + " MB", "Reduce the area, raise the memory budget, or build the contours with TerrainContours on a smaller area.");
	}

	public static Msg W391(int passes, double angle)
	{
		return new Msg("W391", Severity.Warn, "The shell offset directions were smoothed because the exact surface normals fold at this thickness.", $"{passes} averaging passes, largest change {angle.ToString("F1", CultureInfo.InvariantCulture)} degrees", "The thickness is then constant to within the smoothing, not exactly; use a thinner shell for an exact parallel offset.");
	}
}
