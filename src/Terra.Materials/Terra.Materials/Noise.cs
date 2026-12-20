using System;

namespace Terra.Materials;

/// <summary>
/// Integer hashing and periodic noise. Every field here repeats exactly with an integer period, which is
/// what makes the baked textures seamless: a texture whose pattern uses whole periods tiles without a join.
/// All maths is deterministic (integer hashes, no System.Random) so the same seed gives the same pixels on every machine.
/// </summary>
public static class Noise
{
	public static uint Mix(uint x)
	{
		unchecked
		{
			x ^= x >> 16;
			x *= 0x7feb352dU;
			x ^= x >> 15;
			x *= 0x846ca68bU;
			x ^= x >> 16;
			return x;
		}
	}

	public static uint Hash(int x, int y, uint seed)
	{
		unchecked
		{
			uint h = seed * 0x9e3779b1U + 0x85ebca6bU;
			h = Mix(h ^ (uint)x * 0xc2b2ae35U);
			h = Mix(h ^ (uint)y * 0x27d4eb2fU);
			return h;
		}
	}

	/// <summary>A reproducible value in [0,1) for the cell (x,y).</summary>
	public static double Rand(int x, int y, uint seed)
	{
		return (Hash(x, y, seed) >> 8) / 16777216.0;
	}

	/// <summary>Value noise in [0,1] that repeats every <paramref name="px"/> by <paramref name="py"/> lattice cells; u and v are in tile units (0..1 covers the tile).</summary>
	public static double Value(double u, double v, int px, int py, uint seed)
	{
		if (px < 1)
		{
			px = 1;
		}
		if (py < 1)
		{
			py = 1;
		}
		double x = u * px;
		double y = v * py;
		double fx = Math.Floor(x);
		double fy = Math.Floor(y);
		int ix = (int)fx;
		int iy = (int)fy;
		double tx = Mx.Quintic(x - fx);
		double ty = Mx.Quintic(y - fy);
		int x0 = Mx.Mod(ix, px);
		int y0 = Mx.Mod(iy, py);
		int x1 = (x0 + 1) % px;
		int y1 = (y0 + 1) % py;
		double a = Rand(x0, y0, seed);
		double b = Rand(x1, y0, seed);
		double c = Rand(x0, y1, seed);
		double d = Rand(x1, y1, seed);
		return Mx.Lerp(Mx.Lerp(a, b, tx), Mx.Lerp(c, d, tx), ty);
	}

	/// <summary>Fractal sum of periodic value noise, normalised to [0,1]. The base period doubles with every octave, so the result stays periodic.</summary>
	public static double Fbm(double u, double v, int px, int py, int octaves, double gain, uint seed)
	{
		if (octaves < 1)
		{
			octaves = 1;
		}
		if (octaves > 10)
		{
			octaves = 10;
		}
		double sum = 0.0;
		double amp = 1.0;
		double norm = 0.0;
		int fx = Math.Max(1, px);
		int fy = Math.Max(1, py);
		for (int o = 0; o < octaves; o++)
		{
			sum += amp * Value(u, v, fx, fy, seed + (uint)(o * 7919));
			norm += amp;
			amp *= gain;
			fx *= 2;
			fy *= 2;
			if (fx > 4096 || fy > 4096)
			{
				break;
			}
		}
		return sum / norm;
	}

	public static double Fbm(double u, double v, int period, int octaves, double gain, uint seed)
	{
		return Fbm(u, v, period, period, octaves, gain, seed);
	}

	/// <summary>
	/// Fractal noise whose sampling position is bent by a second, slow noise (domain warp), which removes the
	/// square look of plain lattice noise. The warp is periodic too, so the result still tiles.
	/// </summary>
	public static double Wfbm(double u, double v, int period, int octaves, double gain, uint seed, double amount = 0.09)
	{
		double wu = (Value(u, v, 3, 3, seed + 0x1001U) - 0.5) * amount;
		double wv = (Value(u, v, 3, 3, seed + 0x2002U) - 0.5) * amount;
		return Fbm(Mx.Wrap01(u + wu), Mx.Wrap01(v + wv), period, octaves, gain, seed);
	}

	/// <summary>Distances to the nearest and second nearest feature point of a periodic Voronoi diagram with nx by ny cells.</summary>
	public readonly struct CellHit
	{
		public CellHit(double d1, double d2, int cx, int cy, double id, double lx, double ly)
		{
			D1 = d1;
			D2 = d2;
			Cx = cx;
			Cy = cy;
			Id = id;
			Lx = lx;
			Ly = ly;
		}

		/// <summary>Distance to the nearest point, in cell units.</summary>
		public double D1 { get; }

		/// <summary>Distance to the second nearest point, in cell units.</summary>
		public double D2 { get; }

		public int Cx { get; }

		public int Cy { get; }

		/// <summary>A reproducible value in [0,1) belonging to the nearest cell.</summary>
		public double Id { get; }

		/// <summary>Offset from the feature point, in cell units.</summary>
		public double Lx { get; }

		public double Ly { get; }
	}

	public static CellHit Cells(double u, double v, int nx, int ny, double jitter, uint seed)
	{
		if (nx < 1)
		{
			nx = 1;
		}
		if (ny < 1)
		{
			ny = 1;
		}
		double x = u * nx;
		double y = v * ny;
		int bx = (int)Math.Floor(x);
		int by = (int)Math.Floor(y);
		double best = double.MaxValue;
		double second = double.MaxValue;
		int bcx = 0;
		int bcy = 0;
		double blx = 0.0;
		double bly = 0.0;
		for (int j = -1; j <= 1; j++)
		{
			for (int i = -1; i <= 1; i++)
			{
				int cx = bx + i;
				int cy = by + j;
				int wx = Mx.Mod(cx, nx);
				int wy = Mx.Mod(cy, ny);
				double px = cx + 0.5 + (Rand(wx, wy, seed) - 0.5) * jitter;
				double py = cy + 0.5 + (Rand(wx, wy, seed ^ 0xa5a5a5a5U) - 0.5) * jitter;
				double dx = px - x;
				double dy = py - y;
				double d = Math.Sqrt(dx * dx + dy * dy);
				if (d < best)
				{
					second = best;
					best = d;
					bcx = wx;
					bcy = wy;
					blx = x - px;
					bly = y - py;
				}
				else if (d < second)
				{
					second = d;
				}
			}
		}
		return new CellHit(best, second, bcx, bcy, Rand(bcx, bcy, seed ^ 0x5bd1e995U), blx, bly);
	}
}
