using System;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Surface;

public static class Smoothing
{
	public static int Margin(SmoothingOptions o)
	{
		return o.Method switch
		{
			SmoothingMethod.Gaussian => GaussianRadius(o.Strength), 
			SmoothingMethod.Median => MedianRadius(o.Strength), 
			SmoothingMethod.Laplacian => Math.Max(1, o.Iterations), 
			_ => 0, 
		};
	}

	public static int GaussianRadius(double sigma)
	{
		return Math.Max(1, (int)Math.Ceiling(3.0 * sigma));
	}

	public static int MedianRadius(double strength)
	{
		return Math.Max(1, (int)Math.Round(strength, MidpointRounding.AwayFromZero));
	}

	public static float[] Apply(float[] z, int W, int H, float nd, SmoothingOptions o)
	{
		if (z.LongLength != (long)W * (long)H)
		{
			throw new ArgumentException("size mismatch");
		}
		if (!o.Enabled)
		{
			return (float[])z.Clone();
		}
		if (o.Strength < 0.0 || double.IsNaN(o.Strength))
		{
			throw new ArgumentOutOfRangeException("o", "smoothing strength must be positive");
		}
		return o.Method switch
		{
			SmoothingMethod.Gaussian => Gaussian(z, W, H, nd, o.Strength), 
			SmoothingMethod.Median => Median(z, W, H, nd, MedianRadius(o.Strength)), 
			SmoothingMethod.Laplacian => Laplacian(z, W, H, nd, Math.Min(1.0, o.Strength), Math.Max(1, o.Iterations)), 
			_ => (float[])z.Clone(), 
		};
	}

	private static bool Bad(float v, float nd)
	{
		if (v != nd && !float.IsNaN(v))
		{
			return float.IsInfinity(v);
		}
		return true;
	}

	private static float[] Gaussian(float[] z, int W, int H, float nd, double sigma)
	{
		float[] z2 = z;
		int R = GaussianRadius(sigma);
		double[] i = new double[R + 1];
		for (int j = 0; j <= R; j++)
		{
			i[j] = Math.Exp(-0.5 * (double)j * (double)j / (sigma * sigma));
		}
		float[] res = new float[z2.Length];
		Parallel.For(0, H, delegate(int r)
		{
			for (int k = 0; k < W; k++)
			{
				float num = z2[r * W + k];
				if (Bad(num, nd))
				{
					res[r * W + k] = num;
				}
				else
				{
					double num2 = 0.0;
					double num3 = 0.0;
					int num4 = Math.Max(0, r - R);
					int num5 = Math.Min(H - 1, r + R);
					int num6 = Math.Max(0, k - R);
					int num7 = Math.Min(W - 1, k + R);
					for (int l = num4; l <= num5; l++)
					{
						double num8 = i[Math.Abs(l - r)];
						for (int m = num6; m <= num7; m++)
						{
							float num9 = z2[l * W + m];
							if (!Bad(num9, nd))
							{
								double num10 = num8 * i[Math.Abs(m - k)];
								num2 += num10;
								num3 += num10 * (double)num9;
							}
						}
					}
					res[r * W + k] = (float)(num3 / num2);
				}
			}
		});
		return res;
	}

	private static float[] Median(float[] z, int W, int H, float nd, int R)
	{
		float[] z2 = z;
		float[] res = new float[z2.Length];
		Parallel.For(0, H, () => new float[(2 * R + 1) * (2 * R + 1)], delegate(int r, ParallelLoopState _, float[] buf)
		{
			for (int i = 0; i < W; i++)
			{
				float num = z2[r * W + i];
				if (Bad(num, nd))
				{
					res[r * W + i] = num;
				}
				else
				{
					int num2 = 0;
					for (int j = Math.Max(0, r - R); j <= Math.Min(H - 1, r + R); j++)
					{
						for (int k = Math.Max(0, i - R); k <= Math.Min(W - 1, i + R); k++)
						{
							float num3 = z2[j * W + k];
							if (!Bad(num3, nd))
							{
								buf[num2++] = num3;
							}
						}
					}
					Span<float> span = buf.AsSpan(0, num2);
					span.Sort();
					res[r * W + i] = (((num2 & 1) == 1) ? span[num2 / 2] : ((float)(((double)span[num2 / 2 - 1] + (double)span[num2 / 2]) / 2.0)));
				}
			}
			return buf;
		}, delegate
		{
		});
		return res;
	}

	private static float[] Laplacian(float[] z, int W, int H, float nd, double lambda, int iterations)
	{
		float[] array = (float[])z.Clone();
		float[] next = new float[z.Length];
		for (int i = 0; i < iterations; i++)
		{
			float[] src = array;
			Parallel.For(0, H, delegate(int r)
			{
				for (int j = 0; j < W; j++)
				{
					float num = src[r * W + j];
					if (Bad(num, nd))
					{
						next[r * W + j] = num;
					}
					else
					{
						double num2 = 0.0;
						int num3 = 0;
						for (int k = -1; k <= 1; k++)
						{
							for (int l = -1; l <= 1; l++)
							{
								if (k != 0 || l != 0)
								{
									int num4 = r + k;
									int num5 = j + l;
									if (num4 >= 0 && num5 >= 0 && num4 < H && num5 < W)
									{
										float num6 = src[num4 * W + num5];
										if (!Bad(num6, nd))
										{
											num2 += (double)num6;
											num3++;
										}
									}
								}
							}
						}
						next[r * W + j] = ((num3 == 0) ? num : ((float)((double)num + lambda * (num2 / (double)num3 - (double)num))));
					}
				}
			});
			float[] array2 = next;
			float[] array3 = array;
			next = array3;
			array = array2;
		}
		return array;
	}

	public static SmoothingReport Compare(float[] before, float[] after, int W, int H, float nd, SmoothingOptions o, GridWindow? region = null, bool[]? mask = null, int originCol = 0, int originRow = 0)
	{
		GridWindow gridWindow = region ?? new GridWindow(0, 0, W, H);
		long num = 0L;
		long num2 = 0L;
		double num3 = 0.0;
		double num4 = 0.0;
		double num5 = 0.0;
		int maxCol = -1;
		int maxRow = -1;
		for (int i = gridWindow.Row0; i < gridWindow.Row1; i++)
		{
			for (int j = gridWindow.Col0; j < gridWindow.Col1; j++)
			{
				int num6 = i * W + j;
				if (!Bad(before[num6], nd) && (mask == null || mask[num6]))
				{
					num++;
					double num7 = Math.Abs((double)after[num6] - (double)before[num6]);
					if (num7 > 0.0)
					{
						num2++;
					}
					num4 += num7;
					num5 += num7 * num7;
					if (num7 > num3)
					{
						num3 = num7;
						maxCol = originCol + j;
						maxRow = originRow + i;
					}
				}
			}
		}
		return new SmoothingReport(o.Method, o.Strength, (o.Method != SmoothingMethod.Laplacian) ? 1 : Math.Max(1, o.Iterations), num, num2, num3, (num > 0) ? (num4 / (double)num) : 0.0, (num > 0) ? Math.Sqrt(num5 / (double)num) : 0.0, maxCol, maxRow);
	}
}
