using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Flora;

/// <summary>Level of detail of a generated tree.</summary>
public enum TreeLod
{
	/// <summary>Every branch and leaf card.</summary>
	High = 0,
	/// <summary>Thin twigs dropped, larger and fewer leaf clusters.</summary>
	Medium = 1,
	/// <summary>Trunk, main limbs and foliage blobs.</summary>
	Low = 2,
	/// <summary>Trunk and a few crown ellipsoids (a few hundred triangles) for distant trees and large groves.</summary>
	Proxy = 3
}

/// <summary>Builds the render mesh of a tree skeleton for a level of detail and a seasonal state.</summary>
public static class TreeMeshBuilder
{
	public sealed class Request
	{
		public TreeSpecies Species;

		public TreeSkeleton Skeleton;

		public LeafState State;

		public TreeLod Lod;

		public ulong Seed;

		public double Height;

		public double CrownWidth;

		/// <summary>Triangle budget; leaves and thin twigs are thinned until the mesh fits.</summary>
		public int MaxTriangles = 120000;
	}

	public static FMesh Build(Request rq)
	{
		double leafKeep = 1.0;
		double twigCut = 0.0;
		FMesh m = null;
		int budget = rq.MaxTriangles;
		for (int attempt = 0; attempt < 16; attempt++)
		{
			m = BuildOnce(rq, leafKeep, twigCut);
			int tris = m.TriangleCount;
			if (tris <= budget)
			{
				return m;
			}
			int bark = m.CountSlot(Slot.Bark);
			int other = Math.Max(1, tris - bark);
			if (bark > 0.5 * budget)
			{
				// too much wood: drop the thinnest twigs first
				twigCut = (twigCut <= 0.0) ? 0.03 : Math.Min(0.9, twigCut * 1.6);
			}
			else
			{
				// the wood fits: thin the leaves in proportion to what is left of the budget
				double room = Math.Max(0.0, budget - bark);
				leafKeep *= Math.Max(0.1, Math.Min(0.9, 0.93 * room / other));
			}
		}
		return m;
	}

	/// <summary>Density and colour used by the blob/proxy levels: blossom counts as foliage with the flower colour.</summary>
	internal static void Visual(TreeSpecies sp, LeafState st, out double dens, out Rgb col)
	{
		dens = st.Density;
		col = st.LeafColour;
		if (sp.HasFlower && st.Flower > 0.02)
		{
			double f = FM.Clamp01(st.Flower * 0.8);
			col = Rgb.Lerp(col, sp.FlowerColour, f);
			dens = Math.Max(dens, f * 0.8);
		}
	}

	private static int PackColour(Rgb c, double bright)
	{
		return c.Scale(bright).Packed;
	}

