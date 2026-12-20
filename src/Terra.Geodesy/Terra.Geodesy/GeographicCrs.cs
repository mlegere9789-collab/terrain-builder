using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Geodesy;

public sealed class GeographicCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Geographic;

	public GeodeticDatum Datum { get; }

	public double AngleUnitDeg { get; }

	public string AxisDirections { get; }

	public bool Is3D { get; }

	public IReadOnlyList<string> Notes { get; }

	public double[]? AreaOfUse { get; }

	public GeographicCrs(string id, string name, GeodeticDatum datum, string axis = "NE", double angleUnitDeg = 1.0, bool is3D = false, double[]? area = null, IEnumerable<string>? notes = null)
	{
		Id = id;
		Name = name;
		Datum = datum;
		AxisDirections = axis;
		AngleUnitDeg = angleUnitDeg;
		Is3D = is3D;
		AreaOfUse = area;
		Notes = (notes ?? Array.Empty<string>()).ToArray();
	}

	public override string ToString()
	{
		return $"{((Id.Length > 0) ? (Id + " ") : "")}{Name} [geographic{(Is3D ? " 3D" : "")}]";
	}
}
