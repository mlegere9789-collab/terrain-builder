using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>
/// A job names places by coordinates of its data's coordinate system: the area, the origin, control points. When that system counts in feet (or any unit but the metre) the numbers are feet, and the pipeline works in
/// metres: <see cref="ToMetres"/> converts every coordinate of a job once (and marks the job, so that it is never converted twice). Settings that are lengths of the MODEL (a buffer, an error bound, a Z offset,
/// the side of a place's square) are metres by definition and are not touched.
/// </summary>
public static class JobUnits
{
	/// <summary>Converts the coordinates of <paramref name="job"/> from a unit of <paramref name="horizontal"/> metres (plan) and <paramref name="vertical"/> metres (heights) to metres. False when nothing was done (metres already, or the job was converted before).</summary>
	public static bool ToMetres(Job job, double horizontal, double vertical)
	{
		if (job.CoordinatesInMetres == true || (Math.Abs(horizontal - 1.0) < 1E-12 && Math.Abs(vertical - 1.0) < 1E-12))
		{
			return false;
		}
		job.Aoi = Scale(job.Aoi, horizontal);
		foreach (AreaSpec area in job.DataOps.Areas)
		{
			area.Aoi = Scale(area.Aoi, horizontal);
		}
		foreach (NamedAoi saved in job.DataOps.SavedAois)
		{
			saved.Aoi = Scale(saved.Aoi, horizontal);
		}
		job.Origin = job.Origin with { OriginX = job.Origin.OriginX * horizontal, OriginY = job.Origin.OriginY * horizontal };
		if (job.OriginChoice != null)
		{
			job.OriginChoice.X *= horizontal;
			job.OriginChoice.Y *= horizontal;
			job.OriginChoice.Z *= vertical;
		}
		CutFillOptions cut = job.Extras.CutFill;
		cut.X0 *= horizontal;
		cut.Y0 *= horizontal;
		cut.C *= vertical;
		foreach (JobImage image in job.Images)
		{
			Gcps(image.Gcps, horizontal, vertical);
			if (image.Camera != null)
			{
				Gcps(image.Camera.Gcps, horizontal, vertical);
				double[]? p = image.Camera.Position;
				if (p != null && p.Length >= 3)
				{
					image.Camera.Position = new[] { p[0] * horizontal, p[1] * horizontal, p[2] * vertical };
				}
			}
		}
		job.CoordinatesInMetres = true;
		return true;
	}

	private static void Gcps(List<GcpSpec>? list, double h, double v)
	{
		if (list == null)
		{
			return;
		}
		foreach (GcpSpec g in list)
		{
			g.X *= h;
			g.Y *= h;
			g.Z *= v;
		}
	}

	/// <summary>The same area with every coordinate and length multiplied by <paramref name="f"/>.</summary>
	public static Aoi? Scale(Aoi? aoi, double f)
	{
		if (aoi == null)
		{
			return null;
		}
		switch (aoi.Shape)
		{
		case AoiShape.Circle:
			return Aoi.Circle(aoi.CenterX * f, aoi.CenterY * f, aoi.Radius * f, aoi.Name);
		case AoiShape.Polygon:
			if (aoi.PolygonXY != null)
			{
				double[] xy = new double[aoi.PolygonXY.Length];
				for (int i = 0; i < xy.Length; i++)
				{
					xy[i] = aoi.PolygonXY[i] * f;
				}
				return Aoi.Polygon(xy, aoi.Name);
			}
			goto default;
		default:
			return new Aoi
			{
				Shape = aoi.Shape,
				XMin = aoi.XMin * f,
				YMin = aoi.YMin * f,
				XMax = aoi.XMax * f,
				YMax = aoi.YMax * f,
				PolygonXY = aoi.PolygonXY,
				CenterX = aoi.CenterX * f,
				CenterY = aoi.CenterY * f,
				Radius = aoi.Radius * f,
				Name = aoi.Name
			};
		}
	}
}
