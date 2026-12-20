using System;

namespace Terra.Core;

public sealed class GridWaterMask : IWaterMask
{
	public GridWindow Window { get; }

	public bool[] Mask { get; }

	public GridWaterMask(GridWindow window, bool[] mask)
	{
		if (mask.LongLength != window.Count)
		{
			throw new ArgumentException("mask size does not match the window");
		}
		Window = window;
		Mask = mask;
	}

	public bool IsWater(int col, int row)
	{
		int num = col - Window.Col0;
		int num2 = row - Window.Row0;
		if (num >= 0 && num2 >= 0 && num < Window.Cols && num2 < Window.Rows)
		{
			return Mask[num2 * Window.Cols + num];
		}
		return false;
	}
}
