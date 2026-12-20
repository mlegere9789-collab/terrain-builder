using System;
using System.Collections.Generic;

namespace Terra.Figures;

/// <summary>Smooth radius profile along a chain: knots (s, ax, ay) with s in 0..1, interpolated with a cosine ease.</summary>
internal sealed class Profile
{
	public readonly double[] S;

	public readonly double[] Ax;

	public readonly double[] Ay;

	public Profile(params double[] triples)
	{
		int n = triples.Length / 3;
		S = new double[n];
		Ax = new double[n];
		Ay = new double[n];
		for (int i = 0; i < n; i++)
		{
			S[i] = triples[i * 3];
			Ax[i] = triples[i * 3 + 1];
			Ay[i] = triples[i * 3 + 2];
		}
	}

	private Profile(double[] s, double[] ax, double[] ay)
	{
		S = s;
		Ax = ax;
		Ay = ay;
	}

	public Profile Scaled(double fx, double fy, double s)
	{
		double[] ax = new double[S.Length];
		double[] ay = new double[S.Length];
		for (int i = 0; i < S.Length; i++)
		{
			ax[i] = Ax[i] * fx * s;
			ay[i] = Ay[i] * fy * s;
		}
		return new Profile((double[])S.Clone(), ax, ay);
	}

	/// <summary>Multiplies the knots by per-knot factors (for shaping by sex or build).</summary>
	public Profile Shaped(Func<double, double> fx, Func<double, double> fy)
	{
		double[] ax = new double[S.Length];
		double[] ay = new double[S.Length];
		for (int i = 0; i < S.Length; i++)
		{
			ax[i] = Ax[i] * fx(S[i]);
			ay[i] = Ay[i] * fy(S[i]);
		}
		return new Profile((double[])S.Clone(), ax, ay);
	}

	public void At(double s, out double ax, out double ay)
	{
		if (s <= S[0])
		{
			ax = Ax[0];
			ay = Ay[0];
			return;
		}
		for (int i = 1; i < S.Length; i++)
		{
			if (s <= S[i])
			{
				double t = (s - S[i - 1]) / Math.Max(S[i] - S[i - 1], 1e-12);
				double e = 0.5 - 0.5 * Math.Cos(Math.PI * t);
				// blend linear and cosine so single knots do not make visible plateaus
				double w = 0.5 * t + 0.5 * e;
				ax = Ax[i - 1] + (Ax[i] - Ax[i - 1]) * w;
				ay = Ay[i - 1] + (Ay[i] - Ay[i - 1]) * w;
				return;
			}
		}
		ax = Ax[S.Length - 1];
		ay = Ay[S.Length - 1];
	}

	/// <summary>Mean of ax*ay (times pi) over the chain, i.e. the cross-section area averaged along s.</summary>
	public double MeanArea()
	{
		const int n = 200;
		double sum = 0;
		for (int i = 0; i < n; i++)
		{
			At((i + 0.5) / n, out double ax, out double ay);
			sum += Math.PI * ax * ay;
		}
		return sum / n;
	}
}

/// <summary>A stretch of a tube with its own material and radius multiplier (a sleeve, a trouser leg, a shoe).</summary>
internal sealed class Zone
{
	public double S0;

	public double S1;

	public int Material;

	public double Mul = 1.0;

	public Func<double, int> BySector;

	public Zone(double s0, double s1, int material, double mul = 1.0)
	{
		S0 = s0;
		S1 = s1;
		Material = material;
		Mul = mul;
	}
}

internal static class Sweeper
{
	public static V3 Hermite(V3[] p, int i, double t, double[] cum)
	{
		int n = p.Length;
		V3 p0 = p[i], p1 = p[i + 1];
		V3 m0 = i == 0 ? (p1 - p0) : (p[i + 1] - p[i - 1]) * 0.5;
		V3 m1 = i + 2 >= n ? (p1 - p0) : (p[i + 2] - p[i]) * 0.5;
		double t2 = t * t, t3 = t2 * t;
		double h00 = 2 * t3 - 3 * t2 + 1, h10 = t3 - 2 * t2 + t, h01 = -2 * t3 + 3 * t2, h11 = t3 - t2;
		return p0 * h00 + m0 * h10 + p1 * h01 + m1 * h11;
	}

