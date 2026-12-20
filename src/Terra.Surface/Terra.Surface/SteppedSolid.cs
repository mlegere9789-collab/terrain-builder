using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class SteppedSolid
{
	public static SolidResult Build(SurfaceResult top, SolidOptions opt, double baseZ, List<int> loop, BuildLog log)
	{
		double[] vertices = top.Vertices;
		int[] triangles = top.Triangles;
		SteppedPlan plan = SteppedPlan.Build(vertices, triangles, loop, baseZ, opt.Extras.LayerThickness, opt.Extras.StepMinThickness);
		CellLattice lat = plan.Lattice;
		int nx = lat.NX;
		int ny = lat.NY;
		MeshAssembler k = new MeshAssembler(vertices, triangles);
		Dictionary<(int, int), double[]> cache = new Dictionary<(int, int), double[]>();
		Dictionary<(double, double), double> topZ = new Dictionary<(double, double), double>();
		foreach (int item9 in loop)
		{
			topZ[(vertices[3 * item9], vertices[3 * item9 + 1])] = vertices[3 * item9 + 2];
		}
		for (int l = 0; l < nx; l++)
		{
			for (int m = 0; m < ny; m++)
			{
				if (lat.Covered[l, m])
				{
					double z = plan.FloorZ(plan.Level[l, m]);
					int a = k.Vertex(lat.Xs[l], lat.Ys[m], z);
					int c = k.Vertex(lat.Xs[l + 1], lat.Ys[m], z);
					int num = k.Vertex(lat.Xs[l + 1], lat.Ys[m + 1], z);
					int b = k.Vertex(lat.Xs[l], lat.Ys[m + 1], z);
					k.Triangle(a, num, c);
					k.Triangle(a, b, num);
				}
			}
		}
		int num2 = 0;
		int walls = 0;
		for (int n = 0; n < nx; n++)
		{
			for (int num3 = 0; num3 < ny; num3++)
			{
				if (!lat.Covered[n, num3])
				{
					continue;
				}
				double f = plan.FloorZ(plan.Level[n, num3]);
				if (Cov(n + 1, num3))
				{
					double num4 = plan.FloorZ(plan.Level[n + 1, num3]);
					if (f != num4)
					{
						int pi2 = n + 1;
						int pj2 = num3;
						int qi2 = n + 1;
						int qj2 = num3 + 1;
						double lo2 = Math.Min(f, num4);
						double hi2 = Math.Max(f, num4);
						(int, int, int) tuple = ((f > num4) ? (-1, 0, 0) : (1, 0, 0));
						Riser(pi2, pj2, qi2, qj2, lo2, hi2, (tuple.Item1, tuple.Item2, tuple.Item3));
						num2++;
					}
				}
				if (Cov(n, num3 + 1))
				{
					double num5 = plan.FloorZ(plan.Level[n, num3 + 1]);
					if (f != num5)
					{
						int pi3 = n;
						int pj3 = num3 + 1;
						int qi3 = n + 1;
						int qj3 = num3 + 1;
						double lo3 = Math.Min(f, num5);
						double hi3 = Math.Max(f, num5);
						(int, int, int) tuple = ((f > num5) ? (0, -1, 0) : (0, 1, 0));
						Riser(pi3, pj3, qi3, qj3, lo3, hi3, (tuple.Item1, tuple.Item2, tuple.Item3));
						num2++;
					}
				}
				if (!Cov(n, num3 - 1))
				{
					Wall(n, num3, n + 1, num3, (0.0, -1.0, 0.0));
				}
				if (!Cov(n + 1, num3))
				{
					Wall(n + 1, num3, n + 1, num3 + 1, (1.0, 0.0, 0.0));
				}
				if (!Cov(n, num3 + 1))
				{
					Wall(n, num3 + 1, n + 1, num3 + 1, (0.0, 1.0, 0.0));
				}
				if (!Cov(n - 1, num3))
				{
					Wall(n, num3, n, num3 + 1, (-1.0, 0.0, 0.0));
				}
				void Wall(int pi, int pj, int qi, int qj, (double, double, double) outward)
				{
					double item = lat.Xs[pi];
					double item2 = lat.Ys[pj];
					double item3 = lat.Xs[qi];
					double item4 = lat.Ys[qj];
					double num9 = topZ[(item, item2)];
					double num10 = topZ[(item3, item4)];
					List<(double, double, double)> list = new List<(double, double, double)>
					{
						(item, item2, num9),
						(item3, item4, num10)
					};
					foreach (double item10 in LA(qi, qj).Reverse())
					{
						if (item10 > f && item10 < num10)
						{
							list.Add((item3, item4, item10));
						}
					}
					list.Add((item3, item4, f));
					list.Add((item, item2, f));
					double[] array = LA(pi, pj);
					foreach (double num12 in array)
					{
						if (num12 > f && num12 < num9)
						{
							list.Add((item, item2, num12));
						}
					}
					k.Polygon(list, outward);
					walls++;
				}
			}
		}
		int num6 = 0;
		int[,] level = plan.Level;
		foreach (int val in level)
		{
			num6 = Math.Max(num6, val);
		}
		log.Add("solid", $"base=STEPPED sheet={plan.Sheet} minThickness={plan.MinThickness} baseZ={baseZ} levels=0..{num6} risers={num2} walls={walls} checkerboardAdjustments={plan.Adjustments} faces={k.TriangleCount}");
		return new SolidResult(k.Vertices, k.Triangles, baseZ, triangles.Length / 3, vertices.Length / 3, log, "STEPPED");
		bool Cov(int i, int j)
		{
			if (i >= 0 && j >= 0 && i < nx && j < ny)
			{
				return lat.Covered[i, j];
			}
			return false;
		}
		double[] LA(int i, int j)
		{
			if (!cache.TryGetValue((i, j), out double[] value))
			{
				value = (cache[(i, j)] = LevelsAt(i, j));
			}
			return value;
		}
		double[] LevelsAt(int i, int j)
		{
			SortedSet<double> sortedSet = new SortedSet<double>();
			(int, int)[] array2 = new(int, int)[4]
			{
				(i - 1, j - 1),
				(i, j - 1),
				(i, j),
				(i - 1, j)
			};
			for (int num13 = 0; num13 < array2.Length; num13++)
			{
				var (num14, num15) = array2[num13];
				if (Cov(num14, num15))
				{
					sortedSet.Add(plan.FloorZ(plan.Level[num14, num15]));
				}
			}
			return sortedSet.ToArray();
		}
		void Riser(int pi, int pj, int qi, int qj, double lo, double hi, (double, double, double) outward)
		{
			double item5 = lat.Xs[pi];
			double item6 = lat.Ys[pj];
			double item7 = lat.Xs[qi];
			double item8 = lat.Ys[qj];
			List<(double, double, double)> list2 = new List<(double, double, double)>
			{
				(item5, item6, lo),
				(item7, item8, lo)
			};
			double[] array4 = LA(qi, qj);
			foreach (double num17 in array4)
			{
				if (num17 > lo && num17 < hi)
				{
					list2.Add((item7, item8, num17));
				}
			}
			list2.Add((item7, item8, hi));
			list2.Add((item5, item6, hi));
			foreach (double item11 in LA(pi, pj).Reverse())
			{
				if (item11 > lo && item11 < hi)
				{
					list2.Add((item5, item6, item11));
				}
			}
			k.Polygon(list2, outward);
		}
	}
}
