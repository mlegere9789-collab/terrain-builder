using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Flora;

namespace Terra.Plants;

/// <summary>Everything that defines one generated plant.</summary>
public sealed class PlantGenSpec
{
	public PlantSpecies Species;

	/// <summary>Total height in metres (the mesh is exactly this tall).</summary>
	public double Height = 1.0;

	/// <summary>Width (spread) in metres; 0 takes it from the species proportions.</summary>
	public double Width;

	/// <summary>Variant seed: the same seed always gives the same plant.</summary>
	public ulong Seed = 1;

	public TreeLod Lod = TreeLod.Medium;

	public PlantState State;

	/// <summary>Not used for the look of the plant (its state is given or neutral); NaN = not given.</summary>
	public double Latitude = double.NaN;

	public DateTime Date = new DateTime(2024, 7, 15);
}

public sealed class PlantGenResult
{
	public FMesh Mesh;

	/// <summary>The way the plant is drawn: tree, shrub, clump, tuft, bamboo, rosette, fern, mat, pads or column.</summary>
	public string Family;

	/// <summary>Id of the Terra.Flora tree that stands in for the plant when it is a tree without its own Flora species (empty otherwise).</summary>
	public string ProxyFloraId = "";

	public double Height;

	public double Width;

	public int Triangles => Mesh.TriangleCount;
}

