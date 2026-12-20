using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public sealed class DesignSurface
{
	private readonly (double a, double b, double c)? _plane;

	private readonly double[]? _v;

	private readonly int[]? _t;

	private readonly List<int>[]? _cells;

	private readonly double _x0;

	private readonly double _y0;

	private readonly double _cs;

	private readonly int _nx;

	private readonly int _ny;

	public string Label { get; }

	private DesignSurface(string label, (double, double, double)? plane, double[]? v, int[]? t)
	{
		Label = label;
		_plane = plane;
		_v = v;
		_t = t;
		if (v == null || t == null)
		{
			return;
		}
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		for (int i = 0; i < v.Length; i += 3)
		{
			num = Math.Min(num, v[i]);
			num3 = Math.Max(num3, v[i]);
			num2 = Math.Min(num2, v[i + 1]);
			num4 = Math.Max(num4, v[i + 1]);
		}
		int num5 = t.Length / 3;
		if (num5 == 0)
		{
			throw new TerraException(SolidMessages.E786("the design mesh has no triangles"));
		}
		_cs = Math.Max(Math.Sqrt(Math.Max((num3 - num) * (num4 - num2), 1E-12) / (double)num5) * 2.0, 1E-09);
		_nx = (int)Math.Min(2048.0, Math.Floor((num3 - num) / _cs) + 1.0);
		_ny = (int)Math.Min(2048.0, Math.Floor((num4 - num2) / _cs) + 1.0);
		_cs = Math.Max(_cs, Math.Max((num3 - num) / (double)_nx, (num4 - num2) / (double)_ny));
		_x0 = num;
		_y0 = num2;
		_nx = (int)Math.Floor((num3 - num) / _cs) + 1;
		_ny = (int)Math.Floor((num4 - num2) / _cs) + 1;
		_cells = new List<int>[(long)_nx * (long)_ny];
		for (int j = 0; j < num5; j++)
		{
			int num6 = t[3 * j];
			int num7 = t[3 * j + 1];
			int num8 = t[3 * j + 2];
			double x = Math.Min(v[3 * num6], Math.Min(v[3 * num7], v[3 * num8]));
			double x2 = Math.Max(v[3 * num6], Math.Max(v[3 * num7], v[3 * num8]));
			double y = Math.Min(v[3 * num6 + 1], Math.Min(v[3 * num7 + 1], v[3 * num8 + 1]));
			double y2 = Math.Max(v[3 * num6 + 1], Math.Max(v[3 * num7 + 1], v[3 * num8 + 1]));
			for (int k = Cy(y); k <= Cy(y2); k++)
			{
				for (int l = Cx(x); l <= Cx(x2); l++)
				{
					List<int>[] cells = _cells;
					int num9 = k * _nx + l;
					(cells[num9] ?? (cells[num9] = new List<int>())).Add(j);
				}
			}
		}
	}

	private int Cx(double x)
	{
		return Compat.Clamp((int)Math.Floor((x - _x0) / _cs), 0, _nx - 1);
	}

	private int Cy(double y)
	{
		return Compat.Clamp((int)Math.Floor((y - _y0) / _cs), 0, _ny - 1);
	}

	public static DesignSurface Plane(double level)
	{
		return new DesignSurface(System.FormattableString.Invariant($"plane z = {level:G6}"), (level, 0.0, 0.0), null, null);
	}

	public static DesignSurface Tilted(double a, double b, double c, double x0, double y0)
	{
		return new DesignSurface(System.FormattableString.Invariant($"tilted plane z = {a:G6} + {b:G6} (x - {x0:F2}) + {c:G6} (y - {y0:F2})"), (a - b * x0 - c * y0, b, c), null, null);
	}

	public static DesignSurface Mesh(double[] vertices, int[] triangles, string label = "design mesh")
	{
		return new DesignSurface(label, null, vertices, triangles);
	}

	public static DesignSurface Grid(IElevationSource source, DiagonalRule rule = DiagonalRule.BestFit, string label = "design surface")
	{
		GridInfo info = source.Info;
		Aoi aoi = Aoi.Rect(info.X0, info.Y(info.Rows - 1), info.X(info.Cols - 1), info.Y0, label);
		SurfaceResult surfaceResult = ExactGrid.Build(source, aoi, new SurfaceOptions
		{
			Diagonal = rule,
			FaceBudget = long.MaxValue
		});
		return new DesignSurface(label, null, surfaceResult.Vertices, surfaceResult.Triangles);
	}

	internal void Overlay(List<(double x, double y)> tri, Action<List<(double x, double y)>, (double a, double b, double c)> piece)
	{
		(double, double, double)? plane = _plane;
		if (plane.HasValue)
		{
			(double, double, double) valueOrDefault = plane.GetValueOrDefault();
			piece(tri, valueOrDefault);
			return;
		}
		double num = tri.Min(((double x, double y) p) => p.x);
		double x = tri.Max(((double x, double y) p) => p.x);
		double num2 = tri.Min(((double x, double y) p) => p.y);
		double y = tri.Max(((double x, double y) p) => p.y);
		double[] v = _v;
		int[] t = _t;
		for (int i = Cy(num2); i <= Cy(y); i++)
		{
			for (int j = Cx(num); j <= Cx(x); j++)
			{
				List<int> list = _cells[i * _nx + j];
				if (list == null)
				{
					continue;
				}
				foreach (int item in list)
				{
					int num3 = t[3 * item];
					int num4 = t[3 * item + 1];
					int num5 = t[3 * item + 2];
					double val = Math.Min(v[3 * num3], Math.Min(v[3 * num4], v[3 * num5]));
					double val2 = Math.Min(v[3 * num3 + 1], Math.Min(v[3 * num4 + 1], v[3 * num5 + 1]));
					if (Cx(Math.Max(val, num)) != j || Cy(Math.Max(val2, num2)) != i)
					{
						continue;
					}
					double ax = v[3 * num3];
					double ay = v[3 * num3 + 1];
					double bxx = v[3 * num4];
					double by = v[3 * num4 + 1];
					double cx = v[3 * num5];
					double cy = v[3 * num5 + 1];
					double num6 = (bxx - ax) * (cy - ay) - (by - ay) * (cx - ax);
					if (num6 == 0.0)
					{
						continue;
					}
					List<(double, double)> poly = new List<(double, double)>(tri);
					double s = ((num6 > 0.0) ? 1 : (-1));
					poly = CellLattice.ClipHalf(poly, ((double x, double y) p) => s * ((bxx - ax) * (p.y - ay) - (by - ay) * (p.x - ax)), ((double, double) _, (double, double) _) => 0);
					if (poly.Count < 3)
					{
						continue;
					}
					poly = CellLattice.ClipHalf(poly, ((double x, double y) p) => s * ((cx - bxx) * (p.y - by) - (cy - by) * (p.x - bxx)), ((double, double) _, (double, double) _) => 0);
					if (poly.Count >= 3)
					{
						poly = CellLattice.ClipHalf(poly, ((double x, double y) p) => s * ((ax - cx) * (p.y - cy) - (ay - cy) * (p.x - cx)), ((double, double) _, (double, double) _) => 0);
						if (poly.Count >= 3)
						{
							double num7 = v[3 * num3 + 2];
							double num8 = v[3 * num4 + 2];
							double num9 = v[3 * num5 + 2];
							double num10 = ((num8 - num7) * (cy - ay) - (num9 - num7) * (by - ay)) / num6;
							double num11 = ((num9 - num7) * (bxx - ax) - (num8 - num7) * (cx - ax)) / num6;
							piece(poly, (num7 - num10 * ax - num11 * ay, num10, num11));
						}
					}
				}
			}
		}
	}
}
