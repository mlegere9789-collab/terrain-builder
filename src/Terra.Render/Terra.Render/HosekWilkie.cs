using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Terra.Render;

/// <summary>
/// The Hosek-Wilkie analytic sky dome model (Hosek and Wilkie, "An Analytic Model for Full Spectral Sky-Dome Radiance", SIGGRAPH 2012), RGB version.
/// The coefficient tables are the original ones (3-clause BSD licence, see docs/PROVENANCE.md and the third-party notices); the evaluation is a port of the reference C code.
/// Radiance is in the model's own relative units; <see cref="SkyModel"/> scales it to a physical diffuse irradiance.
/// </summary>
public sealed class HosekWilkie
{
	private static readonly object Gate = new object();

	private static double[][] _cfg;

	private static double[][] _rad;

	private readonly double[][] _c = new double[3][];

	private readonly double[] _r = new double[3];

	public double Turbidity { get; }

	public double Albedo { get; }

	/// <summary>Solar elevation in radians used for the coefficients (0 to pi/2).</summary>
	public double Elevation { get; }

	private static void Load()
	{
		lock (Gate)
		{
			if (_cfg != null)
			{
				return;
			}
			double[][] cfg = new double[3][];
			double[][] rad = new double[3][];
			using (Stream s = typeof(HosekWilkie).Assembly.GetManifestResourceStream("Terra.Render.hosek_rgb.txt"))
			{
				if (s == null)
				{
					throw new InvalidOperationException("Missing resource Terra.Render.hosek_rgb.txt");
				}
				using (StreamReader rd = new StreamReader(s))
				{
					string line;
					while ((line = rd.ReadLine()) != null)
					{
						if (line.Length == 0 || line[0] == '#')
						{
							continue;
						}
						string[] p = line.Split(' ');
						int ch = int.Parse(p[1], CultureInfo.InvariantCulture);
						double[] v = new double[p.Length - 2];
						for (int i = 2; i < p.Length; i++)
						{
							v[i - 2] = double.Parse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture);
						}
						if (p[0] == "cfg")
						{
							cfg[ch] = v;
						}
						else
						{
							rad[ch] = v;
						}
					}
				}
			}
			for (int c = 0; c < 3; c++)
			{
				if (cfg[c] == null || cfg[c].Length != 1080 || rad[c] == null || rad[c].Length != 120)
				{
					throw new InvalidOperationException("The sky model table is damaged.");
				}
			}
			_rad = rad;
			_cfg = cfg;
		}
	}

	/// <summary>Coefficient tables: 3 channels, each 2 albedos x 10 turbidities x 6 elevation knots x 9 numbers.</summary>
	public static IReadOnlyList<double[]> ConfigTables
	{
		get
		{
			Load();
			return _cfg;
		}
	}

	public HosekWilkie(double turbidity, double albedo, double solarElevationRadians)
	{
		Load();
		Turbidity = Rm.Clamp(turbidity, 1.0, 10.0);
		Albedo = Rm.Sat(albedo);
		Elevation = Rm.Clamp(solarElevationRadians, 0.0, Rm.Pi / 2.0);
		for (int ch = 0; ch < 3; ch++)
		{
			_c[ch] = Cook(_cfg[ch], Turbidity, Albedo, Elevation);
			_r[ch] = CookRadiance(_rad[ch], Turbidity, Albedo, Elevation);
		}
	}

	private static void Bezier(double[] data, int offset, int stride, double t, double[] output, double weight)
	{
		double s = 1.0 - t;
		double c0 = s * s * s * s * s;
		double c1 = 5.0 * s * s * s * s * t;
		double c2 = 10.0 * s * s * s * t * t;
		double c3 = 10.0 * s * s * t * t * t;
		double c4 = 5.0 * s * t * t * t * t;
		double c5 = t * t * t * t * t;
		for (int i = 0; i < stride; i++)
		{
			output[i] += weight * (c0 * data[offset + i] + c1 * data[offset + i + stride] + c2 * data[offset + i + 2 * stride] + c3 * data[offset + i + 3 * stride] + c4 * data[offset + i + 4 * stride] + c5 * data[offset + i + 5 * stride]);
		}
	}

	private static double[] Cook(double[] data, double turbidity, double albedo, double elevation)
	{
		double t = Math.Pow(elevation / (Rm.Pi / 2.0), 1.0 / 3.0);
		int it = (int)turbidity;
		if (it < 1)
		{
			it = 1;
		}
		if (it > 10)
		{
			it = 10;
		}
		double rem = turbidity - it;
		double[] o = new double[9];
		Bezier(data, 9 * 6 * (it - 1), 9, t, o, (1.0 - albedo) * (1.0 - rem));
		Bezier(data, 9 * 6 * 10 + 9 * 6 * (it - 1), 9, t, o, albedo * (1.0 - rem));
		if (it < 10)
		{
			Bezier(data, 9 * 6 * it, 9, t, o, (1.0 - albedo) * rem);
			Bezier(data, 9 * 6 * 10 + 9 * 6 * it, 9, t, o, albedo * rem);
		}
		return o;
	}

	private static double CookRadiance(double[] data, double turbidity, double albedo, double elevation)
	{
		double t = Math.Pow(elevation / (Rm.Pi / 2.0), 1.0 / 3.0);
		int it = (int)turbidity;
		if (it < 1)
		{
			it = 1;
		}
		if (it > 10)
		{
			it = 10;
		}
		double rem = turbidity - it;
		double[] o = new double[1];
		BezierScalar(data, 6 * (it - 1), t, o, (1.0 - albedo) * (1.0 - rem));
		BezierScalar(data, 6 * 10 + 6 * (it - 1), t, o, albedo * (1.0 - rem));
		if (it < 10)
		{
			BezierScalar(data, 6 * it, t, o, (1.0 - albedo) * rem);
			BezierScalar(data, 6 * 10 + 6 * it, t, o, albedo * rem);
		}
		return o[0];
	}

	private static void BezierScalar(double[] d, int off, double t, double[] o, double w)
	{
		double s = 1.0 - t;
		o[0] += w * (s * s * s * s * s * d[off] + 5.0 * s * s * s * s * t * d[off + 1] + 10.0 * s * s * s * t * t * d[off + 2] + 10.0 * s * s * t * t * t * d[off + 3] + 5.0 * s * t * t * t * t * d[off + 4] + t * t * t * t * t * d[off + 5]);
	}

	/// <summary>Radiance of one colour channel (0 R, 1 G, 2 B) in the direction at angle theta from the zenith and gamma from the sun, in relative units.</summary>
	public double Radiance(int channel, double cosTheta, double cosGamma)
	{
		double[] c = _c[channel];
		double gamma = Math.Acos(Rm.Clamp(cosGamma, -1.0, 1.0));
		double expM = Math.Exp(c[4] * gamma);
		double rayM = cosGamma * cosGamma;
		double mieM = (1.0 + cosGamma * cosGamma) / Math.Pow(1.0 + c[8] * c[8] - 2.0 * c[8] * cosGamma, 1.5);
		double zenith = Math.Sqrt(Math.Max(0.0, cosTheta));
		return (1.0 + c[0] * Math.Exp(c[1] / (cosTheta + 0.01))) * (c[2] + c[3] * expM + c[5] * rayM + c[6] * mieM + c[7] * zenith) * _r[channel];
	}

	public Col Radiance(double cosTheta, double cosGamma)
	{
		return new Col(Radiance(0, cosTheta, cosGamma), Radiance(1, cosTheta, cosGamma), Radiance(2, cosTheta, cosGamma));
	}
}
