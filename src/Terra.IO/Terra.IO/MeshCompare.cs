using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public static class MeshCompare
{
	public static double[] UsedVertices(MeshData m)
	{
		HashSet<int> hashSet = new HashSet<int>();
		List<double> list = new List<double>();
		int[] triangles = m.Triangles;
		foreach (int num in triangles)
		{
			if (hashSet.Add(num))
			{
				list.Add(m.Vertices[3 * num]);
				list.Add(m.Vertices[3 * num + 1]);
				list.Add(m.Vertices[3 * num + 2]);
			}
		}
		return list.ToArray();
	}

	public static double VertexDeviation(double[] a, double[] b)
	{
		if (a.Length == 0 && b.Length == 0)
		{
			return 0.0;
		}
		if (a.Length == 0 || b.Length == 0)
		{
			return double.PositiveInfinity;
		}
		double cell = CellSize(a);
		return Math.Max(OneWay(a, b, cell), OneWay(b, a, cell));
	}

	private static double CellSize(double[] p)
	{
		double num = double.MaxValue;
		double num2 = num;
		double num3 = num;
		double num4 = double.MinValue;
		double num5 = num4;
		double num6 = num4;
		int num7 = p.Length / 3;
		for (int i = 0; i < num7; i++)
		{
			num = Math.Min(num, p[3 * i]);
			num4 = Math.Max(num4, p[3 * i]);
			num2 = Math.Min(num2, p[3 * i + 1]);
			num5 = Math.Max(num5, p[3 * i + 1]);
			num3 = Math.Min(num3, p[3 * i + 2]);
			num6 = Math.Max(num6, p[3 * i + 2]);
		}
		double val = Compat.Cbrt(Math.Max(1E-12, (num4 - num) * (num5 - num2) * Math.Max(num6 - num3, 1E-09)) / (double)Math.Max(1, num7)) * 2.0;
		double num8 = Math.Max(num4 - num, Math.Max(num5 - num2, num6 - num3));
		return Math.Max(val, num8 / 1000.0 + 1E-12);
	}

	private static double OneWay(double[] p, double[] q, double cell)
	{
		Dictionary<(long, long, long), List<int>> dictionary = new Dictionary<(long, long, long), List<int>>();
		for (int i = 0; i < q.Length; i += 3)
		{
			(long, long, long) key = ((long)Math.Floor(q[i] / cell), (long)Math.Floor(q[i + 1] / cell), (long)Math.Floor(q[i + 2] / cell));
			if (!dictionary.TryGetValue(key, out var value))
			{
				value = (dictionary[key] = new List<int>());
			}
			value.Add(i);
		}
		double num = 0.0;
		for (int j = 0; j < p.Length; j += 3)
		{
			long num2 = (long)Math.Floor(p[j] / cell);
			long num3 = (long)Math.Floor(p[j + 1] / cell);
			long num4 = (long)Math.Floor(p[j + 2] / cell);
			double num5 = double.MaxValue;
			for (int k = 0; k <= 64 && (!(num5 < (double)(k - 1) * cell) || num5 == double.MaxValue); k++)
			{
				for (long num6 = num2 - k; num6 <= num2 + k; num6++)
				{
					for (long num7 = num3 - k; num7 <= num3 + k; num7++)
					{
						for (long num8 = num4 - k; num8 <= num4 + k; num8++)
						{
							if ((k > 0 && Math.Abs(num6 - num2) != k && Math.Abs(num7 - num3) != k && Math.Abs(num8 - num4) != k) || !dictionary.TryGetValue((num6, num7, num8), out var value2))
							{
								continue;
							}
							foreach (int item in value2)
							{
								double num9 = p[j] - q[item];
								double num10 = p[j + 1] - q[item + 1];
								double num11 = p[j + 2] - q[item + 2];
								num5 = Math.Min(num5, Math.Sqrt(num9 * num9 + num10 * num10 + num11 * num11));
							}
						}
					}
				}
			}
			if (num5 == double.MaxValue)
			{
				return double.PositiveInfinity;
			}
			num = Math.Max(num, num5);
		}
		return num;
	}

	public static double SurfaceArea(MeshData m)
	{
		double num = 0.0;
		double[] vertices = m.Vertices;
		int[] triangles = m.Triangles;
		for (int i = 0; i < triangles.Length; i += 3)
		{
			int num2 = triangles[i];
			int num3 = triangles[i + 1];
			int num4 = triangles[i + 2];
			double num5 = vertices[3 * num3] - vertices[3 * num2];
			double num6 = vertices[3 * num3 + 1] - vertices[3 * num2 + 1];
			double num7 = vertices[3 * num3 + 2] - vertices[3 * num2 + 2];
			double num8 = vertices[3 * num4] - vertices[3 * num2];
			double num9 = vertices[3 * num4 + 1] - vertices[3 * num2 + 1];
			double num10 = vertices[3 * num4 + 2] - vertices[3 * num2 + 2];
			double num11 = num6 * num10 - num7 * num9;
			double num12 = num7 * num8 - num5 * num10;
			double num13 = num5 * num9 - num6 * num8;
			num += 0.5 * Math.Sqrt(num11 * num11 + num12 * num12 + num13 * num13);
		}
		return num;
	}
}
