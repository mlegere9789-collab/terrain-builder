using System;

namespace Terra.Pipeline;

public sealed class FullRectFinder
{
	private readonly int[] _h;

	private readonly int[] _stackC;

	private readonly int[] _stackH;

	private int _row;

	private long _bestArea;

	public int Width { get; }

	public (int Col0, int Row0, int Cols, int Rows)? Best { get; private set; }

	public FullRectFinder(int width)
	{
		Width = width;
		_h = new int[width];
		_stackC = new int[width + 1];
		_stackH = new int[width + 1];
	}

	public void AddRow(ReadOnlySpan<bool> valid)
	{
		if (valid.Length != Width)
		{
			throw new ArgumentException("row width");
		}
		for (int i = 0; i < Width; i++)
		{
			_h[i] = (valid[i] ? (_h[i] + 1) : 0);
		}
		int num = 0;
		for (int j = 0; j <= Width; j++)
		{
			int num2 = ((j != Width) ? _h[j] : 0);
			int num3 = j;
			while (num > 0 && _stackH[num - 1] >= num2)
			{
				num--;
				int num4 = _stackH[num];
				int num5 = _stackC[num];
				long num6 = (long)num4 * (long)(j - num5);
				if (num4 > 0 && num6 > _bestArea)
				{
					_bestArea = num6;
					Best = (num5, _row - num4 + 1, j - num5, num4);
				}
				num3 = num5;
			}
			if (num2 > 0 && (num == 0 || _stackH[num - 1] < num2))
			{
				_stackC[num] = num3;
				_stackH[num] = num2;
				num++;
			}
		}
		_row++;
	}

	public static (int Col0, int Row0, int Cols, int Rows)? Find(bool[] valid, int width, int height)
	{
		FullRectFinder fullRectFinder = new FullRectFinder(width);
		for (int i = 0; i < height; i++)
		{
			fullRectFinder.AddRow(new ReadOnlySpan<bool>(valid, i * width, width));
		}
		return fullRectFinder.Best;
	}
}
