using System;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

public sealed class GeographicCrs : IAoiCrs
{
	public string Name { get; }

	public GeographicCrs(string name)
	{
		Name = name;
	}

	public bool TryToLambert93(double lon, double lat, out double x, out double y)
	{
		x = (y = double.NaN);
		if (!Compat.IsFinite(lon) || !Compat.IsFinite(lat) || Math.Abs(lat) > 90.0 || Math.Abs(lon) > 180.0)
		{
			return false;
		}
		(x, y) = Lambert93.Forward(lat, lon);
		return true;
	}
}
