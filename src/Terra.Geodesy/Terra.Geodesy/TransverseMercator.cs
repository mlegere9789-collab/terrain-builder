using System;
using Terra.Core;

namespace Terra.Geodesy;

public sealed class TransverseMercator : MapProjection
{
	private readonly double _a;

	private readonly double _qn;

	private readonly double _zb;

	private readonly double[] _cbg = new double[6];

	private readonly double[] _cgb = new double[6];

	private readonly double[] _utg = new double[6];

	private readonly double[] _gtu = new double[6];

	public override string Method => "tmerc";

	public TransverseMercator(Ellipsoid el, double lat0, double k0)
	{
		_a = el.A;
		double num = el.F / (2.0 - el.F);
		double num2 = num * num;
		double num3 = num2 * num;
		double num4 = num3 * num;
		double num5 = num4 * num;
		double num6 = num5 * num;
		_cgb[0] = num * (2.0 + num * (-2.0 / 3.0 + num * (-2.0 + num * (2.577777777777778 + num * (26.0 / 45.0 + num * -4.228148148148148)))));
		_cgb[1] = num2 * (2.3333333333333335 + num * (-1.6 + num * (-5.044444444444444 + num * (8.584126984126984 + num * 2.458201058201058))));
		_cgb[2] = num3 * (3.7333333333333334 + num * (-3.8857142857142857 + num * (-12.019047619047619 + num * 26.03668430335097)));
		_cgb[3] = num4 * (6.792063492063492 + num * (-9.485714285714286 + num * -28.188500881834216));
		_cgb[4] = num5 * (13.250793650793652 + num * -23.22238255571589);
		_cgb[5] = num6 * 27.011268237934903;
		_cbg[0] = num * (-2.0 + num * (2.0 / 3.0 + num * (1.3333333333333333 + num * (-1.8222222222222222 + num * (32.0 / 45.0 + num * 0.9824338624338624)))));
		_cbg[1] = num2 * (1.6666666666666667 + num * (-1.0666666666666667 + num * (-1.4444444444444444 + num * (2.86984126984127 + num * -1.6105820105820106))));
		_cbg[2] = num3 * (-1.7333333333333334 + num * (1.619047619047619 + num * (1.6 + num * -4.474779541446208)));
		_cbg[3] = num4 * (1.9634920634920634 + num * (-2.4 + num * -1.7518165784832451));
		_cbg[4] = num5 * (-2.3301587301587303 + num * 3.5144460477793813);
		_cbg[5] = num6 * 2.8496841430174764;
		_qn = k0 / (1.0 + num) * (1.0 + num2 * (0.25 + num2 * (1.0 / 64.0 + num2 / 256.0)));
		_utg[0] = num * (-0.5 + num * (2.0 / 3.0 + num * (-37.0 / 96.0 + num * (1.0 / 360.0 + num * (81.0 / 512.0 + num * -0.15905919312169312)))));
		_utg[1] = num2 * (-1.0 / 48.0 + num * (-1.0 / 15.0 + num * (0.3034722222222222 + num * (-46.0 / 105.0 + num * 0.2890188388723545))));
		_utg[2] = num3 * (-17.0 / 480.0 + num * (37.0 / 840.0 + num * (0.046651785714285715 + num * -0.06138668430335097)));
		_utg[3] = num4 * (-0.02726314484126984 + num * (11.0 / 504.0 + num * 0.11439745921516754));
		_utg[4] = num5 * (-0.02841641865079365 + num * 0.027268468414301746);
		_utg[5] = num6 * -0.03233083094085698;
		_gtu[0] = num * (0.5 + num * (-2.0 / 3.0 + num * (0.3125 + num * (41.0 / 180.0 + num * (-127.0 / 288.0 + num * 0.20875661375661375)))));
		_gtu[1] = num2 * (13.0 / 48.0 + num * (-0.6 + num * (0.38680555555555557 + num * (281.0 / 630.0 + num * -1.0248393063822752))));
		_gtu[2] = num3 * (61.0 / 240.0 + num * (-103.0 / 140.0 + num * (0.5603050595238095 + num * 0.9237378747795415)));
		_gtu[3] = num4 * (0.30729786706349205 + num * (-1.0654761904761905 + num * 0.9096203979276896));
		_gtu[4] = num5 * (0.4306671626984127 + num * -1.713007555715889);
		_gtu[5] = num6 * 0.6650675310896665;
		double num7 = Gatg(_cbg, lat0);
		double num8 = 0.0;
		for (int i = 1; i <= 6; i++)
		{
			num8 += _gtu[i - 1] * Math.Sin((double)(2 * i) * num7);
		}
		_zb = (0.0 - _qn) * (num7 + num8);
	}

	private static double Gatg(double[] c, double b)
	{
		double num = 0.0;
		for (int i = 1; i <= 6; i++)
		{
			num += c[i - 1] * Math.Sin((double)(2 * i) * b);
		}
		return b + num;
	}

	public override void Forward(double lam, double phi, out double x, out double y)
	{
		double num = Gatg(_cbg, phi);
		double num2 = lam;
		double num3 = Math.Sin(num);
		double num4 = Math.Cos(num);
		double num5 = Math.Sin(num2);
		double num6 = Math.Cos(num2);
		double num7 = num4 * num6;
		num = Math.Atan2(num3, num7);
		num2 = Compat.Asinh(num5 * num4 / MapProjection.Hypot(num3, num7));
		double num8 = 0.0;
		double num9 = 0.0;
		for (int i = 1; i <= 6; i++)
		{
			double num10 = _gtu[i - 1];
			double num11 = 2 * i;
			num8 += num10 * Math.Sin(num11 * num) * Math.Cosh(num11 * num2);
			num9 += num10 * Math.Cos(num11 * num) * Math.Sinh(num11 * num2);
		}
		num += num8;
		num2 += num9;
		x = _a * _qn * num2;
		y = _a * (_qn * num + _zb);
	}

	public override void Inverse(double x, double y, out double lam, out double phi)
	{
		double num = (y / _a - _zb) / _qn;
		double num2 = x / (_a * _qn);
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 1; i <= 6; i++)
		{
			double num5 = _utg[i - 1];
			double num6 = 2 * i;
			num3 += num5 * Math.Sin(num6 * num) * Math.Cosh(num6 * num2);
			num4 += num5 * Math.Cos(num6 * num) * Math.Sinh(num6 * num2);
		}
		num += num3;
		num2 += num4;
		double y2 = Math.Sin(num);
		double num7 = Math.Cos(num);
		double num8 = Math.Sinh(num2);
		lam = Math.Atan2(num8, num7);
		double num9 = Math.Atan2(y2, MapProjection.Hypot(num8, num7));
		double num10 = 0.0;
		for (int j = 1; j <= 6; j++)
		{
			num10 += _cgb[j - 1] * Math.Sin((double)(2 * j) * num9);
		}
		phi = num9 + num10;
	}
}