	internal static FMesh BuildOnce(Request rq, double leafKeep, double twigCut)
	{
		TreeSpecies sp = rq.Species;
		TreeSkeleton sk = rq.Skeleton;
		LeafState st = rq.State;
		TreeLod lod = rq.Lod;
		FMesh mesh = new FMesh();
		double trunkR = Math.Max(sk.Nodes[0].R, 1e-6);
		// 1) wood
		double cutFrac = (lod == TreeLod.High) ? 0.0 : ((lod == TreeLod.Medium) ? 0.045 : 0.2);
		cutFrac = Math.Max(cutFrac, twigCut * 0.5);
		bool woodOnlyTrunk = lod == TreeLod.Proxy;
		for (int i = 1; i < sk.Nodes.Count; i++)
		{
			SkelNode nd = sk.Nodes[i];
			SkelNode par = sk.Nodes[nd.Parent];
			if (woodOnlyTrunk && nd.Order > 0)
			{
				continue;
			}
			double frac = nd.R / trunkR;
			if (frac < cutFrac && nd.Order > 0)
			{
				continue;
			}
			int sides;
			if (lod == TreeLod.Proxy)
			{
				sides = 5;
			}
			else if (lod == TreeLod.Low)
			{
				sides = (frac > 0.5) ? 6 : 4;
			}
			else if (lod == TreeLod.Medium)
			{
				sides = (frac > 0.5) ? 8 : ((frac > 0.12) ? 5 : 3);
			}
			else
			{
				sides = (frac > 0.5) ? 12 : ((frac > 0.2) ? 8 : ((frac > 0.07) ? 5 : 3));
			}
			if (nd.Frond)
			{
				sides = 3;
			}
			double r0 = par.R;
			if (nd.Parent == 0)
			{
				r0 *= 1.25;
			}
			int before = mesh.VertexCount;
			mesh.AddFrustum(par.P, r0, nd.P, nd.R, sides, Slot.Bark, nd.Children == 0);
			int bark = PackColour(sp.Bark, 0.9 + 0.2 * Hash01(rq.Seed, i));
			for (int v = before; v < mesh.VertexCount; v++)
			{
				mesh.Color[v] = bark;
			}
		}
		// 2) foliage
		if (st.Density > 0.015 || st.Flower > 0.02 || st.Fruit > 0.02)
		{
			if (lod == TreeLod.High || lod == TreeLod.Medium)
			{
				AddCards(mesh, rq, leafKeep);
			}
			else if (lod == TreeLod.Low)
			{
				AddBlobs(mesh, rq);
			}
			else
			{
				AddProxyCrown(mesh, rq);
			}
		}
		return mesh;
	}

	internal static double Hash01(ulong seed, int i)
	{
		ulong z = seed + 0x9E3779B97F4A7C15UL * (ulong)(i + 1);
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		z ^= z >> 31;
		return (z >> 11) * (1.0 / 9007199254740992.0);
	}

	private static double MeanSegment(TreeSkeleton sk)
	{
		double s = 0;
		int n = 0;
		foreach (FoliagePoint f in sk.Foliage)
		{
			SkelNode nd = sk.Nodes[f.Node];
			if (nd.Parent >= 0)
			{
				s += (nd.P - sk.Nodes[nd.Parent].P).Length;
				n++;
			}
		}
		return n == 0 ? 0.1 : s / n;
	}

