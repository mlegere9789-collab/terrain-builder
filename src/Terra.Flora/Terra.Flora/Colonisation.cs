using System;
using System.Collections.Generic;

namespace Terra.Flora;

/// <summary>Space colonisation (Runions et al. 2007): a branching structure that grows towards random attractor points inside the crown envelope.</summary>
public static class Colonisation
{
	public sealed class Options
	{
		public int Attractors = 900;

		public int MaxNodes = 6000;

		/// <summary>Short terminal twigs added to every tip (they take part in the pipe model).</summary>
		public int TwigFan = 2;

		/// <summary>Foliage is attached to nodes this close (in segments) to a tip.</summary>
		public int FoliageDepth = 2;
	}

	public static TreeSkeleton Grow(TreeSpecies sp, double H, double crownScale, Rng rng, Options opt)
	{
		TreeSkeleton sk = new TreeSkeleton();
		double D = H * 0.03;
		double crownBase = Math.Max(0.02, sp.ClearTrunk) * H;
		double crownLen = H - crownBase;
		double R = 0.5 * sp.CrownRatio * H * crownScale;
		double killD = 2.0 * D;
		double infl = Math.Max(9.0 * D, 0.28 * H);
		double up = FM.Clamp(0.5 * Math.Cos(sp.BranchAngle * FM.Deg), 0.0, 0.5) - 0.05;
		// 1) trunk (or several stems) up to the crown base
		int stems = (sp.Form == GrowthForm.Multistem) ? rng.Int(3, 5) : 1;
		sk.Add(Vec3.Zero, -1);
		double stemLen = crownBase * (stems > 1 ? 0.8 : 1.0);
		int steps = Math.Max(2, (int)Math.Round(stemLen / D));
		for (int s = 0; s < stems; s++)
		{
			double az = rng.Range(0, 2 * Math.PI);
			double lean = (stems == 1) ? 0.0 : rng.Range(0.12, 0.28);
			Vec3 dir = new Vec3(Math.Cos(az) * lean, Math.Sin(az) * lean, 1.0).Unit();
			int prev = 0;
			Vec3 p = Vec3.Zero;
			for (int k = 1; k <= steps; k++)
			{
				Vec3 wob = new Vec3(rng.Gauss() * 0.02, rng.Gauss() * 0.02, 0);
				p = p + (dir + wob).Unit() * (stemLen / steps);
				prev = sk.Add(p, prev);
			}
		}
		// 2) attractors inside the crown envelope
		List<Vec3> attr = new List<Vec3>();
		int guard = 0;
		Vec3 centre = new Vec3(0, 0, crownBase);
		while (attr.Count < opt.Attractors && guard < opt.Attractors * 400)
		{
			guard++;
			double x = rng.Range(-R, R);
			double y = rng.Range(-R, R);
			double z = rng.Range(crownBase, H);
			double t = (z - crownBase) / Math.Max(crownLen, 1e-9);
			double h = Math.Sqrt(x * x + y * y);
			if (CrownProfile.Inside(sp.Form, R, h, t))
			{
				attr.Add(new Vec3(x, y, z));
			}
		}
		bool[] alive = new bool[attr.Count];
		for (int i = 0; i < alive.Length; i++)
		{
			alive[i] = true;
		}
		// 3) spatial hash of nodes
		double cell = infl;
		Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
		Func<Vec3, long> key = delegate(Vec3 q)
		{
			long cx = (long)Math.Floor(q.X / cell);
			long cy = (long)Math.Floor(q.Y / cell);
			long cz = (long)Math.Floor(q.Z / cell);
			return (cx & 0x1FFFFF) | ((cy & 0x1FFFFF) << 21) | ((cz & 0x1FFFFF) << 42);
		};
		Action<int> index = delegate(int ni)
		{
			long k = key(sk.Nodes[ni].P);
			List<int> l;
			if (!grid.TryGetValue(k, out l))
			{
				l = new List<int>();
				grid[k] = l;
			}
			l.Add(ni);
		};
		for (int i = 0; i < sk.Nodes.Count; i++)
		{
			index(i);
		}
		int iter = 0;
		while (iter++ < 600 && sk.Nodes.Count < opt.MaxNodes)
		{
			Dictionary<int, Vec3> pull = new Dictionary<int, Vec3>();
			Dictionary<int, int> pullCount = new Dictionary<int, int>();
			bool any = false;
			for (int a = 0; a < attr.Count; a++)
			{
				if (!alive[a])
				{
					continue;
				}
				any = true;
				Vec3 ap = attr[a];
				long cx = (long)Math.Floor(ap.X / cell);
				long cy = (long)Math.Floor(ap.Y / cell);
				long cz = (long)Math.Floor(ap.Z / cell);
				int best = -1;
				double bd = infl * infl;
				for (long dx = -1; dx <= 1; dx++)
				{
					for (long dy = -1; dy <= 1; dy++)
					{
						for (long dz = -1; dz <= 1; dz++)
						{
							long kk = ((cx + dx) & 0x1FFFFF) | (((cy + dy) & 0x1FFFFF) << 21) | (((cz + dz) & 0x1FFFFF) << 42);
							List<int> l;
							if (!grid.TryGetValue(kk, out l))
							{
								continue;
							}
							for (int li = 0; li < l.Count; li++)
							{
								double d2 = (sk.Nodes[l[li]].P - ap).LengthSq;
								if (d2 < bd)
								{
									bd = d2;
									best = l[li];
								}
							}
						}
					}
				}
				if (best < 0)
				{
					continue;
				}
				if (bd < killD * killD)
				{
					alive[a] = false;
					continue;
				}
				Vec3 dir = (ap - sk.Nodes[best].P).Unit();
				Vec3 cur;
				if (pull.TryGetValue(best, out cur))
				{
					pull[best] = cur + dir;
					pullCount[best] = pullCount[best] + 1;
				}
				else
				{
					pull[best] = dir;
					pullCount[best] = 1;
				}
			}
			if (!any || pull.Count == 0)
			{
				break;
			}
			List<int> keys = new List<int>(pull.Keys);
			keys.Sort();
			foreach (int ni in keys)
			{
				if (sk.Nodes.Count >= opt.MaxNodes)
				{
					break;
				}
				SkelNode nd = sk.Nodes[ni];
				Vec3 dir = pull[ni].Unit();
				double horiz = Math.Sqrt(nd.P.X * nd.P.X + nd.P.Y * nd.P.Y) / Math.Max(R, 1e-9);
				double gz = up - sp.Droop * 0.9 * FM.Clamp01(horiz * 1.2);
				Vec3 nd2 = (dir + new Vec3(0, 0, gz)).Unit();
				Vec3 np = nd.P + nd2 * D * (0.9 + 0.2 * rng.Next());
				if (np.Z < 0.02 * H)
				{
					np = new Vec3(np.X, np.Y, 0.02 * H);
				}
				int child = sk.Add(np, ni);
				index(child);
			}
		}
		// 4) depth from tips, twig fans, foliage points
		int n0 = sk.Nodes.Count;
		for (int i = 0; i < n0; i++)
		{
			SkelNode nd = sk.Nodes[i];
			if (nd.Children == 0 && i > 0 && sk.Nodes.Count + opt.TwigFan <= opt.MaxNodes + 4000)
			{
				Vec3 dir = (nd.P - sk.Nodes[nd.Parent].P).Unit();
				for (int f = 0; f < opt.TwigFan; f++)
				{
					Vec3 dd = (dir + rng.InSphere() * 0.8).Unit();
					sk.Add(nd.P + dd * (D * 0.55), i);
				}
			}
		}
		MarkFoliage(sk, opt.FoliageDepth);
		sk.AssignOrders();
		return sk;
	}

	/// <summary>Adds a foliage point at every node within the given number of segments of a tip.</summary>
	public static void MarkFoliage(TreeSkeleton sk, int depth)
	{
		int n = sk.Nodes.Count;
		int[] tipDist = new int[n];
		for (int i = 0; i < n; i++)
		{
			tipDist[i] = int.MaxValue;
		}
		for (int i = n - 1; i >= 0; i--)
		{
			SkelNode nd = sk.Nodes[i];
			if (nd.Children == 0)
			{
				tipDist[i] = 0;
			}
			if (nd.Parent >= 0 && tipDist[i] != int.MaxValue)
			{
				tipDist[nd.Parent] = Math.Min(tipDist[nd.Parent], tipDist[i] + 1);
			}
		}
		for (int i = 1; i < n; i++)
		{
			if (tipDist[i] <= depth && !sk.Nodes[i].Frond)
			{
				FoliagePoint fp = new FoliagePoint();
				fp.P = sk.Nodes[i].P;
				fp.Dir = (sk.Nodes[i].P - sk.Nodes[sk.Nodes[i].Parent].P).Unit();
				fp.Depth = tipDist[i];
				fp.Node = i;
				sk.Foliage.Add(fp);
			}
		}
	}
}
