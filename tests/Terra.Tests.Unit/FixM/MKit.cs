using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Surface;

namespace Terra.Tests.FixM;

/// <summary>
/// The test kit of the core tests (fix round M). Surfaces are analytic (plane, paraboloid, sinusoid, saddle, cone, steps) so every expected number is derived by hand or by an independent formula,
/// never copied from the code under test. The mesh helpers below (area, volume, Euler, height at a point) are written here, apart from Terra.Verify, so that they are an independent reference.
/// The grid coordinates are an arbitrary metre grid anywhere on Earth: no place is implied.
/// </summary>
internal static class MKit
{
	public const double X0 = 500000.0;
	public const double YTop = 4100000.0;
	public const float NoData = -9999f;
	public const string Crs = "EPSG:32631";

	/// <summary>A source of cols x rows nodes; f(p, q) gives the height at p metres east of the west edge and q metres north of the south edge.</summary>
	public static ArraySource Grid(int cols, int rows, double step, Func<double, double, double> f, Func<int, int, bool> hole = null, double x0 = X0, double yTop = YTop, string crs = Crs)
	{
		GridInfo info = new GridInfo(x0, yTop, step, -step, cols, rows, NoData, crs, "");
		double south = info.Y(rows - 1);
		float[] z = new float[(long)cols * rows];
		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < cols; c++)
			{
				z[(long)r * cols + c] = (hole != null && hole(c, r)) ? NoData : (float)f(info.X(c) - x0, info.Y(r) - south);
			}
		}
		return new ArraySource(info, z);
	}

	/// <summary>A tile of a larger scene: g(x, y) gives the height at absolute coordinates, x0 and yTop are the tile's own north-west corner.</summary>
	public static ArraySource Tile(int cols, int rows, double step, double x0, double yTop, Func<double, double, double> g, Func<int, int, bool> hole = null, string crs = Crs, string vertical = "")
	{
		GridInfo info = new GridInfo(x0, yTop, step, -step, cols, rows, NoData, crs, vertical);
		float[] z = new float[(long)cols * rows];
		for (int r = 0; r < rows; r++)
		{
			for (int c = 0; c < cols; c++)
			{
				z[(long)r * cols + c] = (hole != null && hole(c, r)) ? NoData : (float)g(info.X(c), info.Y(r));
			}
		}
		return new ArraySource(info, z);
	}

	public static float[] ReadAll(IElevationSource s)
	{
		GridInfo g = s.Info;
		float[] z = new float[(long)g.Cols * g.Rows];
		s.Read(g.Full, z);
		return z;
	}

	public static ArraySource Plane(int cols, int rows, double step, double a, double b, double z0)
	{
		return Grid(cols, rows, step, (p, q) => z0 + a * p + b * q);
	}

	public static ArraySource Paraboloid(int cols, int rows, double step, double k, double z0)
	{
		double L = (cols - 1) * step;
		double W = (rows - 1) * step;
		return Grid(cols, rows, step, (p, q) => z0 + k * ((p - L / 2) * (p - L / 2) + (q - W / 2) * (q - W / 2)));
	}

	public static ArraySource Sinusoid(int cols, int rows, double step, double amplitude, double waves, double z0)
	{
		double L = (cols - 1) * step;
		double W = (rows - 1) * step;
		double kx = 2 * Math.PI * waves / L;
		double ky = 2 * Math.PI * waves / W;
		return Grid(cols, rows, step, (p, q) => z0 + amplitude * Math.Sin(kx * p) * Math.Sin(ky * q));
	}

	public static ArraySource Saddle(int cols, int rows, double step, double k, double z0)
	{
		double L = (cols - 1) * step;
		double W = (rows - 1) * step;
		return Grid(cols, rows, step, (p, q) => z0 + k * ((p - L / 2) * (p - L / 2) - (q - W / 2) * (q - W / 2)));
	}

	/// <summary>A cone with its apex at the centre: height z0 + slope (R - r).</summary>
	public static ArraySource Cone(int cols, int rows, double step, double slope, double z0)
	{
		double L = (cols - 1) * step;
		double W = (rows - 1) * step;
		double R = Math.Sqrt(L * L + W * W) / 2;
		return Grid(cols, rows, step, (p, q) => z0 + slope * (R - Math.Sqrt((p - L / 2) * (p - L / 2) + (q - W / 2) * (q - W / 2))));
	}

	/// <summary>Terraces: the height is z0 + stepHeight * floor(p / treadWidth).</summary>
	public static ArraySource Steps(int cols, int rows, double step, double treadWidth, double stepHeight, double z0)
	{
		return Grid(cols, rows, step, (p, q) => z0 + stepHeight * Math.Floor(p / treadWidth + 1e-9));
	}

	public static Aoi Whole(IElevationSource s)
	{
		GridInfo g = s.Info;
		return Aoi.Rect(g.X0, g.Y(g.Rows - 1), g.X(g.Cols - 1), g.Y0, "whole");
	}

	public static SurfaceResult Exact(IElevationSource s, DiagonalRule rule = DiagonalRule.FixedNW)
	{
		return ExactGrid.Build(s, Whole(s), new SurfaceOptions { Diagonal = rule, FaceBudget = long.MaxValue });
	}

	public static SurfaceResult Tin(IElevationSource s, double maxError)
	{
		return TinBuilder.Build(s, Whole(s), new SurfaceOptions { Mode = SurfaceMode.AdaptiveTin, MaxError = maxError, FaceBudget = long.MaxValue });
	}

	public static SolidResult Solid(SurfaceResult top, double baseZ, bool cleanWalls)
	{
		return SolidBuilder.Build(top, new SolidOptions { BaseElevation = baseZ, CleanWalls = cleanWalls });
	}

	// ---- independent mesh measures -----------------------------------------------------------------------------------------------------

	public static double Area(double[] v, int[] t)
	{
		double a = 0;
		for (int i = 0; i < t.Length; i += 3)
		{
			double[] n = Cross(v, t[i], t[i + 1], t[i + 2]);
			a += 0.5 * Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
		}
		return a;
	}

	/// <summary>Signed volume by the divergence theorem about the first vertex (so large coordinates do not lose digits).</summary>
	public static double SignedVolume(double[] v, int[] t)
	{
		double ox = v[0], oy = v[1], oz = v[2];
		double s = 0;
		for (int i = 0; i < t.Length; i += 3)
		{
			int a = 3 * t[i], b = 3 * t[i + 1], c = 3 * t[i + 2];
			double ax = v[a] - ox, ay = v[a + 1] - oy, az = v[a + 2] - oz;
			double bx = v[b] - ox, by = v[b + 1] - oy, bz = v[b + 2] - oz;
			double cx = v[c] - ox, cy = v[c + 1] - oy, cz = v[c + 2] - oz;
			s += ax * (by * cz - bz * cy) - ay * (bx * cz - bz * cx) + az * (bx * cy - by * cx);
		}
		return s / 6.0;
	}

	private static double[] Cross(double[] v, int a, int b, int c)
	{
		double ux = v[3 * b] - v[3 * a], uy = v[3 * b + 1] - v[3 * a + 1], uz = v[3 * b + 2] - v[3 * a + 2];
		double wx = v[3 * c] - v[3 * a], wy = v[3 * c + 1] - v[3 * a + 1], wz = v[3 * c + 2] - v[3 * a + 2];
		return new[] { uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx };
	}

	/// <summary>Counts of a triangle mesh: vertices actually used, undirected edges, and how many edges are used once, twice, or more; plus the oriented-consistency check (every directed edge used once).</summary>
	public sealed class Topo
	{
		public int Vertices, Edges, Faces, EdgesUsedOnce, EdgesUsedTwice, EdgesUsedMore;
		public bool Oriented = true;
		public int Euler => Vertices - Edges + Faces;
		public bool ClosedManifold => EdgesUsedOnce == 0 && EdgesUsedMore == 0 && Oriented;
	}

	public static Topo Topology(int[] t)
	{
		Topo r = new Topo { Faces = t.Length / 3 };
		HashSet<int> used = new HashSet<int>(t);
		r.Vertices = used.Count;
		Dictionary<long, int> undirected = new Dictionary<long, int>();
		HashSet<long> directed = new HashSet<long>();
		for (int i = 0; i < t.Length; i += 3)
		{
			for (int k = 0; k < 3; k++)
			{
				long a = t[i + k], b = t[i + (k + 1) % 3];
				if (!directed.Add((a << 32) | (uint)b))
				{
					r.Oriented = false;
				}
				long key = a < b ? (a << 32) | (uint)b : (b << 32) | (uint)a;
				undirected[key] = undirected.TryGetValue(key, out int n) ? n + 1 : 1;
			}
		}
		r.Edges = undirected.Count;
		foreach (int n in undirected.Values)
		{
			if (n == 1) r.EdgesUsedOnce++;
			else if (n == 2) r.EdgesUsedTwice++;
			else r.EdgesUsedMore++;
		}
		return r;
	}

	/// <summary>The height of the mesh's upward faces at (x, y), by brute force; NaN when no upward face covers the point.</summary>
	public static double HeightAt(double[] v, int[] t, double x, double y, double eps = 1e-9)
	{
		for (int i = 0; i < t.Length; i += 3)
		{
			int a = 3 * t[i], b = 3 * t[i + 1], c = 3 * t[i + 2];
			double det = (v[b] - v[a]) * (v[c + 1] - v[a + 1]) - (v[c] - v[a]) * (v[b + 1] - v[a + 1]);
			if (det <= 0) continue;   // vertical or downward
			double l1 = ((x - v[a]) * (v[c + 1] - v[a + 1]) - (v[c] - v[a]) * (y - v[a + 1])) / det;
			double l2 = ((v[b] - v[a]) * (y - v[a + 1]) - (x - v[a]) * (v[b + 1] - v[a + 1])) / det;
			double l0 = 1 - l1 - l2;
			if (l0 >= -eps && l1 >= -eps && l2 >= -eps)
			{
				return l0 * v[a + 2] + l1 * v[b + 2] + l2 * v[c + 2];
			}
		}
		return double.NaN;
	}

	/// <summary>Largest |mesh height - source node height| over every valid node of the source inside the mesh's footprint.</summary>
	public static double MaxNodeError(IElevationSource s, double[] v, int[] t)
	{
		GridInfo g = s.Info;
		float[] z = new float[g.Cols * g.Rows];
		s.Read(g.Full, z);
		double worst = 0;
		for (int r = 0; r < g.Rows; r++)
		{
			for (int c = 0; c < g.Cols; c++)
			{
				float zz = z[r * g.Cols + c];
				if (zz == g.NoData) continue;
				double h = HeightAt(v, t, g.X(c), g.Y(r));
				if (double.IsNaN(h)) continue;
				worst = Math.Max(worst, Math.Abs(h - zz));
			}
		}
		return worst;
	}

	/// <summary>A closed, outward-oriented box (12 triangles, 8 vertices).</summary>
	public static (double[] v, int[] t) Box(double x0, double y0, double z0, double x1, double y1, double z1)
	{
		double[] v = { x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0, x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1 };
		int[] t =
		{
			0, 2, 1, 0, 3, 2,   // bottom (normal -z)
			4, 5, 6, 4, 6, 7,   // top (+z)
			0, 1, 5, 0, 5, 4,   // south (-y)
			1, 2, 6, 1, 6, 5,   // east (+x)
			2, 3, 7, 2, 7, 6,   // north (+y)
			3, 0, 4, 3, 4, 7,   // west (-x)
		};
		return (v, t);
	}

	/// <summary>An upside-down square pyramid: a flat top of side s at height h and the apex at height 0 below its centre. Closed and outward-oriented.</summary>
	public static (double[] v, int[] t) InvertedPyramid(double s, double h)
	{
		double[] v = { 0, 0, h, s, 0, h, s, s, h, 0, s, h, s / 2, s / 2, 0 };
		int[] t =
		{
			0, 1, 2, 0, 2, 3,   // the top, counter-clockwise seen from above
			0, 4, 1, 1, 4, 2, 2, 4, 3, 3, 4, 0,   // the four sloping sides, outward (and downward)
		};
		return (v, t);
	}

	/// <summary>Moves, rotates about z and scales a mesh: the metamorphic transformation of the property tests.</summary>
	public static double[] Transform(double[] v, double dx, double dy, double dz, double rotationDeg, double scale)
	{
		double[] r = new double[v.Length];
		double a = rotationDeg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
		for (int i = 0; i < v.Length; i += 3)
		{
			double x = v[i], y = v[i + 1], z = v[i + 2];
			r[i] = (c * x - s * y) * scale + dx;
			r[i + 1] = (s * x + c * y) * scale + dy;
			r[i + 2] = z * scale + dz;
		}
		return r;
	}

	public static (double[] v, int[] t) Copy(double[] v, int[] t) => ((double[])v.Clone(), (int[])t.Clone());

	public static string Inv(double d) => d.ToString("R", CultureInfo.InvariantCulture);
}
