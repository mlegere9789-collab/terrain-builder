using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Geodesy;

public sealed class VerticalCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Vertical;

	public double UnitToMetre { get; }

	public bool Up { get; }

	public string AxisDirections
	{
		get
		{
			if (!Up)
			{
				return "D";
			}
			return "U";
		}
	}

	public IReadOnlyList<string> Notes { get; }

	public double[]? AreaOfUse { get; }

	/// <summary>
	/// The vertical datum (EPSG datum code, or "n:" + datum name when only a name is known; "" when unknown).  Two vertical CRS with the
	/// same non-empty DatumId are the same datum in different units / directions (NAVD88 height in metres, ftUS, ft): converting between
	/// them is a pure scale and needs no grid (F-03).
	/// </summary>
	public string DatumId { get; }

	public VerticalCrs(string id, string name, double unitToMetre = 1.0, bool up = true, double[]? area = null, IEnumerable<string>? notes = null, string datumId = "")
	{
		DatumId = datumId ?? "";
		Id = id;
		Name = name;
		UnitToMetre = unitToMetre;
		Up = up;
		AreaOfUse = area;
		Notes = (notes ?? Array.Empty<string>()).ToArray();
	}

	public override string ToString()
	{
		return $"{((Id.Length > 0) ? (Id + " ") : "")}{Name} [vertical, unit {UnitToMetre.ToString(CultureInfo.InvariantCulture)} m]";
	}
}
