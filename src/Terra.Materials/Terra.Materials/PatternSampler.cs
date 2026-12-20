using System;

namespace Terra.Materials;

/// <summary>What a pattern generator returns for one point of the tile.</summary>
public struct PatternSample
{
	/// <summary>Relief height, 0..1 (drives the normal and bump maps).</summary>
	public double H;

	/// <summary>Lightness variation, 0..1 (0.5 = neutral).</summary>
	public double Tone;

	/// <summary>A reproducible 0..1 value per cell (brick, stone, plank).</summary>
	public double Cell;

	/// <summary>Mortar, grout or joint coverage, 0..1.</summary>
	public double Gap;

	/// <summary>Extra roughness, 0..1 (wet spots, worn spots, rust).</summary>
	public double Wear;
}

/// <summary>
/// The procedural pattern generators. All of them are periodic in u and in v with period 1 (they only use whole numbers of
/// repeats), so a baked tile joins its neighbours without a visible seam. v grows upwards on the surface.
/// Fields read by each generator: Bricks: Cols, Rows, Gap, Stagger, Aspect, Freq, Octaves, Detail.
/// Planks: Cols (boards per tile length), Rows (boards across), Gap, Aspect, Aux (ring count), Detail. Stones: Cols, Rows, Gap, Jitter, Dome, Freq, Detail.
/// RoofTiles: Cols, Rows, Gap, Stagger, Aux (curvature), Aux2 (edge shadow), Jitter (tile height variation). Waves: Freq, Aux (amplitude), Detail.
/// Grass: Cols (blade columns), Rows, Freq, Contrast, Detail. Speckle: Cols (grain size), Aux (crack amount), Aux2 (aggregate), Detail, Freq.
/// Marble: Cols, Rows (vein directions), Aux (warp), Freq. Brushed: Rows (streak count), Detail. Ribs: Cols (ribs), Aux (0 corrugated, 1 standing seam), Detail.
/// Glass: Freq, Detail. Weave: Cols, Rows, Detail. Blotch: Freq, Octaves, Contrast, Detail.
/// </summary>
public static class PatternSampler
{
	public static PatternSample Sample(PatternSpec p, double u, double v, uint seed)
	{
		if (p.Vertical)
		{
			double t = u;
			u = v;
			v = t;
		}
		u = Mx.Wrap01(u);
		v = Mx.Wrap01(v);
		switch (p.Kind)
		{
		case PatternKind.Bricks:
			return Bricks(p, u, v, seed);
		case PatternKind.Planks:
			return Planks(p, u, v, seed);
		case PatternKind.Stones:
			return Stones(p, u, v, seed);
		case PatternKind.RoofTiles:
			return RoofTiles(p, u, v, seed);
		case PatternKind.Waves:
			return Waves(p, u, v, seed);
		case PatternKind.Grass:
			return Grass(p, u, v, seed);
		case PatternKind.Speckle:
			return Speckle(p, u, v, seed);
		case PatternKind.Marble:
			return Marble(p, u, v, seed);
		case PatternKind.Brushed:
			return Brushed(p, u, v, seed);
		case PatternKind.Ribs:
			return Ribs(p, u, v, seed);
		case PatternKind.Glass:
			return GlassPane(p, u, v, seed);
		case PatternKind.Weave:
			return Weave(p, u, v, seed);
		default:
			return Blotch(p, u, v, seed);
		}
	}

	private static int Pos(int n, int fallback)
	{
		return n < 1 ? fallback : n;
	}

	private static int Even(int n)
	{
		n = Pos(n, 2);
		return (n & 1) == 0 ? n : n + 1;
	}

	private static PatternSample Blotch(PatternSpec p, double u, double v, uint seed)
	{
		int f = Pos(p.Freq, 4);
		double h = Noise.Wfbm(u, v, f, Pos(p.Octaves, 4), 0.5, seed);
		double fine = Noise.Value(u, v, 256, 256, seed + 31U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.5 + (h - 0.5) * (0.6 + p.Contrast) + (fine - 0.5) * 0.3 * p.Detail);
		s.Tone = Mx.Sat(0.5 + (Noise.Wfbm(u, v, f + 1, Pos(p.Octaves, 4), 0.55, seed + 101U) - 0.5) * (0.8 + p.Contrast) + (fine - 0.5) * 0.35 * p.Detail);
		s.Cell = Noise.Value(u, v, Math.Max(2, f / 2), Math.Max(2, f / 2), seed + 7U);
		s.Wear = Mx.Sat(h);
		return s;
	}

