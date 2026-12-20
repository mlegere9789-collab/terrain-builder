using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class SlopeStyling
{
	public static readonly Rgb[] ClassColors = new Rgb[6]
	{
		new Rgb(230, 240, 200),
		new Rgb(250, 230, 130),
		new Rgb(240, 160, 70),
		new Rgb(210, 70, 50),
		new Rgb(120, 20, 60),
		new Rgb(60, 0, 40)
	};

	public static double Percent(double nz)
	{
		nz = Compat.Clamp(nz, -1.0, 1.0);
		if (nz <= 0.0)
		{
			return double.PositiveInfinity;
		}
		return 100.0 * Math.Sqrt(Math.Max(0.0, 1.0 - nz * nz)) / nz;
	}

	public static double Value(double nz, SlopeUnit unit)
	{
		if (unit != SlopeUnit.Percent)
		{
			return Derivatives.SlopeDegrees(nz);
		}
		return Percent(nz);
	}

	public static double ToPercent(double degrees)
	{
		return 100.0 * Math.Tan(degrees * Math.PI / 180.0);
	}

	public static double ToDegrees(double percent)
	{
		return Math.Atan(percent / 100.0) * 180.0 / Math.PI;
	}

	public static double[] Thresholds(StyleOptions o)
	{
		if (o.SlopeUnit != SlopeUnit.Percent)
		{
			return o.SlopeThresholds;
		}
		return o.SlopeThresholdsPercent;
	}

	public static string UnitText(SlopeUnit u)
	{
		if (u != SlopeUnit.Percent)
		{
			return "degrees";
		}
		return "%";
	}

	public static Rgb ClassColor(double value, double[] thresholds)
	{
		int num = 0;
		foreach (double item in thresholds.OrderBy((double x) => x))
		{
			if (value >= item)
			{
				num++;
			}
		}
		return ClassColors[Math.Min(num, ClassColors.Length - 1)];
	}

	public static ColorRamp? RampFor(StyleOptions o)
	{
		if (string.IsNullOrWhiteSpace(o.SlopeRampJson))
		{
			return null;
		}
		double zmax = ((o.SlopeUnit == SlopeUnit.Percent) ? 100 : 90);
		return RampDefinition.FromJson(o.SlopeRampJson).ToRamp(0.0, zmax);
	}

	public static Rgb Color(double nz, StyleOptions o, ColorRamp? ramp)
	{
		double num = Value(nz, o.SlopeUnit);
		if (ramp != null)
		{
			double z;
			if (!double.IsInfinity(num))
			{
				z = num;
			}
			else
			{
				IReadOnlyList<RampStop> stops = ramp.Stops;
				z = stops[stops.Count - 1].Elevation;
			}
			return ramp.At(z);
		}
		return ClassColor(num, Thresholds(o));
	}

	public static RampDefinition ClassRamp(double[] thresholds, SlopeUnit unit)
	{
		double[] array = thresholds.OrderBy((double x) => x).ToArray();
		double at = Math.Max((unit == SlopeUnit.Percent) ? 1000 : 90, ((array.Length == 0) ? 0.0 : array[^1]) + 1.0);
		RampDefinition rampDefinition = new RampDefinition("Slope classes (" + UnitText(unit) + ")", RampPositionMode.Absolute, RampInterpolation.Rgb, new RampStopDef[1]
		{
			new RampStopDef(0.0, ClassColors[0].Hex)
		});
		for (int i = 0; i < array.Length; i++)
		{
			rampDefinition = rampDefinition.WithHardStep(array[i], ClassColors[Math.Min(i, ClassColors.Length - 1)].Hex, ClassColors[Math.Min(i + 1, ClassColors.Length - 1)].Hex);
		}
		return rampDefinition.WithStop(at, ClassColors[Math.Min(array.Length, ClassColors.Length - 1)].Hex);
	}

	public static string[] ClassLabels(double[] thresholds, SlopeUnit unit)
	{
		double[] array = thresholds.OrderBy((double x) => x).ToArray();
		string value = ((unit == SlopeUnit.Percent) ? " %" : " deg");
		List<string> list = new List<string>();
		for (int i = 0; i <= array.Length; i++)
		{
			list.Add((i == 0) ? ((array.Length == 0) ? "all" : System.FormattableString.Invariant($"< {array[0]:0.##}{value}")) : ((i == array.Length) ? System.FormattableString.Invariant($">= {array[^1]:0.##}{value}") : System.FormattableString.Invariant($"{array[i - 1]:0.##} to < {array[i]:0.##}{value}")));
		}
		return list.ToArray();
	}
}
