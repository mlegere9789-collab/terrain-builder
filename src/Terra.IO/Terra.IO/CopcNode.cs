namespace Terra.IO;

public sealed record CopcNode(int Level, int X, int Y, int Z, long Offset, int ByteSize, int PointCount)
{
	public (double x0, double y0, double x1, double y1) Box(CopcInfo c)
	{
		double num = 2.0 * c.HalfSize / (double)(1L << Level);
		double num2 = c.CenterX - c.HalfSize + (double)X * num;
		double num3 = c.CenterY - c.HalfSize + (double)Y * num;
		return (x0: num2, y0: num3, x1: num2 + num, y1: num3 + num);
	}
}