	/// <summary>
	/// Rings along a chain of points with per-point rotations. <paramref name="axes"/> turns a rotation into the two cross-section axes.
	/// Zones may overlap nothing; at each zone boundary two rings are emitted so the change of radius is a crisp step.
	/// </summary>
	public static List<Ring> Rings(V3[] pts, Q[] rots, Profile prof, double spacing, IList<Zone> zones, Func<Q, V3[]> axes, out double[] sOfRing, out int[] zoneOfRing, double sStart = 0.0, double sEnd = 1.0)
	{
		int n = pts.Length;
		double[] cum = new double[n];
		for (int i = 1; i < n; i++)
		{
			cum[i] = cum[i - 1] + V3.Distance(pts[i], pts[i - 1]);
		}
		double total = Math.Max(cum[n - 1], 1e-9);
		// sample list (s, zone index)
		List<double> ss = new List<double>();
		for (int i = 0; i + 1 < n; i++)
		{
			double len = cum[i + 1] - cum[i];
			int steps = Math.Max(1, (int)Math.Ceiling(len / Math.Max(spacing, 1e-4)));
			for (int k = 0; k < steps; k++)
			{
				ss.Add((cum[i] + len * k / steps) / total);
			}
		}
		ss.Add(1.0);
		// restrict to [sStart, sEnd]
		List<double> samples = new List<double>();
		samples.Add(sStart);
		foreach (double s in ss)
		{
			if (s > sStart + 1e-9 && s < sEnd - 1e-9)
			{
				samples.Add(s);
			}
		}
		samples.Add(sEnd);
		List<Ring> rings = new List<Ring>();
		List<double> sOut = new List<double>();
		List<int> zOut = new List<int>();
		int zoneIdx(double s, bool preferNext)
		{
			if (zones == null)
			{
				return -1;
			}
			for (int z = 0; z < zones.Count; z++)
			{
				if (s >= zones[z].S0 - 1e-12 && s <= zones[z].S1 + 1e-12)
				{
					if (preferNext && s >= zones[z].S1 - 1e-12 && z + 1 < zones.Count)
					{
						continue;
					}
					return z;
				}
			}
			return -1;
		}
		void Emit(double s, int zone)
		{
			double sc = s * total;
			int seg = 0;
			while (seg + 2 < n && sc > cum[seg + 1])
			{
				seg++;
			}
			double len = Math.Max(cum[seg + 1] - cum[seg], 1e-12);
			double t = M.Clamp((sc - cum[seg]) / len, 0, 1);
			V3 c = Hermite(pts, seg, t, cum);
			Q q = Q.Slerp(rots[seg], rots[seg + 1], t);
			V3[] ax = axes(q);
			prof.At(s, out double ax1, out double ay1);
			double mul = zone >= 0 ? zones[zone].Mul : 1.0;
			rings.Add(new Ring { C = c, Ex = ax[0], Ey = ax[1], Ax = ax1 * mul, Ay = ay1 * mul });
			sOut.Add(s);
			zOut.Add(zone);
		}
		// zone boundaries become extra samples
		List<double> boundaries = new List<double>();
		if (zones != null)
		{
			foreach (Zone z in zones)
			{
				if (z.S0 > sStart + 1e-9 && z.S0 < sEnd - 1e-9)
				{
					boundaries.Add(z.S0);
				}
				if (z.S1 > sStart + 1e-9 && z.S1 < sEnd - 1e-9)
				{
					boundaries.Add(z.S1);
				}
			}
		}
		List<double> all = new List<double>(samples);
		all.AddRange(boundaries);
		all.Sort();
		double last = double.NaN;
		foreach (double s in all)
		{
			if (!double.IsNaN(last) && Math.Abs(s - last) < 1e-9)
			{
				continue;
			}
			last = s;
			bool isBoundary = false;
			foreach (double b in boundaries)
			{
				if (Math.Abs(b - s) < 1e-9)
				{
					isBoundary = true;
				}
			}
			if (isBoundary)
			{
				int zPrev = ZonePrev(zones, s);
				int zNext = ZoneNext(zones, s);
				if (zPrev >= 0 && zNext >= 0 && zPrev != zNext && Math.Abs(zones[zPrev].Mul - zones[zNext].Mul) > 1e-9)
				{
					Emit(s, zPrev);
					Emit(s, zNext);
				}
				else
				{
					Emit(s, zNext >= 0 ? zNext : zPrev);
				}
			}
			else
			{
				Emit(s, zoneIdx(s, false));
			}
		}
		sOfRing = sOut.ToArray();
		zoneOfRing = zOut.ToArray();
		return rings;
	}

	private static int ZonePrev(IList<Zone> zones, double s)
	{
		if (zones == null)
		{
			return -1;
		}
		for (int z = 0; z < zones.Count; z++)
		{
			if (Math.Abs(zones[z].S1 - s) < 1e-9)
			{
				return z;
			}
		}
		for (int z = 0; z < zones.Count; z++)
		{
			if (s > zones[z].S0 && s < zones[z].S1)
			{
				return z;
			}
		}
		return -1;
	}

	private static int ZoneNext(IList<Zone> zones, double s)
	{
		if (zones == null)
		{
			return -1;
		}
		for (int z = 0; z < zones.Count; z++)
		{
			if (Math.Abs(zones[z].S0 - s) < 1e-9)
			{
				return z;
			}
		}
		for (int z = 0; z < zones.Count; z++)
		{
			if (s > zones[z].S0 && s < zones[z].S1)
			{
				return z;
			}
		}
		return -1;
	}

	/// <summary>
	/// Rounds the ends: extra rings shrink along a quarter ellipse; the returned apex points are the poles the caps should fan to.
	/// A round of 0 leaves that end open for a flat cap.
	/// </summary>
	public static List<Ring> RoundEnds(List<Ring> rings, V3 startDir, V3 endDir, double startRound, double endRound, int steps, out V3? startApex, out V3? endApex)
	{
		List<Ring> res = new List<Ring>();
		startApex = null;
		endApex = null;
		if (startRound > 0)
		{
			Ring r0 = rings[0];
			for (int k = 1; k < steps; k++)
			{
				double a = (double)k / steps * Math.PI / 2;
				Ring r = r0.Copy();
				r.C = r0.C - startDir * (startRound * Math.Sin(a));
				r.Ax = r0.Ax * Math.Cos(a);
				r.Ay = r0.Ay * Math.Cos(a);
				res.Insert(0, r);
			}
			startApex = r0.C - startDir * startRound;
		}
		res.AddRange(rings);
		if (endRound > 0)
		{
			Ring r1 = rings[rings.Count - 1];
			for (int k = 1; k < steps; k++)
			{
				double a = (double)k / steps * Math.PI / 2;
				Ring r = r1.Copy();
				r.C = r1.C + endDir * (endRound * Math.Sin(a));
				r.Ax = r1.Ax * Math.Cos(a);
				r.Ay = r1.Ay * Math.Cos(a);
				res.Add(r);
			}
			endApex = r1.C + endDir * endRound;
		}
		return res;
	}
}
