using System;
using System.Runtime.CompilerServices;
using Terra.IO;

namespace Terra.Style;

public static class FeatherMap
{
	private static readonly ConditionalWeakTable<GeoImage, float[]> Cache = new ConditionalWeakTable<GeoImage, float[]>();

	public static float[] Of(GeoImage im)
	{
		lock (Cache)
		{
			if (Cache.TryGetValue(im, out float[] value))
			{
				return value;
			}
			value = Compute(im);
			Cache.Add(im, value);
			return value;
		}
	}

	private static float[] Compute(GeoImage im)
	{
		int w = im.WW;
		int h = im.WH;
		float[] array = new float[(long)w * (long)h];
		if (array.Length == 0)
		{
			return array;
		}
		bool left = im.WinCol0 == 0;
		bool top = im.WinRow0 == 0;
		bool right = im.WinCol0 + w >= im.Width;
		bool bottom = im.WinRow0 + h >= im.Height;
		for (int i = 0; i < h; i++)
		{
			for (int j = 0; j < w; j++)
			{
				array[(long)i * (long)w + j] = ((im.Rgba[((long)i * (long)w + j) * 4 + 3] < im.AlphaThreshold) ? 0f : 1E+09f);
			}
		}
		for (int k = 0; k < h; k++)
		{
			for (int l = 0; l < w; l++)
			{
				int num = k * w + l;
				if (array[num] > 0f)
				{
					array[num] = Math.Min(array[num], Edge(l, k));
				}
			}
		}
		for (int m = 0; m < h; m++)
		{
			for (int n = 0; n < w; n++)
			{
				int num2 = m * w + n;
				float num3 = array[num2];
				if (num3 == 0f)
				{
					continue;
				}
				if (n > 0)
				{
					num3 = Math.Min(num3, array[num2 - 1] + 1f);
				}
				if (m > 0)
				{
					num3 = Math.Min(num3, array[num2 - w] + 1f);
					if (n > 0)
					{
						num3 = Math.Min(num3, array[num2 - w - 1] + 1.3333334f);
					}
					if (n < w - 1)
					{
						num3 = Math.Min(num3, array[num2 - w + 1] + 1.3333334f);
					}
				}
				array[num2] = num3;
			}
		}
		for (int num4 = h - 1; num4 >= 0; num4--)
		{
			for (int num5 = w - 1; num5 >= 0; num5--)
			{
				int num6 = num4 * w + num5;
				float num7 = array[num6];
				if (num7 != 0f)
				{
					if (num5 < w - 1)
					{
						num7 = Math.Min(num7, array[num6 + 1] + 1f);
					}
					if (num4 < h - 1)
					{
						num7 = Math.Min(num7, array[num6 + w] + 1f);
						if (num5 < w - 1)
						{
							num7 = Math.Min(num7, array[num6 + w + 1] + 1.3333334f);
						}
						if (num5 > 0)
						{
							num7 = Math.Min(num7, array[num6 + w - 1] + 1.3333334f);
						}
					}
					array[num6] = num7;
				}
			}
		}
		return array;
		float Edge(int x, int y)
		{
			if (!(x == 0 && left) && !(y == 0 && top) && !(x == w - 1 && right) && !(y == h - 1 && bottom))
			{
				return 1E+09f;
			}
			return 1f;
		}
	}
}
