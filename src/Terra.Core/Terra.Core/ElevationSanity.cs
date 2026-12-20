using System;

namespace Terra.Core;

/// <summary>
/// One rule for "this number is a fill value, not a height": a finite elevation whose size is above 1e30 (the usual float "no data" of -3.4028235e38 or 1e38 when a file does not declare it) is
/// read as nodata by every raster reader, so the audit, the surface build and the exports all see the same void. NaN and infinity are not changed here: the audit reports them (E125).
/// </summary>
public static class ElevationSanity
{
	/// <summary>Magnitudes above this are never heights.</summary>
	public const float FillMagnitude = 1E+30f;

	/// <summary>True for a finite value whose size is above <see cref="FillMagnitude"/>.</summary>
	public static bool IsFillValue(float v)
	{
		return !float.IsNaN(v) && !float.IsInfinity(v) && (v > FillMagnitude || v < -FillMagnitude);
	}

	/// <summary>Replaces every fill value of <paramref name="values"/> by <paramref name="nodata"/>; returns how many were replaced.</summary>
	public static int Clean(Span<float> values, float nodata)
	{
		int n = 0;
		for (int i = 0; i < values.Length; i++)
		{
			if (IsFillValue(values[i]))
			{
				values[i] = nodata;
				n++;
			}
		}
		return n;
	}
}
