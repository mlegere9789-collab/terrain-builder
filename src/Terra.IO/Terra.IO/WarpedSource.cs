using System;
using System.Globalization;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public sealed class WarpedSource : IElevationSource, IDisposable
{
	private readonly IElevationSource _src;

	private readonly string _from;

	private readonly string _to;

	private readonly bool _same;

	private readonly long _kmin;

	private readonly long _jmax;

	private readonly double _step;

	public GridInfo Info { get; }

	public SourceProvenance Provenance => _src.Provenance;

	public string Description { get; }

	public static bool IsGeographic(string crs)
	{
		ICrs crs2 = ModelCrs.TryResolve(crs);
		if (crs2 != null && !(crs2 is ProjectedCrs))
		{
			if (crs2 is CompoundCrs compoundCrs)
			{
				return !(compoundCrs.Horizontal is ProjectedCrs);
			}
			return true;
		}
		return false;
	}

	public static string ChooseTarget(GridInfo g, string requested)
	{
		if (!string.IsNullOrWhiteSpace(requested))
		{
			return requested.Trim();
		}
		if (!IsGeographic(g.Horizontal))
		{
			return g.Horizontal;
		}
		// no country is assumed: the grid system comes from the position itself (UTM zone with the Norway and Svalbard exceptions, UPS at the poles)
		double lon = g.X0 + g.Dx * (double)(g.Cols - 1) / 2.0;
		double lat = g.Y0 + g.Dy * (double)(g.Rows - 1) / 2.0;
		return UtmZones.EpsgFor(Math.Max(-90.0, Math.Min(90.0, lat)), lon);
	}

	/// <summary>
	/// The one grid system for all the geographic grids of a job: the zone of the middle of all of them together (the middle of longitudes is taken on the circle, so tiles on both
	/// sides of the antimeridian meet in one zone). Named by the user: that one. When no grid is geographic: the system of the first grid.
	/// </summary>
	public static string ChooseCommonTarget(System.Collections.Generic.IEnumerable<GridInfo> grids, string requested)
	{
		if (!string.IsNullOrWhiteSpace(requested))
		{
			return requested.Trim();
		}
		double sx = 0.0, sy = 0.0, sl = 0.0;
		int n = 0;
		string first = "";
		foreach (GridInfo g in grids)
		{
			if (first.Length == 0)
			{
				first = g.Horizontal;
			}
			if (!IsGeographic(g.Horizontal))
			{
				continue;
			}
			double lon = g.X0 + g.Dx * (double)(g.Cols - 1) / 2.0;
			double lat = g.Y0 + g.Dy * (double)(g.Rows - 1) / 2.0;
			// the middle of each tile counts once
			sx += Math.Cos(lon * Math.PI / 180.0);
			sy += Math.Sin(lon * Math.PI / 180.0);
			sl += lat;
			n++;
		}
		if (n == 0)
		{
			return first;
		}
		double lonMid = (Math.Abs(sx) < 1E-12 && Math.Abs(sy) < 1E-12) ? 0.0 : Math.Atan2(sy, sx) * 180.0 / Math.PI;
		return UtmZones.EpsgFor(Math.Max(-90.0, Math.Min(90.0, sl / n)), lonMid);
	}

	public static double ChooseStep(GridInfo g, string target)
	{
		if (!IsGeographic(g.Horizontal) && string.Equals(g.Horizontal, target, StringComparison.Ordinal))
		{
			return Math.Min(Math.Abs(g.Dx), Math.Abs(g.Dy));
		}
		int num = g.Cols / 2;
		int num2 = g.Rows / 2;
		double x = g.X(num);
		double y = g.Y(num2);
		(double X, double Y) tuple = ModelCrs.Convert(g.Horizontal, target, x, y);
		double item = tuple.X;
		double item2 = tuple.Y;
		(double X, double Y) tuple2 = ModelCrs.Convert(g.Horizontal, target, g.X(Math.Min(num + 1, g.Cols - 1)) + ((num + 1 >= g.Cols) ? g.Dx : 0.0), y);
		double item3 = tuple2.X;
		double item4 = tuple2.Y;
		(double X, double Y) tuple3 = ModelCrs.Convert(g.Horizontal, target, x, g.Y(Math.Min(num2 + 1, g.Rows - 1)) + ((num2 + 1 >= g.Rows) ? g.Dy : 0.0));
		double item5 = tuple3.X;
		double item6 = tuple3.Y;
		double val = Math.Sqrt((item3 - item) * (item3 - item) + (item4 - item2) * (item4 - item2));
		double val2 = Math.Sqrt((item5 - item) * (item5 - item) + (item6 - item2) * (item6 - item2));
		double num3 = Math.Min(val, val2);
		if (!(num3 > 0.0) || !Compat.IsFinite(num3))
		{
			throw new TerraException(Messages.E110("a raster whose cell size cannot be measured on the ground"));
		}
		double num4 = Math.Pow(10.0, Math.Floor(Math.Log10(num3)));
		double[] array = new double[3] { 5.0, 2.0, 1.0 };
		foreach (double num5 in array)
		{
			if (num5 * num4 <= num3 * 1.000000001)
			{
				return num5 * num4;
			}
		}
		return num4;
	}

	public WarpedSource(IElevationSource src, string targetCrs, double step)
	{
		if (!(step > 0.0) || !Compat.IsFinite(step))
		{
			throw new TerraException(new Msg("E175", Severity.Block, "The re-gridding step must be larger than zero.", step.ToString(CultureInfo.InvariantCulture), "Use a step in metres such as 20."));
		}
		GridInfo info = src.Info;
		if (info.Dx <= 0.0 || info.Dy >= 0.0)
		{
			throw new TerraException(Messages.E110("re-gridding needs a north-up source"));
		}
		_src = src;
		_from = info.Horizontal;
		_to = targetCrs;
		_step = step;
		_same = string.Equals(_from, _to, StringComparison.Ordinal);
		double minX = double.MaxValue;
		double maxX = double.MinValue;
		double minY = double.MaxValue;
		double maxY = double.MinValue;
		double x = info.X0;
		double num = info.X(info.Cols - 1);
		double y = info.Y0;
		double num2 = info.Y(info.Rows - 1);
		for (int i = 0; i <= 32; i++)
		{
			double num3 = (double)i / 32.0;
			Acc(x + num3 * (num - x), y);
			Acc(x + num3 * (num - x), num2);
			Acc(x, y + num3 * (num2 - y));
			Acc(num, y + num3 * (num2 - y));
		}
		double num4 = Math.Ceiling(minX / step - 1E-09);
		double num5 = Math.Floor(maxX / step + 1E-09);
		double num6 = Math.Ceiling(minY / step - 1E-09);
		double num7 = Math.Floor(maxY / step + 1E-09);
		if (!(Math.Abs(num4) < 1000000000000000.0) || !(Math.Abs(num5) < 1000000000000000.0) || !(Math.Abs(num6) < 1000000000000000.0) || !(Math.Abs(num7) < 1000000000000000.0))
		{
			throw new TerraException(Messages.E110("a re-gridded raster whose extent is not finite or not measurable in steps of this size"));
		}
		if (num5 - num4 + 1.0 < 2.0 || num7 - num6 + 1.0 < 2.0)
		{
			throw new TerraException(Messages.E130("the re-gridded raster holds fewer than 2 x 2 nodes"));
		}
		if ((num5 - num4 + 1.0) * (num7 - num6 + 1.0) > 400000000.0 || num5 - num4 + 1.0 > 2147483647.0 || num7 - num6 + 1.0 > 2147483647.0)
		{
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a re-gridded raster of {(num5 - num4 + 1.0) * (num7 - num6 + 1.0):N0} nodes")));
		}
		long num8 = (long)num4;
		long num9 = (long)num5;
		long num10 = (long)num6;
		long num11 = (long)num7;
		long num12 = num9 - num8 + 1;
		long num13 = num11 - num10 + 1;
		_kmin = num8;
		_jmax = num11;
		Info = new GridInfo((double)num8 * step, (double)num11 * step, step, -step, (int)num12, (int)num13, -9999f, targetCrs, info.Vertical);
		string text = (IsGeographic(_from) ? FormattableString.Invariant($"{info.Cols} x {info.Rows} nodes of {Math.Abs(info.Dx):G6} x {Math.Abs(info.Dy):G6} degrees") : FormattableString.Invariant($"{info.Cols} x {info.Rows} nodes of {info.Dx:G6} x {Math.Abs(info.Dy):G6} m"));
		Description = FormattableString.Invariant($"re-gridded from {text} ({_from}) to {Info.Cols} x {Info.Rows} nodes of {step:G6} m ({_to}), bilinear");
		void Acc(double sx, double sy)
		{
			double val;
			double val2;
			if (!_same)
			{
				(val, val2) = ModelCrs.Convert(_from, _to, sx, sy);
			}
			else
			{
				val2 = sy;
				val = sx;
			}
			minX = Math.Min(minX, val);
			maxX = Math.Max(maxX, val);
			minY = Math.Min(minY, val2);
			maxY = Math.Max(maxY, val2);
		}
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		dest.Slice(0, (int)w.Count).Fill(Info.NoData);
		GridWindow gridWindow = w.Intersect(Info.Full);
		if (gridWindow.IsEmpty)
		{
			return;
		}
		GridInfo info = _src.Info;
		int num = gridWindow.Cols * gridWindow.Rows;
		double[] array = new double[num];
		double[] array2 = new double[num];
		int num2 = int.MaxValue;
		int num3 = int.MaxValue;
		int num4 = int.MinValue;
		int num5 = int.MinValue;
		for (int i = 0; i < gridWindow.Rows; i++)
		{
			Cancel.Poll();
			double num6 = (double)(_jmax - (gridWindow.Row0 + i)) * _step;
			for (int j = 0; j < gridWindow.Cols; j++)
			{
				double num7 = (double)(_kmin + gridWindow.Col0 + j) * _step;
				int num8 = i * gridWindow.Cols + j;
				double num9;
				double num10;
				if (!_same)
				{
					(num9, num10) = ModelCrs.Convert(_to, _from, num7, num6);
				}
				else
				{
					double num11 = num6;
					num10 = num11;
					num9 = num7;
				}
				double num12 = (num9 - info.X0) / info.Dx;
				double num13 = (num10 - info.Y0) / info.Dy;
				if (Math.Abs(num12 - Math.Round(num12)) < 1E-09)
				{
					num12 = Math.Round(num12);
				}
				if (Math.Abs(num13 - Math.Round(num13)) < 1E-09)
				{
					num13 = Math.Round(num13);
				}
				if (!(num12 >= 0.0) || !(num13 >= 0.0) || !(num12 <= (double)(info.Cols - 1)) || !(num13 <= (double)(info.Rows - 1)))
				{
					array[num8] = double.NaN;
					continue;
				}
				array[num8] = num12;
				array2[num8] = num13;
				int num14 = (int)Math.Floor(num12);
				int num15 = (int)Math.Floor(num13);
				num2 = Math.Min(num2, num14);
				num3 = Math.Min(num3, num15);
				num4 = Math.Max(num4, Math.Min(num14 + 1, info.Cols - 1));
				num5 = Math.Max(num5, Math.Min(num15 + 1, info.Rows - 1));
			}
		}
		if (num4 < num2 || num5 < num3)
		{
			return;
		}
		GridWindow window = new GridWindow(num2, num3, num4 - num2 + 1, num5 - num3 + 1);
		float[] array3 = new float[window.Count];
		_src.Read(window, array3);
		float noData = info.NoData;
		for (int k = 0; k < gridWindow.Rows; k++)
		{
			for (int l = 0; l < gridWindow.Cols; l++)
			{
				int num16 = k * gridWindow.Cols + l;
				double num17 = array[num16];
				double num18 = array2[num16];
				if (!double.IsNaN(num17))
				{
					int num19 = (int)Math.Floor(num17);
					int num20 = (int)Math.Floor(num18);
					double num21 = num17 - (double)num19;
					double num22 = num18 - (double)num20;
					int num23 = Math.Min(num19 + 1, info.Cols - 1);
					int num24 = Math.Min(num20 + 1, info.Rows - 1);
					float num25 = array3[(num20 - num3) * window.Cols + num19 - num2];
					float num26 = array3[(num20 - num3) * window.Cols + num23 - num2];
					float num27 = array3[(num24 - num3) * window.Cols + num19 - num2];
					float num28 = array3[(num24 - num3) * window.Cols + num23 - num2];
					bool flag = num25 == noData || float.IsNaN(num25);
					if (num21 > 0.0)
					{
						flag |= num26 == noData || float.IsNaN(num26);
					}
					if (num22 > 0.0)
					{
						flag |= num27 == noData || float.IsNaN(num27);
					}
					if (num21 > 0.0 && num22 > 0.0)
					{
						flag |= num28 == noData || float.IsNaN(num28);
					}
					if (!flag)
					{
						double num29 = ((num21 == 0.0 && num22 == 0.0) ? ((double)num25) : ((1.0 - num21) * (1.0 - num22) * (double)num25 + ((num21 > 0.0) ? (num21 * (1.0 - num22) * (double)num26) : 0.0) + ((num22 > 0.0) ? ((1.0 - num21) * num22 * (double)num27) : 0.0) + ((num21 > 0.0 && num22 > 0.0) ? (num21 * num22 * (double)num28) : 0.0)));
						dest[(gridWindow.Row0 - w.Row0 + k) * w.Cols + (gridWindow.Col0 - w.Col0 + l)] = (float)num29;
					}
				}
			}
		}
	}

	public void Dispose()
	{
		if (_src is IDisposable disposable)
		{
			disposable.Dispose();
		}
	}
}
