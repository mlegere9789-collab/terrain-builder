using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public static class GridOverlay
{
	public static double NiceInterval(double range, int target)
	{
		if (!(range > 0.0) || target < 1)
		{
			return 1.0;
		}
		double num = range / (double)target;
		double num2 = Math.Pow(10.0, Math.Floor(Math.Log10(num)));
		double num3 = num / num2;
		return (double)((num3 < 1.5) ? 1 : ((num3 < 3.5) ? 2 : ((num3 < 7.5) ? 5 : 10))) * num2;
	}

	public static GridOverlayResult Build(double xmin, double ymin, double xmax, double ymax, GridLineOptions o)
	{
		GridLineOptions o2 = o;
		if (!(xmax > xmin) || !(ymax > ymin))
		{
			throw new ArgumentException("empty extent");
		}
		double num = ((o2.Interval > 0.0) ? o2.Interval : NiceInterval(Math.Min(xmax - xmin, ymax - ymin), Math.Max(1, o2.TargetLines)));
		double num2 = num * o2.TickFraction;
		double num3 = num2 * 1.2;
		GridOverlayResult gridOverlayResult = new GridOverlayResult
		{
			Interval = num,
			Extent = (xmin: xmin, ymin: ymin, xmax: xmax, ymax: ymax),
			Crosses = o2.Crosses,
			TickLength = num2,
			TextHeight = num3
		};
		List<double> list = Multiples(xmin, xmax, num);
		List<double> list2 = Multiples(ymin, ymax, num);
		int dec = ContourLabeler.DecimalsFor((o2.LabelStyle == GridLabelStyle.Kilometres) ? (num / 1000.0) : num);
		foreach (double item in list)
		{
			gridOverlayResult.Lines.Add(new GridLine(IsEasting: true, item, ymin, ymax));
			gridOverlayResult.Ticks.Add(new GridTick(IsEasting: true, item, (x: item, y: ymin), (x: item, y: ymin - num2), Lab(item), (x: item, y: ymin - num2 - num3 * 1.5), 0.0));
		}
		foreach (double item2 in list2)
		{
			gridOverlayResult.Lines.Add(new GridLine(IsEasting: false, item2, xmin, xmax));
			gridOverlayResult.Ticks.Add(new GridTick(IsEasting: false, item2, (x: xmin, y: item2), (x: xmin - num2, y: item2), Lab(item2), (x: xmin - num2 - num3 * 0.3, y: item2), 90.0));
		}
		foreach (double item3 in list)
		{
			foreach (double item4 in list2)
			{
				gridOverlayResult.Intersections.Add((item3, item4));
			}
		}
		return gridOverlayResult;
		string Lab(double v)
		{
			if (o2.LabelStyle != GridLabelStyle.Kilometres)
			{
				return v.ToString("F" + dec, CultureInfo.InvariantCulture);
			}
			return (v / 1000.0).ToString("F" + dec, CultureInfo.InvariantCulture);
		}
	}

	public static List<double> Multiples(double lo, double hi, double interval)
	{
		List<double> list = new List<double>();
		long num = (long)Math.Ceiling(lo / interval - 1E-09);
		long num2 = (long)Math.Floor(hi / interval + 1E-09);
		if (num2 - num > 100000)
		{
			throw new TerraException(new Msg("E602", Severity.Block, System.FormattableString.Invariant($"{num2 - num + 1:N0} grid lines would be created."), System.FormattableString.Invariant($"interval {interval:G6} m"), "Use a larger grid interval."));
		}
		for (long num3 = num; num3 <= num2; num3++)
		{
			list.Add((double)num3 * interval);
		}
		return list;
	}

	public static Drawing2D ToDrawing(GridOverlayResult g, Func<double, double, (double x, double y)>? map = null, double rotationDeg = 0.0)
	{
		if (map == null)
		{
			map = (double x, double y) => (x: x, y: y);
		}
		Drawing2D drawing2D = new Drawing2D().Layer("GRID_LINES", 8, "#888888").Layer("GRID_TICKS").Layer("GRID_TEXT");
		if (g.Crosses)
		{
			double tickLength = g.TickLength;
			foreach (var intersection in g.Intersections)
			{
				double item = intersection.x;
				double item2 = intersection.y;
				(double, double) tuple = map(item - tickLength, item2);
				(double, double) tuple2 = map(item + tickLength, item2);
				drawing2D.Line("GRID_LINES", tuple.Item1, tuple.Item2, tuple2.Item1, tuple2.Item2);
				tuple = map(item, item2 - tickLength);
				tuple2 = map(item, item2 + tickLength);
				drawing2D.Line("GRID_LINES", tuple.Item1, tuple.Item2, tuple2.Item1, tuple2.Item2);
			}
		}
		else
		{
			foreach (GridLine line in g.Lines)
			{
				((double x, double y) a, (double x, double y) b) ends = line.Ends;
				(double, double) item3 = ends.a;
				(double, double) item4 = ends.b;
				(double, double) tuple3 = map(item3.Item1, item3.Item2);
				(double, double) tuple4 = map(item4.Item1, item4.Item2);
				drawing2D.Line("GRID_LINES", tuple3.Item1, tuple3.Item2, tuple4.Item1, tuple4.Item2);
			}
		}
		(double xmin, double ymin, double xmax, double ymax) extent = g.Extent;
		double item5 = extent.xmin;
		double item6 = extent.ymin;
		double item7 = extent.xmax;
		double item8 = extent.ymax;
		(double, double)[] pts = new(double, double)[4]
		{
			map(item5, item6),
			map(item7, item6),
			map(item7, item8),
			map(item5, item8)
		};
		drawing2D.Polyline("GRID_TICKS", pts, closed: true);
		foreach (GridTick tick in g.Ticks)
		{
			(double, double) tuple5 = map(tick.Start.x, tick.Start.y);
			(double, double) tuple6 = map(tick.End.x, tick.End.y);
			(double, double) tuple7 = map(tick.TextPoint.x, tick.TextPoint.y);
			drawing2D.Line("GRID_TICKS", tuple5.Item1, tuple5.Item2, tuple6.Item1, tuple6.Item2);
			drawing2D.Text("GRID_TEXT", tuple7.Item1, tuple7.Item2, g.TextHeight, tick.TextRotationDeg + rotationDeg, tick.Label, centered: true);
		}
		return drawing2D;
	}
}
