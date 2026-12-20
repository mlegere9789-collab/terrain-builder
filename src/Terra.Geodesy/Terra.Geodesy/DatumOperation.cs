using System;
using System.Globalization;

namespace Terra.Geodesy;

/// <summary>
/// One datum shift to WGS 84 together with the area in which it is valid (an EPSG operation, from PROJ's database).
/// A datum has several of them (for example NAD27 has 30, Pulkovo 1942 has 11): <see cref="GeodeticDatum.Resolve"/> picks the one
/// that covers a point, exactly as PROJ's pj_get_suggested_operation does.  A shift is never applied outside its area of use.
/// </summary>
public sealed class DatumOperation
{
	public HelmertShift Shift { get; }

	/// <summary>Stated accuracy in metres, -1 when the EPSG operation gives none.</summary>
	public double Accuracy { get; }

	/// <summary>West, south, east, north in degrees; west &gt; east means the area crosses the antimeridian.</summary>
	public double[] AreaOfUse { get; }

	public string Name { get; }

	/// <summary>"h" exact EPSG Helmert, "f" 7-parameter fit of a concatenated operation, "e" WGS 84-equivalent frame (zero shift).</summary>
	public string Kind { get; }

	public bool IsOffshore { get; }

	public bool IsPriority { get; }

	internal double PseudoArea { get; }

	public double AccuracyM => (Accuracy < 0.0) ? double.NaN : Accuracy;

	public DatumOperation(HelmertShift shift, double accuracy, double[] areaOfUse, string name, string kind, int flags)
	{
		Accuracy = accuracy;
		AreaOfUse = areaOfUse;
		Name = name;
		Kind = kind;
		IsOffshore = (flags & 1) != 0;
		IsPriority = (flags & 2) != 0;
		Shift = shift with
		{
			Note = name,
			AccuracyM = ((accuracy < 0.0) ? double.NaN : accuracy)
		};
		double w = areaOfUse[0] * Math.PI / 180.0;
		double s = areaOfUse[1] * Math.PI / 180.0;
		double e = areaOfUse[2] * Math.PI / 180.0;
		double n = areaOfUse[3] * Math.PI / 180.0;
		if (w > e)
		{
			e += 2.0 * Math.PI;
		}
		PseudoArea = (e - w) * (Math.Sin(n) - Math.Sin(s));
	}

	/// <summary>Does the area of use contain this position (degrees)?  Antimeridian-aware.</summary>
	public bool Contains(double lonDeg, double latDeg)
	{
		return AreaContains(AreaOfUse, lonDeg, latDeg);
	}

	public static bool AreaContains(double[] area, double lonDeg, double latDeg)
	{
		if (area == null || area.Length < 4)
		{
			return false;
		}
		double w = area[0];
		double s = area[1];
		double e = area[2];
		double n = area[3];
		if (latDeg < s - 1E-9 || latDeg > n + 1E-9)
		{
			return false;
		}
		double lon = lonDeg;
		if (lon > 180.0 || lon < -180.0)
		{
			lon = lon - Math.Floor((lon + 180.0) / 360.0) * 360.0;
		}
		if (w <= e)
		{
			return lon >= w - 1E-9 && lon <= e + 1E-9;
		}
		return lon >= w - 1E-9 || lon <= e + 1E-9;
	}

	public static double[] Centre(double[] area)
	{
		double w = area[0];
		double e = area[2];
		if (w > e)
		{
			e += 360.0;
		}
		double lon = (w + e) / 2.0;
		if (lon > 180.0)
		{
			lon -= 360.0;
		}
		return new double[2] { lon, (area[1] + area[3]) / 2.0 };
	}

	/// <summary>Port of the selection rule of PROJ's pj_get_suggested_operation (src/4D_api.cpp).</summary>
	internal static DatumOperation? Select(System.Collections.Generic.IReadOnlyList<DatumOperation> ops, double lonDeg, double latDeg)
	{
		DatumOperation best = null;
		double bestAccuracy = double.MaxValue;
		for (int i = 0; i < ops.Count; i++)
		{
			DatumOperation op = ops[i];
			if (!op.Contains(lonDeg, latDeg))
			{
				continue;
			}
			if (best == null || (((op.Accuracy >= 0.0 && op.Accuracy < bestAccuracy) || (op.Accuracy == bestAccuracy && op.PseudoArea < best.PseudoArea && !best.IsPriority)) && !op.IsOffshore))
			{
				best = op;
				bestAccuracy = op.Accuracy;
			}
		}
		return best;
	}

	public override string ToString()
	{
		return Name + " (accuracy " + (double.IsNaN(AccuracyM) ? "not stated" : AccuracyM.ToString("0.##", CultureInfo.InvariantCulture) + " m") + ")";
	}
}