public static class PlantGenerator
{
	public static PlantGenResult Generate(PlantGenSpec spec)
	{
		if (spec == null || spec.Species == null)
		{
			throw new ArgumentNullException("spec");
		}
		if (!(spec.Height >= 0.02) || spec.Height > 150.0 || !FM.Finite(spec.Height))
		{
			throw PlantsErrors.Of(PlantsMessages.BadSetting("Height", spec.Height, 0.02, 150.0));
		}
		PlantSpecies s = spec.Species;
		PlantState st = spec.State ?? new PlantState { Density = 1.0, LeafColour = Rgb.FromHex("55853A"), FlowerColour = PlantSeasons.FlowerRgb(s.FlowerColour) };
		PlantGenResult r = new PlantGenResult();
		r.Height = spec.Height;
		double width = spec.Width > 0 ? spec.Width : Math.Max(0.02, PlantTraits.SpreadTypical(s) * spec.Height / Math.Max(0.02, PlantTraits.HeightTypical(s)));
		r.Width = width;
		if (s.IsTreeLike)
		{
			r.Family = "tree";
			string id = s.FloraId.Length > 0 ? s.FloraId : TreeArchetypes.For(s);
			if (s.FloraId.Length == 0)
			{
				r.ProxyFloraId = id;
			}
			TreeSpec ts = new TreeSpec();
			ts.SpeciesId = id;
			ts.Height = spec.Height;
			ts.Seed = spec.Seed;
			ts.Lod = spec.Lod;
			ts.Date = spec.Date;
			ts.Latitude = spec.Latitude;
			ts.CrownScale = s.FloraId.Length > 0 ? 1.0 : FM.Clamp(width / Math.Max(0.1, TreeCrown(id) * spec.Height), 0.5, 1.5);
			LeafState ls = new LeafState();
			ls.Density = st.Density;
			ls.LeafColour = st.LeafColour;
			ls.Flower = st.Flower;
			ls.Fruit = st.Fruit;
			ls.Phase = st.Phase;
			ts.StateOverride = ls;
			r.Mesh = TreeGenerator.Generate(ts).Mesh;
			return r;
		}
		Rng rng = new Rng(spec.Seed ^ FM.Hash(s.Id));
		FMesh m = new FMesh();
		double lodFactor = spec.Lod == TreeLod.High ? 1.0 : (spec.Lod == TreeLod.Medium ? 0.55 : (spec.Lod == TreeLod.Low ? 0.28 : 0.0));
		bool proxy = spec.Lod == TreeLod.Proxy;
		switch (s.Form)
		{
			case PlantForm.Shrub:
			case PlantForm.Climber:
				r.Family = s.Form == PlantForm.Climber ? "column" : "shrub";
				Shrub(m, s, st, spec.Height, s.Form == PlantForm.Climber ? Math.Min(width, spec.Height * 0.35) : width, rng, lodFactor, proxy);
				break;
			case PlantForm.Grass:
				r.Family = "tuft";
				Tuft(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			case PlantForm.Bamboo:
				r.Family = "bamboo";
				Bamboo(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			case PlantForm.Fern:
				r.Family = "fern";
				Fern(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			case PlantForm.Succulent:
				r.Family = "rosette";
				Rosette(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			case PlantForm.Groundcover:
				r.Family = "mat";
				Mat(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			case PlantForm.Aquatic:
				r.Family = "pads";
				Pads(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
			default:
				r.Family = "clump";
				Clump(m, s, st, spec.Height, width, rng, lodFactor, proxy);
				break;
		}
		FitHeight(m, spec.Height);
		r.Mesh = m;
		return r;
	}

	private static double TreeCrown(string floraId)
	{
		TreeSpecies t = SpeciesLibrary.Find(floraId);
		return t == null ? 0.7 : t.CrownRatio;
	}

	/// <summary>Scales the mesh vertically so its top is exactly the requested height and its lowest point is the ground.</summary>
	private static void FitHeight(FMesh m, double height)
	{
		if (m.V.Count == 0)
		{
			return;
		}
		Bounds3 b = m.Bounds();
		double top = b.Max.Z;
		double bottom = b.Min.Z;
		double f = top - bottom < 1e-12 ? 1.0 : height / (top - bottom);
		for (int i = 0; i < m.V.Count; i++)
		{
			Vec3 p = m.V[i];
			m.V[i] = new Vec3(p.X, p.Y, (p.Z - bottom) * f);
		}
	}

	private static int Packed(Rgb c)
	{
		return c.Packed;
	}

	private static int Vary(Rgb c, Rng rng, double amount)
	{
		double f = 1.0 + rng.Range(-amount, amount);
		return c.Scale(f).Packed;
	}

	private static void Quad(FMesh m, Vec3 a, Vec3 b, Vec3 c, Vec3 d, Slot slot, int colour)
	{
		int ia = m.AddVertex(a, new Vec2(0, 0), colour);
		int ib = m.AddVertex(b, new Vec2(1, 0), colour);
		int ic = m.AddVertex(c, new Vec2(1, 1), colour);
		int id = m.AddVertex(d, new Vec2(0, 1), colour);
		m.AddQuad(ia, ib, ic, id, slot);
	}

	/// <summary>A leaf card from a base point along a direction (azimuth, elevation in radians), lying flat across its width.</summary>
	private static void Leaf(FMesh m, Vec3 at, double azimuth, double elevation, double length, double width, Slot slot, int colour)
	{
		Vec3 dir = new Vec3(Math.Cos(azimuth) * Math.Cos(elevation), Math.Sin(azimuth) * Math.Cos(elevation), Math.Sin(elevation));
		Vec3 side = new Vec3(-Math.Sin(azimuth), Math.Cos(azimuth), 0.0);
		Vec3 tip = at + dir * length;
		Vec3 mid = at + dir * (length * 0.5);
		Quad(m, at, mid - side * (width * 0.5), tip, mid + side * (width * 0.5), slot, colour);
	}

	private static void Blob(FMesh m, Vec3 c, Vec3 radii, Slot slot, int colour, int rings, int segs)
	{
		int first = m.V.Count;
		m.AddEllipsoid(c, radii, rings, segs, slot);
		for (int i = first; i < m.V.Count; i++)
		{
			m.Color[i] = colour;
		}
	}

	private static Rgb Ground(PlantState st)
	{
		return st.LeafColour;
	}

	// ------------------------------------------------------------------ shrub and climber

	private static void Shrub(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.02, w * 0.5);
		if (proxy)
		{
			Blob(m, new Vec3(0, 0, h * 0.5), new Vec3(r, r, h * 0.5), Slot.Leaf, Packed(Ground(st)), 4, 6);
			return;
		}
		int stems = Math.Max(3, (int)Math.Round(7 * (0.4 + 0.6 * lod)));
		double stemR = Math.Max(0.004, h * 0.012);
		List<Vec3> tops = new List<Vec3>();
		for (int i = 0; i < stems; i++)
		{
			double az = 2.0 * Math.PI * (i + rng.Next() * 0.5) / stems;
			double lean = r * rng.Range(0.25, 0.85);
			Vec3 b = new Vec3(Math.Cos(az) * r * 0.08, Math.Sin(az) * r * 0.08, 0.0);
			Vec3 mid = new Vec3(Math.Cos(az) * lean * 0.5, Math.Sin(az) * lean * 0.5, h * 0.5);
			Vec3 top = new Vec3(Math.Cos(az) * lean, Math.Sin(az) * lean, h * rng.Range(0.8, 1.0));
			m.AddFrustum(b, stemR, mid, stemR * 0.7, 5, Slot.Bark);
			m.AddFrustum(mid, stemR * 0.7, top, stemR * 0.4, 5, Slot.Bark);
			tops.Add(top);
		}
		// foliage clumps along the upper stems
		int clumps = (int)Math.Round(26 * (0.3 + 0.7 * lod) * st.Density);
		for (int i = 0; i < clumps; i++)
		{
			Vec3 t = tops[rng.Int(0, tops.Count)];
			double k = rng.Range(0.35, 1.0);
			Vec3 c = new Vec3(t.X * k + rng.Range(-0.15, 0.15) * r, t.Y * k + rng.Range(-0.15, 0.15) * r, Math.Max(h * 0.15, t.Z * k));
			double cr = Math.Max(0.015, r * rng.Range(0.22, 0.4));
			Blob(m, c, new Vec3(cr, cr, cr * 0.8), Slot.Leaf, Vary(Ground(st), rng, 0.12), 3, 6);
		}
		// flowers and fruit sit on the outside of the foliage
		int flowers = (int)Math.Round(18 * lod * st.Flower * 2.0);
		for (int i = 0; i < flowers; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double rr = r * rng.Range(0.55, 1.0);
			double fr = Math.Max(0.008, Math.Min(h, r) * 0.05);
			Blob(m, new Vec3(Math.Cos(az) * rr, Math.Sin(az) * rr, h * rng.Range(0.4, 1.0)), new Vec3(fr, fr, fr), Slot.Flower, Packed(st.FlowerColour), 3, 5);
		}
		int fruits = (int)Math.Round(14 * lod * st.Fruit * 2.0);
		for (int i = 0; i < fruits; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double rr = r * rng.Range(0.4, 0.9);
			double fr = Math.Max(0.006, Math.Min(h, r) * 0.035);
			Blob(m, new Vec3(Math.Cos(az) * rr, Math.Sin(az) * rr, h * rng.Range(0.3, 0.9)), new Vec3(fr, fr, fr), Slot.Fruit, Packed(Rgb.FromHex("B83A2A")), 3, 5);
		}
	}

	// ------------------------------------------------------------------ clump (perennial, annual, bulb, vegetable)

	private static void Clump(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.02, w * 0.5);
		bool leafy = s.Crop != null && s.Crop.Kind == CropKind.Vegetable && s.Bloom.Count == 0 || s.Crop != null && (s.Crop.Kind == CropKind.Vegetable || s.Crop.Kind == CropKind.Herb) && s.Form != PlantForm.Perennial && st.Flower < 0.05;
		if (proxy)
		{
			Blob(m, new Vec3(0, 0, h * 0.3), new Vec3(r, r, h * 0.3), Slot.Leaf, Packed(Ground(st)), 3, 6);
			if (st.Flower > 0.05)
			{
				Blob(m, new Vec3(0, 0, h * 0.9), new Vec3(r * 0.5, r * 0.5, h * 0.1), Slot.Flower, Packed(st.FlowerColour), 3, 6);
			}
			return;
		}
		int leaves = Math.Max(4, (int)Math.Round(18 * (0.3 + 0.7 * lod) * Math.Max(0.15, st.Density)));
		double leafLen = Math.Max(0.02, (leafy ? h : h * 0.45) * 1.0);
		double leafWid = Math.Max(0.01, Math.Min(leafLen * 0.45, r * 0.8));
		bool dormant = st.Density < 0.1;
		for (int i = 0; i < leaves; i++)
		{
			double az = 2.0 * Math.PI * (i + rng.Next() * 0.4) / leaves;
			double el = rng.Range(0.25, leafy ? 1.1 : 0.9);
			double len = leafLen * rng.Range(0.6, 1.0) * (dormant ? 0.25 : 1.0);
			Leaf(m, new Vec3(Math.Cos(az) * r * 0.05, Math.Sin(az) * r * 0.05, 0.0), az, el, len, leafWid, Slot.Leaf, Vary(Ground(st), rng, 0.12));
		}
		if (leafy)
		{
			return;
		}
		if (st.Flower > 0.03 || st.Fruit > 0.03)
		{
			int stalks = Math.Max(1, (int)Math.Round((s.Form == PlantForm.Bulb ? 1 : 2 + 6 * lod) * Math.Max(0.4, st.Flower)));
			int head = (int)(FM.Hash(s.Genus) % 3);
			for (int i = 0; i < stalks; i++)
			{
				double az = rng.Range(0, 2.0 * Math.PI);
				double lean = r * rng.Range(0.0, 0.5);
				Vec3 b = new Vec3(Math.Cos(az) * r * 0.1, Math.Sin(az) * r * 0.1, 0.0);
				Vec3 t = new Vec3(Math.Cos(az) * lean, Math.Sin(az) * lean, h * rng.Range(0.85, 1.0));
				m.AddFrustum(b, Math.Max(0.002, h * 0.006), t, Math.Max(0.0015, h * 0.004), 4, Slot.Bark);
				double hr = Math.Max(0.01, Math.Min(r * 0.35, h * 0.12));
				if (head == 0)
				{
					int petals = Math.Max(5, (int)Math.Round(10 * (0.5 + 0.5 * lod)));
					for (int p = 0; p < petals; p++)
					{
						double pa = 2.0 * Math.PI * p / petals;
						Leaf(m, t, pa, 0.2, hr, hr * 0.5, Slot.Flower, Packed(st.FlowerColour));
					}
					Blob(m, t, new Vec3(hr * 0.25, hr * 0.25, hr * 0.2), Slot.Fruit, Packed(Rgb.FromHex("7A5A2A")), 3, 5);
				}
				else if (head == 1)
				{
					for (int k = 0; k < 4; k++)
					{
						Blob(m, t - new Vec3(0, 0, k * hr * 0.9), new Vec3(hr * (1.0 - 0.18 * k) * 0.6, hr * (1.0 - 0.18 * k) * 0.6, hr * 0.5), Slot.Flower, Packed(st.FlowerColour), 3, 5);
					}
				}
				else
				{
					Blob(m, t, new Vec3(hr, hr, hr * 0.8), Slot.Flower, Packed(st.FlowerColour), 3, 6);
				}
			}
		}
	}

	// ------------------------------------------------------------------ grass, sedge and rush tufts

	private static void Blade(FMesh m, Vec3 at, double azimuth, double length, double width, double arch, int segs, Slot slot, int colour)
	{
		Vec3 side = new Vec3(-Math.Sin(azimuth), Math.Cos(azimuth), 0.0);
		Vec3 outward = new Vec3(Math.Cos(azimuth), Math.Sin(azimuth), 0.0);
		Vec3 prevL = at - side * (width * 0.5);
		Vec3 prevR = at + side * (width * 0.5);
		Vec3 pos = at;
		double elev = Math.PI * 0.5 - 0.15;
		double seg = length / segs;
		for (int i = 1; i <= segs; i++)
		{
			elev -= arch / segs;
			pos = pos + (outward * Math.Cos(elev) + new Vec3(0, 0, Math.Sin(elev))) * seg;
			double ww = width * 0.5 * (1.0 - (double)i / (segs + 0.6));
			Vec3 l = pos - side * ww;
			Vec3 r = pos + side * ww;
			Quad(m, prevL, prevR, r, l, slot, colour);
			prevL = l;
			prevR = r;
		}
	}

	private static void Tuft(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.02, w * 0.5);
		if (proxy)
		{
			m.AddCone(new Vec3(0, 0, 0), r, new Vec3(0, 0, h), 6, Slot.Grass, false);
			return;
		}
		int blades = Math.Max(6, (int)Math.Round(46 * (0.25 + 0.75 * lod) * Math.Max(0.2, st.Density)));
		double arch = s.HasTag("sedge") || s.HasTag("rush") || s.Form == PlantForm.Grass && s.HasTag("lawn") ? 0.7 : 1.2;
		for (int i = 0; i < blades; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double len = h * rng.Range(0.7, 1.15);
			Blade(m, new Vec3(Math.Cos(az) * r * 0.1, Math.Sin(az) * r * 0.1, 0.0), az, len * (1.0 + 0.0), Math.Max(0.004, h * 0.025), arch * rng.Range(0.6, 1.2), lod >= 0.5 ? 4 : 3, Slot.Grass, Vary(Ground(st), rng, 0.15));
		}
		if (st.Flower > 0.05)
		{
			int heads = Math.Max(2, (int)Math.Round(10 * lod * st.Flower));
			for (int i = 0; i < heads; i++)
			{
				double az = rng.Range(0, 2.0 * Math.PI);
				double lean = r * rng.Range(0.1, 0.5);
				Vec3 b = new Vec3(0, 0, 0);
				Vec3 t = new Vec3(Math.Cos(az) * lean, Math.Sin(az) * lean, h * rng.Range(1.0, 1.2));
				m.AddFrustum(b, Math.Max(0.002, h * 0.006), t, Math.Max(0.0015, h * 0.003), 4, Slot.Bark);
				Blob(m, t, new Vec3(Math.Max(0.006, h * 0.03), Math.Max(0.006, h * 0.03), Math.Max(0.01, h * 0.08)), Slot.Flower, Packed(st.FlowerColour), 3, 5);
			}
		}
	}

	private static void Bamboo(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.05, w * 0.5);
		if (proxy)
		{
			m.AddCone(new Vec3(0, 0, 0), r, new Vec3(0, 0, h), 6, Slot.Leaf, false);
			return;
		}
		int culms = Math.Max(3, (int)Math.Round(9 * (0.4 + 0.6 * lod)));
		double cr = Math.Max(0.004, h * 0.008);
		for (int i = 0; i < culms; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double dist = r * Math.Sqrt(rng.Next()) * 0.7;
			double lean = r * rng.Range(0.05, 0.5);
			Vec3 b = new Vec3(Math.Cos(az) * dist, Math.Sin(az) * dist, 0.0);
			Vec3 t = new Vec3(b.X + Math.Cos(az) * lean, b.Y + Math.Sin(az) * lean, h * rng.Range(0.85, 1.0));
			int nodes = 4;
			Vec3 prev = b;
			for (int k = 1; k <= nodes; k++)
			{
				Vec3 p = Vec3.Lerp(b, t, (double)k / nodes);
				m.AddFrustum(prev, cr, p, cr * 0.9, 5, Slot.Bark);
				prev = p;
			}
			int tufts = (int)Math.Round(5 * lod * Math.Max(0.3, st.Density));
			for (int k = 0; k < tufts; k++)
			{
				Vec3 p = Vec3.Lerp(b, t, rng.Range(0.55, 1.0));
				for (int l = 0; l < 4; l++)
				{
					Leaf(m, p, rng.Range(0, 2.0 * Math.PI), rng.Range(-0.2, 0.5), Math.Max(0.03, h * 0.07), Math.Max(0.006, h * 0.012), Slot.Leaf, Vary(Ground(st), rng, 0.1));
				}
			}
		}
	}

	// ------------------------------------------------------------------ fern and succulent rosette

	private static void Fern(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.03, w * 0.5);
		if (proxy)
		{
			Blob(m, new Vec3(0, 0, h * 0.4), new Vec3(r, r, h * 0.4), Slot.Leaf, Packed(Ground(st)), 3, 6);
			return;
		}
		int fronds = Math.Max(4, (int)Math.Round(14 * (0.3 + 0.7 * lod) * Math.Max(0.2, st.Density)));
		for (int i = 0; i < fronds; i++)
		{
			double az = 2.0 * Math.PI * (i + rng.Next() * 0.5) / fronds;
			Blade(m, new Vec3(0, 0, 0), az, Math.Max(0.05, Math.Min(r * 1.4, h * 1.6)), Math.Max(0.015, h * 0.18), rng.Range(1.1, 1.7), lod >= 0.5 ? 5 : 3, Slot.Leaf, Vary(Ground(st), rng, 0.12));
		}
	}

	private static void Rosette(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.03, w * 0.5);
		if (proxy)
		{
			m.AddCone(new Vec3(0, 0, 0), r, new Vec3(0, 0, h * 0.7), 6, Slot.Leaf, true);
			return;
		}
		int leaves = Math.Max(6, (int)Math.Round(24 * (0.3 + 0.7 * lod)));
		double len = Math.Max(0.03, r * 1.1);
		for (int i = 0; i < leaves; i++)
		{
			double az = i * 2.399963 + rng.Range(-0.1, 0.1);
			double ring = (double)i / leaves;
			double el = 1.2 - 1.1 * ring;
			double l = len * (0.45 + 0.55 * ring);
			Vec3 at = new Vec3(0, 0, h * 0.05);
			Vec3 dir = new Vec3(Math.Cos(az) * Math.Cos(el), Math.Sin(az) * Math.Cos(el), Math.Sin(el));
			m.AddCone(at, Math.Max(0.006, l * 0.16), at + dir * l, 4, Slot.Leaf, false);
		}
		if (st.Flower > 0.05 || s.HasTag("monocarpic") && st.Flower > 0.01)
		{
			Vec3 t = new Vec3(0, 0, h);
			m.AddFrustum(new Vec3(0, 0, h * 0.3), Math.Max(0.004, h * 0.02), t, Math.Max(0.002, h * 0.01), 5, Slot.Bark);
			Blob(m, t, new Vec3(Math.Max(0.01, r * 0.2), Math.Max(0.01, r * 0.2), Math.Max(0.02, h * 0.08)), Slot.Flower, Packed(st.FlowerColour), 3, 6);
		}
	}

