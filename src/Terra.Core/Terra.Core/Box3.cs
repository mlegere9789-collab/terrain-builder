using System;

namespace Terra.Core;

public readonly record struct Box3(double X0, double Y0, double Z0, double X1, double Y1, double Z1)
{
	public bool IsFinite
	{
		get
		{
			if (Compat.IsFinite(X0) && Compat.IsFinite(Y0) && Compat.IsFinite(Z0) && Compat.IsFinite(X1) && Compat.IsFinite(Y1) && Compat.IsFinite(Z1) && X1 >= X0 && Y1 >= Y0)
			{
				return Z1 >= Z0;
			}
			return false;
		}
	}

	public Box3 Union(Box3 o)
	{
		return new Box3(Math.Min(X0, o.X0), Math.Min(Y0, o.Y0), Math.Min(Z0, o.Z0), Math.Max(X1, o.X1), Math.Max(Y1, o.Y1), Math.Max(Z1, o.Z1));
	}
}
