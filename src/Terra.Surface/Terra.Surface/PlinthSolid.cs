using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class PlinthSolid
{
	public static SolidResult BuildCleanFlat(SurfaceResult top, double baseZ, List<int> loop, BuildLog log)
	{
		double[] vertices = top.Vertices;
		int[] triangles = top.Triangles;
		MeshAssembler meshAssembler = new MeshAssembler(vertices, triangles);
		List<(int, int)> list = StraightRuns(vertices, loop);
		List<(double, double, double)> list2 = new List<(double, double, double)>();
		foreach (var item3 in list)
		{
			int item = item3.Item1;
			int item2 = item3.Item2;
			List<(double, double, double)> list3 = new List<(double, double, double)>();
			for (int i = item; i <= item2; i++)
			{
				int num = loop[i % loop.Count];
				list3.Add((vertices[3 * num], vertices[3 * num + 1], vertices[3 * num + 2]));
			}
			(double, double, double) a = list3[0];
			(double, double, double) b = list3[list3.Count - 1];
			List<(double, double, double)> ring = new List<(double, double, double)>(list3)
			{
				(b.Item1, b.Item2, baseZ),
				(a.Item1, a.Item2, baseZ)
			};
			meshAssembler.Polygon(ring, Outward(a, b));
			list2.Add((a.Item1, a.Item2, baseZ));
		}
		meshAssembler.Polygon(list2, (x: 0.0, y: 0.0, z: -1.0));
		log.Add("solid", $"base=FLAT cleanWalls=on runs={list.Count} faces={meshAssembler.TriangleCount}");
		return new SolidResult(meshAssembler.Vertices, meshAssembler.Triangles, baseZ, triangles.Length / 3, vertices.Length / 3, log, "FLAT");
	}

	private static (double, double, double) Outward((double x, double y, double z) a, (double x, double y, double z) b)
	{
		return (b.y - a.y, 0.0 - (b.x - a.x), 0.0);
	}

	private static List<(int s, int e)> StraightRuns(double[] v, List<int> loop)
	{
		List<int> loop2 = loop;
		double[] v2 = v;
		int i = loop2.Count;
		List<int> list = new List<int>();
		for (int j = 0; j < i; j++)
		{
			if (Corner(j))
			{
				list.Add(j);
			}
		}
		List<(int, int)> list2 = new List<(int, int)>();
		for (int l = 0; l < list.Count; l++)
		{
			int item = list[l];
			int item2 = ((l + 1 < list.Count) ? list[l + 1] : (list[0] + i));
			list2.Add((item, item2));
		}
		return list2;
		bool Corner(int k)
		{
			int num = loop2[(k + i - 1) % i];
			int num2 = loop2[k % i];
			int num3 = loop2[(k + 1) % i];
			return (v2[3 * num2] - v2[3 * num]) * (v2[3 * num3 + 1] - v2[3 * num2 + 1]) - (v2[3 * num2 + 1] - v2[3 * num + 1]) * (v2[3 * num3] - v2[3 * num2]) != 0.0;
		}
	}

	public static SolidResult Build(SurfaceResult top, SolidOptions opt, double baseZ, List<int> loop, BuildLog log)
	{
		double plinthWidth = opt.PlinthWidth;
		double plinthHeight = opt.PlinthHeight;
		if (!(plinthWidth >= 0.0) || !(plinthWidth <= 100.0) || !Compat.IsFinite(plinthWidth))
		{
			throw new TerraException(SolidMessages.E781($"width {plinthWidth}"));
		}
		if (!(plinthHeight > 0.0) || !Compat.IsFinite(plinthHeight))
		{
			throw new TerraException(SolidMessages.E781($"height {plinthHeight}"));
		}
		double[] v = top.Vertices;
		int[] triangles = top.Triangles;
		double zp = baseZ + plinthHeight;
		double num = double.MaxValue;
		foreach (int item7 in loop)
		{
			num = Math.Min(num, v[3 * item7 + 2]);
		}
		if (!(zp < num))
		{
			throw new TerraException(SolidMessages.E780(zp, num));
		}
		if (plinthWidth == 0.0)
		{
			throw new TerraException(SolidMessages.E781("width 0 leaves no border; use the flat base"));
		}
		CellLattice cellLattice = new CellLattice(v, triangles, loop);
		double xmin = cellLattice.Xs[0];
		double xmax = cellLattice.Xs[^1];
		double ymin = cellLattice.Ys[0];
		double ymax = cellLattice.Ys[^1];
		bool flag = loop.All((int i) => v[3 * i] == xmin || v[3 * i] == xmax || v[3 * i + 1] == ymin || v[3 * i + 1] == ymax);
		bool clean = opt.CleanWalls && flag;
		MeshAssembler j = new MeshAssembler(v, triangles);
		if (clean)
		{
			foreach (var item8 in StraightRuns(v, loop))
			{
				int item = item8.s;
				int item2 = item8.e;
				List<(double, double, double)> list = new List<(double, double, double)>();
				for (int k = item; k <= item2; k++)
				{
					int num2 = loop[k % loop.Count];
					list.Add((v[3 * num2], v[3 * num2 + 1], v[3 * num2 + 2]));
				}
				(double, double, double) a2 = list[0];
				(double, double, double) b2 = list[list.Count - 1];
				List<(double, double, double)> ring = new List<(double, double, double)>(list)
				{
					(b2.Item1, b2.Item2, zp),
					(a2.Item1, a2.Item2, zp)
				};
				j.Polygon(ring, Outward(a2, b2));
			}
		}
		else
		{
			for (int l = 0; l < loop.Count; l++)
			{
				int num3 = loop[l];
				int num4 = loop[(l + 1) % loop.Count];
				(double, double, double) tuple = (v[3 * num3], v[3 * num3 + 1], v[3 * num3 + 2]);
				(double, double, double) tuple2 = (v[3 * num4], v[3 * num4 + 1], v[3 * num4 + 2]);
				j.Polygon(new(double, double, double)[4]
				{
					tuple,
					tuple2,
					(tuple2.Item1, tuple2.Item2, zp),
					(tuple.Item1, tuple.Item2, zp)
				}, (x: tuple2.Item2 - tuple.Item2, y: 0.0 - (tuple2.Item1 - tuple.Item1), z: 0.0));
			}
		}
		int num5 = 0;
		for (int m = 0; m < cellLattice.NX; m++)
		{
			for (int n = 0; n < cellLattice.NY; n++)
			{
				if (!cellLattice.Covered[m, n])
				{
					int a3 = j.Vertex(cellLattice.Xs[m], cellLattice.Ys[n], zp);
					int b3 = j.Vertex(cellLattice.Xs[m + 1], cellLattice.Ys[n], zp);
					int num6 = j.Vertex(cellLattice.Xs[m + 1], cellLattice.Ys[n + 1], zp);
					int c = j.Vertex(cellLattice.Xs[m], cellLattice.Ys[n + 1], zp);
					j.Triangle(a3, b3, num6);
					j.Triangle(a3, num6, c);
					num5++;
				}
			}
		}
		double item3 = xmin - plinthWidth;
		double item4 = xmax + plinthWidth;
		double item5 = ymin - plinthWidth;
		double item6 = ymax + plinthWidth;
		(double, double, double) outward = (0.0, 0.0, 1.0);
		List<(double, double, double)> list2 = new List<(double, double, double)>
		{
			(item3, item5, zp),
			(item4, item5, zp),
			(xmax, ymin, zp)
		};
		foreach (double item9 in Inner(cellLattice.Xs, desc: true))
		{
			if (item9 != xmax && item9 != xmin)
			{
				list2.Add((item9, ymin, zp));
			}
		}
		list2.Add((xmin, ymin, zp));
		j.Polygon(list2, outward);
		List<(double, double, double)> list3 = new List<(double, double, double)>
		{
			(item4, item5, zp),
			(item4, item6, zp),
			(xmax, ymax, zp)
		};
		foreach (double item10 in Inner(cellLattice.Ys, desc: true))
		{
			if (item10 != ymax && item10 != ymin)
			{
				list3.Add((xmax, item10, zp));
			}
		}
		list3.Add((xmax, ymin, zp));
		j.Polygon(list3, outward);
		List<(double, double, double)> list4 = new List<(double, double, double)>
		{
			(item4, item6, zp),
			(item3, item6, zp),
			(xmin, ymax, zp)
		};
		foreach (double item11 in Inner(cellLattice.Xs, desc: false))
		{
			if (item11 != xmax && item11 != xmin)
			{
				list4.Add((item11, ymax, zp));
			}
		}
		list4.Add((xmax, ymax, zp));
		j.Polygon(list4, outward);
		List<(double, double, double)> list5 = new List<(double, double, double)>
		{
			(item3, item6, zp),
			(item3, item5, zp),
			(xmin, ymin, zp)
		};
		foreach (double item12 in Inner(cellLattice.Ys, desc: false))
		{
			if (item12 != ymax && item12 != ymin)
			{
				list5.Add((xmin, item12, zp));
			}
		}
		list5.Add((xmin, ymax, zp));
		j.Polygon(list5, outward);
		(double, double) tuple3 = (item3, item5);
		(double, double) tuple4 = (item4, item5);
		(double, double) tuple5 = (item4, item6);
		(double, double) tuple6 = (item3, item6);
		Wall(tuple3, tuple4);
		Wall(tuple4, tuple5);
		Wall(tuple5, tuple6);
		Wall(tuple6, tuple3);
		j.Polygon(new(double, double, double)[4]
		{
			(item3, item5, baseZ),
			(item4, item5, baseZ),
			(item4, item6, baseZ),
			(item3, item6, baseZ)
		}, (x: 0.0, y: 0.0, z: -1.0));
		log.Add("solid", $"base=PLINTH width={plinthWidth} height={plinthHeight} plinthTop={zp} baseZ={baseZ} rect={flag} cleanWalls={clean} lattice cells outside terrain={num5} faces={j.TriangleCount}");
		if (opt.CleanWalls && !flag)
		{
			log.Add("solid", SolidMessages.W780("the area is not a rectangle; every boundary edge keeps its own wall quad").ToString());
		}
		return new SolidResult(j.Vertices, j.Triangles, baseZ, triangles.Length / 3, v.Length / 3, log, "PLINTH");
		IEnumerable<double> Inner(double[] arr, bool desc)
		{
			if (!clean)
			{
				if (!desc)
				{
					return arr;
				}
				return arr.Reverse();
			}
			return Array.Empty<double>();
		}
		void Wall((double x, double y) a, (double x, double y) b)
		{
			j.Polygon(new(double, double, double)[4]
			{
				(a.x, a.y, zp),
				(b.x, b.y, zp),
				(b.x, b.y, baseZ),
				(a.x, a.y, baseZ)
			}, (x: b.y - a.y, y: 0.0 - (b.x - a.x), z: 0.0));
		}
	}
}
