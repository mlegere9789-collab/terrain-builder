using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Flora;

/// <summary>One node of a branching structure. Node 0 is the base of the trunk.</summary>
public sealed class SkelNode
{
	public Vec3 P;

	public int Parent = -1;

	/// <summary>Radius in metres after the pipe model has run.</summary>
	public double R;

	/// <summary>0 = trunk (the path from the base to the highest node), 1 = limbs off the trunk, and so on.</summary>
	public int Order;

	/// <summary>True when this node belongs to a palm frond rachis.</summary>
	public bool Frond;

	public int Children;
}

/// <summary>Where foliage grows: a position, the direction of the twig that carries it and its twig depth (0 = outermost).</summary>
public sealed class FoliagePoint
{
	public Vec3 P;

	public Vec3 Dir;

	public int Depth;

	public int Node;
}

/// <summary>The woody skeleton of a tree: nodes joined by segments (node to its parent), with foliage points.</summary>
public sealed class TreeSkeleton
{
	public readonly List<SkelNode> Nodes = new List<SkelNode>();

	public readonly List<FoliagePoint> Foliage = new List<FoliagePoint>();

	/// <summary>Palm crown centre (null for other trees).</summary>
	public bool IsPalm;

	public int Add(Vec3 p, int parent, bool frond = false)
	{
		SkelNode n = new SkelNode();
		n.P = p;
		n.Parent = parent;
		n.Frond = frond;
		Nodes.Add(n);
		if (parent >= 0)
		{
			Nodes[parent].Children++;
		}
		return Nodes.Count - 1;
	}

	public int SegmentCount => Nodes.Count - 1;

	public double MaxZ => Nodes.Count == 0 ? 0 : Nodes.Max((SkelNode n) => n.P.Z);

	/// <summary>Computes radii with the pipe model (parent radius^n = sum of child radius^n) with a given tip radius, then rescales so the trunk is dbh metres across at the breast height.</summary>
	public void ComputeRadii(double exponent, double dbh, double breastHeight)
	{
		int n = Nodes.Count;
		double[] acc = new double[n];
		for (int i = 0; i < n; i++)
		{
			Nodes[i].R = 0;
		}
		for (int i = n - 1; i >= 0; i--)
		{
			SkelNode nd = Nodes[i];
			double r = (nd.Children == 0) ? 1.0 : Math.Pow(acc[i], 1.0 / exponent);
			nd.R = r;
			if (nd.Parent >= 0)
			{
				acc[nd.Parent] += Math.Pow(r, exponent);
			}
		}
		// Radius at breast height measured along the trunk path.
		List<int> trunk = TrunkPath();
		double rb = Nodes[trunk[0]].R;
		for (int k = 1; k < trunk.Count; k++)
		{
			SkelNode a = Nodes[trunk[k - 1]];
			SkelNode b = Nodes[trunk[k]];
			if (b.P.Z >= breastHeight)
			{
				double t = (b.P.Z - a.P.Z) < 1e-9 ? 0 : (breastHeight - a.P.Z) / (b.P.Z - a.P.Z);
				rb = FM.Lerp(a.R, b.R, FM.Clamp01(t));
				break;
			}
			rb = b.R;
		}
		double s = (dbh * 0.5) / Math.Max(rb, 1e-9);
		for (int i = 0; i < n; i++)
		{
			Nodes[i].R *= s;
		}
	}

	/// <summary>Trunk radius at a height z, interpolated along the trunk path.</summary>
	public double TrunkRadiusAt(double z)
	{
		List<int> trunk = TrunkPath();
		double r = Nodes[trunk[0]].R;
		for (int k = 1; k < trunk.Count; k++)
		{
			SkelNode a = Nodes[trunk[k - 1]];
			SkelNode b = Nodes[trunk[k]];
			if (b.P.Z >= z)
			{
				double t = (b.P.Z - a.P.Z) < 1e-12 ? 0 : (z - a.P.Z) / (b.P.Z - a.P.Z);
				return FM.Lerp(a.R, b.R, FM.Clamp01(t));
			}
			r = b.R;
		}
		return r;
	}

	/// <summary>Indices of the trunk path from node 0 to the highest node.</summary>
	public List<int> TrunkPath()
	{
		int top = 0;
		for (int i = 1; i < Nodes.Count; i++)
		{
			if (Nodes[i].P.Z > Nodes[top].P.Z)
			{
				top = i;
			}
		}
		List<int> path = new List<int>();
		for (int k = top; k >= 0; k = Nodes[k].Parent)
		{
			path.Add(k);
		}
		path.Reverse();
		return path;
	}

