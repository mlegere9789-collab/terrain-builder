using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Style;

public static class RampAccessibility
{
	public static RampAccessibilityReport Check(ColorRamp ramp, int classes = 10, double passDeltaE = 5.0, double warnDeltaE = 2.3, CvdModel model = CvdModel.Machado2009, double severity = 1.0)
	{
		if (classes < 2)
		{
			throw new ArgumentOutOfRangeException("classes", "at least two classes");
		}
		double z0 = ramp.Stops[0].Elevation;
		IReadOnlyList<RampStop> stops = ramp.Stops;
		double elevation = stops[stops.Count - 1].Elevation;
		double w = (elevation - z0) / (double)classes;
		double[] array = (from i in Enumerable.Range(0, classes)
			select z0 + ((double)i + 0.5) * w).ToArray();
		Rgb[] array2 = array.Select(ramp.At).ToArray();
		List<RampConditionResult> list = new List<RampConditionResult> { Evaluate("normal", Deficiency.None, array, array2, w, passDeltaE, warnDeltaE, model, severity) };
		foreach (Deficiency item in ColorVisionSim.All)
		{
			list.Add(Evaluate(ColorVisionSim.Name(item), item, array, array2, w, passDeltaE, warnDeltaE, model, severity));
		}
		return new RampAccessibilityReport
		{
			RampName = ramp.Name,
			Classes = classes,
			Elevations = array,
			Colors = array2,
			Results = list,
			PassDeltaE = passDeltaE,
			WarnDeltaE = warnDeltaE
		};
	}

	private static RampConditionResult Evaluate(string name, Deficiency d, double[] zs, Rgb[] cols, double w, double pass, double warn, CvdModel model, double severity)
	{
		Rgb[] array = cols.Select((Rgb c) => ColorVisionSim.Simulate(c, d, severity, model)).ToArray();
		ColorSpaces.Lab[] array2 = array.Select(ColorSpaces.ToLab).ToArray();
		double num = double.MaxValue;
		double num2 = 0.0;
		int num3 = 0;
		for (int i = 0; i + 1 < array2.Length; i++)
		{
			double num4 = ColorSpaces.DeltaE2000(array2[i], array2[i + 1]);
			num2 += num4;
			if (num4 < num)
			{
				num = num4;
				num3 = i;
			}
		}
		bool flag = true;
		bool flag2 = true;
		for (int j = 0; j + 1 < array2.Length; j++)
		{
			if (array2[j + 1].L < array2[j].L - 1E-09)
			{
				flag = false;
			}
			if (array2[j + 1].L > array2[j].L + 1E-09)
			{
				flag2 = false;
			}
		}
		string verdict = ((num >= pass) ? "PASS" : ((num >= warn) ? "WARN" : "FAIL"));
		return new RampConditionResult(name, num, num2 / (double)(array2.Length - 1), num3, zs[num3], zs[num3 + 1], verdict, flag || flag2, array);
	}
}
