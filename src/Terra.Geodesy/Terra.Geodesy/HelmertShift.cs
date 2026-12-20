using System.Runtime.CompilerServices;

namespace Terra.Geodesy;

public sealed record HelmertShift(double Tx, double Ty, double Tz, double Rx = 0.0, double Ry = 0.0, double Rz = 0.0, double Ds = 0.0, string Note = "", double AccuracyM = double.NaN)
{
	public bool IsIdentity
	{
		get
		{
			if (Tx == 0.0 && Ty == 0.0 && Tz == 0.0 && Rx == 0.0 && Ry == 0.0 && Rz == 0.0)
			{
				return Ds == 0.0;
			}
			return false;
		}
	}

	public static readonly HelmertShift Identity = new HelmertShift(0.0, 0.0, 0.0);

	private const double ArcSec = 4.84813681109536E-06;

	public static HelmertShift FromArray(double[] p, string note = "", double acc = double.NaN)
	{
		return new HelmertShift(p[0], p[1], p[2], (p.Length > 3) ? p[3] : 0.0, (p.Length > 4) ? p[4] : 0.0, (p.Length > 5) ? p[5] : 0.0, (p.Length > 6) ? p[6] : 0.0, note, acc);
	}

	public void Forward(ref double x, ref double y, ref double z)
	{
		double num = Rx * 4.84813681109536E-06;
		double num2 = Ry * 4.84813681109536E-06;
		double num3 = Rz * 4.84813681109536E-06;
		double num4 = 1.0 + Ds * 1E-06;
		double num5 = Tx + num4 * (x - num3 * y + num2 * z);
		double num6 = Ty + num4 * (num3 * x + y - num * z);
		double num7 = Tz + num4 * ((0.0 - num2) * x + num * y + z);
		x = num5;
		y = num6;
		z = num7;
	}

	public void Inverse(ref double x, ref double y, ref double z)
	{
		double num = Rx * 4.84813681109536E-06;
		double num2 = Ry * 4.84813681109536E-06;
		double num3 = Rz * 4.84813681109536E-06;
		double num4 = 1.0 / (1.0 + Ds * 1E-06);
		double num5 = x - Tx;
		double num6 = y - Ty;
		double num7 = z - Tz;
		double num8 = num4 * (num5 + num3 * num6 - num2 * num7);
		double num9 = num4 * ((0.0 - num3) * num5 + num6 + num * num7);
		double num10 = num4 * (num2 * num5 - num * num6 + num7);
		x = num8;
		y = num9;
		z = num10;
	}

	[CompilerGenerated]
	private HelmertShift(HelmertShift original)
	{
		Tx = original.Tx;
		Ty = original.Ty;
		Tz = original.Tz;
		Rx = original.Rx;
		Ry = original.Ry;
		Rz = original.Rz;
		Ds = original.Ds;
		Note = original.Note;
		AccuracyM = original.AccuracyM;
	}
}
