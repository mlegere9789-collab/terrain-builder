using System;
using Terra.Core;
using Terra.IO;

namespace Terra.Style;

public static class GridCurvature
{
	public readonly record struct Derivs(double P, double Q, double R, double S, double T);

	public static bool TryDerivatives(double[] z, int cols, int rows, int c, int r, double dx, double dy, CurvatureMethod method, out Derivs d)
	{
		d = default(Derivs);
		if (c < 1 || r < 1 || c >= cols - 1 || r >= rows - 1)
		{
			return false;
		}
		int num = r * cols + c;
		double num2 = z[num - cols - 1];
		double num3 = z[num - cols];
		double num4 = z[num - cols + 1];
		double num5 = z[num - 1];
		double num6 = z[num];
		double num7 = z[num + 1];
		double num8 = z[num + cols - 1];
		double num9 = z[num + cols];
		double num10 = z[num + cols + 1];
		if (!Compat.IsFinite(num2) || !Compat.IsFinite(num3) || !Compat.IsFinite(num4) || !Compat.IsFinite(num5) || !Compat.IsFinite(num6) || !Compat.IsFinite(num7) || !Compat.IsFinite(num8) || !Compat.IsFinite(num9) || !Compat.IsFinite(num10))
		{
			return false;
		}
		double s = (num4 + num8 - num2 - num10) / (4.0 * dx * dy);
		if (method == CurvatureMethod.ZevenbergenThorne)
		{
			d = new Derivs((num7 - num5) / (2.0 * dx), (num3 - num9) / (2.0 * dy), (num5 + num7 - 2.0 * num6) / (dx * dx), s, (num3 + num9 - 2.0 * num6) / (dy * dy));
		}
		else
		{
			d = new Derivs((num4 + num7 + num10 - num2 - num5 - num8) / (6.0 * dx), (num2 + num3 + num4 - num8 - num9 - num10) / (6.0 * dy), (num2 + num4 + num5 + num7 + num8 + num10 - 2.0 * (num3 + num6 + num9)) / (3.0 * dx * dx), s, (num2 + num3 + num4 + num8 + num9 + num10 - 2.0 * (num5 + num6 + num7)) / (3.0 * dy * dy));
		}
		return true;
	}

	public static double Value(Derivs d, CurvatureKind kind)
	{
		double p = d.P;
		double q = d.Q;
		double r = d.R;
		double s = d.S;
		double t = d.T;
		double num = p * p + q * q;
		double num2 = 1.0 + num;
		switch (kind)
		{
		case CurvatureKind.Profile:
			if (!(num < 1E-24))
			{
				return (0.0 - (p * p * r + 2.0 * p * q * s + q * q * t)) / (num * Math.Pow(num2, 1.5));
			}
			return 0.0;
		case CurvatureKind.Plan:
			if (!(num < 1E-24))
			{
				return (0.0 - (q * q * r - 2.0 * p * q * s + p * p * t)) / Math.Pow(num, 1.5);
			}
			return 0.0;
		case CurvatureKind.Tangential:
			if (!(num < 1E-24))
			{
				return (0.0 - (q * q * r - 2.0 * p * q * s + p * p * t)) / (num * Math.Sqrt(num2));
			}
			return 0.0;
		case CurvatureKind.Mean:
			return (0.0 - ((1.0 + q * q) * r - 2.0 * p * q * s + (1.0 + p * p) * t)) / (2.0 * Math.Pow(num2, 1.5));
		case CurvatureKind.Gaussian:
			return (r * t - s * s) / (num2 * num2);
		case CurvatureKind.Total:
			return 0.0 - (r + t);
		case CurvatureKind.MaxPrincipal:
		case CurvatureKind.MinPrincipal:
		{
			double num3 = (0.0 - ((1.0 + q * q) * r - 2.0 * p * q * s + (1.0 + p * p) * t)) / (2.0 * Math.Pow(num2, 1.5));
			double num4 = (r * t - s * s) / (num2 * num2);
			double num5 = Math.Sqrt(Math.Max(0.0, num3 * num3 - num4));
			if (kind != CurvatureKind.MaxPrincipal)
			{
				return num3 - num5;
			}
			return num3 + num5;
		}
		default:
			throw new ArgumentOutOfRangeException("kind");
		}
	}

	public static double[] Compute(double[] z, int cols, int rows, double dx, double dy, CurvatureKind kind, CurvatureMethod method = CurvatureMethod.ZevenbergenThorne)
	{
		if (z.LongLength != (long)cols * (long)rows)
		{
			throw new ArgumentException("size mismatch");
		}
		double[] array = new double[z.Length];
		Compat.Fill(array, double.NaN);
		for (int i = 1; i < rows - 1; i++)
		{
			for (int j = 1; j < cols - 1; j++)
			{
				if (TryDerivatives(z, cols, rows, j, i, dx, dy, method, out var d))
				{
					array[i * cols + j] = Value(d, kind);
				}
			}
		}
		return array;
	}

	public static double[] ToDouble(float[] z, float nodata)
	{
		double[] array = new double[z.Length];
		for (int i = 0; i < z.Length; i++)
		{
			array[i] = ((z[i] == nodata || float.IsNaN(z[i]) || float.IsInfinity(z[i])) ? double.NaN : ((double)z[i]));
		}
		return array;
	}

	public static (double[] values, GridWindow window) ComputeWindow(IElevationSource src, GridWindow want, CurvatureKind kind, CurvatureMethod method)
	{
		GridInfo info = src.Info;
		GridWindow gridWindow = new GridWindow(want.Col0 - 1, want.Row0 - 1, want.Cols + 2, want.Rows + 2).Intersect(info.Full);
		if (gridWindow.IsEmpty)
		{
			throw new TerraException(Messages.E130("curvature window outside the data"));
		}
		float[] array = new float[gridWindow.Count];
		src.Read(gridWindow, array);
		return (values: Compute(ToDouble(array, info.NoData), gridWindow.Cols, gridWindow.Rows, Math.Abs(info.Dx), Math.Abs(info.Dy), kind, method), window: gridWindow);
	}

	public static void WriteGeoTiff(string path, IElevationSource src, GridWindow window, CurvatureKind kind, CurvatureMethod method, string? credit = null)
	{
		GridInfo info = src.Info;
		(double[] values, GridWindow window) tuple = ComputeWindow(src, window, kind, method);
		double[] item = tuple.values;
		GridWindow item2 = tuple.window;
		GridWindow gridWindow = window.Intersect(info.Full);
		float[] array = new float[gridWindow.Count];
		for (int i = 0; i < gridWindow.Rows; i++)
		{
			for (int j = 0; j < gridWindow.Cols; j++)
			{
				double num = item[(gridWindow.Row0 + i - item2.Row0) * item2.Cols + (gridWindow.Col0 + j - item2.Col0)];
				array[i * gridWindow.Cols + j] = (Compat.IsFinite(num) ? ((float)num) : (-9999f));
			}
		}
		GridInfo info2 = new GridInfo(info.X(gridWindow.Col0), info.Y(gridWindow.Row0), info.Dx, info.Dy, gridWindow.Cols, gridWindow.Rows, -9999f, info.Horizontal, info.Vertical);
		GeoTiffWriter.Write(path, new ArraySource(info2, array), info2.Full, pixelIsArea: true, 0, credit);
	}
}
