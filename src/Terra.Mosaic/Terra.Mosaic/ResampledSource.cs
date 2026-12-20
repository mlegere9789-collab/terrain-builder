using System;
using Terra.Core;

namespace Terra.Mosaic;

public sealed class ResampledSource : IElevationSource
{
	private readonly IElevationSource _src;

	private readonly ResamplePolicy _policy;

	private readonly int _kmin;

	private readonly int _jmin;

	private readonly double _anchorX;

	private readonly double _anchorY;

	private readonly double _step;

	public GridInfo Info { get; }

	public SourceProvenance Provenance => _src.Provenance;

	public string Description { get; }

	public ResampledSource(IElevationSource src, double step, double anchorX, double anchorY, ResamplePolicy policy)
	{
		if (policy == ResamplePolicy.Block)
		{
			throw new ArgumentException("Block is not a resampling policy");
		}
		GridInfo info = src.Info;
		if (info.Dx <= 0.0 || info.Dy >= 0.0)
		{
			throw new TerraException(Messages.E110("resampling needs a north-up source (Dx > 0, Dy < 0)"));
		}
		_src = src;
		_policy = policy;
		_step = step;
		_anchorX = anchorX;
		_anchorY = anchorY;
		double x = info.X0;
		double num = info.X(info.Cols - 1);
		double y = info.Y0;
		double num2 = info.Y(info.Rows - 1);
		int num3 = (int)Math.Ceiling((x - anchorX) / step - 1E-09);
		int num4 = (int)Math.Floor((num - anchorX) / step + 1E-09);
		int num5 = (int)Math.Ceiling((anchorY - y) / step - 1E-09);
		int num6 = (int)Math.Floor((anchorY - num2) / step + 1E-09);
		if (num4 < num3 || num6 < num5)
		{
			throw new TerraException(Messages.E130("the resampled source has no node of the target grid inside it"));
		}
		_kmin = num3;
		_jmin = num5;
		Info = new GridInfo(anchorX + (double)num3 * step, anchorY - (double)num5 * step, step, -step, num4 - num3 + 1, num6 - num5 + 1, info.NoData, info.Horizontal, info.Vertical);
		Description = System.FormattableString.Invariant($"{policy} resampling from {info.Dx:G6} m step to {step:G6} m step (source {info.Cols}x{info.Rows} nodes -> {Info.Cols}x{Info.Rows} nodes)");
	}

	private static void Keys(double t, Span<double> w)
	{
		double num = t * t;
		double num2 = num * t;
		w[0] = -0.5 * num2 + num - 0.5 * t;
		w[1] = 1.5 * num2 - 2.5 * num + 1.0;
		w[2] = -1.5 * num2 + 2.0 * num + 0.5 * t;
		w[3] = 0.5 * num2 - 0.5 * num;
	}

