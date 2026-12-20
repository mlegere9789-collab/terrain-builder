using System;

namespace Terra.Geodesy;

internal sealed class GeoNode : HNode
{
	private readonly GeographicCrs _g;

	private readonly bool _swap;

	private const double D2R = Math.PI / 180.0;

	public override GeodeticDatum Datum => _g.Datum;

	public override bool Is3D => _g.Is3D;

	public GeoNode(GeographicCrs g, bool authority)
	{
		_g = g;
		_swap = !authority && AxisMapping.NeedsSwap(g.AxisDirections);
	}

	public override void ToGeodetic(ref double x, ref double y, ref double z, out double lon, out double lat, out double h)
	{
		double v = x;
		double v2 = y;
		AxisMapping.ToEN(_swap ? Swap(_g.AxisDirections) : _g.AxisDirections, v, v2, out var e, out var n);
		lon = (e * _g.AngleUnitDeg + _g.Datum.PrimeMeridianDeg) * (Math.PI / 180.0);
		lat = n * _g.AngleUnitDeg * (Math.PI / 180.0);
		h = z;
	}

	private static string Swap(string d)
	{
		return new string(new char[2]
		{
			d[1],
			d[0]
		});
	}

	public override void FromGeodetic(double lon, double lat, double z, out double x, out double y, out double zOut)
	{
		double num = (lon / (Math.PI / 180.0) - _g.Datum.PrimeMeridianDeg) / _g.AngleUnitDeg;
		double n = lat / (Math.PI / 180.0) / _g.AngleUnitDeg;
		if (num > 180.0 / _g.AngleUnitDeg + 1E-09)
		{
			num -= 360.0 / _g.AngleUnitDeg;
		}
		else if (num < -180.0 / _g.AngleUnitDeg - 1E-09)
		{
			num += 360.0 / _g.AngleUnitDeg;
		}
		AxisMapping.FromEN(_swap ? Swap(_g.AxisDirections) : _g.AxisDirections, num, n, out x, out y);
		zOut = z;
	}

	public override string Describe(bool source)
	{
		return $"{(source ? "from" : "to")} geographic {_g.Id} {_g.Name}";
	}
}