	private static void AddCards(FMesh mesh, Request rq, double leafKeep)
	{
		TreeSpecies sp = rq.Species;
		TreeSkeleton sk = rq.Skeleton;
		LeafState st = rq.State;
		bool medium = rq.Lod == TreeLod.Medium;
		double seg = MeanSegment(sk);
		double ls = sp.LeafSize;
		bool spray = sp.Leaf == LeafKind.Needle || sp.Leaf == LeafKind.Scale;
		bool frond = sp.Leaf == LeafKind.Frond;
		double cw = spray ? Math.Max(seg * 1.1, ls * 3.0) : (frond ? seg * 1.05 : ls * 0.75);
		double ch = spray ? Math.Max(seg * 1.4, ls * 4.0) : (frond ? Math.Max(ls * 0.28, 0.1) : ls);
		if (sp.Leaf == LeafKind.Compound)
		{
			cw = ls * 0.5;
			ch = ls;
		}
		int perPoint = spray ? 2 : (frond ? 2 : 4);
		if (medium)
		{
			perPoint = Math.Max(1, perPoint / 2);
			cw *= 1.8;
			ch *= 1.8;
		}
		double keep = FM.Clamp01(st.Density) * leafKeep * (medium ? 0.85 : 1.0);
		int ixFoliage = 0;
		foreach (FoliagePoint fp in sk.Foliage)
		{
			ixFoliage++;
			double u = Hash01(rq.Seed ^ 0xA5A5UL, ixFoliage);
			if (!frond && u > keep)
			{
				continue;
			}
			if (frond && u > leafKeep)
			{
				continue;
			}
			Rng r = new Rng(rq.Seed ^ (ulong)(ixFoliage * 7919));
			for (int k = 0; k < perPoint; k++)
			{
				Vec3 pos = fp.P + r.InSphere() * (frond ? 0.0 : Math.Max(seg * 0.5, ls));
				Vec3 axisU;
				Vec3 axisV;
				if (frond)
				{
					Vec3 side = Vec3.Cross(fp.Dir, Vec3.UnitZ).Unit();
					if (side.LengthSq < 1e-6)
					{
						side = new Vec3(1, 0, 0);
					}
					double sgn = (k % 2 == 0) ? 1.0 : -1.0;
					Vec3 outDir = (side * sgn + new Vec3(0, 0, -0.55) + fp.Dir * 0.25).Unit();
					axisV = outDir * ch * (0.6 + 0.4 * Math.Sin(Math.PI * Math.Min(1.0, (double)(fp.Node % 17 + 3) / 20.0)));
					axisU = fp.Dir * cw;
					pos = fp.P + axisV * 0.5;
				}
				else
				{
					Vec3 nrm = (fp.Dir * 0.5 + r.InSphere()).Unit();
					axisU = nrm.Perpendicular() * cw;
					axisV = Vec3.Cross(nrm, axisU).Unit() * ch;
					if (sp.Leaf == LeafKind.Compound || sp.Droop > 0.2)
					{
						axisV = (axisV + new Vec3(0, 0, -ch * 0.8)).Unit() * ch;
					}
				}
				int before = mesh.VertexCount;
				Slot slot = spray ? Slot.Needle : Slot.Leaf;
				mesh.AddCard(pos, axisU, axisV, slot);
				int col = PackColour(st.LeafColour, 0.88 + 0.24 * r.Next());
				for (int v = before; v < mesh.VertexCount; v++)
				{
					mesh.Color[v] = col;
				}
			}
			if (st.Flower > 0.02 && sp.HasFlower && Hash01(rq.Seed ^ 0xF10UL, ixFoliage) < st.Flower * 0.7)
			{
				double fs = FM.Clamp(Math.Max(ls * 1.2, 0.06), 0.05, 0.35);
				Vec3 nrm = (fp.Dir * 0.3 + r.InSphere()).Unit();
				int before = mesh.VertexCount;
				mesh.AddCard(fp.P + nrm * fs * 0.4, nrm.Perpendicular() * fs, Vec3.Cross(nrm, nrm.Perpendicular()).Unit() * fs, Slot.Flower);
				int col = PackColour(sp.FlowerColour, 0.92 + 0.16 * r.Next());
				for (int v = before; v < mesh.VertexCount; v++)
				{
					mesh.Color[v] = col;
				}
			}
			if (st.Fruit > 0.02 && sp.HasFruit && Hash01(rq.Seed ^ 0xF7UL, ixFoliage) < st.Fruit * 0.3 && mesh.TriangleCount < rq.MaxTriangles)
			{
				double fr = FM.Clamp(ls * 0.18, 0.012, 0.05);
				int before = mesh.VertexCount;
				mesh.AddEllipsoid(fp.P + new Vec3(0, 0, -fr * 1.5), new Vec3(fr, fr, fr), 3, 5, Slot.Fruit);
				int col = PackColour(sp.FruitColour, 0.9 + 0.2 * r.Next());
				for (int v = before; v < mesh.VertexCount; v++)
				{
					mesh.Color[v] = col;
				}
			}
		}
	}

