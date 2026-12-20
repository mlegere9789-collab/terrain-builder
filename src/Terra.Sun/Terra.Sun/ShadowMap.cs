using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Sun;

/// <summary>The surface that receives a ground shadow map: a horizontal plane or a height field defined by meshes (a terrain).</summary>
public sealed class GroundSurface
{
	private readonly ShadowScene _terrain;
	private readonly double _z;

	private GroundSurface(ShadowScene terrain, double z)
	{
		_terrain = terrain;
		_z = z;
	}

	/// <summary>A horizontal plane at height z.</summary>
	public static GroundSurface Plane(double z)
	{
		return new GroundSurface(null, z);
	}

	/// <summary>The upper surface of terrain meshes: the point of the surface below (x, y) is found with a vertical ray from above the scene.</summary>
	public static GroundSurface Terrain(IReadOnlyList<TriMesh> terrainMeshes)
	{
		return new GroundSurface(new ShadowScene(terrainMeshes), 0.0);
	}

	/// <summary>Height of the surface at (x, y); false where there is none (outside the terrain).</summary>
	public bool TryHeight(double x, double y, out double z, out Vec3 normal)
	{
		if (_terrain == null)
		{
			z = _z;
			normal = new Vec3(0, 0, 1);
			return true;
		}
		var origin = new Vec3(x, y, _terrain.Max.Z + _terrain.Diagonal * 0.01 + 1.0);
		if (_terrain.Hit(origin, new Vec3(0, 0, -1), origin.Z - _terrain.Min.Z + _terrain.Diagonal * 0.02 + 2.0, out double t, out int m, out int tri))
		{
			z = origin.Z - t;
			Vec3 n = _terrain.Casters[m].Normal(tri);
			normal = n.Z < 0 ? -n : n;
			return true;
		}
		z = 0;
		normal = new Vec3(0, 0, 1);
		return false;
	}
}

/// <summary>Lit fraction of a rectangle of ground, on a regular grid, for one position of the Sun.</summary>
public sealed class ShadowMap
{
	public double X0 { get; }
	public double Y0 { get; }
	public double Cell { get; }
	public int Nx { get; }
	public int Ny { get; }
	/// <summary>Lit fraction per cell, 0 = fully in shadow (or facing away from the Sun), 1 = fully lit; row-major with y rows from the south.</summary>
	public float[] Lit { get; }
	/// <summary>False for cells that have no ground (outside a terrain surface).</summary>
	public bool[] Valid { get; }

	internal ShadowMap(double x0, double y0, double cell, int nx, int ny, float[] lit, bool[] valid)
	{
		X0 = x0;
		Y0 = y0;
		Cell = cell;
		Nx = nx;
		Ny = ny;
		Lit = lit;
		Valid = valid;
	}

	public float At(int ix, int iy) => Lit[iy * Nx + ix];

	/// <summary>Fraction of the valid ground that is in shadow (area weighted by cell, shade = 1 - lit).</summary>
	public double ShadowedFraction
	{
		get
		{
			double s = 0;
			int n = 0;
			for (int i = 0; i < Lit.Length; i++)
			{
				if (Valid[i])
				{
					s += 1.0 - Lit[i];
					n++;
				}
			}
			return n == 0 ? 0.0 : s / n;
		}
	}

	/// <summary>Shadowed ground area in square model units.</summary>
	public double ShadowedArea
	{
		get
		{
			double s = 0;
			for (int i = 0; i < Lit.Length; i++)
			{
				if (Valid[i])
				{
					s += 1.0 - Lit[i];
				}
			}
			return s * Cell * Cell;
		}
	}

	/// <summary>Computes the map. <paramref name="supersample"/> sub-samples per cell side (1, 2, 3, 4) give soft edges. Parallel over rows; the result does not depend on the thread count.</summary>
	public static ShadowMap Compute(ShadowScene scene, GroundSurface ground, double xMin, double yMin, double xMax, double yMax, double cell, Vec3 sunDirection, int supersample = 2, CancellationToken cancel = default(CancellationToken))
	{
		if (!(cell > 0.0) || double.IsInfinity(cell))
		{
			throw new ArgumentOutOfRangeException("cell");
		}
		if (!(xMax > xMin) || !(yMax > yMin))
		{
			throw new ArgumentException("empty rectangle");
		}
		int nx = (int)Math.Ceiling((xMax - xMin) / cell - 1e-9), ny = (int)Math.Ceiling((yMax - yMin) / cell - 1e-9);
		if ((long)nx * ny > 100000000L)
		{
			throw new ArgumentException("the map would have more than 100 million cells");
		}
		int ss = Math.Max(1, Math.Min(8, supersample));
		var lit = new float[nx * ny];
		var valid = new bool[nx * ny];
		Vec3 s = sunDirection.Unit();
		bool up = s.Z > 0.0;
		var po = new ParallelOptions { CancellationToken = cancel };
		Parallel.For(0, ny, po, iy =>
		{
			for (int ix = 0; ix < nx; ix++)
			{
				int hits = 0, total = 0;
				for (int sy = 0; sy < ss; sy++)
				{
					for (int sx = 0; sx < ss; sx++)
					{
						double x = xMin + (ix + (sx + 0.5) / ss) * cell, y = yMin + (iy + (sy + 0.5) / ss) * cell;
						if (!ground.TryHeight(x, y, out double z, out Vec3 n))
						{
							continue;
						}
						total++;
						if (up && Vec3.Dot(n, s) > 0.0 && scene.IsLit(new Vec3(x, y, z), n, s))
						{
							hits++;
						}
					}
				}
				valid[iy * nx + ix] = total > 0;
				lit[iy * nx + ix] = total == 0 ? 0f : (float)hits / total;
			}
		});
		return new ShadowMap(xMin, yMin, cell, nx, ny, lit, valid);
	}

	/// <summary>Closed outlines of the shadowed region (lit below the threshold) as polygons of (x, y), traced with marching squares on the cell centres. Outer boundaries run counter-clockwise, holes clockwise.</summary>
	public IReadOnlyList<double[]> ShadowOutlines(double threshold = 0.5)
	{
		return MarchingSquares.Trace(this, threshold);
	}
}
