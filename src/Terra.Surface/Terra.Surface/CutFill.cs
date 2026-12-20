using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class CutFill
{
	public static CutFillResult Compute(double[] verts, int[] tris, DesignSurface design, GridInfo? grid = null, GridWindow? window = null)
	{
		double cut = 0.0;
		double fill = 0.0;
		double cutA = 0.0;
		double fillA = 0.0;
		double num = 0.0;
		double num2 = 0.0;
		double cutC = 0.0;
		double fillC = 0.0;
		int cw = 0;
		int ch = 0;
		double[] cutMap = Array.Empty<double>();
		double[] fillMap = Array.Empty<double>();
		GridWindow valueOrDefault = window.GetValueOrDefault();
		if (grid.HasValue)
		{
			grid.GetValueOrDefault();
			if (window.HasValue)
			{
				GridWindow valueOrDefault2 = window.GetValueOrDefault();
				cw = Math.Max(0, valueOrDefault2.Cols - 1);
				ch = Math.Max(0, valueOrDefault2.Rows - 1);
				cutMap = new double[(long)cw * (long)ch];
				fillMap = new double[(long)cw * (long)ch];
			}
		}
		for (int i = 0; i < tris.Length; i += 3)
		{
			int num3 = tris[i];
			int num4 = tris[i + 1];
			int num5 = tris[i + 2];
			double num6 = verts[3 * num3];
			double num7 = verts[3 * num3 + 1];
			double num8 = verts[3 * num4];
			double num9 = verts[3 * num4 + 1];
			double num10 = verts[3 * num5];
			double num11 = verts[3 * num5 + 1];
			double num12 = (num8 - num6) * (num11 - num7) - (num9 - num7) * (num10 - num6);
			if (num12 == 0.0)
			{
				continue;
			}
			double num13 = Math.Abs(num12) / 2.0;
			num2 += num13;
			double num14 = verts[3 * num3 + 2];
			double num15 = verts[3 * num4 + 2];
			double num16 = verts[3 * num5 + 2];
			double tb = ((num15 - num14) * (num11 - num7) - (num16 - num14) * (num9 - num7)) / num12;
			double tc = ((num16 - num14) * (num8 - num6) - (num15 - num14) * (num10 - num6)) / num12;
			double ta = num14 - tb * num6 - tc * num7;
			List<(double, double)> tri = ((num12 > 0.0) ? new List<(double, double)>
			{
				(num6, num7),
				(num8, num9),
				(num10, num11)
			} : new List<(double, double)>
			{
				(num6, num7),
				(num10, num11),
				(num8, num9)
			});
			double triCovered = 0.0;
			design.Overlay(tri, delegate(List<(double x, double y)> poly, (double a, double b, double c) d)
			{
				double ka = ta - d.a;
				double kb = tb - d.b;
				double kc = tc - d.c;
				if (grid.HasValue)
				{
					GridInfo valueOrDefault3 = grid.GetValueOrDefault();
					if (window.HasValue)
					{
						GridWindow valueOrDefault4 = window.GetValueOrDefault();
						double num19 = poly.Min(((double x, double y) p) => p.x);
						double num20 = poly.Max(((double x, double y) p) => p.x);
						double num21 = poly.Min(((double x, double y) p) => p.y);
						double num22 = poly.Max(((double x, double y) p) => p.y);
						int val = (int)Math.Floor((num19 - valueOrDefault3.X0) / valueOrDefault3.Dx);
						int val2 = (int)Math.Floor((num20 - valueOrDefault3.X0) / valueOrDefault3.Dx);
						int val3 = (int)Math.Floor((num22 - valueOrDefault3.Y0) / valueOrDefault3.Dy);
						int val4 = (int)Math.Floor((num21 - valueOrDefault3.Y0) / valueOrDefault3.Dy);
						for (int j = Math.Max(val3, valueOrDefault4.Row0); j <= Math.Min(val4, valueOrDefault4.Row0 + ch - 1); j++)
						{
							for (int k = Math.Max(val, valueOrDefault4.Col0); k <= Math.Min(val2, valueOrDefault4.Col0 + cw - 1); k++)
							{
								double val5 = valueOrDefault3.X(k);
								double val6 = valueOrDefault3.X(k + 1);
								double val7 = valueOrDefault3.Y(j);
								double val8 = valueOrDefault3.Y(j + 1);
								List<(double, double)> list = CellLattice.ClipRect(poly, Math.Min(val5, val6), Math.Max(val5, val6), Math.Min(val8, val7), Math.Max(val8, val7));
								if (list.Count >= 3)
								{
									Integrate(list, ka, kb, kc, out var cut2, out var fill2, out var cutArea, out var fillArea, out var area);
									int num23 = (j - valueOrDefault4.Row0) * cw + (k - valueOrDefault4.Col0);
									cutMap[num23] += cut2;
									fillMap[num23] += fill2;
									AddK(ref cut, ref cutC, cut2);
									AddK(ref fill, ref fillC, fill2);
									cutA += cutArea;
									fillA += fillArea;
									triCovered += area;
								}
							}
						}
						return;
					}
				}
				Integrate(poly, ka, kb, kc, out var cut3, out var fill3, out var cutArea2, out var fillArea2, out var area2);
				AddK(ref cut, ref cutC, cut3);
				AddK(ref fill, ref fillC, fill3);
				cutA += cutArea2;
				fillA += fillArea2;
				triCovered += area2;
			});
			num += triCovered;
		}
		return new CutFillResult(cut, fill, fill - cut, cutA, fillA, num, Math.Max(0.0, num2 - num), valueOrDefault, cutMap, fillMap, design.Label);
		static void AddK(ref double sum, ref double comp, double x)
		{
			double num17 = x - comp;
			double num18 = sum + num17;
			comp = num18 - sum - num17;
			sum = num18;
		}
	}

	private static void Integrate(List<(double x, double y)> poly, double ka, double kb, double kc, out double cut, out double fill, out double cutArea, out double fillArea, out double area)
	{
		cut = (fill = (cutArea = (fillArea = (area = 0.0))));
		for (int i = 1; i + 1 < poly.Count; i++)
		{
			(double, double) tuple = poly[0];
			(double, double) tuple2 = poly[i];
			(double, double) tuple3 = poly[i + 1];
			double num = Math.Abs((tuple2.Item1 - tuple.Item1) * (tuple3.Item2 - tuple.Item2) - (tuple2.Item2 - tuple.Item2) * (tuple3.Item1 - tuple.Item1)) / 2.0;
			if (num != 0.0)
			{
				double d = ka + kb * tuple.Item1 + kc * tuple.Item2;
				double d2 = ka + kb * tuple2.Item1 + kc * tuple2.Item2;
				double d3 = ka + kb * tuple3.Item1 + kc * tuple3.Item2;
				area += num;
				TriangleParts(num, d, d2, d3, out var pos, out var neg, out var posArea, out var negArea);
				cut += pos;
				fill += neg;
				cutArea += posArea;
				fillArea += negArea;
			}
		}
	}

	internal static void TriangleParts(double A, double d0, double d1, double d2, out double pos, out double neg, out double posArea, out double negArea)
	{
		double num = A * (d0 + d1 + d2) / 3.0;
		if (d0 >= 0.0 && d1 >= 0.0 && d2 >= 0.0)
		{
			pos = num;
			neg = 0.0;
			posArea = ((d0 + d1 + d2 > 0.0) ? A : 0.0);
			negArea = 0.0;
			return;
		}
		if (d0 <= 0.0 && d1 <= 0.0 && d2 <= 0.0)
		{
			pos = 0.0;
			neg = 0.0 - num;
			posArea = 0.0;
			negArea = ((d0 + d1 + d2 < 0.0) ? A : 0.0);
			return;
		}
		double num2;
		double num3;
		double num4;
		if (d0 > 0.0 != d1 > 0.0 && d0 > 0.0 != d2 > 0.0)
		{
			num2 = d0;
			num3 = d1;
			num4 = d2;
		}
		else if (d1 > 0.0 != d0 > 0.0 && d1 > 0.0 != d2 > 0.0)
		{
			num2 = d1;
			num3 = d0;
			num4 = d2;
		}
		else
		{
			num2 = d2;
			num3 = d0;
			num4 = d1;
		}
		double num5 = A * num2 * num2 / ((num2 - num3) * (num2 - num4));
		double num6 = num5 * num2 / 3.0;
		double num7 = num - num6;
		double num8 = A - num5;
		if (num2 > 0.0)
		{
			pos = num6;
			posArea = num5;
			neg = 0.0 - num7;
			negArea = num8;
		}
		else
		{
			neg = 0.0 - num6;
			negArea = num5;
			pos = num7;
			posArea = num8;
		}
	}

	public static CutFillResult ComputePlane(SurfaceResult terrain, double level, GridInfo? grid = null, GridWindow? window = null)
	{
		return Compute(terrain.Vertices, terrain.Triangles, DesignSurface.Plane(level), grid, window);
	}
}
