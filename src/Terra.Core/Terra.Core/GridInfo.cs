using System;

namespace Terra.Core;

public readonly record struct GridInfo(double X0, double Y0, double Dx, double Dy, int Cols, int Rows, float NoData, string Horizontal, string Vertical)
{
	public double Step => Math.Abs(Dx);

	public long NodeCount => (long)Cols * (long)Rows;

	public GridWindow Full => new GridWindow(0, 0, Cols, Rows);

	public double X(int col)
	{
		return X0 + (double)col * Dx;
	}

	public double Y(int row)
	{
		return Y0 + (double)row * Dy;
	}
}
