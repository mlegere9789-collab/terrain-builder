using System.Collections.Generic;

namespace Terra.Style;

public sealed class GridOverlayResult
{
	public double Interval { get; init; }

	public (double xmin, double ymin, double xmax, double ymax) Extent { get; init; }

	public List<GridLine> Lines { get; init; } = new List<GridLine>();


	public List<GridTick> Ticks { get; init; } = new List<GridTick>();


	public List<(double x, double y)> Intersections { get; init; } = new List<(double, double)>();


	public bool Crosses { get; init; }

	public double TickLength { get; init; }

	public double TextHeight { get; init; }
}
