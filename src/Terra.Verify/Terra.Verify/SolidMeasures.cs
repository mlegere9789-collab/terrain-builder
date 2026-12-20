using System;

namespace Terra.Verify;

public sealed record SolidMeasures(double Volume, double Area, double Cx, double Cy, double Cz, string Method, bool RulesOk = true, string Rules = "")
{
	public double MaxCentroidDifference(SolidMeasures o)
	{
		return Math.Max(Math.Abs(Cx - o.Cx), Math.Max(Math.Abs(Cy - o.Cy), Math.Abs(Cz - o.Cz)));
	}
}
