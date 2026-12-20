using System;
using Terra.Audit;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record DataFacts(double Step, double Width, double Height, long Nodes, double ZMin, double ZMax, double NodataFraction = 0.0, int PhotoCount = 0)
{
	public double Relief => Math.Max(0.0, ZMax - ZMin);

	public double LongestSide => Math.Max(Width, Height);

	public long Cells => Math.Max(0L, (long)Math.Floor(Width / Math.Max(1E-09, Step)) * (long)Math.Floor(Height / Math.Max(1E-09, Step)));

	public static DataFacts Measure(IElevationSource src, Aoi aoi, int photoCount = 0)
	{
		AoiGeometry.Require(aoi);
		GridInfo info = src.Info;
		GridWindow win = aoi.NodeWindow(info).Intersect(info.Full);
		if (win.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		long count = win.Count;
		int num = (int)Math.Max(1.0, Math.Ceiling(Math.Sqrt((double)count / 1000000.0)));
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		long num4 = 0L;
		long num5 = 0L;
		float[] array = new float[win.Cols];
		for (int i = 0; i < win.Rows; i += num)
		{
			src.Read(new GridWindow(win.Col0, win.Row0 + i, win.Cols, 1), array);
			double y = info.Y(win.Row0 + i);
			for (int j = 0; j < win.Cols; j += num)
			{
				if (aoi.Shape != 0 && !aoi.Contains(info.X(win.Col0 + j), y))
				{
					continue;
				}
				num4++;
				float num6 = array[j];
				if (num6 == info.NoData || float.IsNaN(num6) || float.IsInfinity(num6))
				{
					num5++;
					continue;
				}
				if ((double)num6 < num2)
				{
					num2 = num6;
				}
				if ((double)num6 > num3)
				{
					num3 = num6;
				}
			}
		}
		if (num2 > num3)
		{
			num2 = 0.0;
			num3 = 0.0;
		}
		bool exact;
		long nodes = Estimates.CountNodes(aoi, info, win, out exact);
		return new DataFacts(info.Step, (double)(win.Cols - 1) * info.Step, (double)(win.Rows - 1) * info.Step, nodes, num2, num3, (num4 == 0L) ? 0.0 : ((double)num5 / (double)num4), photoCount);
	}

	public static DataFacts FromAudit(AuditReport audit, Aoi aoi, int photoCount = 0)
	{
		double num = 0.0;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		foreach (TileInfo tile in audit.Tiles)
		{
			if (tile.LoadError != null)
			{
				continue;
			}
			GridInfo grid = tile.Grid;
			double num4 = Math.Min(grid.X0, grid.X(grid.Cols - 1));
			double num5 = Math.Max(grid.X0, grid.X(grid.Cols - 1));
			double num6 = Math.Min(grid.Y0, grid.Y(grid.Rows - 1));
			double num7 = Math.Max(grid.Y0, grid.Y(grid.Rows - 1));
			if (!(aoi.XMax < num4) && !(aoi.XMin > num5) && !(aoi.YMax < num6) && !(aoi.YMin > num7))
			{
				num = ((num == 0.0) ? grid.Step : Math.Min(num, grid.Step));
				if (tile.Stats != null && tile.Stats.Valid > 0)
				{
					num2 = Math.Min(num2, tile.Stats.Min);
					num3 = Math.Max(num3, tile.Stats.Max);
				}
			}
		}
		if (num == 0.0)
		{
			num = 0.5;
		}
		if (num2 > num3)
		{
			num2 = 0.0;
			num3 = 0.0;
		}
		double num8 = aoi.XMax - aoi.XMin;
		double num9 = aoi.YMax - aoi.YMin;
		long nodes = (long)(Math.Floor(num8 / num) + 1.0) * (long)(Math.Floor(num9 / num) + 1.0);
		return new DataFacts(num, num8, num9, nodes, num2, num3, 0.0, photoCount);
	}
}
