namespace Terra.Style;

public sealed record GroundPlane(double Cx, double Cy, double Z0, double Gx, double Gy, double SlopeDeg, double AspectDeg, double RmsResidual, int Points)
{
	public double ZAt(double x, double y)
	{
		return Z0 + Gx * (x - Cx) + Gy * (y - Cy);
	}
}
