using System;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public sealed class DetailZone
{
	public const double Eps = 1E-07;

	public string Name { get; init; } = "zone";


	public AoiShape Shape { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double XMin { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double YMin { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double XMax { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double YMax { get; init; }

	[JobCoordinate(JobCoordinateKind.HorizontalPairs)]
	public double[]? PolygonXY { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double CenterX { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double CenterY { get; init; }

	[JobCoordinate(JobCoordinateKind.Horizontal)]
	public double Radius { get; init; }

	public double MaxError { get; init; } = 0.01;


	public static DetailZone FromAoi(Aoi a, string name, double e)
	{
		switch (a.Shape)
		{
		case AoiShape.Circle:
			return Circle(name, a.CenterX, a.CenterY, a.Radius, e);
		case AoiShape.Polygon:
			if (a.PolygonXY != null)
			{
				return Polygon(name, a.PolygonXY, e);
			}
			break;
		}
		return Rect(name, a.XMin, a.YMin, a.XMax, a.YMax, e);
	}

	public static DetailZone Rect(string name, double xmin, double ymin, double xmax, double ymax, double e)
	{
		return new DetailZone
		{
			Name = name,
			Shape = AoiShape.Rectangle,
			XMin = xmin,
			YMin = ymin,
			XMax = xmax,
			YMax = ymax,
			MaxError = e
		};
	}

	public static DetailZone Circle(string name, double cx, double cy, double r, double e)
	{
		return new DetailZone
		{
			Name = name,
			Shape = AoiShape.Circle,
			CenterX = cx,
			CenterY = cy,
			Radius = r,
			XMin = cx - r,
			XMax = cx + r,
			YMin = cy - r,
			YMax = cy + r,
			MaxError = e
		};
	}

	public static DetailZone Polygon(string name, double[] xy, double e)
	{
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			num = Math.Min(num, xy[i]);
			num3 = Math.Max(num3, xy[i]);
			num2 = Math.Min(num2, xy[i + 1]);
			num4 = Math.Max(num4, xy[i + 1]);
		}
		return new DetailZone
		{
			Name = name,
			Shape = AoiShape.Polygon,
			PolygonXY = xy,
			XMin = num,
			XMax = num3,
			YMin = num2,
			YMax = num4,
			MaxError = e
		};
	}

	public void Validate()
	{
		if (!(MaxError >= 0.0) || !Compat.IsFinite(MaxError))
		{
			throw new TerraException(TinMessages.E180(Name, "the error bound e must be a finite number from 0 upward: " + D(MaxError)));
		}
		switch (Shape)
		{
		case AoiShape.Rectangle:
			if (!Compat.IsFinite(XMin) || !Compat.IsFinite(XMax) || !Compat.IsFinite(YMin) || !Compat.IsFinite(YMax) || !(XMax > XMin) || !(YMax > YMin))
			{
				throw new TerraException(TinMessages.E180(Name, "the rectangle is empty or not finite"));
			}
			break;
		case AoiShape.Circle:
			if (!(Radius > 0.0) || !Compat.IsFinite(Radius) || !Compat.IsFinite(CenterX) || !Compat.IsFinite(CenterY))
			{
				throw new TerraException(TinMessages.E180(Name, "the circle needs a positive radius"));
			}
			break;
		default:
			if (PolygonXY == null || PolygonXY.Length < 6 || PolygonXY.Length % 2 != 0 || PolygonXY.Any((double v) => !Compat.IsFinite(v)))
			{
				throw new TerraException(TinMessages.E180(Name, "a polygon needs at least three finite points"));
			}
			break;
		}
		static string D(double v)
		{
			return v.ToString("R", CultureInfo.InvariantCulture);
		}
	}

	public bool BoundingBoxMayContain(double x, double y)
	{
		if (x >= XMin - 1E-07 && x <= XMax + 1E-07 && y >= YMin - 1E-07)
		{
			return y <= YMax + 1E-07;
		}
		return false;
	}

	public ZoneHit Classify(double x, double y)
	{
		if (!BoundingBoxMayContain(x, y))
		{
			return ZoneHit.Outside;
		}
		switch (Shape)
		{
		case AoiShape.Rectangle:
			if (x < XMin - 1E-07 || x > XMax + 1E-07 || y < YMin - 1E-07 || y > YMax + 1E-07)
			{
				return ZoneHit.Outside;
			}
			if (!(x > XMin + 1E-07) || !(x < XMax - 1E-07) || !(y > YMin + 1E-07) || !(y < YMax - 1E-07))
			{
				return ZoneHit.Boundary;
			}
			return ZoneHit.Inside;
		case AoiShape.Circle:
		{
			double num10 = Math.Sqrt((x - CenterX) * (x - CenterX) + (y - CenterY) * (y - CenterY));
			if (num10 > Radius + 1E-07)
			{
				return ZoneHit.Outside;
			}
			if (!(num10 < Radius - 1E-07))
			{
				return ZoneHit.Boundary;
			}
			return ZoneHit.Inside;
		}
		default:
		{
			double[] polygonXY = PolygonXY;
			int num = polygonXY.Length / 2;
			int num2 = 0;
			int num3 = num - 1;
			while (num2 < num)
			{
				if (DistToSegment(x, y, polygonXY[2 * num3], polygonXY[2 * num3 + 1], polygonXY[2 * num2], polygonXY[2 * num2 + 1]) <= 1E-07)
				{
					return ZoneHit.Boundary;
				}
				num3 = num2++;
			}
			bool flag = false;
			int num4 = 0;
			int num5 = num - 1;
			while (num4 < num)
			{
				double num6 = polygonXY[2 * num4];
				double num7 = polygonXY[2 * num4 + 1];
				double num8 = polygonXY[2 * num5];
				double num9 = polygonXY[2 * num5 + 1];
				if (num7 > y != num9 > y && x < (num8 - num6) * (y - num7) / (num9 - num7) + num6)
				{
					flag = !flag;
				}
				num5 = num4++;
			}
			if (!flag)
			{
				return ZoneHit.Outside;
			}
			return ZoneHit.Inside;
		}
		}
	}

	private static double DistToSegment(double px, double py, double ax, double ay, double bx, double by)
	{
		double num = bx - ax;
		double num2 = by - ay;
		double num3 = num * num + num2 * num2;
		double num4 = ((num3 == 0.0) ? 0.0 : Compat.Clamp(((px - ax) * num + (py - ay) * num2) / num3, 0.0, 1.0));
		double num5 = ax + num4 * num - px;
		double num6 = ay + num4 * num2 - py;
		return Math.Sqrt(num5 * num5 + num6 * num6);
	}
}
