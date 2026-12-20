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
		// the cut/fill design plane: z = A + B (x - X0) + C (y - Y0): A is a level, B and C are gradients (a height per distance), X0 and Y0 are places
		CutFillOptions cut = job.Extras.CutFill;
		cut.X0 *= horizontal;
		cut.Y0 *= horizontal;
		cut.A *= vertical;
		cut.B *= vertical / horizontal;
		cut.C *= vertical / horizontal;
		// elevations the user states: the level of the water, the first contour, the elevation of a solid's base, the constant that fills holes
		job.Style.Water.Level *= vertical;
		job.Derived.Contours.Start *= vertical;
		job.Solid.BaseElevation *= vertical;
		job.Surface.FillConstant *= vertical;
		// the sections and the spot points the user gave are places of the data's coordinate system as well
		foreach (SectionSpec section in job.Derived.Sections)
		{
			section.PointsXY = Pairs(section.PointsXY, horizontal) ?? Array.Empty<double>();
		}
		job.Derived.Spot.UserPointsXY = Pairs(job.Derived.Spot.UserPointsXY, horizontal);
		// the TIN's detail zones, break lines and re-detail regions
		for (int i = 0; i < job.Tin.Zones.Count; i++)
		{
			job.Tin.Zones[i] = Scale(job.Tin.Zones[i], horizontal);
		}
		for (int i = 0; i < job.Tin.BreakLines.Count; i++)
		{
			BreakLine line = job.Tin.BreakLines[i];
			job.Tin.BreakLines[i] = new BreakLine { Name = line.Name, XY = Pairs(line.XY, horizontal) ?? Array.Empty<double>(), Closed = line.Closed };
		}
		foreach (RedetailRegion region in job.Tin.Redetails)
		{
			region.Region = Scale(region.Region, horizontal);
		}
		foreach (JobImage image in job.Images)
		{
			Gcps(image.Gcps, horizontal, vertical);
			// bounds in the job's own coordinate system; an image that names a coordinate system of its own states them in that one
			if (string.IsNullOrWhiteSpace(image.Crs))
			{
				image.Bounds = Pairs(image.Bounds, horizontal);
			}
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

	private static double[]? Pairs(double[]? xy, double f)
	{
		if (xy == null)
		{
			return null;
		}
		double[] r = new double[xy.Length];
		for (int i = 0; i < r.Length; i++)
		{
			r[i] = xy[i] * f;
		}
		return r;
	}

	/// <summary>The same zone with every coordinate and length of its shape multiplied by <paramref name="f"/> (the error bound is a length of the model and stays).</summary>
	public static DetailZone Scale(DetailZone zone, double f)
	{
		return new DetailZone
		{
			Name = zone.Name,
			Shape = zone.Shape,
			XMin = zone.XMin * f,
			YMin = zone.YMin * f,
			XMax = zone.XMax * f,
			YMax = zone.YMax * f,
			PolygonXY = Pairs(zone.PolygonXY, f),
			CenterX = zone.CenterX * f,
			CenterY = zone.CenterY * f,
			Radius = zone.Radius * f,
			MaxError = zone.MaxError
		};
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
				PolygonXY = Pairs(aoi.PolygonXY, f),
				CenterX = aoi.CenterX * f,
				CenterY = aoi.CenterY * f,
				Radius = aoi.Radius * f,
				Name = aoi.Name
			};
		}
	}
}
