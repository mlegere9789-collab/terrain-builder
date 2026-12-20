using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Geodesy;

public sealed class ProjectedCrs : ICrs
{
	public string Id { get; }

	public string Name { get; }

	public CrsKind Kind => CrsKind.Projected;

	public GeographicCrs Base { get; }

	public Projection Projection { get; }

	public double UnitToMetre { get; }

	public string AxisDirections { get; }

	public IReadOnlyList<string> Notes { get; }

	public double[]? AreaOfUse { get; }

	public double? SphereRadius { get; }

	public HelmertShift? ShiftOverride { get; }

	public GeodeticDatum Datum
	{
		get
		{
			if (!(ShiftOverride == null))
			{
				return Base.Datum with
				{
					ToWgs84 = ShiftOverride
				};
			}
			return Base.Datum;
		}
	}

	public ProjectedCrs(string id, string name, GeographicCrs @base, Projection projection, double unitToMetre = 1.0, string axis = "EN", double[]? area = null, double? sphereRadius = null, HelmertShift? shiftOverride = null, IEnumerable<string>? notes = null)
	{
		Id = id;
		Name = name;
		Base = @base;
		Projection = projection;
		UnitToMetre = unitToMetre;
		AxisDirections = axis;
		AreaOfUse = area;
		SphereRadius = sphereRadius;
		ShiftOverride = shiftOverride;
		Notes = (notes ?? Array.Empty<string>()).ToArray();
	}

	public override string ToString()
	{
		return $"{((Id.Length > 0) ? (Id + " ") : "")}{Name} [projected, {Projection.Method}]";
	}
}
