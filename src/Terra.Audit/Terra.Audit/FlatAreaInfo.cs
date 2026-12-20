namespace Terra.Audit;

public sealed record FlatAreaInfo(int[] Cells, (int c0, int r0, int c1, int r1)[] Box, int[] Left, int[] Right, int[] Top, int[] Bottom)
{
	public int Count => Cells.Length;
}
