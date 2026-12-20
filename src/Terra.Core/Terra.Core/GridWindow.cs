using System;

namespace Terra.Core;

public readonly record struct GridWindow(int Col0, int Row0, int Cols, int Rows)
{
	public long Count => (long)Cols * (long)Rows;

	public int Col1 => Col0 + Cols;

	public int Row1 => Row0 + Rows;

	public bool IsEmpty
	{
		get
		{
			if (Cols > 0)
			{
				return Rows <= 0;
			}
			return true;
		}
	}

	public GridWindow Intersect(GridWindow o)
	{
		int num = Math.Max(Col0, o.Col0);
		int num2 = Math.Max(Row0, o.Row0);
		int num3 = Math.Min(Col1, o.Col1);
		int num4 = Math.Min(Row1, o.Row1);
		if (num3 > num && num4 > num2)
		{
			return new GridWindow(num, num2, num3 - num, num4 - num2);
		}
		return new GridWindow(num, num2, 0, 0);
	}
}
