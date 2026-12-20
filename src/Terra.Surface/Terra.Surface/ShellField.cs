using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Surface;

public sealed class ShellField
{
	public static readonly int[] Schedule = new int[6] { 0, 2, 8, 32, 128, 512 };

	public double Thickness { get; }

	public double Exaggeration { get; }

	public int Iterations { get; }

	public double MaxAngleDegrees { get; }

	public IReadOnlyList<double[]> Normals { get; }

	private ShellField(double t, double e, int it, double ang, IReadOnlyList<double[]> n)
	{
		Thickness = t;
		Exaggeration = e;
		Iterations = it;
		MaxAngleDegrees = ang;
		Normals = n;
	}

	public static ShellField Build(IReadOnlyList<SurfaceResult> tops, double thickness, double exaggeration)
	{
		if (!(exaggeration > 0.0) || !Compat.IsFinite(exaggeration))
		{
			exaggeration = 1.0;
		}
		Dictionary<(double, double, double), int> dictionary = new Dictionary<(double, double, double), int>();
		List<double> list = new List<double>();
		int[][] array = new int[tops.Count][];
		for (int i = 0; i < tops.Count; i++)
		{
			double[] vertices = tops[i].Vertices;
			int[] array2 = (array[i] = new int[vertices.Length / 3]);
			for (int j = 0; j < array2.Length; j++)
			{
				(double, double, double) key = (vertices[3 * j], vertices[3 * j + 1], vertices[3 * j + 2]);
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = list.Count / 3);
					list.Add(vertices[3 * j]);
					list.Add(vertices[3 * j + 1]);
					list.Add(exaggeration * vertices[3 * j + 2]);
				}
				array2[j] = value;
			}
		}
		double[] array3 = list.ToArray();
		int num2 = array3.Length / 3;
		List<int> list2 = new List<int>();
		for (int k = 0; k < tops.Count; k++)
		{
			int[] triangles = tops[k].Triangles;
			for (int l = 0; l < triangles.Length; l++)
			{
				list2.Add(array[k][triangles[l]]);
			}
		}
		int[] t = list2.ToArray();
		double[] array4 = Accumulate(array3, t, num2);
		Normalize(array4);
		double[] array5 = null;
		int it = 0;
		double num3 = 0.0;
		for (int m = 0; m < Schedule.Length; m++)
		{
			Cancel.Poll();
			double[] array6 = Smooth(array4, t, num2, Schedule[m]);
			if (!Folds(array3, t, array6, thickness))
			{
				array5 = array6;
				it = Schedule[m];
				break;
			}
		}
		if (array5 == null)
		{
			throw new TerraException(ShellMessages.E232(thickness));
		}
		for (int n = 0; n < num2; n++)
		{
			double val = array4[3 * n] * array5[3 * n] + array4[3 * n + 1] * array5[3 * n + 1] + array4[3 * n + 2] * array5[3 * n + 2];
			num3 = Math.Max(num3, Math.Acos(Math.Max(-1.0, Math.Min(1.0, val))) * 180.0 / Math.PI);
		}
		List<double[]> list3 = new List<double[]>();
		for (int num4 = 0; num4 < tops.Count; num4++)
		{
			int[] array7 = array[num4];
			double[] array8 = new double[3 * array7.Length];
			for (int num5 = 0; num5 < array7.Length; num5++)
			{
				array8[3 * num5] = array5[3 * array7[num5]];
				array8[3 * num5 + 1] = array5[3 * array7[num5] + 1];
				array8[3 * num5 + 2] = array5[3 * array7[num5] + 2];
			}
			list3.Add(array8);
		}
		return new ShellField(thickness, exaggeration, it, num3, list3);
	}

	private static double[] Accumulate(double[] P, int[] T, int n)
	{
		double[] array = new double[3 * n];
		for (int i = 0; i < T.Length; i += 3)
		{
			int num = T[i];
			int num2 = T[i + 1];
			int num3 = T[i + 2];
			double num4 = P[3 * num2] - P[3 * num];
			double num5 = P[3 * num2 + 1] - P[3 * num + 1];
			double num6 = P[3 * num2 + 2] - P[3 * num + 2];
			double num7 = P[3 * num3] - P[3 * num];
			double num8 = P[3 * num3 + 1] - P[3 * num + 1];
			double num9 = P[3 * num3 + 2] - P[3 * num + 2];
			double num10 = num5 * num9 - num6 * num8;
			double num11 = num6 * num7 - num4 * num9;
			double num12 = num4 * num8 - num5 * num7;
			int[] array2 = new int[3] { num, num2, num3 };
			foreach (int num13 in array2)
			{
				array[3 * num13] += num10;
				array[3 * num13 + 1] += num11;
				array[3 * num13 + 2] += num12;
			}
		}
		return array;
	}

	private static void Normalize(double[] a)
	{
		for (int i = 0; i < a.Length; i += 3)
		{
			double num = Math.Sqrt(a[i] * a[i] + a[i + 1] * a[i + 1] + a[i + 2] * a[i + 2]);
			if (num > 0.0)
			{
				a[i] /= num;
				a[i + 1] /= num;
				a[i + 2] /= num;
			}
			else
			{
				a[i] = 0.0;
				a[i + 1] = 0.0;
				a[i + 2] = 1.0;
			}
		}
	}

	private static double[] Smooth(double[] exact, int[] T, int n, int passes)
	{
		if (passes == 0)
		{
			return exact;
		}
		double[] array = (double[])exact.Clone();
		double[] array2 = new double[array.Length];
		for (int i = 0; i < passes; i++)
		{
			if ((i & 7) == 0)
			{
				Cancel.Poll();
			}
			Array.Copy(array, array2, array.Length);
			for (int j = 0; j < T.Length; j += 3)
			{
				int num = T[j];
				int num2 = T[j + 1];
				int num3 = T[j + 2];
				array2[3 * num] += array[3 * num2] + array[3 * num3];
				array2[3 * num + 1] += array[3 * num2 + 1] + array[3 * num3 + 1];
				array2[3 * num + 2] += array[3 * num2 + 2] + array[3 * num3 + 2];
				array2[3 * num2] += array[3 * num] + array[3 * num3];
				array2[3 * num2 + 1] += array[3 * num + 1] + array[3 * num3 + 1];
				array2[3 * num2 + 2] += array[3 * num + 2] + array[3 * num3 + 2];
				array2[3 * num3] += array[3 * num] + array[3 * num2];
				array2[3 * num3 + 1] += array[3 * num + 1] + array[3 * num2 + 1];
				array2[3 * num3 + 2] += array[3 * num + 2] + array[3 * num2 + 2];
			}
			Normalize(array2);
			double[] array3 = array2;
			array2 = array;
			array = array3;
		}
		return array;
	}

	private static bool Folds(double[] P, int[] T, double[] N, double t)
	{
		for (int i = 0; i < T.Length; i += 3)
		{
			int a = T[i];
			int b = T[i + 1];
			int c = T[i + 2];
			double x = 0.0;
			double y = 0.0;
			double z = 0.0;
			double x2 = 0.0;
			double y2 = 0.0;
			double z2 = 0.0;
			Cross(P, a, b, c, 0.0, null, ref x, ref y, ref z);
			Cross(P, a, b, c, t, N, ref x2, ref y2, ref z2);
			if (x * x2 + y * y2 + z * z2 <= 0.0)
			{
				return true;
			}
		}
		return false;
	}

	private static void Cross(double[] P, int a, int b, int c, double t, double[]? N, ref double x, ref double y, ref double z)
	{
		double num = P[3 * a];
		double num2 = P[3 * a + 1];
		double num3 = P[3 * a + 2];
		double num4 = P[3 * b];
		double num5 = P[3 * b + 1];
		double num6 = P[3 * b + 2];
		double num7 = P[3 * c];
		double num8 = P[3 * c + 1];
		double num9 = P[3 * c + 2];
		if (N != null)
		{
			num -= t * N[3 * a];
			num2 -= t * N[3 * a + 1];
			num3 -= t * N[3 * a + 2];
			num4 -= t * N[3 * b];
			num5 -= t * N[3 * b + 1];
			num6 -= t * N[3 * b + 2];
			num7 -= t * N[3 * c];
			num8 -= t * N[3 * c + 1];
			num9 -= t * N[3 * c + 2];
		}
		double num10 = num4 - num;
		double num11 = num5 - num2;
		double num12 = num6 - num3;
		double num13 = num7 - num;
		double num14 = num8 - num2;
		double num15 = num9 - num3;
		x = num11 * num15 - num12 * num14;
		y = num12 * num13 - num10 * num15;
		z = num10 * num14 - num11 * num13;
	}

	public string Describe()
	{
		return string.Format(CultureInfo.InvariantCulture, "parallel offset along {0}vertex normals, thickness {1:R} m (model space, exaggeration {2:R}){3}", (Iterations == 0) ? "exact " : "", Thickness, Exaggeration, (Iterations == 0) ? "" : System.FormattableString.Invariant($"; the exact normals fold at this thickness on this terrain, so they were smoothed with {Iterations} averaging passes (largest change {MaxAngleDegrees:F1} degrees)"));
	}
}
