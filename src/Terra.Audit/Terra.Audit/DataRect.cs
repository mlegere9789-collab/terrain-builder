using System;

namespace Terra.Audit;

public readonly record struct DataRect(double X0, double Y0, double X1, double Y1)
{
	public double Width => X1 - X0;

	public double Height => Y1 - Y0;

	public bool Intersects(DataRect o)
	{
		if (X0 <= o.X1 && X1 >= o.X0 && Y0 <= o.Y1)
		{
			return Y1 >= o.Y0;
		}
		return false;
	}

	public DataRect Union(DataRect o)
	{
		return new DataRect(Math.Min(X0, o.X0), Math.Min(Y0, o.Y0), Math.Max(X1, o.X1), Math.Max(Y1, o.Y1));
	}

	public DataRect Grow(double fraction, double minimum)
	{
		double num = Math.Max(minimum, Width * fraction);
		double num2 = Math.Max(minimum, Height * fraction);
		return new DataRect(X0 - num, Y0 - num2, X1 + num, Y1 + num2);
	}
}
