using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public static class SensitivityMath
{
	private delegate IEnumerable<(double[] s, int n)> Bands();

	private const int FineBins = 100000;

	private const double FineW = 0.001;

	public static SensitivityReport Compute(IElevationSource src, Aoi aoi, int bandRows = 256)
	{
		if (aoi == null)
		{
			throw new TerraException(Messages.E130(Messages.NoAreaEvidence));
		}
		if (src == null)
		{
			throw new TerraException(Messages.E101(Messages.NoGridEvidence));
		}
		IElevationSource src2 = src;
		GridInfo info = src2.Info;
		GridWindow win = aoi.NodeWindow(info).Intersect(info.Full);
		if (win.IsEmpty)
		{
			return new SensitivityReport(0L, 0.0, 0.0, 0.0, 0.0, 0.0);
		}
		bool[] mask = ((aoi.Shape == AoiShape.Rectangle) ? null : aoi.NodeMask(info, win));
		float nd = info.NoData;
		return Run(() => Gen());
		IEnumerable<(double[], int)> Gen()
		{
			for (int r0 = 0; r0 < win.Rows - 1; r0 += bandRows)
			{
				Cancel.Poll();
				int rows = Math.Min(bandRows + 1, win.Rows - r0);
				GridWindow window = new GridWindow(win.Col0, win.Row0 + r0, win.Cols, rows);
				float[] array = new float[window.Count];
				src2.Read(window, array);
				yield return Band(array, win.Cols, rows, nd, mask, r0);
			}
		}
	}

	public static SensitivityReport FromGrid(float[] z, int W, int H, float nd, Func<int, int, bool>? valid = null)
	{
		float[] z2 = z;
		Func<int, int, bool> valid2 = valid;
		return Run(() => Gen());
		IEnumerable<(double[], int)> Gen()
		{
			for (int r0 = 0; r0 < H - 1; r0 += 256)
			{
				Cancel.Poll();
				int num = Math.Min(257, H - r0);
				float[] array = new float[(long)num * (long)W];
				Array.Copy(z2, (long)r0 * (long)W, array, 0L, array.LongLength);
				yield return Band(array, W, num, nd, null, r0, valid2);
			}
		}
	}

	private static (double[], int) Band(float[] z, int W, int rows, float nd, bool[]? mask, int rowOffset, Func<int, int, bool>? extraValid = null)
	{
		bool[] mask2 = mask;
		float[] z2 = z;
		Func<int, int, bool> extraValid2 = extraValid;
		double[] array = new double[(long)(rows - 1) * (long)(W - 1)];
		int item = 0;
		for (int i = 0; i < rows - 1; i++)
		{
			for (int j = 0; j < W - 1; j++)
			{
				if (Ok(j, i) && Ok(j + 1, i) && Ok(j, i + 1) && Ok(j + 1, i + 1))
				{
					array[item++] = Math.Abs((double)z2[i * W + j] + (double)z2[(i + 1) * W + j + 1] - (double)z2[i * W + j + 1] - (double)z2[(i + 1) * W + j]) / 2.0;
				}
			}
		}
		return (array, item);
		bool Ok(int c, int r)
		{
			int num = r * W + c;
			if (mask2 != null && !mask2[(long)(rowOffset + r) * (long)W + c])
			{
				return false;
			}
			if (z2[num] == nd || float.IsNaN(z2[num]) || float.IsInfinity(z2[num]))
			{
				return false;
			}
			if (extraValid2 != null)
			{
				return extraValid2(c, rowOffset + r);
			}
			return true;
		}
	}

	private static SensitivityReport Run(Func<IEnumerable<(double[] s, int n)>> bands)
	{
		Func<IEnumerable<(double[] s, int n)>> bands2 = bands;
		long num = 0L;
		double max = 0.0;
		long num2 = 0L;
		long num3 = 0L;
		long[] hist = new long[100001];
		foreach (var item9 in bands2())
		{
			double[] item = item9.Item1;
			int item2 = item9.Item2;
			num += item2;
			for (int i = 0; i < item2; i++)
			{
				double num4 = item[i];
				if (num4 > max)
				{
					max = num4;
				}
				if (num4 > 0.01)
				{
					num2++;
				}
				if (num4 > 0.1)
				{
					num3++;
				}
				// a difference above 100 m (or one that is not a number) goes in the last bin: the cast of a huge double to int is undefined and gave a negative index
				double scaled = num4 / 0.001;
				int num5 = (double.IsNaN(scaled) || scaled < 0.0) ? 0 : ((scaled >= 100000.0) ? 100000 : (int)scaled);
				hist[num5]++;
			}
		}
		if (num == 0L)
		{
			return new SensitivityReport(0L, 0.0, 0.0, 0.0, 0.0, 0.0);
		}
		long k2 = Math.Max(1L, (long)Math.Ceiling(0.5 * (double)num));
		long k3 = Math.Max(1L, (long)Math.Ceiling(0.99 * (double)num));
		(int bin, long before) tuple = Find(k2);
		int item3 = tuple.bin;
		long item4 = tuple.before;
		(int bin, long before) tuple2 = Find(k3);
		int item5 = tuple2.bin;
		long item6 = tuple2.before;
		double median = Resolve(item3, item4, k2);
		double p = Resolve(item5, item6, k3);
		return new SensitivityReport(num, median, p, max, (double)num2 / (double)num, (double)num3 / (double)num);
		(int bin, long before) Find(long k)
		{
			long num9 = 0L;
			for (int l = 0; l <= 100000; l++)
			{
				if (num9 + hist[l] >= k)
				{
					return (bin: l, before: num9);
				}
				num9 += hist[l];
			}
			return (bin: 100000, before: num9);
		}
		double Resolve(int bin, long before, long k)
		{
			if (bin >= 100000)
			{
				return Refine(bands2, 100.0, max * 1.000000000001 + 1E-300, before, k, max);
			}
			double num6 = (double)bin * 0.001;
			double num7 = num6 + 0.001;
			if (hist[bin] > 6000000)
			{
				return Refine(bands2, num6, num7, before, k, max);
			}
			List<double> list = new List<double>((int)hist[bin]);
			foreach (var item10 in bands2())
			{
				double[] item7 = item10.Item1;
				int item8 = item10.Item2;
				for (int j = 0; j < item8; j++)
				{
					double num8 = item7[j];
					if (num8 >= num6 && num8 < num7)
					{
						list.Add(num8);
					}
				}
			}
			list.Sort();
			return list[(int)Compat.Clamp(k - before - 1, 0L, list.Count - 1)];
		}
	}

	private static double Refine(Func<IEnumerable<(double[] s, int n)>> bands, double lo, double hi, long below, long k, double max)
	{
		for (int i = 0; i < 40; i++)
		{
			long[] array = new long[1024];
			double num = (hi - lo) / 1024.0;
			foreach (var item5 in bands())
			{
				double[] item = item5.Item1;
				int item2 = item5.Item2;
				for (int j = 0; j < item2; j++)
				{
					double num2 = item[j];
					if (!(num2 < lo) && !(num2 >= hi))
					{
						int num3 = (int)((num2 - lo) / num);
						if (num3 >= 1024)
						{
							num3 = 1023;
						}
						array[num3]++;
					}
				}
			}
			long num4 = below;
			int l;
			for (l = 0; l < 1024 && num4 + array[l] < k; l++)
			{
				num4 += array[l];
			}
			if (l >= 1024)
			{
				return max;
			}
			double num5 = lo + (double)l * num;
			double num6 = lo + (double)(l + 1) * num;
			if (array[l] <= 400000 || num < 1E-15 * Math.Max(1.0, max))
			{
				List<double> list = new List<double>((int)array[l]);
				foreach (var item6 in bands())
				{
					double[] item3 = item6.Item1;
					int item4 = item6.Item2;
					for (int m = 0; m < item4; m++)
					{
						double num7 = item3[m];
						if (num7 >= num5 && num7 < num6)
						{
							list.Add(num7);
						}
					}
				}
				list.Sort();
				if (list.Count != 0)
				{
					return list[(int)Compat.Clamp(k - num4 - 1, 0L, list.Count - 1)];
				}
				return num5;
			}
			lo = num5;
			hi = num6;
			below = num4;
		}
		return lo;
	}
}
