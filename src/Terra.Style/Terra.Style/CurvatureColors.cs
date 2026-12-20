using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Surface;

namespace Terra.Style;

public static class CurvatureColors
{
	public static readonly Rgb Neutral = new Rgb(240, 240, 240);

	public static readonly Rgb Convex = new Rgb(180, 40, 40);

	public static readonly Rgb Concave = new Rgb(40, 60, 190);

	public static readonly Rgb NoValue = new Rgb(200, 200, 200);

	public static double Scale(IEnumerable<double> values, double clipPercentile)
	{
		double[] array = (from x in values.Where(Compat.IsFinite).Select(Math.Abs)
			orderby x
			select x).ToArray();
		if (array.Length == 0)
		{
			return 1E-09;
		}
		double num = Compat.Clamp(clipPercentile, 50.0, 100.0) / 100.0;
		int val = (int)Math.Min(array.Length - 1, Math.Ceiling(num * (double)array.Length) - 1.0);
		return Math.Max(1E-09, array[Math.Max(0, val)]);
	}

	public static Rgb Map(double k, double scale)
	{
		if (!Compat.IsFinite(k))
		{
			return NoValue;
		}
		double num = Compat.Clamp(k / scale, -1.0, 1.0);
		if (!(num >= 0.0))
		{
			return Rgb.Lerp(Neutral, Concave, 0.0 - num);
		}
		return Rgb.Lerp(Neutral, Convex, num);
	}

	public static int[] ForSurface(SurfaceResult top, IElevationSource src, CurvatureOptions o, string colorVision = "off")
	{
		GridInfo info = src.Info;
		(double[] values, GridWindow window) tuple = GridCurvature.ComputeWindow(src, top.Window, o.Kind, o.Method);
		double[] item = tuple.values;
		GridWindow item2 = tuple.window;
		double[] array = new double[top.VertexCount];
		for (int i = 0; i < array.Length; i++)
		{
			int num = (int)Math.Round((top.Vertices[3 * i] - info.X0) / info.Dx);
			int num2 = (int)Math.Round((top.Vertices[3 * i + 1] - info.Y0) / info.Dy);
			int num3 = num - item2.Col0;
			int num4 = num2 - item2.Row0;
			array[i] = ((num3 >= 0 && num4 >= 0 && num3 < item2.Cols && num4 < item2.Rows) ? item[num4 * item2.Cols + num3] : double.NaN);
		}
		double scale = Scale(array, o.ClipPercentile);
		int[] array2 = new int[array.Length];
		for (int j = 0; j < array2.Length; j++)
		{
			array2[j] = ColorVision.Apply(Map(array[j], scale), colorVision).ToArgb();
		}
		return array2;
	}
}
