using System;
using Terra.Core;

namespace Terra.Surface;

public sealed record CoverageGrid(double X0, double Y1, double Cell, int Cols, int Rows)
{
	public long Count => (long)Cols * (long)Rows;

	public double CenterX(int col)
	{
		return X0 + ((double)col + 0.5) * Cell;
	}

	public double CenterY(int row)
	{
		return Y1 - ((double)row + 0.5) * Cell;
	}

	public static CoverageGrid ForNodes(GridInfo g, GridWindow w, double cell = 0.0)
	{
		double step = g.Step;
		double num = ((cell > 0.0) ? cell : step);
		double x = g.X(w.Col0) - step / 2.0;
		double y = g.Y(w.Row0) + step / 2.0;
		double num2 = (double)w.Cols * step;
		return new CoverageGrid(Rows: Math.Max(1, (int)Math.Ceiling((double)w.Rows * step / num - 1E-09)), X0: x, Y1: y, Cell: num, Cols: Math.Max(1, (int)Math.Ceiling(num2 / num - 1E-09)));
	}
}