	public static double Sample(ResamplePolicy policy, Func<int, int, double?> node, double fc, double fr, int cols, int rows, out bool usedFallback)
	{
		usedFallback = false;
		if (Math.Abs(fc - Math.Round(fc)) < 1E-09)
		{
			fc = Math.Round(fc);
		}
		if (Math.Abs(fr - Math.Round(fr)) < 1E-09)
		{
			fr = Math.Round(fr);
		}
		if (fc < 0.0 || fr < 0.0 || fc > (double)(cols - 1) || fr > (double)(rows - 1))
		{
			return double.NaN;
		}
		if (policy == ResamplePolicy.Nearest)
		{
			int val = (int)Math.Floor(fc + 0.5);
			int val2 = (int)Math.Floor(fr + 0.5);
			return node(Math.Min(val, cols - 1), Math.Min(val2, rows - 1)) ?? double.NaN;
		}
		int num = (int)Math.Floor(fc);
		int num2 = (int)Math.Floor(fr);
		double num3 = fc - (double)num;
		double num4 = fr - (double)num2;
		if (policy == ResamplePolicy.Bicubic)
		{
			bool flag = num - 1 >= 0 && num + 2 <= cols - 1 && num2 - 1 >= 0 && num2 + 2 <= rows - 1;
			if (num3 == 0.0 && num4 == 0.0)
			{
				return node(num, num2) ?? double.NaN;
			}
			if (flag)
			{
				Span<double> w = stackalloc double[4];
				Span<double> w2 = stackalloc double[4];
				Keys(num3, w);
				Keys(num4, w2);
				double num5 = 0.0;
				bool flag2 = true;
				for (int i = 0; i < 4 && flag2; i++)
				{
					double num6 = 0.0;
					for (int j = 0; j < 4; j++)
					{
						double? num7 = node(num - 1 + j, num2 - 1 + i);
						if (!num7.HasValue)
						{
							flag2 = false;
							break;
						}
						num6 += w[j] * num7.Value;
					}
					num5 += w2[i] * num6;
				}
				if (flag2)
				{
					return num5;
				}
			}
			usedFallback = true;
		}
		int arg = Math.Min(num + 1, cols - 1);
		int arg2 = Math.Min(num2 + 1, rows - 1);
		double? num8 = node(num, num2);
		double? num9 = ((num3 == 0.0) ? num8 : node(arg, num2));
		double? num10 = ((num4 == 0.0) ? num8 : node(num, arg2));
		double? num11 = ((num3 == 0.0) ? num10 : ((num4 == 0.0) ? num9 : node(arg, arg2)));
		if (!num8.HasValue || !num9.HasValue || !num10.HasValue || !num11.HasValue)
		{
			return double.NaN;
		}
		return (num8.Value * (1.0 - num3) + num9.Value * num3) * (1.0 - num4) + (num10.Value * (1.0 - num3) + num11.Value * num3) * num4;
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		GridInfo g = _src.Info;
		float noData = Info.NoData;
		dest.Slice(0, (int)w.Count).Fill(noData);
		GridWindow gridWindow = w.Intersect(Info.Full);
		if (gridWindow.IsEmpty)
		{
			return;
		}
		int num = Math.Max(0, (int)Math.Floor(Math.Min(fcOf(gridWindow.Col0), fcOf(gridWindow.Col1 - 1))) - 2);
		int num2 = Math.Min(g.Cols - 1, (int)Math.Ceiling(Math.Max(fcOf(gridWindow.Col0), fcOf(gridWindow.Col1 - 1))) + 2);
		int num3 = Math.Max(0, (int)Math.Floor(Math.Min(frOf(gridWindow.Row0), frOf(gridWindow.Row1 - 1))) - 2);
		int num4 = Math.Min(g.Rows - 1, (int)Math.Ceiling(Math.Max(frOf(gridWindow.Row0), frOf(gridWindow.Row1 - 1))) + 2);
		GridWindow sw = new GridWindow(num, num3, num2 - num + 1, num4 - num3 + 1);
		float[] buf = new float[sw.Count];
		_src.Read(sw, buf);
		float snd = g.NoData;
		for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
		{
			for (int j = gridWindow.Col0; j < gridWindow.Col1; j++)
			{
				bool usedFallback;
				double num5 = Sample(_policy, Node, fcOf(j), frOf(i), g.Cols, g.Rows, out usedFallback);
				if (!double.IsNaN(num5))
				{
					dest[(i - w.Row0) * w.Cols + (j - w.Col0)] = (float)num5;
				}
			}
		}
		double? Node(int c, int r)
		{
			if (c < sw.Col0 || r < sw.Row0 || c >= sw.Col1 || r >= sw.Row1)
			{
				return null;
			}
			float num6 = buf[(r - sw.Row0) * sw.Cols + c - sw.Col0];
			if (num6 != snd && !float.IsNaN(num6) && !float.IsInfinity(num6))
			{
				return num6;
			}
			return null;
		}
		double fcOf(int col)
		{
			return (Info.X(col) - g.X0) / g.Dx;
		}
		double frOf(int row)
		{
			return (Info.Y(row) - g.Y0) / g.Dy;
		}
	}
}
