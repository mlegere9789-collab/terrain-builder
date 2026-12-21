using System;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class VertexColors
{
	public static int[] Compute(double[] v, int[] t, StyleOptions o, ColorMode mode, double zmin, double zmax, ColorRamp? custom = null)
	{
		double[] v2 = v;
		StyleOptions o2 = o;
		int num = v2.Length / 3;
		ColorRamp ramp = custom ?? ColorRamp.Preset(o2.Ramp, zmin, zmax);
		double[] i = Derivatives.VertexNormals(v2, t);
		int[] res = new int[num];
		string cv = ColorVision.Effective(o2);
		ColorRamp slopeRamp = ((mode == ColorMode.Slope) ? SlopeStyling.RampFor(o2) : null);
		double[] curv = ((mode >= ColorMode.Curvature) ? Derivatives.LaplacianCurvature(v2, t) : null);
		double cmax = ((curv == null) ? 1.0 : Math.Max(1E-09, curv.Select(Math.Abs).Max()));
		Par.ForBlocks(num, 4096, delegate(long b0, long b1)
		{
			for (int j = (int)b0; j < b1; j++)
			{
				double nx = i[3 * j];
				double ny = i[3 * j + 1];
				double nz = i[3 * j + 2];
				double z = v2[3 * j + 2];
				ColorMode colorMode = mode;
				Rgb c;
				if ((uint)(colorMode - 5) <= 4u)
				{
					// the Laplacian is the mean of the neighbours minus the height: positive in a hollow. Convex ground (a ridge, a summit) is red and concave ground blue, as in the curvature maps and their legend (fix round U, QC-7 M-2: the colours were swapped)
					double num2 = -curv[j] / cmax;
					c = ((num2 >= 0.0) ? Rgb.Lerp(new Rgb(240, 240, 240), new Rgb(180, 40, 40), Math.Min(1.0, num2)) : Rgb.Lerp(new Rgb(240, 240, 240), new Rgb(40, 60, 190), Math.Min(1.0, -num2)));
				}
				else
				{
					c = Shade(o2, mode, ramp, slopeRamp, z, nx, ny, nz, zmin);
				}
				res[j] = ColorVision.Apply(c, cv).ToArgb();
			}
		});
		return res;
	}

	public static Rgb Shade(StyleOptions o, ColorMode mode, ColorRamp ramp, ColorRamp? slopeRamp, double z, double nx, double ny, double nz, double zmin)
	{
		switch (mode)
		{
		case ColorMode.Slope:
			return SlopeStyling.Color(nz, o, slopeRamp);
		case ColorMode.Aspect:
		{
			double num3 = Derivatives.AspectDegrees(nx, ny, nz);
			if (!double.IsNaN(num3))
			{
				return Hue(num3);
			}
			return new Rgb(200, 200, 200);
		}
		case ColorMode.Hillshade:
		{
			byte num4 = (byte)Math.Round(255.0 * Derivatives.Hillshade(nx, ny, nz, o.SunAzimuth, o.SunAltitude, o.HillshadeMulti));
			return new Rgb(num4, num4, num4);
		}
		default:
		{
			Rgb result = ((o.BandInterval > 0.0) ? ramp.Banded(z, o.BandInterval, zmin) : ramp.At(z));
			if (mode == ColorMode.HypsoHillshade)
			{
				double num = Derivatives.Hillshade(nx, ny, nz, o.SunAzimuth, o.SunAltitude, o.HillshadeMulti);
				double num2 = 1.0 - o.HillshadeStrength * (1.0 - Compat.Clamp(num / Math.Max(1E-09, Math.Sin(o.SunAltitude * Math.PI / 180.0)), 0.0, 1.0));
				result = new Rgb((byte)Compat.Clamp((double)(int)result.R * num2, 0.0, 255.0), (byte)Compat.Clamp((double)(int)result.G * num2, 0.0, 255.0), (byte)Compat.Clamp((double)(int)result.B * num2, 0.0, 255.0));
			}
			return result;
		}
		}
	}

	private static Rgb Hue(double deg)
	{
		double num = deg / 60.0;
		double num2 = 1.0 - Math.Abs(num % 2.0 - 1.0);
		double num3 = 0.0;
		double num4 = 0.0;
		double num5 = 0.0;
		switch ((int)num)
		{
		case 0:
			num5 = 0.0;
			num4 = num2;
			num3 = 1.0;
			break;
		case 1:
			num5 = 0.0;
			num4 = 1.0;
			num3 = num2;
			break;
		case 2:
			num5 = num2;
			num4 = 1.0;
			num3 = 0.0;
			break;
		case 3:
			num5 = 1.0;
			num4 = num2;
			num3 = 0.0;
			break;
		case 4:
			num5 = 1.0;
			num4 = 0.0;
			num3 = num2;
			break;
		default:
			num5 = num2;
			num4 = 0.0;
			num3 = 1.0;
			break;
		}
		return new Rgb((byte)(55.0 + 200.0 * num3), (byte)(55.0 + 200.0 * num4), (byte)(55.0 + 200.0 * num5));
	}
}
