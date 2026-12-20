using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class EdgeInterpolation
{
	public static (SurfaceResult Top, EdgeInterpolationInfo? Info) Apply(SurfaceResult top, IElevationSource src, Aoi aoi)
	{
		Aoi aoi2 = aoi;
		if (aoi2.Shape != 0 || top.Window.IsEmpty || top.Triangles.Length == 0)
		{
			return (Top: top, Info: null);
		}
		GridInfo g = src.Info;
		GridWindow window = top.Window;
		double xW = g.X(window.Col0);
		double xE = g.X(window.Col0 + window.Cols - 1);
		double yN = g.Y(window.Row0);
		double yS = g.Y(window.Row0 + window.Rows - 1);
		double eps = 1E-09 * Math.Max(1.0, g.Step);
		bool gw = xW - aoi2.XMin > eps && window.Col0 > 0;
		bool ge = aoi2.XMax - xE > eps && window.Col0 + window.Cols < g.Cols;
		bool gn = aoi2.YMax - yN > eps && window.Row0 > 0;
		bool gs = yS - aoi2.YMin > eps && window.Row0 + window.Rows < g.Rows;
		if (!gw && !ge && !gn && !gs)
		{
			return (Top: top, Info: null);
		}
		int c0 = window.Col0 - (gw ? 1 : 0);
		int num = window.Col0 + window.Cols - 1 + (ge ? 1 : 0);
		int r2 = window.Row0 - (gn ? 1 : 0);
		int num2 = window.Row0 + window.Rows - 1 + (gs ? 1 : 0);
		GridWindow ew = new GridWindow(c0, r2, num - c0 + 1, num2 - r2 + 1);
		float[] z = new float[ew.Count];
		src.Read(ew, z);
		List<double> verts = new List<double>(top.Vertices);
		List<int> tris = new List<int>(top.Triangles);
		double[] V = top.Vertices;
		HashSet<long> hashSet = new HashSet<long>();
		for (int i = 0; i < top.Triangles.Length; i += 3)
		{
			int num3 = top.Triangles[i];
			int num4 = top.Triangles[i + 1];
			int num5 = top.Triangles[i + 2];
			hashSet.Add(K(num3, num4));
			hashSet.Add(K(num4, num5));
			hashSet.Add(K(num5, num3));
		}
		List<(int, int)> list = new List<(int, int)>();
		foreach (long item3 in hashSet.OrderBy((long k) => k))
		{
			int num6 = (int)(item3 >> 32);
			int num7 = (int)(item3 & 0xFFFFFFFFu);
			if (!hashSet.Contains(K(num7, num6)))
			{
				list.Add((num6, num7));
			}
		}
		Dictionary<(int, int), int> cache = new Dictionary<(int, int), int>();
		double area = 0.0;
		int newTris = 0;
		HashSet<int> hashSet2 = new HashSet<int>();
		foreach (var item4 in list)
		{
			int item = item4.Item1;
			int item2 = item4.Item2;
			int num8 = (((OnW(item) && OnW(item2)) || (OnE(item) && OnE(item2))) ? 1 : (((OnN(item) && OnN(item2)) || (OnS(item) && OnS(item2))) ? 2 : 0));
			if (num8 == 0)
			{
				continue;
			}
			int q2 = Make(item, num8);
			int num9 = Make(item2, num8);
			Tri(item, q2, num9);
			Tri(item, num9, item2);
			int[] array = new int[2] { item, item2 };
			foreach (int num10 in array)
			{
				if (DispX(num10) && DispY(num10))
				{
					hashSet2.Add(num10);
				}
			}
		}
		foreach (int item5 in hashSet2.OrderBy((int v) => v))
		{
			int r3 = Make(item5, 1);
			int q3 = Make(item5, 2);
			int num11 = Make(item5, 3);
			Tri(item5, q3, num11);
			Tri(item5, num11, r3);
		}
		if (newTris == 0)
		{
			return (Top: top, Info: null);
		}
		double maxGap = Math.Max(Math.Max(gw ? (xW - aoi2.XMin) : 0.0, ge ? (aoi2.XMax - xE) : 0.0), Math.Max(gn ? (aoi2.YMax - yN) : 0.0, gs ? (yS - aoi2.YMin) : 0.0));
		string sides = string.Join(", ", new string[4]
		{
			gw ? "west" : null,
			ge ? "east" : null,
			gn ? "north" : null,
			gs ? "south" : null
		}.Where((string x) => x != null));
		EdgeInterpolationInfo edgeInterpolationInfo = new EdgeInterpolationInfo(verts.Count / 3 - V.Length / 3, newTris, area, sides, maxGap);
		top.Log.Add("aoi", edgeInterpolationInfo.Describe());
		return (Top: top with
		{
			Vertices = verts.ToArray(),
			Triangles = tris.ToArray()
		}, Info: edgeInterpolationInfo);
		double Bilinear(double x, double y)
		{
			double num14 = (x - g.X(c0)) / g.Dx;
			double num15 = (y - g.Y(r2)) / g.Dy;
			int num16 = Compat.Clamp((int)Math.Floor(num14 + 1E-12), 0, ew.Cols - 2);
			int num17 = Compat.Clamp((int)Math.Floor(num15 + 1E-12), 0, ew.Rows - 2);
			double num18 = num14 - (double)num16;
			double num19 = num15 - (double)num17;
			float num20 = z[num17 * ew.Cols + num16];
			float num21 = z[num17 * ew.Cols + num16 + 1];
			float num22 = z[(num17 + 1) * ew.Cols + num16];
			float num23 = z[(num17 + 1) * ew.Cols + num16 + 1];
			float[] array2 = new float[4] { num20, num21, num22, num23 };
			foreach (float num24 in array2)
			{
				if (num24 == g.NoData || float.IsNaN(num24) || float.IsInfinity(num24))
				{
					throw new TerraException(PolicyMessages.E208($"no valid data around ({x.ToString("F3", CultureInfo.InvariantCulture)}, {y.ToString("F3", CultureInfo.InvariantCulture)})"));
				}
			}
			return (1.0 - num18) * (1.0 - num19) * (double)num20 + num18 * (1.0 - num19) * (double)num21 + (1.0 - num18) * num19 * (double)num22 + num18 * num19 * (double)num23;
		}
		bool DispX(int v)
		{
			if (!OnW(v))
			{
				return OnE(v);
			}
			return true;
		}
		bool DispY(int v)
		{
			if (!OnN(v))
			{
				return OnS(v);
			}
			return true;
		}
		static long K(int p, int q)
		{
			return ((long)p << 32) | (uint)q;
		}
		int Make(int v, int kind)
		{
			if (kind == 1 && !DispX(v))
			{
				return v;
			}
			if (kind == 2 && !DispY(v))
			{
				return v;
			}
			if (kind == 3)
			{
				if (!DispX(v) && !DispY(v))
				{
					return v;
				}
				if (!DispY(v))
				{
					return Make(v, 1);
				}
				if (!DispX(v))
				{
					return Make(v, 2);
				}
			}
			if (cache.TryGetValue((v, kind), out var value))
			{
				return value;
			}
			double num25 = ((kind != 2) ? TX(v) : V[3 * v]);
			double num26 = ((kind != 1) ? TY(v) : V[3 * v + 1]);
			value = verts.Count / 3;
			verts.Add(num25);
			verts.Add(num26);
			verts.Add(Bilinear(num25, num26));
			cache[(v, kind)] = value;
			return value;
		}
		bool OnE(int v)
		{
			if (ge)
			{
				return Math.Abs(V[3 * v] - xE) < eps;
			}
			return false;
		}
		bool OnN(int v)
		{
			if (gn)
			{
				return Math.Abs(V[3 * v + 1] - yN) < eps;
			}
			return false;
		}
		bool OnS(int v)
		{
			if (gs)
			{
				return Math.Abs(V[3 * v + 1] - yS) < eps;
			}
			return false;
		}
		bool OnW(int v)
		{
			if (gw)
			{
				return Math.Abs(V[3 * v] - xW) < eps;
			}
			return false;
		}
		double TX(int v)
		{
			if (!OnW(v))
			{
				if (!OnE(v))
				{
					return V[3 * v];
				}
				return aoi2.XMax;
			}
			return aoi2.XMin;
		}
		double TY(int v)
		{
			if (!OnN(v))
			{
				if (!OnS(v))
				{
					return V[3 * v + 1];
				}
				return aoi2.YMin;
			}
			return aoi2.YMax;
		}
		void Tri(int p, int q, int r)
		{
			if (p != q && q != r && p != r)
			{
				double num12 = (verts[3 * q] - verts[3 * p]) * (verts[3 * r + 1] - verts[3 * p + 1]) - (verts[3 * q + 1] - verts[3 * p + 1]) * (verts[3 * r] - verts[3 * p]);
				if (!(Math.Abs(num12) < 1E-18))
				{
					if (num12 < 0.0)
					{
						int num13 = r;
						r = q;
						q = num13;
					}
					tris.Add(p);
					tris.Add(q);
					tris.Add(r);
					newTris++;
					area += Math.Abs(num12) / 2.0;
				}
			}
		}
	}
}