	// ------------------------------------------------------------------ groundcover mat and floating pads

	private static void Mat(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		double r = Math.Max(0.05, w * 0.5);
		if (proxy)
		{
			Blob(m, new Vec3(0, 0, h * 0.5), new Vec3(r, r, h * 0.5), Slot.Leaf, Packed(Ground(st)), 3, 6);
			return;
		}
		int leaves = Math.Max(8, (int)Math.Round(40 * (0.25 + 0.75 * lod) * Math.Max(0.3, st.Density)));
		for (int i = 0; i < leaves; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double dist = r * Math.Sqrt(rng.Next()) * 0.9;
			double sz = Math.Max(0.02, Math.Min(r * 0.35, h * 2.0 + 0.04));
			Leaf(m, new Vec3(Math.Cos(az) * dist, Math.Sin(az) * dist, h * rng.Range(0.0, 0.5)), rng.Range(0, 2.0 * Math.PI), rng.Range(0.05, 0.6), sz, sz * 0.7, Slot.Leaf, Vary(Ground(st), rng, 0.12));
		}
		int flowers = (int)Math.Round(24 * lod * st.Flower);
		for (int i = 0; i < flowers; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double dist = r * Math.Sqrt(rng.Next()) * 0.9;
			double fr = Math.Max(0.006, Math.Min(r * 0.12, 0.04));
			Blob(m, new Vec3(Math.Cos(az) * dist, Math.Sin(az) * dist, h * rng.Range(0.6, 1.0)), new Vec3(fr, fr, fr * 0.6), Slot.Flower, Packed(st.FlowerColour), 3, 5);
		}
		if (m.V.Count > 0)
		{
			Bounds3 b = m.Bounds();
			if (b.SizeZ < h * 0.5)
			{
				Blob(m, new Vec3(0, 0, h), new Vec3(0.004, 0.004, 0.004), Slot.Leaf, Packed(Ground(st)), 2, 3);
			}
		}
	}

