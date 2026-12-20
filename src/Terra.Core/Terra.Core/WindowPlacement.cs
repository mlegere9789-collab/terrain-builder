using System;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class WindowPlacement
{
	public readonly record struct Rect(int X, int Y, int Width, int Height, int MinWidth, int MinHeight);

	public const double MaxFraction = 0.9;

	public const int DefaultWidth = 1100;

	public const int DefaultHeight = 780;

	public const int MinWidth = 760;

	public const int MinHeight = 520;

	public const int FitMargin = 24;

	public const int FitHeightSlack = 80;

	public static Rect Compute(string? saved, double sx, double sy, double sw, double sh, int minW = 760, int minH = 520, int defaultW = 1100, int defaultH = 780)
	{
		int num = Math.Max(200, (int)Math.Floor(sw * 0.9));
		int num2 = Math.Max(150, (int)Math.Floor(sh * 0.9));
		int num3 = Math.Min(minW, num);
		int num4 = Math.Min(minH, num2);
		int val = defaultW;
		int val2 = defaultH;
		int? num5 = null;
		int? num6 = null;
		if (TryParse(saved, out var x, out var y, out var w, out var h))
		{
			val = w;
			val2 = h;
			num5 = x;
			num6 = y;
		}
		val = Math.Max(num3, Math.Min(num, val));
		val2 = Math.Max(num4, Math.Min(num2, val2));
		int num7 = (int)Math.Round(sx);
		int num8 = (int)Math.Round(sy);
		int num9 = (int)Math.Floor(sw);
		int num10 = (int)Math.Floor(sh);
		int val3 = num5 ?? (num7 + (num9 - val) / 2);
		int val4 = num6 ?? (num8 + (num10 - val2) / 2);
		val3 = Math.Max(num7, Math.Min(num7 + num9 - val, val3));
		val4 = Math.Max(num8, Math.Min(num8 + num10 - val2, val4));
		return new Rect(val3, val4, val, val2, num3, num4);
	}

	public static Rect Fit(int x, int y, int w, int h, double sx, double sy, double sw, double sh, int margin = 24, int minW = 760, int minH = 520)
	{
		int num = (int)Math.Round(sx);
		int num2 = (int)Math.Round(sy);
		int num3 = (int)Math.Floor(sw);
		int num4 = (int)Math.Floor(sh);
		int val = Math.Max(200, num3 - 2 * margin);
		int val2 = Math.Max(150, num4 - Math.Max(2 * margin, 80));
		int num5 = Math.Max(1, Math.Min(w, val));
		int num6 = Math.Max(1, Math.Min(h, val2));
		int num7 = Math.Max(num + margin, Math.Min(num + num3 - margin - num5, x));
		int num8 = Math.Max(num2 + margin, Math.Min(num2 + num4 - margin - num6, y));
		if (num7 + num5 > num + num3)
		{
			num7 = Math.Max(num, num + num3 - num5);
		}
		if (num8 + num6 > num2 + num4)
		{
			num8 = Math.Max(num2, num2 + num4 - num6);
		}
		return new Rect(num7, num8, num5, num6, Math.Min(minW, num5), Math.Min(minH, num6));
	}

	public static string Format(int x, int y, int w, int h)
	{
		return string.Join(",", new int[4] { x, y, w, h }.Select((int v) => v.ToString(CultureInfo.InvariantCulture)));
	}

	public static bool TryParse(string? text, out int x, out int y, out int w, out int h)
	{
		x = (y = (w = (h = 0)));
		string[] array = (text ?? "").Split(',');
		if (array.Length != 4)
		{
			return false;
		}
		int[] array2 = new int[4];
		for (int i = 0; i < 4; i++)
		{
			if (!int.TryParse(array[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out array2[i]))
			{
				return false;
			}
		}
		if (array2[2] < 100 || array2[3] < 100 || array2[2] > 20000 || array2[3] > 20000)
		{
			return false;
		}
		x = array2[0];
		y = array2[1];
		w = array2[2];
		h = array2[3];
		return true;
	}
}
