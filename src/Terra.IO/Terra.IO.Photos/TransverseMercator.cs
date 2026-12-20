using System;
using Terra.Core;

namespace Terra.IO.Photos;

public sealed class TransverseMercator
{
	private readonly double _e;

	private readonly double _k0;

	private readonly double _lon0;

	private readonly double _fe;

	private readonly double _fn;

	private readonly double _A;

	private readonly double[] _al = new double[7];

	private readonly double[] _be = new double[7];

	public TransverseMercator(double a, double f, double k0, double lon0Rad, double fe, double fn)
	{
		double num = f / (2.0 - f);
		double num2 = num * num;
		double num3 = num2 * num;
		double num4 = num3 * num;
		double num5 = num4 * num;
		double num6 = num5 * num;
		_e = Math.Sqrt(f * (2.0 - f));
		_k0 = k0;
		_lon0 = lon0Rad;
		_fe = fe;
		_fn = fn;
		_A = a / (1.0 + num) * (1.0 + num2 / 4.0 + num4 / 64.0 + num6 / 256.0);
		_al[1] = num / 2.0 - 2.0 * num2 / 3.0 + 5.0 * num3 / 16.0 + 41.0 * num4 / 180.0 - 127.0 * num5 / 288.0 + 7891.0 * num6 / 37800.0;
		_al[2] = 13.0 * num2 / 48.0 - 3.0 * num3 / 5.0 + 557.0 * num4 / 1440.0 + 281.0 * num5 / 630.0 - 1983433.0 * num6 / 1935360.0;
		_al[3] = 61.0 * num3 / 240.0 - 103.0 * num4 / 140.0 + 15061.0 * num5 / 26880.0 + 167603.0 * num6 / 181440.0;
		_al[4] = 49561.0 * num4 / 161280.0 - 179.0 * num5 / 168.0 + 6601661.0 * num6 / 7257600.0;
		_al[5] = 34729.0 * num5 / 80640.0 - 3418889.0 * num6 / 1995840.0;
		_al[6] = 212378941.0 * num6 / 319334400.0;
		_be[1] = num / 2.0 - 2.0 * num2 / 3.0 + 37.0 * num3 / 96.0 - num4 / 360.0 - 81.0 * num5 / 512.0 + 96199.0 * num6 / 604800.0;
		_be[2] = num2 / 48.0 + num3 / 15.0 - 437.0 * num4 / 1440.0 + 46.0 * num5 / 105.0 - 1118711.0 * num6 / 3870720.0;
		_be[3] = 17.0 * num3 / 480.0 - 37.0 * num4 / 840.0 - 209.0 * num5 / 4480.0 + 5569.0 * num6 / 90720.0;
		_be[4] = 4397.0 * num4 / 161280.0 - 11.0 * num5 / 504.0 - 830251.0 * num6 / 7257600.0;
		_be[5] = 4583.0 * num5 / 161280.0 - 108847.0 * num6 / 3991680.0;
		_be[6] = 20648693.0 * num6 / 638668800.0;
	}

	public (double x, double y) Forward(double lonDeg, double latDeg)
	{
		double a = latDeg * Math.PI / 180.0;
		double num = lonDeg * Math.PI / 180.0 - _lon0;
		double num2 = Math.Sin(a);
		double a2 = Math.Atan(Math.Sinh(Compat.Asinh(Math.Tan(a)) - _e * Compat.Atanh(_e * num2)));
		double num3 = Math.Atan2(Math.Tan(a2), Math.Cos(num));
		double num4 = Compat.Asinh(Math.Sin(num) / Math.Sqrt(Math.Tan(a2) * Math.Tan(a2) + Math.Cos(num) * Math.Cos(num)));
		double num5 = num3;
		double num6 = num4;
		for (int i = 1; i <= 6; i++)
		{
			num5 += _al[i] * Math.Sin((double)(2 * i) * num3) * Math.Cosh((double)(2 * i) * num4);
			num6 += _al[i] * Math.Cos((double)(2 * i) * num3) * Math.Sinh((double)(2 * i) * num4);
		}
		return (x: _fe + _k0 * _A * num6, y: _fn + _k0 * _A * num5);
	}

	public (double lon, double lat) Inverse(double x, double y)
	{
		double num = (y - _fn) / (_k0 * _A);
		double num2 = (x - _fe) / (_k0 * _A);
		double num3 = num;
		double num4 = num2;
		for (int i = 1; i <= 6; i++)
		{
			num3 -= _be[i] * Math.Sin((double)(2 * i) * num) * Math.Cosh((double)(2 * i) * num2);
			num4 -= _be[i] * Math.Cos((double)(2 * i) * num) * Math.Sinh((double)(2 * i) * num2);
		}
		double num5 = Math.Asin(Math.Sin(num3) / Math.Cosh(num4));
		double num6 = _lon0 + Math.Atan2(Math.Sinh(num4), Math.Cos(num3));
		double num7 = num5;
		for (int j = 0; j < 12; j++)
		{
			double num8 = Math.Atan(Math.Sinh(Compat.Asinh(Math.Tan(num5)) + _e * Compat.Atanh(_e * Math.Sin(num7))));
			if (Math.Abs(num8 - num7) < 1E-15)
			{
				num7 = num8;
				break;
			}
			num7 = num8;
		}
		return (lon: num6 * 180.0 / Math.PI, lat: num7 * 180.0 / Math.PI);
	}
}
