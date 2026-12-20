using System.Collections.Generic;

namespace Terra.Style;

public sealed class PerceptualRamp : ColorRamp
{
	public RampInterpolation Space { get; }

	public PerceptualRamp(string name, RampInterpolation space, IEnumerable<RampStop> stops)
		: base(name, stops)
	{
		Space = space;
	}

	public override Rgb At(double z)
	{
		if (double.IsNaN(z))
		{
			return base.Stops[0].Color;
		}
		if (z <= base.Stops[0].Elevation)
		{
			return base.Stops[0].Color;
		}
		IReadOnlyList<RampStop> stops = base.Stops;
		if (z >= stops[stops.Count - 1].Elevation)
		{
			IReadOnlyList<RampStop> stops2 = base.Stops;
			return stops2[stops2.Count - 1].Color;
		}
		int i;
		for (i = 0; i + 1 < base.Stops.Count && base.Stops[i + 1].Elevation <= z; i++)
		{
		}
		RampStop rampStop = base.Stops[i];
		if (rampStop.Elevation == z)
		{
			return rampStop.Color;
		}
		RampStop rampStop2 = base.Stops[i + 1];
		return Mix(rampStop.Color, rampStop2.Color, (z - rampStop.Elevation) / (rampStop2.Elevation - rampStop.Elevation));
	}

	public Rgb Mix(Rgb a, Rgb b, double t)
	{
		switch (Space)
		{
		case RampInterpolation.LinearRgb:
			var (num, num2, num3) = ColorSpaces.ToLinear(a);
			var (num4, num5, num6) = ColorSpaces.ToLinear(b);
			return ColorSpaces.FromLinear(num + (num4 - num) * t, num2 + (num5 - num2) * t, num3 + (num6 - num3) * t);
		case RampInterpolation.Lab:
		{
			ColorSpaces.Lab lab3 = ColorSpaces.ToLab(a);
			ColorSpaces.Lab lab4 = ColorSpaces.ToLab(b);
			return ColorSpaces.FromLab(new ColorSpaces.Lab(lab3.L + (lab4.L - lab3.L) * t, lab3.A + (lab4.A - lab3.A) * t, lab3.B + (lab4.B - lab3.B) * t));
		}
		case RampInterpolation.Oklab:
		{
			ColorSpaces.Lab lab = ColorSpaces.ToOklab(a);
			ColorSpaces.Lab lab2 = ColorSpaces.ToOklab(b);
			return ColorSpaces.FromOklab(new ColorSpaces.Lab(lab.L + (lab2.L - lab.L) * t, lab.A + (lab2.A - lab.A) * t, lab.B + (lab2.B - lab.B) * t));
		}
		default:
			return Rgb.Lerp(a, b, t);
		}
	}
}
