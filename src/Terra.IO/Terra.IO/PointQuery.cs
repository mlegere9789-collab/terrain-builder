using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public sealed class PointQuery
{
	public double XMin { get; set; } = double.NegativeInfinity;


	public double YMin { get; set; } = double.NegativeInfinity;


	public double XMax { get; set; } = double.PositiveInfinity;


	public double YMax { get; set; } = double.PositiveInfinity;


	public ISet<int>? Classes { get; set; }

	public bool ExcludeWithheld { get; set; } = true;


	public Func<double, double, bool>? Inside { get; set; }

	public int? MaxCopcLevel { get; set; }

	public long MaxPoints { get; set; } = long.MaxValue;


	public static PointQuery ForAoi(Aoi aoi, ISet<int>? classes, double margin = 0.0)
	{
		PointQuery pointQuery = new PointQuery
		{
			XMin = aoi.XMin - margin,
			XMax = aoi.XMax + margin,
			YMin = aoi.YMin - margin,
			YMax = aoi.YMax + margin,
			Classes = classes
		};
		if (aoi.Shape != 0)
		{
			double r = margin;
			Aoi shape = aoi;
			pointQuery.Inside = (double x, double y) => (shape.Shape != AoiShape.Circle) ? (x >= shape.XMin - r && x <= shape.XMax + r && y >= shape.YMin - r && y <= shape.YMax + r) : ((x - shape.CenterX) * (x - shape.CenterX) + (y - shape.CenterY) * (y - shape.CenterY) <= (shape.Radius + r) * (shape.Radius + r));
		}
		return pointQuery;
	}
}
