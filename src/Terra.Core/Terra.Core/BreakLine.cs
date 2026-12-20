using System;
using System.Linq;

namespace Terra.Core;

public sealed class BreakLine
{
	public string Name { get; init; } = "break";


	[JobCoordinate(JobCoordinateKind.HorizontalPairs)]
	public double[] XY { get; init; } = Array.Empty<double>();


	public bool Closed { get; init; }

	public static BreakLine Of(string name, params double[] xy)
	{
		return new BreakLine
		{
			Name = name,
			XY = xy
		};
	}

	public void Validate()
	{
		if (XY == null || XY.Length < 4 || XY.Length % 2 != 0 || XY.Any((double v) => !Compat.IsFinite(v)))
		{
			throw new TerraException(TinMessages.E181(Name, "a break line needs at least two finite points (x,y pairs)"));
		}
	}
}