	private static void Pads(FMesh m, PlantSpecies s, PlantState st, double h, double w, Rng rng, double lod, bool proxy)
	{
		bool floating = s.HasTag("floating");
		double r = Math.Max(0.05, w * 0.5);
		if (!floating)
		{
			// emergent aquatic plants (reeds, rushes, cattails): upright blades with an optional head
			Tuft(m, s, st, h, w, rng, lod, proxy);
			return;
		}
		int pads = Math.Max(3, (int)Math.Round(14 * (0.3 + 0.7 * lod)));
		for (int i = 0; i < pads; i++)
		{
			double az = rng.Range(0, 2.0 * Math.PI);
			double dist = r * Math.Sqrt(rng.Next()) * 0.8;
			double pr = Math.Max(0.02, r * rng.Range(0.18, 0.3));
			Vec3 c = new Vec3(Math.Cos(az) * dist, Math.Sin(az) * dist, 0.0);
			int first = m.V.Count;
			m.AddCone(c + new Vec3(0, 0, 0), pr, c + new Vec3(0, 0, Math.Max(0.002, h * 0.05)), 8, Slot.Leaf, false);
			for (int k = first; k < m.V.Count; k++)
			{
				m.Color[k] = Vary(Ground(st), rng, 0.1);
			}
		}
		if (st.Flower > 0.05)
		{
			int fl = Math.Max(1, (int)Math.Round(4 * lod * st.Flower));
			for (int i = 0; i < fl; i++)
			{
				double az = rng.Range(0, 2.0 * Math.PI);
				double dist = r * rng.Range(0.1, 0.6);
				double fr = Math.Max(0.01, r * 0.1);
				Blob(m, new Vec3(Math.Cos(az) * dist, Math.Sin(az) * dist, h * 0.6), new Vec3(fr, fr, fr * 0.7), Slot.Flower, Packed(st.FlowerColour), 3, 6);
			}
		}
	}
}

