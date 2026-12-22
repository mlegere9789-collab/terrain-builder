using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>
/// An elevation grid whose coordinate system uses a length unit other than the metre (a state-plane grid in feet, say), presented in METRES: the origin and the cell size are multiplied by the unit of the
/// plan coordinates, the heights by the vertical unit, and the coordinate system is replaced by the metre equivalent of the same projection. Everything downstream (areas, volumes, face budgets, errors in metres) then
/// works in metres, and the result is the same as for the same ground surveyed in metres.
/// </summary>
public sealed class UnitScaledSource : IElevationSource
{
	private readonly IElevationSource _inner;

	private readonly double _vertical;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	/// <summary>Metres per unit of the original plan coordinates.</summary>
	public double HorizontalFactor { get; }

	/// <summary>Metres per unit of the original heights.</summary>
	public double VerticalFactor => _vertical;

	/// <summary>The coordinate system the grid was in before the conversion.</summary>
	public string OriginalCrs { get; }

	/// <summary>The same grid, in the units the unit factors of its coordinate system ask for; the grid itself when nothing has to be converted.</summary>
	public static IElevationSource Normalise(IElevationSource source, out CrsUnitFactors factors)
	{
		return Normalise(source, out factors, null);
	}

	/// <summary>
	/// <see cref="Normalise(IElevationSource, out CrsUnitFactors)"/> with the unit of the heights the person named (FixZ: "m", "usft", "ft"; <c>--vertical-unit</c>). It applies only when no vertical coordinate system of the
	/// file states a unit, so a file's own statement always wins; an empty or unknown name changes nothing.
	/// </summary>
	public static IElevationSource Normalise(IElevationSource source, out CrsUnitFactors factors, string? namedVerticalUnit)
	{
		GridInfo i = source.Info;
		factors = LengthUnits.FactorsOf(i.Horizontal, i.Vertical);
		if (!factors.VerticalStated && VerticalUnitChoice.TryParse(namedVerticalUnit, out VerticalUnitChoice choice) && choice.MetresPerUnit.HasValue)
		{
			factors = new CrsUnitFactors(factors.Horizontal, choice.MetresPerUnit.Value, VerticalStated: true);
		}
		return factors.NeedsConversion ? new UnitScaledSource(source, factors) : source;
	}

	public UnitScaledSource(IElevationSource inner, CrsUnitFactors factors)
	{
		_inner = inner;
		HorizontalFactor = factors.Horizontal;
		_vertical = factors.Vertical;
		GridInfo g = inner.Info;
		OriginalCrs = g.Horizontal;
		double h = factors.Horizontal;
		Info = new GridInfo(g.X0 * h, g.Y0 * h, g.Dx * h, g.Dy * h, g.Cols, g.Rows, g.NoData, LengthUnits.MetreEquivalent(g.Horizontal), LengthUnits.MetreEquivalent(g.Vertical));
		Dictionary<string, string> notes = new Dictionary<string, string>(Compat.Copy(inner.Provenance.Sidecar))
		{
			["units.horizontal"] = LengthUnits.DescribeUnit(h) + " converted to metres (x " + h.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture) + ")",
			["units.vertical"] = LengthUnits.DescribeUnit(factors.Vertical) + (factors.VerticalStated ? " (the vertical coordinate system's unit)" : " (the unit of the plan coordinates: no vertical coordinate system states another)") + " converted to metres",
			["units.original_crs"] = g.Horizontal
		};
		Provenance = new SourceProvenance(inner.Provenance.Paths, inner.Provenance.Sha256, notes);
	}

	public void Read(GridWindow window, Span<float> destination)
	{
		_inner.Read(window, destination);
		if (Math.Abs(_vertical - 1.0) <= 1E-15)
		{
			return;
		}
		float nodata = Info.NoData;
		double f = _vertical;
		for (int k = 0; k < destination.Length; k++)
		{
			float v = destination[k];
			if (float.IsNaN(v) || v == nodata)
			{
				continue;
			}
			destination[k] = (float)(v * f);
		}
	}
}
