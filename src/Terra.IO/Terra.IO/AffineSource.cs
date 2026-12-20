using System;
using System.Globalization;
using Terra.Core;

namespace Terra.IO;

public sealed class AffineSource : IElevationSource, IDisposable
{
	private readonly IElevationSource _src;

	private readonly double _a;

	private readonly double _b;

	private readonly double _c;

	private readonly double _d;

	private readonly double _e;

	private readonly double _f;

	private readonly double _det;

	private readonly double _off;

	private readonly bool _exact;

	private readonly double _x0;

	private readonly double _y0;

	private readonly double _step;

	public GridInfo Info { get; }

	public SourceProvenance Provenance => _src.Provenance;

	public string Description { get; }

	public double RotationDegrees { get; }

	public bool Exact => _exact;

	public AffineSource(IElevationSource raw, double[] affine, bool pixelIsPoint, string crs, string vertical)
	{
		_src = raw;
		_a = affine[0];
		_b = affine[1];
		_c = affine[2];
		_d = affine[3];
		_e = affine[4];
		_f = affine[5];
		_off = (pixelIsPoint ? 0.0 : 0.5);
		_det = _a * _e - _b * _d;
		if (!(Math.Abs(_det) > 0.0) || !Compat.IsFinite(_det))
		{
			throw new TerraException(Messages.E201("the GeoTIFF transform is singular"));
		}
		int cols = raw.Info.Cols;
		int rows = raw.Info.Rows;
		double num = Math.Sqrt(_a * _a + _d * _d);
		double num2 = Math.Sqrt(_b * _b + _e * _e);
		RotationDegrees = Math.Atan2(_d, _a) * 180.0 / Math.PI;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		double num5 = double.MaxValue;
		double num6 = double.MinValue;
		(int, int)[] array = new(int, int)[4]
		{
			(0, 0),
			(cols - 1, 0),
			(0, rows - 1),
			(cols - 1, rows - 1)
		};
		for (int k = 0; k < array.Length; k++)
		{
			(int, int) tuple = array[k];
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			double val = X(item, item2);
			double val2 = Y(item, item2);
			num3 = Math.Min(num3, val);
			num4 = Math.Max(num4, val);
			num5 = Math.Min(num5, val2);
			num6 = Math.Max(num6, val2);
			double X(double i, double j)
			{
				return _a * (i + _off) + _b * (j + _off) + _c;
			}
			double Y(double i, double j)
			{
				return _d * (i + _off) + _e * (j + _off) + _f;
			}
		}
		bool flag = Math.Abs(num - num2) <= 1E-09 * Math.Max(num, num2);
		_exact = flag & ((Math.Abs(_b) <= 1E-12 * num2 && Math.Abs(_d) <= 1E-12 * num) || (Math.Abs(_a) <= 1E-12 * num && Math.Abs(_e) <= 1E-12 * num2));
		_step = Math.Min(num, num2);
		if (_exact)
		{
			_x0 = num3;
			_y0 = num6;
			double num7 = Math.Round((num4 - num3) / _step) + 1.0;
			double num8 = Math.Round((num6 - num5) / _step) + 1.0;
			if (!(num7 >= 1.0) || !(num8 >= 1.0) || !(num7 <= 2147483647.0) || !(num8 <= 2147483647.0))
			{
				throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a re-ordered raster of {num7:N0} x {num8:N0} nodes")));
			}
			int cols2 = (int)num7;
			int rows2 = (int)num8;
			Info = new GridInfo(num3, num6, _step, -_step, cols2, rows2, raw.Info.NoData, crs, vertical);
			Description = "re-ordered exactly onto a north-up grid (" + ((RotationDegrees == 0.0) ? "flipped" : ("turned by " + RotationDegrees.ToString("0.###", CultureInfo.InvariantCulture) + " degrees")) + "): every node is a source node, no interpolation";
			return;
		}
		double num9 = Math.Ceiling(num3 / _step - 1E-09);
		double num10 = Math.Floor(num4 / _step + 1E-09);
		double num11 = Math.Ceiling(num5 / _step - 1E-09);
		double num12 = Math.Floor(num6 / _step + 1E-09);
		if (!(Math.Abs(num9) < 1000000000000000.0) || !(Math.Abs(num10) < 1000000000000000.0) || !(Math.Abs(num11) < 1000000000000000.0) || !(Math.Abs(num12) < 1000000000000000.0))
		{
			throw new TerraException(Messages.E110("a re-gridded raster whose extent is not finite or not measurable in steps of this size"));
		}
		if (num10 - num9 + 1.0 < 2.0 || num12 - num11 + 1.0 < 2.0)
		{
			throw new TerraException(Messages.E130("the re-gridded raster holds fewer than 2 x 2 nodes"));
		}
		if ((num10 - num9 + 1.0) * (num12 - num11 + 1.0) > 400000000.0 || num10 - num9 + 1.0 > 2147483647.0 || num12 - num11 + 1.0 > 2147483647.0)
		{
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"a re-gridded raster of {(num10 - num9 + 1.0) * (num12 - num11 + 1.0):N0} nodes")));
		}
		long num13 = (long)num9;
		long num14 = (long)num10;
		long num15 = (long)num11;
		long num16 = (long)num12;
		long num17 = num14 - num13 + 1;
		long num18 = num16 - num15 + 1;
		_x0 = (double)num13 * _step;
		_y0 = (double)num16 * _step;
		Info = new GridInfo(_x0, _y0, _step, -_step, (int)num17, (int)num18, raw.Info.NoData, crs, vertical);
		Description = $"grid rotated by {RotationDegrees.ToString("0.###", CultureInfo.InvariantCulture)} degrees re-gridded north-up to {Info.Cols} x {Info.Rows} nodes of {_step.ToString("G6", CultureInfo.InvariantCulture)} m (bilinear; error at most M x step^2 / 4 for a surface with second derivatives up to M, zero for a plane)";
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
			for (int j = 0; j < gridWindow.Cols; j++)
			{
				double num6 = Info.X(gridWindow.Col0 + j);
				double num7 = Info.Y(gridWindow.Row0 + i);
				double num8 = num6 - _c;
				double num9 = num7 - _f;
				double num10 = (_e * num8 - _b * num9) / _det - _off;
				double num11 = ((-_d) * num8 + _a * num9) / _det - _off;
				int num12 = i * gridWindow.Cols + j;
				if (Math.Abs(num10 - Math.Round(num10)) < 1E-07)
				{
					num10 = Math.Round(num10);
				}
				if (Math.Abs(num11 - Math.Round(num11)) < 1E-07)
				{
					num11 = Math.Round(num11);
				}
				if (!(num10 >= 0.0) || !(num11 >= 0.0) || !(num10 <= (double)(info.Cols - 1)) || !(num11 <= (double)(info.Rows - 1)))
				{
					array[num12] = double.NaN;
					continue;
				}
				array[num12] = num10;
				array2[num12] = num11;
				int num13 = (int)Math.Floor(num10);
				int num14 = (int)Math.Floor(num11);
				num2 = Math.Min(num2, num13);
				num3 = Math.Min(num3, num14);
				num4 = Math.Max(num4, Math.Min(num13 + 1, info.Cols - 1));
				num5 = Math.Max(num5, Math.Min(num14 + 1, info.Rows - 1));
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
				int num15 = k * gridWindow.Cols + l;
				double num16 = array[num15];
				double num17 = array2[num15];
				if (!double.IsNaN(num16))
				{
					int num18 = (int)Math.Floor(num16);
					int num19 = (int)Math.Floor(num17);
					double num20 = num16 - (double)num18;
					double num21 = num17 - (double)num19;
					int num22 = Math.Min(num18 + 1, info.Cols - 1);
					int num23 = Math.Min(num19 + 1, info.Rows - 1);
					float num24 = array3[(num19 - num3) * window.Cols + num18 - num2];
					float num25 = array3[(num19 - num3) * window.Cols + num22 - num2];
					float num26 = array3[(num23 - num3) * window.Cols + num18 - num2];
					float num27 = array3[(num23 - num3) * window.Cols + num22 - num2];
					bool flag = num24 == noData || float.IsNaN(num24);
					if (num20 > 0.0)
					{
						flag |= num25 == noData || float.IsNaN(num25);
					}
					if (num21 > 0.0)
					{
						flag |= num26 == noData || float.IsNaN(num26);
					}
					if (num20 > 0.0 && num21 > 0.0)
					{
						flag |= num27 == noData || float.IsNaN(num27);
					}
					if (!flag)
					{
						double num28 = ((num20 == 0.0 && num21 == 0.0) ? ((double)num24) : ((1.0 - num20) * (1.0 - num21) * (double)num24 + ((num20 > 0.0) ? (num20 * (1.0 - num21) * (double)num25) : 0.0) + ((num21 > 0.0) ? ((1.0 - num20) * num21 * (double)num26) : 0.0) + ((num20 > 0.0 && num21 > 0.0) ? (num20 * num21 * (double)num27) : 0.0)));
						dest[(gridWindow.Row0 - w.Row0 + k) * w.Cols + (gridWindow.Col0 - w.Col0 + l)] = (float)num28;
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