/// <summary>Chooses the Terra.Flora tree that stands in for a tree, conifer or palm that has no Flora species of its own: the best match by growth habit, leaf kind, leaf fall, size and climate.</summary>
public static class TreeArchetypes
{
	public static string For(PlantSpecies s)
	{
		string best = null;
		double bestScore = double.MaxValue;
		double h = PlantTraits.HeightTypical(s);
		foreach (TreeSpecies t in SpeciesLibrary.All)
		{
			double score = Math.Abs(Math.Log(Math.Max(0.5, t.HeightTypical) / Math.Max(0.5, h))) * 2.0;
			bool wantNeedle = s.Form == PlantForm.Conifer;
			bool wantFrond = s.Form == PlantForm.Palm;
			bool isNeedle = t.Leaf == LeafKind.Needle || t.Leaf == LeafKind.Scale;
			bool isFrond = t.Leaf == LeafKind.Frond;
			if (wantFrond != isFrond)
			{
				score += 20;
			}
			if (wantNeedle != isNeedle)
			{
				score += 12;
			}
			bool evergreen = s.IsEvergreen;
			bool tEvergreen = t.Phen == Phenology.Evergreen;
			if (evergreen != tEvergreen && !wantNeedle && !wantFrond)
			{
				score += 3;
			}
			GrowthForm form = WantedForm(s);
			if (t.Form != form)
			{
				score += 2.5;
			}
			int overlap = s.Koppen.Count((string z) => t.Zones.Contains(z));
			score -= Math.Min(3.0, overlap * 0.6);
			string genus = t.Latin.Split(' ')[0];
			if (string.Equals(genus, s.Genus, StringComparison.OrdinalIgnoreCase))
			{
				score -= 3.0;
			}
			if (score < bestScore - 1e-9 || Math.Abs(score - bestScore) < 1e-9 && string.CompareOrdinal(t.Id, best) < 0)
			{
				bestScore = score;
				best = t.Id;
			}
		}
		return best;
	}

	private static GrowthForm WantedForm(PlantSpecies s)
	{
		if (s.Form == PlantForm.Palm)
		{
			return GrowthForm.Palm;
		}
		if (s.HasTag("columnar"))
		{
			return GrowthForm.Columnar;
		}
		if (s.HasTag("weeping"))
		{
			return GrowthForm.Weeping;
		}
		if (s.HasTag("umbrella"))
		{
			return GrowthForm.Umbrella;
		}
		if (s.Form == PlantForm.Conifer)
		{
			return GrowthForm.Conical;
		}
		return s.HeightClass <= 5 ? GrowthForm.Spreading : GrowthForm.Round;
	}
}
