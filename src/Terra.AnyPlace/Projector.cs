using System;
using System.Collections.Generic;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>Converts between longitude/latitude and one projected coordinate system, for choosing tiles.</summary>
internal sealed class Projector
{
	private readonly CrsTransformer _to;

	private readonly CrsTransformer _from;

	public string Crs { get; }

	public bool IsGeographic { get; }

	public Projector(string crs)
	{
		Crs = crs;
		ICrs c = CrsParser.Parse(crs);
		IsGeographic = c.Kind == CrsKind.Geographic;
		_to = CrsTransformer.Create("OGC:CRS84", c.Id);
		_from = CrsTransformer.Create(c.Id, "OGC:CRS84");
	}

	public (double X, double Y) ToCrs(double lon, double lat)
	{
		(double x, double y, double _) = _to.Transform(lon, lat);
		return (x, y);
	}

	public (double Lon, double Lat) ToLonLat(double x, double y)
	{
		(double lon, double lat, double _) = _from.Transform(x, y);
		return (lon, lat);
	}

	/// <summary>The projected bounding rectangles of a box (one per part when it crosses the antimeridian), from a grid of sample points.</summary>
	public List<double[]> BoxesOf(GeoBox box, int steps = 8)
	{
		List<double[]> list = new List<double[]>();
		foreach (GeoBox part in box.Parts())
		{
			double minX = double.MaxValue;
			double minY = double.MaxValue;
			double maxX = double.MinValue;
			double maxY = double.MinValue;
			for (int i = 0; i <= steps; i++)
			{
				for (int j = 0; j <= steps; j++)
				{
					double lon = part.West + (part.East - part.West) * i / steps;
					double lat = part.South + (part.North - part.South) * j / steps;
					try
					{
						(double x, double y) = ToCrs(lon, lat);
						if (!Num.Finite(x) || !Num.Finite(y))
						{
							continue;
						}
						minX = Math.Min(minX, x);
						minY = Math.Min(minY, y);
						maxX = Math.Max(maxX, x);
						maxY = Math.Max(maxY, y);
					}
					catch (CrsException)
					{
					}
				}
			}
			if (minX <= maxX && minY <= maxY)
			{
				list.Add(new[] { minX, minY, maxX, maxY });
			}
		}
		return list;
	}

	/// <summary>Longitude/latitude footprint of a projected rectangle (from its corners and edge middles).</summary>
	public GeoBox? FootprintOf(double x0, double y0, double x1, double y1)
	{
		double w = double.MaxValue;
		double e = double.MinValue;
		double s = double.MaxValue;
		double n = double.MinValue;
		List<double> lons = new List<double>();
		for (int i = 0; i <= 2; i++)
		{
			for (int j = 0; j <= 2; j++)
			{
				try
				{
					(double lon, double lat) = ToLonLat(x0 + (x1 - x0) * i / 2.0, y0 + (y1 - y0) * j / 2.0);
					if (!Num.Finite(lon) || !Num.Finite(lat))
					{
						continue;
					}
					lons.Add(lon);
					s = Math.Min(s, lat);
					n = Math.Max(n, lat);
				}
				catch (CrsException)
				{
				}
			}
		}
		if (lons.Count == 0)
		{
			return null;
		}
		// longitudes near the antimeridian: if they span more than 180 degrees, shift the negative ones
		double minL = double.MaxValue;
		double maxL = double.MinValue;
		foreach (double l in lons)
		{
			minL = Math.Min(minL, l);
			maxL = Math.Max(maxL, l);
		}
		if (maxL - minL > 180.0)
		{
			w = double.MaxValue;
			e = double.MinValue;
			foreach (double l in lons)
			{
				double v = l < 0.0 ? l + 360.0 : l;
				w = Math.Min(w, v);
				e = Math.Max(e, v);
			}
			return new GeoBox(w, s, e, n);
		}
		return new GeoBox(minL, s, maxL, n);
	}
}
