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

	/// <summary>PROJ's `exact` Helmert: the full rotation matrix instead of the small-angle form (operations with rotations of hundreds of arc-seconds, such as the Saba and Sint Eustatius shifts).</summary>
	public bool IsExact { get; }

	private readonly double[] _m = new double[9];

	private readonly double[] _mInv = new double[9];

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
		IsExact = (flags & 4) != 0;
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
		BuildMatrix();
	}

	/// <summary>
	/// The matrix of PROJ's `exact` Helmert, (1 + ds) Rz.Ry.Rx (position-vector convention), and its inverse (the transposed rotation over 1 + ds: exact).
	/// The other operations use <see cref="HelmertShift"/> as it is: its forward is the small-angle form and its inverse the transposed matrix, which is what EPSG and PROJ define
	/// (so the result equals PROJ's; for rotations of tens of arc-seconds a round trip is open by the size of the squared rotation, about 0.1 m, inside the stated accuracy).
	/// </summary>
	private void BuildMatrix()
	{
		if (!IsExact)
		{
			return;
		}
		const double arcSec = 4.84813681109536E-06;
		double rx = Shift.Rx * arcSec;
		double ry = Shift.Ry * arcSec;
		double rz = Shift.Rz * arcSec;
		double k = 1.0 + Shift.Ds * 1E-06;
		double cx = Math.Cos(rx), sx = Math.Sin(rx), cy = Math.Cos(ry), sy = Math.Sin(ry), cz = Math.Cos(rz), sz = Math.Sin(rz);
		double[] r = new double[9]
		{
			cz * cy, cz * sy * sx - sz * cx, cz * sy * cx + sz * sx,
			sz * cy, sz * sy * sx + cz * cx, sz * sy * cx - cz * sx,
			-sy, cy * sx, cy * cx
		};
		for (int i = 0; i < 9; i++)
		{
			_m[i] = k * r[i];
		}
		for (int row = 0; row < 3; row++)
		{
			for (int col = 0; col < 3; col++)
			{
				_mInv[row * 3 + col] = r[col * 3 + row] / k;
			}
		}
	}

	/// <summary>Applies the operation (datum ellipsoid to WGS 84, geocentric metres).</summary>
	public void Forward(ref double x, ref double y, ref double z)
	{
		if (!IsExact)
		{
			Shift.Forward(ref x, ref y, ref z);
			return;
		}
		double nx = Shift.Tx + _m[0] * x + _m[1] * y + _m[2] * z;
		double ny = Shift.Ty + _m[3] * x + _m[4] * y + _m[5] * z;
		double nz = Shift.Tz + _m[6] * x + _m[7] * y + _m[8] * z;
		x = nx;
		y = ny;
		z = nz;
	}

	/// <summary>The inverse of <see cref="Forward"/> (PROJ's: exact for an exact Helmert, the transposed small-angle matrix otherwise).</summary>
	public void Inverse(ref double x, ref double y, ref double z)
	{
		if (!IsExact)
		{
			Shift.Inverse(ref x, ref y, ref z);
			return;
		}
		double px = x - Shift.Tx;
		double py = y - Shift.Ty;
		double pz = z - Shift.Tz;
		x = _mInv[0] * px + _mInv[1] * py + _mInv[2] * pz;
		y = _mInv[3] * px + _mInv[4] * py + _mInv[5] * pz;
		z = _mInv[6] * px + _mInv[7] * py + _mInv[8] * pz;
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

	/// <summary>
	/// Port of the selection rule of PROJ's pj_get_suggested_operation (src/4D_api.cpp).  The first <paramref name="primary"/> operations are PROJ's list for the CRS;
	/// the rest (a second tier, in the datum's own order) is only consulted when none of them covers the point.  primary &lt; 0 = all are primary.
	/// </summary>
	internal static DatumOperation? Select(System.Collections.Generic.IReadOnlyList<DatumOperation> ops, double lonDeg, double latDeg, int primary = -1)
	{
		int n = (primary < 0 || primary > ops.Count) ? ops.Count : primary;
		DatumOperation first = SelectRange(ops, lonDeg, latDeg, 0, n);
		if (first != null || n >= ops.Count)
		{
			return first;
		}
		return SelectRange(ops, lonDeg, latDeg, n, ops.Count);
	}

	private static DatumOperation? SelectRange(System.Collections.Generic.IReadOnlyList<DatumOperation> ops, double lonDeg, double latDeg, int from, int to)
	{
		DatumOperation best = null;
		double bestAccuracy = double.MaxValue;
		for (int i = from; i < to; i++)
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
