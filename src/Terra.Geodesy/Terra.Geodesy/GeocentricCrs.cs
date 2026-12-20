using System;
using System.Collections.Generic;

namespace Terra.Geodesy;

public sealed class GeocentricCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Geocentric;

	public GeodeticDatum Datum { get; }

	public string AxisDirections => "XYZ";

	public IReadOnlyList<string> Notes { get; } = Array.Empty<string>();


	public double[]? AreaOfUse => null;

	public GeocentricCrs(string id, string name, GeodeticDatum datum)
	{
		Id = id;
		Name = name;
		Datum = datum;
	}

	public override string ToString()
	{
		return ((Id.Length > 0) ? (Id + " ") : "") + Name + " [geocentric]";
	}
}
