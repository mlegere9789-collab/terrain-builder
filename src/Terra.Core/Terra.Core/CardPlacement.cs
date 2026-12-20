using System;

namespace Terra.Core;

public static class CardPlacement
{
	public const int Margin = 24;

	public static WindowPlacement.Rect Position(string? wizardPlacement, int cardW, int cardH, (int X, int Y, int W, int H)? main, double sx, double sy, double sw, double sh)
	{
		int x;
		int y;
		int w;
		int h;
		bool flag = WindowPlacement.TryParse(wizardPlacement, out x, out y, out w, out h);
		(int, int)? obj;
		if (main.HasValue)
		{
			(int, int, int, int) valueOrDefault = main.GetValueOrDefault();
			obj = (valueOrDefault.Item1 + valueOrDefault.Item3 / 2, valueOrDefault.Item2 + valueOrDefault.Item4 / 2);
		}
		else
		{
			obj = null;
		}
		(int, int)? tuple = obj;
		int num;
		int num2;
		if (flag)
		{
			num = x;
			num2 = y;
		}
		else if (main.HasValue)
		{
			(int, int, int, int) valueOrDefault2 = main.GetValueOrDefault();
			num = valueOrDefault2.Item1 + 24;
			num2 = valueOrDefault2.Item2 + 24;
		}
		else
		{
			num = (int)Math.Round(sx) + 24;
			num2 = (int)Math.Round(sy) + 24;
		}
		(int, int) valueOrDefault3 = default((int, int));
		int num3;
		if (tuple.HasValue)
		{
			valueOrDefault3 = tuple.GetValueOrDefault();
			num3 = 1;
		}
		else
		{
			num3 = 0;
		}
		if (((uint)num3 & (flag ? 1u : 0u)) != 0 && num <= valueOrDefault3.Item1 && num + cardW >= valueOrDefault3.Item1 && num2 <= valueOrDefault3.Item2 && num2 + cardH >= valueOrDefault3.Item2)
		{
			num = main.Value.X + 24;
			num2 = main.Value.Y + 24;
		}
		return WindowPlacement.Fit(num, num2, cardW, cardH, sx, sy, sw, sh);
	}

	public static bool Covers(WindowPlacement.Rect r, int px, int py)
	{
		if (px >= r.X && px <= r.X + r.Width && py >= r.Y)
		{
			return py <= r.Y + r.Height;
		}
		return false;
	}
}
