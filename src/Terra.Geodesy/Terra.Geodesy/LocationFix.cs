using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Geodesy;

/// <summary>
/// A position that was typed. <see cref="Lat"/>/<see cref="Lon"/> are WGS 84 degrees. <see cref="Crs"/> with <see cref="CrsX"/>/<see cref="CrsY"/> is the position in the
/// coordinate system the area is built in: the system the text was written in when it named one, else the UTM zone of the point. <see cref="X"/>/<see cref="Y"/> are
/// Lambert-93 metres, an extra that is only meaningful (and only filled in) for a point in metropolitan France; elsewhere they are NaN.
/// </summary>
public sealed record LocationFix(double Lat, double Lon, double X, double Y, string Format, string Description, IReadOnlyList<string> Notes)
{
	/// <summary>Authority code of the system the area is built in ("EPSG:32631" ...).</summary>
	public string Crs { get; init; } = "";

	public double CrsX { get; init; } = double.NaN;

	public double CrsY { get; init; } = double.NaN;

	public bool InMetropolitanFrance
	{
		get
		{
			double x = X;
			if (x >= 90000.0 && x <= 1300000.0)
			{
				x = Y;
				if (x >= 6040000.0)
				{
					return x <= 7130000.0;
				}
				return false;
			}
			return false;
		}
	}

	/// <summary>The area around the point in the point's own coordinate system (the UTM zone of the point unless the text named another system).</summary>
	public Aoi ToAoi(double widthM, double heightM, string name = "AOI")
	{
		double cx = Compat.IsFinite(CrsX) ? CrsX : X;
		double cy = Compat.IsFinite(CrsY) ? CrsY : Y;
		return Aoi.Rect(cx - widthM / 2.0, cy - heightM / 2.0, cx + widthM / 2.0, cy + heightM / 2.0, name);
	}

	/// <summary>The area around the point in a named model coordinate system (empty = the point's own system, see <see cref="ToAoi(double, double, string)"/>).</summary>
	public Aoi ToAoi(double widthM, double heightM, string name, string modelCrs)
	{
		if (string.IsNullOrWhiteSpace(modelCrs) || string.Equals(modelCrs.Trim(), Crs, StringComparison.OrdinalIgnoreCase))
		{
			return ToAoi(widthM, heightM, name);
		}
		(double mx, double my) = ModelCrs.FromLonLat(modelCrs.Trim(), Lon, Lat);
		return Aoi.Rect(mx - widthM / 2.0, my - heightM / 2.0, mx + widthM / 2.0, my + heightM / 2.0, name);
	}
}