	/// <summary>Assigns branch orders: the trunk path is 0; at each fork the child with the larger subtree continues the order, the others get order + 1.</summary>
	public void AssignOrders()
	{
		int n = Nodes.Count;
		int[] size = new int[n];
		for (int i = n - 1; i >= 0; i--)
		{
			size[i] += 1;
			if (Nodes[i].Parent >= 0)
			{
				size[Nodes[i].Parent] += size[i];
			}
		}
		int[] heavy = new int[n];
		for (int i = 0; i < n; i++)
		{
			heavy[i] = -1;
		}
		for (int i = 1; i < n; i++)
		{
			int p = Nodes[i].Parent;
			if (p >= 0 && (heavy[p] < 0 || size[i] > size[heavy[p]]))
			{
				heavy[p] = i;
			}
		}
		HashSet<int> trunk = new HashSet<int>(TrunkPath());
		for (int i = 0; i < n; i++)
		{
			SkelNode nd = Nodes[i];
			if (i == 0 || trunk.Contains(i))
			{
				nd.Order = 0;
			}
			else
			{
				int p = nd.Parent;
				nd.Order = (heavy[p] == i) ? Nodes[p].Order : Nodes[p].Order + 1;
			}
		}
	}

	/// <summary>Number of tips (nodes without children).</summary>
	public int TipCount => Nodes.Count((SkelNode n) => n.Children == 0);

	/// <summary>Largest relative violation of the pipe model over all forks (0 = exact), measured on the rescaled radii.</summary>
	public double PipeModelError(double exponent)
	{
		double[] acc = new double[Nodes.Count];
		for (int i = 1; i < Nodes.Count; i++)
		{
			acc[Nodes[i].Parent] += Math.Pow(Nodes[i].R, exponent);
		}
		double worst = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			if (Nodes[i].Children > 0)
			{
				double expect = Math.Pow(acc[i], 1.0 / exponent);
				worst = Math.Max(worst, Math.Abs(expect - Nodes[i].R) / Math.Max(Nodes[i].R, 1e-12));
			}
		}
		return worst;
	}

	public TreeSkeleton Clone()
	{
		TreeSkeleton c = new TreeSkeleton();
		c.IsPalm = IsPalm;
		foreach (SkelNode n in Nodes)
		{
			SkelNode m = new SkelNode();
			m.P = n.P;
			m.Parent = n.Parent;
			m.R = n.R;
			m.Order = n.Order;
			m.Frond = n.Frond;
			m.Children = n.Children;
			c.Nodes.Add(m);
		}
		foreach (FoliagePoint f in Foliage)
		{
			FoliagePoint g = new FoliagePoint();
			g.P = f.P;
			g.Dir = f.Dir;
			g.Depth = f.Depth;
			g.Node = f.Node;
			c.Foliage.Add(g);
		}
		return c;
	}

	/// <summary>Horizontal distance from the trunk axis that 97 percent of the nodes stay within (a robust crown radius that ignores single long outliers).</summary>
	public double RobustRadial()
	{
		if (Nodes.Count == 0)
		{
			return 0;
		}
		double[] r = Nodes.Select((SkelNode n) => Math.Sqrt(n.P.X * n.P.X + n.P.Y * n.P.Y)).OrderBy((double x) => x).ToArray();
		return r[Math.Min(r.Length - 1, (int)Math.Floor(r.Length * 0.97))];
	}

	/// <summary>Scales the skeleton horizontally (not in height) so that the robust crown diameter is the given width times 0.92.</summary>
	public void FitCrownWidth(double width)
	{
		double cur = RobustRadial() * 2.0;
		if (cur < 1e-9 || width <= 0)
		{
			return;
		}
		double f = width * 0.92 / cur;
		foreach (SkelNode n in Nodes)
		{
			n.P = new Vec3(n.P.X * f, n.P.Y * f, n.P.Z);
		}
		foreach (FoliagePoint fp in Foliage)
		{
			fp.P = new Vec3(fp.P.X * f, fp.P.Y * f, fp.P.Z);
		}
	}

	public void ScaleAll(double s)
	{
		for (int i = 0; i < Nodes.Count; i++)
		{
			Nodes[i].P = Nodes[i].P * s;
			Nodes[i].R *= s;
		}
		foreach (FoliagePoint f in Foliage)
		{
			f.P = f.P * s;
		}
	}
}

/// <summary>Relative crown radius (0..1) at relative height t (0 = crown base, 1 = crown top), by growth form.</summary>
public static class CrownProfile
{
	public static double Radius(GrowthForm form, double t)
	{
		t = FM.Clamp01(t);
		double e = 1.0 - (2.0 * t - 1.0) * (2.0 * t - 1.0);
		double ellipse = Math.Sqrt(Math.Max(0.0, e));
		switch (form)
		{
			case GrowthForm.Spreading:
				{
					double u = Math.Abs(2.0 * t - 1.0);
					return Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(u, 2.6)), 1.0 / 2.6);
				}
			case GrowthForm.Vase:
				return (0.25 + 0.75 * Math.Pow(t, 0.7)) * Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(t, 5.0)));
			case GrowthForm.Conical:
			case GrowthForm.Columnar:
				return Math.Pow(1.0 - t, form == GrowthForm.Conical ? 0.9 : 0.55) * Math.Min(1.0, 0.3 + t * 12.0);
			case GrowthForm.Umbrella:
				return Math.Pow(ellipse, 0.7);
			default:
				return ellipse;
		}
	}

	/// <summary>True when a point (horizontal distance h from the axis, height fraction t) lies inside the crown envelope of radius R.</summary>
	public static bool Inside(GrowthForm form, double R, double h, double t)
	{
		return t >= 0 && t <= 1 && h <= R * Radius(form, t);
	}
}
