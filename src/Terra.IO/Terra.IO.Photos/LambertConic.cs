using System;

namespace Terra.IO.Photos;

public sealed class LambertConic
{
	private readonly double _a;

	private readonly double _e;

	private readonly double _n;

	private readonly double _F;

	private readonly double _r0;

	private readonly double _lon0;

	private readonly double _x0;

	private readonly double _y0;

	private double M(double phi)
	{
		return Math.Cos(phi) / Math.Sqrt(1.0 - _e * _e * Math.Sin(phi) * Math.Sin(phi));
	}

	private double T(double phi)
	{
		double num = _e * Math.Sin(phi);
		return Math.Tan(Math.PI / 4.0 - phi / 2.0) / Math.Pow((1.0 - num) / (1.0 + num), _e / 2.0);
	}

	public LambertConic(double a, double f, double lat0, double lon0, double lat1, double lat2, double x0, double y0)
	{
		_a = a;
		_e = Math.Sqrt(f * (2.0 - f));
		_lon0 = lon0;
		_x0 = x0;
		_y0 = y0;
		_n = (Math.Log(M(lat1)) - Math.Log(M(lat2))) / (Math.Log(T(lat1)) - Math.Log(T(lat2)));
		_F = M(lat1) / (_n * Math.Pow(T(lat1), _n));
		_r0 = _a * _F * Math.Pow(T(lat0), _n);
	}

	public (double x, double y) Forward(double lonDeg, double latDeg)
	{
		double phi = latDeg * Math.PI / 180.0;
		double num = lonDeg * Math.PI / 180.0;
		double num2 = _a * _F * Math.Pow(T(phi), _n);
		double num3 = _n * (num - _lon0);
		return (x: _x0 + num2 * Math.Sin(num3), y: _y0 + _r0 - num2 * Math.Cos(num3));
	}

	public (double lon, double lat) Inverse(double x, double y)
	{
		double num = x - _x0;
		double num2 = _r0 - (y - _y0);
		double num3 = (double)Math.Sign(_n) * Math.Sqrt(num * num + num2 * num2);
		double num4 = Math.Atan2((double)Math.Sign(_n) * num, (double)Math.Sign(_n) * num2);
		double num5 = Math.Pow(num3 / (_a * _F), 1.0 / _n);
		double num6 = Math.PI / 2.0 - 2.0 * Math.Atan(num5);
		for (int i = 0; i < 20; i++)
		{
			double num7 = _e * Math.Sin(num6);
			double num8 = Math.PI / 2.0 - 2.0 * Math.Atan(num5 * Math.Pow((1.0 - num7) / (1.0 + num7), _e / 2.0));
			if (Math.Abs(num8 - num6) < 1E-15)
			{
				num6 = num8;
				break;
			}
			num6 = num8;
		}
		return (lon: (num4 / _n + _lon0) * 180.0 / Math.PI, lat: num6 * 180.0 / Math.PI);
	}
}
