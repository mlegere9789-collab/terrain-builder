using System;

namespace Terra.IO;

public readonly record struct PointBounds(double MinX, double MaxX, double MinY, double MaxY, double MinZ, double MaxZ)
{
	public double Area => Math.Max(0.0, MaxX - MinX) * Math.Max(0.0, MaxY - MinY);

	public bool Meets(PointQuery q)
	{
		if (!(MaxX < q.XMin) && !(MinX > q.XMax) && !(MaxY < q.YMin))
		{
			return !(MinY > q.YMax);
		}
		return false;
	}
}
