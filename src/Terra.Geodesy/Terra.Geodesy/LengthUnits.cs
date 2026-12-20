using System;
using System.Globalization;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>The length units of a coordinate system as the pipeline needs them: every grid, point and area is converted to METRES at the boundary, from the unit the coordinate system itself declares.</summary>
/// <param name="Horizontal">Metres per unit of the easting and northing (0.3048 international foot, 0.3048006096012192 US survey foot, 1 metre; 1 for a geographic CRS, which has no length unit).</param>
/// <param name="Vertical">Metres per unit of the heights: the vertical CRS's unit when one is stated, otherwise the horizontal unit (a data set whose plan coordinates are in feet has its heights in feet unless it says otherwise).</param>
/// <param name="VerticalStated">True when a vertical coordinate system gave the vertical unit.</param>
public sealed record CrsUnitFactors(double Horizontal, double Vertical, bool VerticalStated)
{
	/// <summary>True when something has to be converted.</summary>
	public bool NeedsConversion => Math.Abs(Horizontal - 1.0) > 1E-12 || Math.Abs(Vertical - 1.0) > 1E-12;
}

public static class LengthUnits
{
	/// <summary>The unit factors of a coordinate system (a horizontal CRS, or a compound one) and the vertical coordinate system that goes with it, if any. Unknown or empty strings give factors of 1.</summary>
	public static CrsUnitFactors FactorsOf(string? horizontalCrs, string? verticalCrs = null)
	{
		double h = 1.0;
		ICrs? crs = ModelCrs.TryResolve(horizontalCrs);
		double? compoundVertical = null;
		if (crs is CompoundCrs compound)
		{
			compoundVertical = compound.Vertical.UnitToMetre;
			crs = compound.Horizontal;
		}
		if (crs is ProjectedCrs projected)
		{
			h = projected.UnitToMetre;
		}
		double? vertical = compoundVertical;
		if (vertical == null && !string.IsNullOrWhiteSpace(verticalCrs) && ModelCrs.TryResolve(verticalCrs) is { } v)
		{
			if (v is VerticalCrs vc)
			{
				vertical = vc.UnitToMetre;
			}
			else if (v is CompoundCrs cc)
			{
				vertical = cc.Vertical.UnitToMetre;
			}
		}
		return new CrsUnitFactors(h, vertical ?? h, vertical.HasValue);
	}

	/// <summary>True when the horizontal CRS is a projected one whose unit is not the metre.</summary>
	public static bool HasNonMetricUnit(string? horizontalCrs)
	{
		return Math.Abs(FactorsOf(horizontalCrs).Horizontal - 1.0) > 1E-12;
	}

	/// <summary>The suffix that turns the text of a coordinate system into "the same system counted in metres": "EPSG:2994@m".</summary>
	public const string MetreSuffix = "@m";

	/// <summary>
	/// The same coordinate system with the METRE as its unit (the model's coordinate system once the data are converted): the text of the system followed by "@m", which <see cref="CrsParser"/> reads as the same
	/// definition (projection, ellipsoid, datum shifts) with the length unit replaced. A vertical system in feet likewise. The text is returned unchanged when the system already is in metres, is not a projected or
	/// vertical one, or cannot be read.
	/// </summary>
	public static string MetreEquivalent(string crsId)
	{
		if (string.IsNullOrWhiteSpace(crsId) || crsId.TrimEnd().EndsWith(MetreSuffix, StringComparison.OrdinalIgnoreCase))
		{
			return crsId;
		}
		ICrs? crs = ModelCrs.TryResolve(crsId);
		return crs != null && NeedsMetres(crs) ? crsId.Trim() + MetreSuffix : crsId;
	}

	private static bool NeedsMetres(ICrs crs)
	{
		switch (crs)
		{
		case ProjectedCrs p:
			return Math.Abs(p.UnitToMetre - 1.0) > 1E-12;
		case VerticalCrs v:
			return Math.Abs(v.UnitToMetre - 1.0) > 1E-12;
		case CompoundCrs c:
			return NeedsMetres(c.Horizontal) || NeedsMetres(c.Vertical);
		default:
			return false;
		}
	}

	/// <summary>The same coordinate system counted in metres (what the suffix "@m" asks for): a projected system with its unit replaced, a vertical system likewise, a compound one in both parts; any other system is returned as it is.</summary>
	public static ICrs InMetres(ICrs crs)
	{
		switch (crs)
		{
		case ProjectedCrs p when Math.Abs(p.UnitToMetre - 1.0) > 1E-12:
			return new ProjectedCrs(p.Id.Length > 0 ? p.Id + MetreSuffix : "", p.Name + " (metres)", p.Base, p.Projection, 1.0, p.AxisDirections, p.AreaOfUse, p.SphereRadius, p.ShiftOverride, p.Notes);
		case VerticalCrs v when Math.Abs(v.UnitToMetre - 1.0) > 1E-12:
			return new VerticalCrs(v.Id.Length > 0 ? v.Id + MetreSuffix : "", v.Name + " (metres)", 1.0, v.Up, v.AreaOfUse, v.Notes, v.DatumId);
		case CompoundCrs c when NeedsMetres(c):
			return new CompoundCrs(c.Id.Length > 0 ? c.Id + MetreSuffix : "", c.Name + " (metres)", InMetres(c.Horizontal), (VerticalCrs)InMetres(c.Vertical));
		default:
			return crs;
		}
	}

	/// <summary>Words for a unit factor: "international foot (0.3048 m)", "US survey foot (0.3048006096 m)", "metre", else "unit of 1.2345 m".</summary>
	public static string DescribeUnit(double metresPerUnit)
	{
		if (Math.Abs(metresPerUnit - 1.0) < 1E-12)
		{
			return "metre";
		}
		if (Math.Abs(metresPerUnit - 0.3048) < 1E-9)
		{
			return "international foot (0.3048 m)";
		}
		if (Math.Abs(metresPerUnit - 1200.0 / 3937.0) < 1E-9)
		{
			return "US survey foot (0.3048006096 m)";
		}
		return "unit of " + metresPerUnit.ToString("0.#########", CultureInfo.InvariantCulture) + " m";
	}
}
