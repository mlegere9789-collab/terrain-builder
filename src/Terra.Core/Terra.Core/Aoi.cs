using System;

namespace Terra.Core;

public sealed class Aoi
{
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

	public string Name { get; init; } = "AOI";


	public static Aoi Rect(double xmin, double ymin, double xmax, double ymax, string name = "AOI")
	{
		return new Aoi
		{
			Shape = AoiShape.Rectangle,
			XMin = xmin,
			YMin = ymin,
			XMax = xmax,
			YMax = ymax,
			Name = name
		};
	}

	public static Aoi Circle(double cx, double cy, double r, string name = "AOI")
	{
		return new Aoi
		{
			Shape = AoiShape.Circle,
			CenterX = cx,
			CenterY = cy,
			Radius = r,
			XMin = cx - r,
			XMax = cx + r,
			YMin = cy - r,
			YMax = cy + r,
			Name = name
		};
	}

	public static Aoi Polygon(double[] xy, string name = "AOI")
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
		return new Aoi
		{
			Shape = AoiShape.Polygon,
			PolygonXY = xy,
			XMin = num,
			XMax = num3,
			YMin = num2,
			YMax = num4,
			Name = name
		};
	}

	public bool Contains(double x, double y)
	{
		return ContainsXY(x, y);
	}

	private bool ContainsXY(double x, double y)
	{
		switch (Shape)
		{
		case AoiShape.Rectangle:
			if (x >= XMin && x <= XMax && y >= YMin)
			{
				return y <= YMax;
			}
			return false;
		case AoiShape.Circle:
		{
			double num8 = x - CenterX;
			double num9 = y - CenterY;
			return num8 * num8 + num9 * num9 <= Radius * Radius;
		}
		default:
		{
			double[] polygonXY = PolygonXY;
			bool flag = false;
			int num = polygonXY.Length / 2;
			int num2 = 0;
			int num3 = num - 1;
			while (num2 < num)
			{
				double num4 = polygonXY[2 * num2];
				double num5 = polygonXY[2 * num2 + 1];
				double num6 = polygonXY[2 * num3];
				double num7 = polygonXY[2 * num3 + 1];
				if (num5 > y != num7 > y && x < (num6 - num4) * (y - num5) / (num7 - num5) + num4)
				{
					flag = !flag;
				}
				num3 = num2++;
			}
			return flag;
		}
		}
	}

	public GridWindow NodeWindow(GridInfo g)
	{
		int num = C(Math.Ceiling((XMin - g.X0) / g.Dx - 1E-09));
		int num2 = C(Math.Floor((XMax - g.X0) / g.Dx + 1E-09));
		int num3 = C(Math.Ceiling((YMax - g.Y0) / g.Dy - 1E-09));
		int num4 = C(Math.Floor((YMin - g.Y0) / g.Dy + 1E-09));
		return new GridWindow(num, num3, num2 - num + 1, num4 - num3 + 1);
		static int C(double d)
		{
			if (!double.IsNaN(d))
			{
				return (int)Compat.Clamp(d, -536870911.0, 536870911.0);
			}
			return 0;
		}
	}

	public bool[]? NodeMask(GridInfo g, GridWindow w)
	{
		if (Shape == AoiShape.Rectangle)
		{
			return null;
		}
		bool[] array = new bool[w.Count];
		for (int i = 0; i < w.Rows; i++)
		{
			for (int j = 0; j < w.Cols; j++)
			{
				array[i * w.Cols + j] = ContainsXY(g.X(w.Col0 + j), g.Y(w.Row0 + i));
			}
		}
		return array;
	}
}