	private static PatternSample Bricks(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 4);
		int rows = Math.Abs(p.Stagger) > 1e-9 ? Even(p.Rows) : Pos(p.Rows, 4);
		double yv = v * rows;
		int r = (int)Math.Floor(yv);
		double fy = yv - r;
		double off = (r & 1) == 1 ? p.Stagger : 0.0;
		double xv = u * cols + off;
		int c = (int)Math.Floor(xv);
		double fx = xv - c;
		int cc = Mx.Mod(c, cols);
		double id = Noise.Rand(cc, r, seed + 3U);
		double dx = Math.Min(fx, 1.0 - fx) * p.Aspect;
		double dy = Math.Min(fy, 1.0 - fy);
		double d = Math.Min(dx, dy);
		double half = Mx.Clamp(p.Gap, 0.0, 0.5) * 0.5;
		double gap = half <= 0.0 ? 0.0 : 1.0 - Mx.Smooth(half * 0.7, half * 1.3 + 0.004, d);
		double bevel = Mx.Smooth(half, half + 0.07, d);
		int f = Pos(p.Freq, 16);
		double n = Noise.Fbm(u, v, f, Pos(p.Octaves, 4), 0.55, seed);
		double fine = Noise.Value(u, v, 192, 192, seed + 5U);
		PatternSample s = default(PatternSample);
		double top = 0.62 + 0.2 * bevel + (n - 0.5) * 0.35 * p.Detail + (fine - 0.5) * 0.12 * p.Detail + (id - 0.5) * 0.06;
		s.H = Mx.Sat(Mx.Lerp(top, 0.1, gap));
		s.Tone = Mx.Sat(0.5 + (Noise.Fbm(u, v, f / 2 + 1, 4, 0.5, seed + 17U) - 0.5) * 1.1 + (fine - 0.5) * 0.4);
		s.Cell = id;
		s.Gap = gap;
		s.Wear = Mx.Sat(n);
		return s;
	}

	private static PatternSample Planks(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 2);
		int rows = Pos(p.Rows, 6);
		double yv = v * rows;
		int r = (int)Math.Floor(yv);
		double fy = yv - r;
		double joint = Noise.Rand(r, 0, seed + 9U);
		double xv = u * cols + joint;
		int c = (int)Math.Floor(xv);
		double fx = xv - c;
		int cc = Mx.Mod(c, cols);
		double id = Noise.Rand(cc, r, seed + 3U);
		double dx = Math.Min(fx, 1.0 - fx) * p.Aspect;
		double dy = Math.Min(fy, 1.0 - fy);
		double d = Math.Min(dx, dy);
		double half = Mx.Clamp(p.Gap, 0.0, 0.5) * 0.5;
		double gap = half <= 0.0 ? 0.0 : 1.0 - Mx.Smooth(half * 0.7, half * 1.3 + 0.004, d);
		uint ps = unchecked(seed + (uint)(id * 65535.0));
		double warp = Noise.Fbm(u, v, 2, rows * 3, 3, 0.5, ps);
		double rings = 0.5 + 0.5 * Math.Sin(2.0 * Math.PI * (fy * Math.Max(0.5, p.Aux) + warp * 2.0 + id * 3.0));
		double streak = Noise.Value(u + id, v, 3, rows * 24, ps + 5U);
		double fine = Noise.Value(u, v, 8, Math.Max(32, rows * 64), seed + 77U);
		double grain = 0.45 * rings + 0.35 * streak + 0.2 * fine;
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(Mx.Lerp(0.6 + (grain - 0.5) * 0.18 * (0.5 + p.Detail), 0.08, gap));
		s.Tone = Mx.Sat(0.5 + (grain - 0.5) * 1.3);
		s.Cell = id;
		s.Gap = gap;
		s.Wear = Mx.Sat(streak);
		return s;
	}

	private static PatternSample Stones(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 6);
		int rows = Pos(p.Rows, 6);
		Noise.CellHit h = Noise.Cells(u, v, cols, rows, Mx.Clamp(p.Jitter, 0.0, 1.0), seed);
		double edge = h.D2 - h.D1;
		double half = Mx.Clamp(p.Gap, 0.0, 0.6) * 0.5;
		double gap = half <= 0.0 ? 0.0 : 1.0 - Mx.Smooth(half * 0.6, half * 1.4 + 0.01, edge);
		double dome = 1.0 - Mx.Clamp(p.Dome, 0.0, 1.0) * Mx.Clamp(h.D1 * 1.4, 0.0, 1.0) * Mx.Clamp(h.D1 * 1.4, 0.0, 1.0);
		int f = Pos(p.Freq, 24);
		double n = Noise.Fbm(u, v, f, 4, 0.55, seed + 3U);
		double fine = Noise.Value(u, v, 256, 256, seed + 9U);
		PatternSample s = default(PatternSample);
		double top = 0.4 + 0.45 * dome + (n - 0.5) * 0.25 * p.Detail + (fine - 0.5) * 0.1 * p.Detail + (h.Id - 0.5) * 0.12;
		s.H = Mx.Sat(Mx.Lerp(top, 0.05, gap));
		s.Tone = Mx.Sat(0.5 + (n - 0.5) * 1.2 + (fine - 0.5) * 0.35);
		s.Cell = h.Id;
		s.Gap = gap;
		s.Wear = Mx.Sat(n);
		return s;
	}

	private static PatternSample RoofTiles(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 6);
		int rows = Math.Abs(p.Stagger) > 1e-9 ? Even(p.Rows) : Pos(p.Rows, 6);
		double yv = v * rows;
		int r = (int)Math.Floor(yv);
		double fy = yv - r;
		double off = (r & 1) == 1 ? p.Stagger : 0.0;
		double xv = u * cols + off;
		int c = (int)Math.Floor(xv);
		double fx = xv - c;
		int cc = Mx.Mod(c, cols);
		double id = Noise.Rand(cc, r, seed + 3U);
		double side = Math.Min(fx, 1.0 - fx);
		double half = Mx.Clamp(p.Gap, 0.0, 0.5) * 0.5;
		double gap = half <= 0.0 ? 0.0 : 1.0 - Mx.Smooth(half * 0.6, half * 1.4 + 0.004, side);
		// the exposed lower edge of each tile is thick, the upper part is covered by the next course
		double thick = 1.0 - fy;
		double lift = 0.25 + 0.7 * thick * thick;
		double curve = p.Aux * (0.5 - 0.5 * Math.Cos(2.0 * Math.PI * fx));
		double shadow = Mx.Clamp(p.Aux2, 0.0, 1.0) * (1.0 - Mx.Smooth(0.0, 0.28, fy));
		double n = Noise.Fbm(u, v, 14, 4, 0.55, seed);
		double fine = Noise.Value(u, v, 192, 192, seed + 5U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(Mx.Lerp(lift * 0.8 + 0.18 * curve + (id - 0.5) * 0.08 * p.Jitter + (n - 0.5) * 0.12 * p.Detail + (fine - 0.5) * 0.06, 0.04, gap));
		s.Tone = Mx.Sat(0.5 + (n - 0.5) * 1.2 - shadow * 0.55 + (fine - 0.5) * 0.3);
		s.Cell = id;
		s.Gap = Mx.Sat(gap + shadow * 0.0);
		s.Wear = Mx.Sat(n);
		return s;
	}

	private static readonly int[,] WaveDirs = new int[8, 2] { { 2, 1 }, { -3, 2 }, { 5, 3 }, { 4, -5 }, { 7, 2 }, { -6, 7 }, { 9, -4 }, { 3, 8 } };

	private static PatternSample Waves(PatternSpec p, double u, double v, uint seed)
	{
		int k = Pos(p.Freq, 1);
		double wu = (Noise.Value(u, v, 4, 4, seed + 0x51U) - 0.5) * 0.12;
		double wv = (Noise.Value(u, v, 4, 4, seed + 0x52U) - 0.5) * 0.12;
		double su = u + wu;
		double sv = v + wv;
		double sum = 0.0;
		double amp = 1.0;
		double norm = 0.0;
		for (int i = 0; i < 8; i++)
		{
			double phase = Noise.Rand(i, 77, seed) * 2.0 * Math.PI;
			double arg = 2.0 * Math.PI * (WaveDirs[i, 0] * k * su + WaveDirs[i, 1] * k * sv) + phase;
			sum += amp * Math.Sin(arg);
			norm += amp;
			amp *= 0.72;
		}
		double w = 0.5 + 0.5 * sum / norm;
		double fine = Noise.Fbm(u, v, 24, 3, 0.5, seed + 4U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.5 + (w - 0.5) * (0.5 + Mx.Clamp(p.Aux, 0.0, 2.0)) + (fine - 0.5) * 0.12 * p.Detail);
		s.Tone = Mx.Sat(0.5 + (w - 0.5) * 0.9 + (fine - 0.5) * 0.2);
		s.Cell = fine;
		s.Wear = 0.0;
		return s;
	}

	private static PatternSample Grass(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 96);
		int rows = Pos(p.Rows, 24);
		double blades = Noise.Value(u, v, cols, rows, seed);
		double blades2 = Noise.Value(u, v, cols * 2, rows * 3, seed + 13U);
		double clump = Noise.Wfbm(u, v, Pos(p.Freq, 6), 4, 0.55, seed + 29U, 0.12);
		double patch = Noise.Fbm(u, v, 3, 3, 0.5, seed + 31U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.35 + 0.35 * blades + 0.2 * blades2 + 0.2 * (clump - 0.5));
		s.Tone = Mx.Sat(0.5 + (clump - 0.5) * (0.6 + p.Contrast) + (blades - 0.5) * 0.6 * p.Detail + (blades2 - 0.5) * 0.3);
		s.Cell = patch;
		s.Gap = 0.0;
		s.Wear = Mx.Sat(1.0 - clump);
		return s;
	}

	private static PatternSample Speckle(PatternSpec p, double u, double v, uint seed)
	{
		int g = Pos(p.Cols, 256);
		double a = Noise.Value(u, v, g, g, seed);
		double b = Noise.Value(u, v, g / 2, g / 2, seed + 3U);
		double c = Noise.Value(u, v, g / 4, g / 4, seed + 5U);
		double grain = 0.5 * a + 0.3 * b + 0.2 * c;
		double broad = Noise.Wfbm(u, v, Pos(p.Freq, 5), 4, 0.5, seed + 41U);
		double agg = 0.0;
		if (p.Aux2 > 0.0)
		{
			int n = Math.Max(8, g / 6);
			Noise.CellHit h = Noise.Cells(u, v, n, n, 1.0, seed + 61U);
			double pick = h.Id > 1.0 - Mx.Clamp(p.Aux2, 0.0, 1.0) ? 1.0 : 0.0;
			agg = pick * (1.0 - Mx.Smooth(0.12, 0.3, h.D1));
		}
		double crack = 0.0;
		if (p.Aux > 0.0)
		{
			double ridge = Math.Abs(Noise.Fbm(u, v, 3, 3, 4, 0.5, seed + 71U) - 0.5) * 2.0;
			crack = (1.0 - Mx.Smooth(0.0, 0.035, ridge)) * Mx.Clamp(p.Aux, 0.0, 1.0);
		}
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.5 + (grain - 0.5) * 0.7 * (0.4 + p.Detail) + agg * 0.25 - crack * 0.45);
		s.Tone = Mx.Sat(0.5 + (grain - 0.5) * 0.9 * p.Detail + (broad - 0.5) * (0.4 + p.Contrast) + agg * 0.4 - crack * 0.5);
		s.Cell = broad;
		s.Gap = crack;
		s.Wear = Mx.Sat(broad * 0.6 + agg * 0.4);
		return s;
	}

	private static PatternSample Marble(PatternSpec p, double u, double v, uint seed)
	{
		int k1 = Pos(p.Cols, 1);
		int k2 = Math.Max(0, p.Rows);
		double warp = (Noise.Fbm(u, v, Pos(p.Freq, 4), 5, 0.55, seed) - 0.5) * Math.Max(0.2, p.Aux);
		double vein = Math.Abs(Math.Sin(Math.PI * (k1 * u + k2 * v + warp)));
		double thin = 1.0 - Mx.Smooth(0.0, 0.13, vein);
		double soft = 1.0 - Mx.Smooth(0.0, 0.5, vein);
		double fine = Noise.Value(u, v, 256, 256, seed + 3U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.6 + (fine - 0.5) * 0.04);
		s.Tone = Mx.Sat(0.62 - 0.45 * thin - 0.2 * soft * p.Contrast + (fine - 0.5) * 0.12 * p.Detail);
		s.Cell = soft;
		s.Gap = 0.0;
		s.Wear = Mx.Sat(thin);
		return s;
	}

	private static PatternSample Brushed(PatternSpec p, double u, double v, uint seed)
	{
		int rows = Pos(p.Rows, 128);
		double a = Noise.Value(u, v, 2, rows, seed);
		double b = Noise.Value(u, v, 4, rows * 2, seed + 7U);
		double c = Noise.Value(u, v, 8, rows * 4, seed + 11U);
		double broad = Noise.Fbm(u, v, 3, 3, 0.5, seed + 13U);
		double streak = 0.45 * a + 0.35 * b + 0.2 * c;
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.5 + (streak - 0.5) * 0.25 * (0.3 + p.Detail));
		s.Tone = Mx.Sat(0.5 + (streak - 0.5) * 0.9 * p.Detail + (broad - 0.5) * (0.3 + p.Contrast));
		s.Cell = broad;
		s.Wear = Mx.Sat(streak);
		return s;
	}

	private static PatternSample Ribs(PatternSpec p, double u, double v, uint seed)
	{
		int n = Pos(p.Cols, 8);
		double x = Mx.Wrap01(u * n);
		double profile;
		if (p.Aux >= 0.5)
		{
			profile = 0.45 + 0.5 * (1.0 - Mx.Smooth(0.0, 0.1, Math.Min(x, 1.0 - x)));
		}
		else
		{
			profile = 0.5 + 0.5 * Math.Sin(2.0 * Math.PI * x);
		}
		double a = Noise.Value(u, v, 2, 192, seed);
		double b = Noise.Value(u, v, 6, 384, seed + 5U);
		double broad = Noise.Fbm(u, v, 4, 3, 0.5, seed + 9U);
		double streak = 0.6 * a + 0.4 * b;
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(profile * 0.85 + (streak - 0.5) * 0.06 * p.Detail);
		s.Tone = Mx.Sat(0.5 + (profile - 0.5) * 0.35 + (streak - 0.5) * 0.5 * p.Detail + (broad - 0.5) * (0.3 + p.Contrast));
		s.Cell = broad;
		s.Wear = Mx.Sat(streak);
		return s;
	}

	private static PatternSample GlassPane(PatternSpec p, double u, double v, uint seed)
	{
		double smudge = Noise.Fbm(u, v, Pos(p.Freq, 3), 4, 0.5, seed);
		double fine = Noise.Value(u, v, 128, 128, seed + 3U);
		PatternSample s = default(PatternSample);
		s.H = 0.5;
		s.Tone = Mx.Sat(0.5 + (smudge - 0.5) * 0.35 * p.Detail + (fine - 0.5) * 0.05 * p.Detail);
		s.Cell = smudge;
		s.Wear = Mx.Sat((smudge - 0.35) * 1.4) * p.Detail;
		return s;
	}

	private static PatternSample Weave(PatternSpec p, double u, double v, uint seed)
	{
		int cols = Pos(p.Cols, 32);
		int rows = Pos(p.Rows, 32);
		double a = Math.Sin(2.0 * Math.PI * cols * u);
		double b = Math.Sin(2.0 * Math.PI * rows * v);
		double over = 0.5 + 0.5 * a * b;
		double yarn = 0.5 + 0.25 * Math.Sin(2.0 * Math.PI * cols * u * 4.0) + 0.25 * Math.Sin(2.0 * Math.PI * rows * v * 4.0);
		double n = Noise.Wfbm(u, v, 6, 4, 0.55, seed);
		double fine = Noise.Value(u, v, 256, 256, seed + 3U);
		PatternSample s = default(PatternSample);
		s.H = Mx.Sat(0.35 + 0.4 * over + 0.1 * yarn + (fine - 0.5) * 0.15 * p.Detail);
		s.Tone = Mx.Sat(0.5 + (over - 0.5) * 0.6 + (n - 0.5) * 0.7 + (fine - 0.5) * 0.3 * p.Detail);
		s.Cell = n;
		s.Wear = Mx.Sat(n);
		return s;
	}
}
