using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public sealed class SectionSpec
{
	public string Name { get; set; } = "Section";


	public SectionKind Kind { get; set; }

	[JobCoordinate(JobCoordinateKind.HorizontalPairs)]
	public double[] PointsXY { get; set; } = Array.Empty<double>();


	public int PointCount => PointsXY.Length / 2;

	public static SectionSpec Plane(string name, double x0, double y0, double x1, double y1)
	{
		SectionSpec sectionSpec = new SectionSpec();
		sectionSpec.Name = name;
		sectionSpec.Kind = SectionKind.Plane;
		sectionSpec.PointsXY = new double[4] { x0, y0, x1, y1 };
		return sectionSpec;
	}

	public static SectionSpec Curve(string name, params double[] xy)
	{
		return new SectionSpec
		{
			Name = name,
			Kind = SectionKind.Curve,
			PointsXY = xy
		};
	}

	public List<string> Problems()
	{
		List<string> list = new List<string>();
		if (string.IsNullOrWhiteSpace(Name) || Name.Length > 60 || Name.Any(delegate(char c)
		{
			bool flag2 = char.IsLetterOrDigit(c);
			if (!flag2)
			{
				bool flag3 = ((c == ' ' || c == '-' || c == '_') ? true : false);
				flag2 = flag3;
			}
			return !flag2;
		}))
		{
			list.Add("the section name '" + Name + "' must be 1 to 60 letters, digits, spaces, dashes or underscores");
		}
		if (PointsXY == null || PointsXY.Length % 2 != 0)
		{
			list.Add("the coordinates are not x,y pairs");
			return list;
		}
		if (PointsXY.Any((double v) => !Compat.IsFinite(v)))
		{
			list.Add("a coordinate is not a finite number");
		}
		if (Kind == SectionKind.Plane && PointsXY.Length != 4)
		{
			list.Add("a plane is defined by exactly two points");
		}
		if (Kind == SectionKind.Curve && PointsXY.Length < 4)
		{
			list.Add("a curve needs at least two points");
		}
		if (list.Count == 0)
		{
			bool flag = false;
			for (int i = 2; i < PointsXY.Length; i += 2)
			{
				if (PointsXY[i] != PointsXY[0] || PointsXY[i + 1] != PointsXY[1])
				{
					flag = true;
				}
			}
			if (!flag)
			{
				list.Add("all points are the same");
			}
		}
		return list;
	}
}
