using System;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.Pipeline;

/// <summary>
/// What the IGN tile-index and orthophotograph services need from a job: the area in Lambert-93 (EPSG:2154), and an area that is in metropolitan France.
/// The area is read in the coordinate system the job names (Place.Crs); it is never assumed to be Lambert-93 because its numbers look like it.
/// </summary>
public static class IgnAccess
{
	public const double MinX = 90000.0;

	public const double MaxX = 1300000.0;

	public const double MinY = 6040000.0;

	public const double MaxY = 7130000.0;

	public static Msg E1124()
	{
		return new Msg("E1124", Severity.Block, "The coordinate system of the area is not named, so it cannot be sent to the French IGN service.", "", "Name it in 'Coordinate system you name for the model', or use Find data for a place anywhere on Earth.");
	}

	public static Msg E1125(string crs)
	{
		return new Msg("E1125", Severity.Block, "The area is not in metropolitan France, which is all the IGN service covers.", crs, "Use Find data to list the providers for the place you are working on.");
	}

	/// <summary>The job's area as a Lambert-93 box (x0, y0, x1, y1), or the message that says why it cannot be used.</summary>
	public static bool TryBox(Job job, out double x0, out double y0, out double x1, out double y1, out Msg problem)
	{
		x0 = y0 = x1 = y1 = 0.0;
		problem = null;
		if (job == null || job.Aoi == null)
		{
			problem = new Msg("E130", Severity.Block, "No area of interest in the job.", "", "Choose an area first.");
			return false;
		}
		string crs = (job.Place.Crs ?? "").Trim();
		if (crs.Length == 0)
		{
			problem = E1124();
			return false;
		}
		Aoi a = job.Aoi;
		if (ModelCrs.IsLambert93(crs))
		{
			x0 = a.XMin;
			y0 = a.YMin;
			x1 = a.XMax;
			y1 = a.YMax;
		}
		else
		{
			try
			{
				double[] xs = { a.XMin, a.XMax, a.XMin, a.XMax };
				double[] ys = { a.YMin, a.YMin, a.YMax, a.YMax };
				x0 = y0 = double.MaxValue;
				x1 = y1 = double.MinValue;
				for (int i = 0; i < 4; i++)
				{
					(double X, double Y) p = ModelCrs.Convert(crs, "EPSG:2154", xs[i], ys[i]);
					x0 = Math.Min(x0, p.X);
					y0 = Math.Min(y0, p.Y);
					x1 = Math.Max(x1, p.X);
					y1 = Math.Max(y1, p.Y);
				}
			}
			catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is FormatException)
			{
				problem = E1125(crs);
				return false;
			}
		}
		if (!(x0 >= MinX && x1 <= MaxX && y0 >= MinY && y1 <= MaxY) || double.IsNaN(x0 + y0 + x1 + y1))
		{
			problem = E1125(crs);
			return false;
		}
		return true;
	}
}
