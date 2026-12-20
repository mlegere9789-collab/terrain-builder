using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Surface;

public sealed record UnderBuildingRegion(int Id, string Kind, string Origin, int Cells, double Area, double Perimeter, double XMin, double YMin, double XMax, double YMax, double CentroidX, double CentroidY, double BuildingFraction, double ZMin, double ZMax, double ZMean, IReadOnlyList<double[]> Rings)
{
	public bool HasElevation => Compat.IsFinite(ZMean);

	public static double SignedArea(double[] ring)
	{
		double num = 0.0;
		int num2 = ring.Length / 2;
		int num3 = 0;
		int num4 = num2 - 1;
		while (num3 < num2)
		{
			num += ring[2 * num4] * ring[2 * num3 + 1] - ring[2 * num3] * ring[2 * num4 + 1];
			num4 = num3++;
		}
		return num / 2.0;
	}

	public static bool IsHole(double[] ring)
	{
		return SignedArea(ring) < 0.0;
	}

	public string ToText()
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string kind = Kind;
		string text = ((kind == "UnderBuilding") ? ("terrain interpolated under a building (no ground point, " + (BuildingFraction * 100.0).ToString("0", invariantCulture) + " % of the cells hold building points)") : ((!(kind == "NoData")) ? "no ground point (no building point either)" : "nodata in the elevation grid"));
		string value = text;
		string value2 = (HasElevation ? $", model height {ZMin.ToString("0.00", invariantCulture)} to {ZMax.ToString("0.00", invariantCulture)} m (mean {ZMean.ToString("0.00", invariantCulture)})" : "");
		return $"#{Id}: {value}; {Area.ToString("0.0", invariantCulture)} m2 in {Cells} cell(s), perimeter {Perimeter.ToString("0.0", invariantCulture)} m, around {CentroidX.ToString("0.0", invariantCulture)}, {CentroidY.ToString("0.0", invariantCulture)}{value2}";
	}
}
