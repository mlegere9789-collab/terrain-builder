using System;

namespace Terra.Geodesy;

/// <summary>
/// Transverse Mercator Zoned Grid System (EPSG method 9824; PROJ <c>tmerczoned</c>, which appeared after PROJ 9.8): a transverse Mercator whose central meridian
/// is that of the zone of the point, the zones being <c>width</c> degrees wide from the initial longitude (zone 1 starts there), with the zone number in the
/// millions of the easting: <c>E = zone * 1 000 000 + FE + E_tm</c>. With an initial longitude of -180 degrees and a width of 6 degrees it is the UTM grid with
/// the zone number written into the easting (EPSG:32600 and 32700). The longitude passed in is relative to the initial longitude; a point on the boundary of a
/// zone belongs to the zone to its east.
/// </summary>
public sealed class TransverseMercatorZoned : MapProjection
{
	private readonly TransverseMercator _tm;

	private readonly double _width;

	public override string Method => "tmerczoned";

	public TransverseMercatorZoned(Ellipsoid el, double lat0, double k0, double widthDeg)
	{
		if (!(widthDeg > 0.0) || widthDeg > 360.0)
		{
			throw new CrsException("Transverse Mercator zoned grid: the zone width must be between 0 and 360 degrees.");
		}
		_tm = new TransverseMercator(el, lat0, k0);
		_width = widthDeg * Math.PI / 180.0;
	}

	private double Centre(int zone)
	{
		return (zone - 0.5) * _width;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		if (lam < 0.0)
		{
			lam += 2.0 * Math.PI;
		}
		int zone = (int)(lam / _width + 1E-12) + 1;
		_tm.Forward(lam - Centre(zone), phi, out x, out y);
		x += zone * 1000000.0;
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		int zone = (int)Math.Round(x / 1000000.0, MidpointRounding.AwayFromZero);
		_tm.Inverse(x - zone * 1000000.0, y, out lam, out phi);
		lam += Centre(zone);
	}
}
