using Terra.Core;

namespace Terra.Surface;

public sealed class NodeMap
{
	public GridWindow Window { get; }

	public int[] Index { get; }

	public NodeMap(GridWindow w, int[] index)
	{
		Window = w;
		Index = index;
	}

	public int Get(int col, int row)
	{
		int num = col - Window.Col0;
		int num2 = row - Window.Row0;
		if (num >= 0 && num2 >= 0 && num < Window.Cols && num2 < Window.Rows)
		{
			return Index[num2 * Window.Cols + num];
		}
		return -1;
	}
}
