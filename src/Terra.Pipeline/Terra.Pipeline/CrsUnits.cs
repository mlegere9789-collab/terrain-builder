using System;
using System.Globalization;
using Terra.Geodesy;

namespace Terra.Pipeline;

/// <summary>The length unit of the coordinates of a coordinate system, in words (QC-4 m-9): the area boxes and prompts say "metres" or "feet" for the system the data is in, not always "m".</summary>
public static class CrsUnits
{
	/// <summary>Metres in one unit of the system; 1 when the system is unknown, geographic or not named.</summary>
	public static double UnitToMetre(string? crs)
	{
		try
		{
			ICrs resolved = ModelCrs.TryResolve(crs);
			if (resolved is CompoundCrs compound)
			{
				resolved = compound.Horizontal;
			}
			if (resolved is ProjectedCrs projected && projected.UnitToMetre > 0.0)
			{
				return projected.UnitToMetre;
			}
		}
		catch (Exception ex) when (ex is CrsException || ex is ArgumentException || ex is FormatException)
		{
		}
		return 1.0;
	}

	/// <summary>The short symbol: m, ft, US ft, or "N m" for a unit that is neither.</summary>
	public static string Symbol(string? crs)
	{
		return SymbolOf(UnitToMetre(crs));
	}

	public static string SymbolOf(double u)
	{
		if (Math.Abs(u - 1.0) < 1E-9) return "m";
		if (Math.Abs(u - 0.3048) < 1E-9) return "ft";
		if (Math.Abs(u - 1200.0 / 3937.0) < 1E-9) return "US ft";
		return u.ToString("0.######", CultureInfo.InvariantCulture) + " m";
	}
}
