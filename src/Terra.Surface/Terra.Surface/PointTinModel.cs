using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public sealed class PointTinModel
{
	private readonly record struct Pv(double X, double Y, double Z, int Kind, int A, int B, int Line);

	private readonly record struct Src(int Kind, int A, int B);

	public double[] SrcX = Array.Empty<double>();

	public double[] SrcY = Array.Empty<double>();

	public double[] SrcZ = Array.Empty<double>();

	public double[] OrigX = Array.Empty<double>();

	public double[] OrigY = Array.Empty<double>();

	public byte[] SrcClass = Array.Empty<byte>();

	public bool[] Kept = Array.Empty<bool>();

	private ExactDelaunay _mesh;

	private int[] _workIdx = Array.Empty<int>();

	private long[] _wu = Array.Empty<long>();

	private long[] _wv = Array.Empty<long>();

	private double[] _wz = Array.Empty<double>();

	private int[] _tris = Array.Empty<int>();

	public PointTinReport Report { get; private set; }

	public double OriginX { get; private set; }

	public double OriginY { get; private set; }

	public double UnitsPerMetre { get; private set; }

	public int TriangleCount => _tris.Length / 3;

	public (double[] Vertices, int[] Triangles) FullMesh()
	{
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		List<double> list = new List<double>();
		int[] array = new int[_tris.Length];
		for (int i = 0; i < _tris.Length; i++)
		{
			int num = _tris[i];
			if (!dictionary.TryGetValue(num, out var value))
			{
				value = (dictionary[num] = dictionary.Count);
				list.Add(X(_wu[num]));
				list.Add(Y(_wv[num]));
				list.Add(_wz[num]);
			}
			array[i] = value;
		}
		return (Vertices: list.ToArray(), Triangles: array);
	}

	private double X(long u)
	{
		return OriginX + (double)u / UnitsPerMetre;
	}

	private double Y(long v)
	{
		return OriginY + (double)v / UnitsPerMetre;
	}

	private static long HilbertKey(long x, long y)
	{
		long num = 0L;
		for (long num2 = 32768L; num2 > 0; num2 /= 2)
		{
			long num3 = (((x & num2) > 0) ? 1 : 0);
			long num4 = (((y & num2) > 0) ? 1 : 0);
			num += num2 * num2 * ((3 * num3) ^ num4);
			if (num4 == 0L)
			{
				if (num3 == 1)
				{
					x = 65535 - x;
					y = 65535 - y;
				}
				long num5 = y;
				y = x;
				x = num5;
			}
		}
		return num;
	}

	private static int[] SpatialOrder(long[] u, long[] v)
	{
		long[] u2 = u;
		long[] v2 = v;
		int num = u2.Length;
		long num2 = long.MaxValue;
		long num3 = long.MaxValue;
		long num4 = long.MinValue;
		long num5 = long.MinValue;
		for (int i = 0; i < num; i++)
		{
			num2 = Math.Min(num2, u2[i]);
			num4 = Math.Max(num4, u2[i]);
			num3 = Math.Min(num3, v2[i]);
			num5 = Math.Max(num5, v2[i]);
		}
		double num6 = Math.Max(1L, Math.Max(num4 - num2, num5 - num3));
		long[] key = new long[num];
		int[] array = new int[num];
		for (int j = 0; j < num; j++)
		{
			array[j] = j;
			key[j] = HilbertKey((long)((double)(u2[j] - num2) / num6 * 65535.0), (long)((double)(v2[j] - num3) / num6 * 65535.0));
		}
		Array.Sort(array, delegate(int a, int b)
		{
			int num7 = key[a].CompareTo(key[b]);
			if (num7 != 0)
			{
				return num7;
			}
			num7 = u2[a].CompareTo(u2[b]);
			return (num7 == 0) ? v2[a].CompareTo(v2[b]) : num7;
		});
		return array;
	}

	public static PointTinModel Build(PointSet pts, Aoi aoi, PointCloudOptions po, double maxError, long faceBudget, Progress? progress = null)
	{
		PointSet pts2 = pts;
		PointTinModel pointTinModel = new PointTinModel();
		if (pts2.Count < 3)
		{
			throw new TerraException(Messages.E130($"only {pts2.Count} point(s) of the selected classes in and around the area; a surface needs at least 3"));
		}
		double num = po.LatticeMm / 1000.0;
		if (!(num > 0.0) || !(num <= 1.0))
		{
			throw new TerraException(new Msg("E172", Severity.Block, "The point lattice must be between 0 and 1000 millimetres.", po.LatticeMm.ToString(CultureInfo.InvariantCulture), "Use 1 mm unless you know why not."));
		}
		pointTinModel.UnitsPerMetre = 1.0 / num;
		pointTinModel.OriginX = Math.Floor(aoi.XMin - po.Margin);
		pointTinModel.OriginY = Math.Floor(aoi.YMin - po.Margin);
		int count = pts2.Count;
		double num2 = 268435456.0 / pointTinModel.UnitsPerMetre;
		long[] u = new long[count];
		long[] v = new long[count];
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 0; i < count; i++)
		{
			double num5 = (pts2.X[i] - pointTinModel.OriginX) * pointTinModel.UnitsPerMetre;
			double num6 = (pts2.Y[i] - pointTinModel.OriginY) * pointTinModel.UnitsPerMetre;
			if (Math.Abs(num5) >= 268435456.0 || Math.Abs(num6) >= 268435456.0 || !Compat.IsFinite(num5 + num6))
			{
				throw new TerraException(new Msg("E173", Severity.Block, System.FormattableString.Invariant($"A point lies more than {num2 / 1000.0:F0} km from the area; the exact predicates need a smaller extent."), $"point {i}", "Choose a smaller area or a coarser lattice."));
			}
			u[i] = (long)Math.Round(num5);
			v[i] = (long)Math.Round(num6);
			double num7 = ((double)u[i] - num5) / pointTinModel.UnitsPerMetre;
			double num8 = ((double)v[i] - num6) / pointTinModel.UnitsPerMetre;
			double num9 = num7 * num7 + num8 * num8;
			num3 = Math.Max(num3, Math.Sqrt(num9));
			num4 += num9;
		}
		int[] array = Enumerable.Range(0, count).ToArray();
		Array.Sort(array, delegate(int a, int b)
		{
			int num17 = u[a].CompareTo(u[b]);
			if (num17 != 0)
			{
				return num17;
			}
			num17 = v[a].CompareTo(v[b]);
			if (num17 != 0)
			{
				return num17;
			}
			num17 = pts2.Z[a].CompareTo(pts2.Z[b]);
			return (num17 != 0) ? num17 : a.CompareTo(b);
		});
		List<int> list = new List<int>(count);
		long num10 = 0L;
		for (int j = 0; j < count; j++)
		{
			int num11 = array[j];
			if (j > 0 && u[num11] == u[array[j - 1]] && v[num11] == v[array[j - 1]])
			{
				num10++;
			}
			else
			{
				list.Add(num11);
			}
		}
		int count2 = list.Count;
		pointTinModel.SrcX = new double[count2];
		pointTinModel.SrcY = new double[count2];
		pointTinModel.SrcZ = new double[count2];
		pointTinModel.OrigX = new double[count2];
		pointTinModel.OrigY = new double[count2];
		pointTinModel.SrcClass = new byte[count2];
		pointTinModel.Kept = new bool[count2];
		long[] array2 = new long[count2];
		long[] array3 = new long[count2];
		for (int k = 0; k < count2; k++)
		{
			int num12 = list[k];
			array2[k] = u[num12];
			array3[k] = v[num12];
			pointTinModel.SrcX[k] = pointTinModel.X(u[num12]);
			pointTinModel.SrcY[k] = pointTinModel.Y(v[num12]);
			pointTinModel.SrcZ[k] = pts2.Z[num12];
			pointTinModel.OrigX[k] = pts2.X[num12];
			pointTinModel.OrigY[k] = pts2.Y[num12];
			pointTinModel.SrcClass[k] = pts2.Class[num12];
		}
		progress?.Step("points", 0.1);
		PointThinning thinning = po.Thinning;
		int[] array4 = thinning switch
		{
			PointThinning.GridCell => ThinGrid(array2, array3, pointTinModel.SrcZ, po.ThinningCell, pointTinModel.UnitsPerMetre), 
			PointThinning.MinSpacing => ThinSpacing(array2, array3, po.ThinningCell, pointTinModel.UnitsPerMetre), 
			_ => Enumerable.Range(0, count2).ToArray(), 
		};
		if (array4.Length < 3)
		{
			throw new TerraException(Messages.E130("thinning left fewer than three points; use a smaller cell or spacing"));
		}
		pointTinModel._workIdx = array4;
		pointTinModel._wu = new long[array4.Length];
		pointTinModel._wv = new long[array4.Length];
		pointTinModel._wz = new double[array4.Length];
		for (int l = 0; l < array4.Length; l++)
		{
			pointTinModel._wu[l] = array2[array4[l]];
			pointTinModel._wv[l] = array3[array4[l]];
			pointTinModel._wz[l] = pointTinModel.SrcZ[array4[l]];
		}
		pointTinModel._mesh = new ExactDelaunay(pointTinModel._wu, pointTinModel._wv, pointTinModel._wz);
		double residual = 0.0;
		double errorBound = 0.0;
		long num13 = Math.Max(3L, faceBudget / 2 + 2);
		if (thinning == PointThinning.Error)
		{
			if (!(maxError >= 0.0) || !Compat.IsFinite(maxError))
			{
				throw new TerraException(new Msg("E171", Severity.Block, "The maximum vertical error must be a number from 0 upward.", maxError.ToString(CultureInfo.InvariantCulture), "Enter a finite error bound in metres."));
			}
			errorBound = maxError;
			int[] array5 = pointTinModel._mesh.GreedyInsert(maxError, num13, out residual, progress);
			if (pointTinModel._mesh.InsertedCount >= num13 && residual > maxError)
			{
				throw new TerraException(Messages.E140(2L * (long)array5.Length, faceBudget));
			}
			int[] array6 = array5;
			foreach (int num14 in array6)
			{
				pointTinModel.Kept[array4[num14]] = true;
			}
		}
		else
		{
			if (array4.Length > num13)
			{
				throw new TerraException(Messages.E140(2L * (long)array4.Length, faceBudget));
			}
			pointTinModel._mesh.Triangulate(SpatialOrder(pointTinModel._wu, pointTinModel._wv));
			int[] array6 = array4;
			foreach (int num15 in array6)
			{
				pointTinModel.Kept[num15] = true;
			}
		}
		progress?.Step("delaunay", 0.8);
		pointTinModel._tris = pointTinModel._mesh.RealTriangles();
		int num16 = pointTinModel.Kept.Count((bool b) => b);
		PointTinModel pointTinModel2 = pointTinModel;
		long inputPoints = count;
		long duplicates = num10;
		long workPoints = array4.Length;
		long keptVertices = num16;
		double latticeMetres = num;
		double snapMaxXY = num3;
		double snapRmsXY = Math.Sqrt(num4 / (double)Math.Max(1, count));
		PointThinning thinning2 = thinning;
		bool flag = (uint)(thinning - 2) <= 1u;
		pointTinModel2.Report = new PointTinReport(inputPoints, duplicates, workPoints, keptVertices, latticeMetres, snapMaxXY, snapRmsXY, thinning2, flag ? po.ThinningCell : 0.0, errorBound, residual, pointTinModel.OriginX, pointTinModel.OriginY);
		return pointTinModel;
	}

	private static int[] ThinGrid(long[] u, long[] v, double[] z, double cell, double unitsPerMetre)
	{
		if (!(cell > 0.0))
		{
			throw new TerraException(new Msg("E174", Severity.Block, "The thinning cell must be larger than zero.", cell.ToString(CultureInfo.InvariantCulture), "Enter a cell size in metres."));
		}
		double num = cell * unitsPerMetre;
		Dictionary<(long, long), (int idx, double d2)> dictionary = new Dictionary<(long, long), (int idx, double d2)>();
		for (int j = 0; j < u.Length; j++)
		{
			long num2 = (long)Math.Floor((double)u[j] / num);
			long num3 = (long)Math.Floor((double)v[j] / num);
			double num4 = (double)u[j] - ((double)num2 + 0.5) * num;
			double num5 = (double)v[j] - ((double)num3 + 0.5) * num;
			double num6 = num4 * num4 + num5 * num5;
			if (!dictionary.TryGetValue((num2, num3), out var value) || num6 < value.Item2)
			{
				dictionary[(num2, num3)] = (j, num6);
			}
		}
		return (from b in dictionary.Values
			select b.idx into i
			orderby i
			select i).ToArray();
	}

	private static int[] ThinSpacing(long[] u, long[] v, double spacing, double unitsPerMetre)
	{
		if (!(spacing > 0.0))
		{
			throw new TerraException(new Msg("E174", Severity.Block, "The thinning spacing must be larger than zero.", spacing.ToString(CultureInfo.InvariantCulture), "Enter a spacing in metres."));
		}
		double num = spacing * unitsPerMetre;
		double num2 = num * num;
		Dictionary<(long, long), List<int>> dictionary = new Dictionary<(long, long), List<int>>();
		List<int> list = new List<int>();
		int[] array = SpatialOrder(u, v);
		foreach (int num3 in array)
		{
			long num4 = (long)Math.Floor((double)u[num3] / num);
			long num5 = (long)Math.Floor((double)v[num3] / num);
			bool flag = true;
			for (long num6 = num4 - 1; num6 <= num4 + 1 && flag; num6++)
			{
				for (long num7 = num5 - 1; num7 <= num5 + 1 && flag; num7++)
				{
					if (!dictionary.TryGetValue((num6, num7), out var value))
					{
						continue;
					}
					foreach (int item in value)
					{
						double num8 = u[num3] - u[item];
						double num9 = v[num3] - v[item];
						if (num8 * num8 + num9 * num9 < num2)
						{
							flag = false;
							break;
						}
					}
				}
			}
			if (flag)
			{
				if (!dictionary.TryGetValue((num4, num5), out var value2))
				{
					value2 = (dictionary[(num4, num5)] = new List<int>());
				}
				value2.Add(num3);
				list.Add(num3);
			}
		}
		list.Sort();
		return list.ToArray();
	}

	public SurfaceResult Clip(Aoi aoi, BuildLog log)
	{
		if (aoi.Shape != 0)
		{
			throw new TerraException(new Msg("E170", Severity.Block, "The point-cloud surface needs a rectangular area.", aoi.Shape.ToString(), "Use the exact grid for polygon or circle areas."));
		}
		double xmin = aoi.XMin;
		double xmax = aoi.XMax;
		double ymin = aoi.YMin;
		double ymax = aoi.YMax;
		if (!(xmax > xmin) || !(ymax > ymin))
		{
			throw new TerraException(Messages.E130("empty rectangle"));
		}
		double[] lineVal = new double[4] { xmin, xmax, ymin, ymax };
		List<double> verts = new List<double>();
		List<int> list = new List<int>();
		Dictionary<(long, long), int> posIdx = new Dictionary<(long, long), int>();
		long num = 0L;
		long num2 = 0L;
		Pv a;
		Pv b;
		Pv c;
		double det;
		for (int k = 0; k < _tris.Length; k += 3)
		{
			int num3 = _tris[k];
			int num4 = _tris[k + 1];
			int num5 = _tris[k + 2];
			a = Orig(num3);
			b = Orig(num4);
			c = Orig(num5);
			double num6 = Math.Min(a.X, Math.Min(b.X, c.X));
			double num7 = Math.Max(a.X, Math.Max(b.X, c.X));
			double num8 = Math.Min(a.Y, Math.Min(b.Y, c.Y));
			double num9 = Math.Max(a.Y, Math.Max(b.Y, c.Y));
			if (num7 < xmin || num6 > xmax || num9 < ymin || num8 > ymax)
			{
				continue;
			}
			if (num6 >= xmin && num7 <= xmax && num8 >= ymin && num9 <= ymax)
			{
				list.Add(Out(in a));
				list.Add(Out(in b));
				list.Add(Out(in c));
				num2++;
				continue;
			}
			det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
			List<(Pv, Src)> list2 = new List<(Pv, Src)>
			{
				(a, Edge(num3, num4)),
				(b, Edge(num4, num5)),
				(c, Edge(num5, num3))
			};
			for (int l = 0; l < 4; l++)
			{
				if (list2.Count < 3)
				{
					break;
				}
				List<(Pv, Src)> list3 = new List<(Pv, Src)>(list2.Count + 2);
				for (int m = 0; m < list2.Count; m++)
				{
					(Pv, Src) tuple = list2[m];
					Pv p2 = tuple.Item1;
					Src s2 = tuple.Item2;
					Pv p3 = list2[(m + 1) % list2.Count].Item1;
					bool num10 = Inside(in p2, l);
					bool flag = Inside(in p3, l);
					if (num10)
					{
						list3.Add((p2, s2));
						if (!flag)
						{
							list3.Add((Cut(in p2, in p3, in s2, l), new Src(1, l, 0)));
						}
					}
					else if (flag)
					{
						list3.Add((Cut(in p2, in p3, in s2, l), s2));
					}
				}
				list2 = list3;
			}
			if (list2.Count < 3)
			{
				continue;
			}
			List<int> list4 = new List<int>(list2.Count);
			foreach (var item in list2)
			{
				Pv p4 = item.Item1;
				int num11 = Out(in p4);
				if (list4.Count != 0)
				{
					if (list4[list4.Count - 1] == num11)
					{
						continue;
					}
				}
				list4.Add(num11);
			}
			if (list4.Count > 1)
			{
				if (list4[0] == list4[list4.Count - 1])
				{
					list4.RemoveAt(list4.Count - 1);
				}
			}
			if (list4.Count < 3)
			{
				continue;
			}
			double num12 = 0.0;
			for (int n = 1; n + 1 < list4.Count; n++)
			{
				num12 += (verts[3 * list4[n]] - verts[3 * list4[0]]) * (verts[3 * list4[n + 1] + 1] - verts[3 * list4[0] + 1]) - (verts[3 * list4[n] + 1] - verts[3 * list4[0] + 1]) * (verts[3 * list4[n + 1]] - verts[3 * list4[0]]);
			}
			if (num12 > 0.0)
			{
				num++;
				for (int num13 = 1; num13 + 1 < list4.Count; num13++)
				{
					list.Add(list4[0]);
					list.Add(list4[num13]);
					list.Add(list4[num13 + 1]);
				}
			}
			Pv Cut(in Pv p, in Pv q, in Src s, int ln)
			{
				if (s.Kind == 0)
				{
					Pv pv = Orig(s.A);
					Pv pv2 = Orig(s.B);
					double num16 = lineVal[ln];
					if (ln < 2)
					{
						double num17 = (num16 - pv.X) / (pv2.X - pv.X);
						return new Pv(num16, pv.Y + num17 * (pv2.Y - pv.Y), pv.Z + num17 * (pv2.Z - pv.Z), 1, s.A, s.B, ln);
					}
					double num18 = (num16 - pv.Y) / (pv2.Y - pv.Y);
					return new Pv(pv.X + num18 * (pv2.X - pv.X), num16, pv.Z + num18 * (pv2.Z - pv.Z), 1, s.A, s.B, ln);
				}
				int a2 = s.A;
				int num19 = ((ln < 2) ? ln : a2);
				int num20 = ((ln < 2) ? a2 : ln);
				double x2 = lineVal[num19];
				double y2 = lineVal[num20];
				return new Pv(x2, y2, PlaneZ(x2, y2), 2, 0, 0, num19 * 2 + (num20 - 2));
			}
		}
		log.Add("clip", System.FormattableString.Invariant($"{_tris.Length / 3:N0} surface triangles, {num2:N0} kept whole, {num:N0} cut to the area, {list.Count / 3:N0} in the result"));
		if (list.Count == 0)
		{
			throw new TerraException(Messages.E130("the points do not cover any part of the area"));
		}
		double[] vertices = verts.ToArray();
		int[] triangles = list.ToArray();
		return new SurfaceResult(vertices, triangles, new NodeMap(new GridWindow(0, 0, 0, 0), Array.Empty<int>()), log, new GridWindow(0, 0, 0, 0), null, null, Report.ResidualError, (Report.Thinning == PointThinning.Error) ? ("POINTTIN e=" + Report.ErrorBound.ToString("0.###", CultureInfo.InvariantCulture)) : "POINTTIN");
		static Src Edge(int i, int j)
		{
			if (i >= j)
			{
				return new Src(0, j, i);
			}
			return new Src(0, i, j);
		}
		bool Inside(in Pv p, int line)
		{
			return line switch
			{
				0 => p.X >= xmin, 
				1 => p.X <= xmax, 
				2 => p.Y >= ymin, 
				_ => p.Y <= ymax, 
			};
		}
		Pv Orig(int id)
		{
			return new Pv(X(_wu[id]), Y(_wv[id]), _wz[id], 0, id, 0, 0);
		}
		int Out(in Pv p)
		{
			(long, long) key = (BitConverter.DoubleToInt64Bits(p.X), BitConverter.DoubleToInt64Bits(p.Y));
			if (posIdx.TryGetValue(key, out var value))
			{
				return value;
			}
			value = verts.Count / 3;
			posIdx[key] = value;
			verts.Add(p.X);
			verts.Add(p.Y);
			verts.Add(p.Z);
			return value;
		}
		double PlaneZ(double x, double y)
		{
			double num14 = ((x - a.X) * (c.Y - a.Y) - (y - a.Y) * (c.X - a.X)) / det;
			double num15 = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / det;
			return a.Z + num14 * (b.Z - a.Z) + num15 * (c.Z - a.Z);
		}
	}

	public float[] Rasterize(GridInfo g, GridWindow w)
	{
		float[] array = new float[w.Count];
		Compat.Fill(array, g.NoData);
		bool[] array2 = new bool[w.Count];
		for (int i = 0; i < _tris.Length; i += 3)
		{
			int num = _tris[i];
			int num2 = _tris[i + 1];
			int num3 = _tris[i + 2];
			double num4 = Math.Min(X(_wu[num]), Math.Min(X(_wu[num2]), X(_wu[num3])));
			double num5 = Math.Max(X(_wu[num]), Math.Max(X(_wu[num2]), X(_wu[num3])));
			double num6 = Math.Min(Y(_wv[num]), Math.Min(Y(_wv[num2]), Y(_wv[num3])));
			double num7 = Math.Max(Y(_wv[num]), Math.Max(Y(_wv[num2]), Y(_wv[num3])));
			int num8 = Math.Max(w.Col0, (int)Math.Ceiling((num4 - g.X0) / g.Dx - 1E-09));
			int num9 = Math.Min(w.Col1 - 1, (int)Math.Floor((num5 - g.X0) / g.Dx + 1E-09));
			int num10 = Math.Max(w.Row0, (int)Math.Ceiling((num7 - g.Y0) / g.Dy - 1E-09));
			int num11 = Math.Min(w.Row1 - 1, (int)Math.Floor((num6 - g.Y0) / g.Dy + 1E-09));
			if (num8 > num9 || num10 > num11)
			{
				continue;
			}
			long num12 = _wu[num];
			long num13 = _wv[num];
			long num14 = _wu[num2];
			long num15 = _wv[num2];
			long num16 = _wu[num3];
			long num17 = _wv[num3];
			long num18 = (num14 - num12) * (num17 - num13) - (num15 - num13) * (num16 - num12);
			for (int j = num10; j <= num11; j++)
			{
				for (int k = num8; k <= num9; k++)
				{
					int num19 = (j - w.Row0) * w.Cols + (k - w.Col0);
					if (!array2[num19])
					{
						long num20 = (long)Math.Round((g.X(k) - OriginX) * UnitsPerMetre);
						long num21 = (long)Math.Round((g.Y(j) - OriginY) * UnitsPerMetre);
						long num22 = (num14 - num20) * (num17 - num21) - (num15 - num21) * (num16 - num20);
						long num23 = (num16 - num20) * (num13 - num21) - (num17 - num21) * (num12 - num20);
						long num24 = (num12 - num20) * (num15 - num21) - (num13 - num21) * (num14 - num20);
						if (num22 >= 0 && num23 >= 0 && num24 >= 0)
						{
							array[num19] = (float)(((double)num22 * _wz[num] + (double)num23 * _wz[num2] + (double)num24 * _wz[num3]) / (double)num18);
							array2[num19] = true;
						}
					}
				}
			}
		}
		return array;
	}
}