	private static void AddBlobs(FMesh mesh, Request rq)
	{
		TreeSkeleton sk = rq.Skeleton;
		LeafState st = rq.State;
		double cell = (rq.Species.Leaf == LeafKind.Frond) ? Math.Max(rq.CrownWidth / 2.2, 0.5) : Math.Max(rq.CrownWidth / 4.2, rq.Height / 10.0);
		Dictionary<long, List<FoliagePoint>> cells = new Dictionary<long, List<FoliagePoint>>();
		foreach (FoliagePoint fp in sk.Foliage)
		{
			long cx = (long)Math.Floor(fp.P.X / cell) & 0x1FFFFF;
			long cy = (long)Math.Floor(fp.P.Y / cell) & 0x1FFFFF;
			long cz = (long)Math.Floor(fp.P.Z / cell) & 0x1FFFFF;
			long k = cx | (cy << 21) | (cz << 42);
			List<FoliagePoint> l;
			if (!cells.TryGetValue(k, out l))
			{
				l = new List<FoliagePoint>();
				cells[k] = l;
			}
			l.Add(fp);
		}
		bool frond = rq.Species.Leaf == LeafKind.Frond;
		double vd;
		Rgb vc;
		Visual(rq.Species, st, out vd, out vc);
		foreach (long k in cells.Keys.OrderBy((long x) => x))
		{
			List<FoliagePoint> l = cells[k];
			if (l.Count < 2)
			{
				continue;
			}
			Vec3 c = Vec3.Zero;
			foreach (FoliagePoint f in l)
			{
				c = c + f.P;
			}
			c = c * (1.0 / l.Count);
			double ext = 0;
			double extZ = 0;
			foreach (FoliagePoint f in l)
			{
				ext = Math.Max(ext, Math.Sqrt((f.P.X - c.X) * (f.P.X - c.X) + (f.P.Y - c.Y) * (f.P.Y - c.Y)));
				extZ = Math.Max(extZ, Math.Abs(f.P.Z - c.Z));
			}
			double grow = 0.35 + 0.65 * Math.Sqrt(vd);
			double rx = Math.Max(cell * 0.32, ext * 1.15) * grow;
			double rz = Math.Max(cell * 0.28, extZ * 1.15) * grow * (frond ? 0.35 : 1.0);
			int before = mesh.VertexCount;
			mesh.AddEllipsoid(c, new Vec3(rx, rx, rz), 3, 6, rq.Species.Leaf == LeafKind.Needle || rq.Species.Leaf == LeafKind.Scale ? Slot.Needle : Slot.Leaf);
			int col = PackColour(vc, 0.85 + 0.2 * Hash01(rq.Seed, (int)(k & 0xFFFF)));
			for (int v = before; v < mesh.VertexCount; v++)
			{
				mesh.Color[v] = col;
			}
		}
	}

	private static void AddProxyCrown(FMesh mesh, Request rq)
	{
		TreeSpecies sp = rq.Species;
		LeafState st = rq.State;
		double H = rq.Height;
		double crownBase = Math.Max(0.02, sp.ClearTrunk) * H;
		double len = H - crownBase;
		double R = rq.CrownWidth * 0.5;
		double vd;
		Rgb vc;
		Visual(sp, st, out vd, out vc);
		double grow = 0.4 + 0.6 * Math.Sqrt(vd);
		int col = PackColour(vc, 1.0);
		Slot slot = (sp.Leaf == LeafKind.Needle || sp.Leaf == LeafKind.Scale) ? Slot.Needle : Slot.Leaf;
		if (sp.Leaf == LeafKind.Frond)
		{
			int before = mesh.VertexCount;
			mesh.AddEllipsoid(new Vec3(0, 0, H - len * 0.1), new Vec3(R * grow, R * grow, Math.Max(len * 0.18, R * 0.25)), 3, 8, slot);
			for (int v = before; v < mesh.VertexCount; v++)
			{
				mesh.Color[v] = col;
			}
			return;
		}
		int[] steps = new int[] { 1, 3, 5 };
		foreach (int s in steps)
		{
			double t = s / 6.0;
			double rr = Math.Max(R * CrownProfile.Radius(sp.Form, t), R * 0.12) * grow;
			double zc = crownBase + len * t;
			int before = mesh.VertexCount;
			mesh.AddEllipsoid(new Vec3(0, 0, zc), new Vec3(rr * 1.05, rr * 1.05, len * 0.22), 3, 8, slot);
			for (int v = before; v < mesh.VertexCount; v++)
			{
				mesh.Color[v] = col;
			}
		}
	}
}
