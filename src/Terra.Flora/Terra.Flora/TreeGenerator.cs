using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Flora;

/// <summary>Everything that defines one generated tree.</summary>
public sealed class TreeSpec
{
	public string SpeciesId = "quercus-robur";

	/// <summary>Total height in metres.</summary>
	public double Height = 10.0;

	/// <summary>Variant seed: the same seed always gives the same branches.</summary>
	public ulong Seed = 1;

	public TreeLod Lod = TreeLod.High;

	public DateTime Date = new DateTime(2024, 7, 15);

	/// <summary>Latitude of the site in degrees (south negative); NaN = not given, which the generator refuses unless <see cref="StateOverride"/> is set: no place is assumed.</summary>
	public double Latitude = double.NaN;

	/// <summary>Multiplies the crown width (0.5 to 1.5).</summary>
	public double CrownScale = 1.0;

	/// <summary>Multiplies the leaf density (0.3 to 1.0): sparse or stressed trees.</summary>
	public double Vigour = 1.0;

	/// <summary>Triangle budget; 0 = the default of the level of detail (see LodBudget).</summary>
	public int MaxTriangles = 0;

	/// <summary>Overrides the seasonal state computed from Date and Latitude when not null.</summary>
	public LeafState StateOverride;

	public TreeSpec Clone()
	{
		return (TreeSpec)MemberwiseClone();
	}
}

public sealed class TreeResult
{
	public TreeSpec Spec;

	public TreeSpecies Species;

	public FMesh Mesh;

	public LeafState State;

	/// <summary>Exactly the requested height, metres.</summary>
	public double Height;

	/// <summary>Largest horizontal extent of the mesh, metres.</summary>
	public double CrownWidth;

	/// <summary>Trunk diameter at breast height, metres.</summary>
	public double Dbh;

	public int Branches;

	public int Tips;

	public int FoliagePoints;

	public int Triangles => Mesh.TriangleCount;
}

public static class LodBudget
{
	public static int Triangles(TreeLod lod)
	{
		switch (lod)
		{
			case TreeLod.High:
				return 60000;
			case TreeLod.Medium:
				return 20000;
			case TreeLod.Low:
				return 6000;
			default:
				return 1200;
		}
	}
}

public static class TreeGenerator
{
	private static readonly object Gate = new object();

	private static readonly Dictionary<string, TreeSkeleton> Cache = new Dictionary<string, TreeSkeleton>(StringComparer.Ordinal);

	public const double PipeExponent = 2.5;

	public static void ClearCache()
	{
		lock (Gate)
		{
			Cache.Clear();
		}
	}

	public static int CacheSize
	{
		get
		{
			lock (Gate)
			{
				return Cache.Count;
			}
		}
	}

	/// <summary>The unscaled skeleton of a species and seed at the species' reference height (cached; always returns a private copy).</summary>
	public static TreeSkeleton Skeleton(TreeSpecies sp, ulong seed, double crownScale)
	{
		string key = sp.Id + "|" + seed.ToString(CultureInfo.InvariantCulture) + "|" + Math.Round(crownScale, 2).ToString("R", CultureInfo.InvariantCulture);
		lock (Gate)
		{
			TreeSkeleton hit;
			if (Cache.TryGetValue(key, out hit))
			{
				return hit.Clone();
			}
		}
		double Href = sp.HeightTypical;
		Rng rng = new Rng(seed ^ FM.Hash(sp.Id));
		TreeSkeleton sk;
		if (sp.Form == GrowthForm.Palm)
		{
			sk = TreeGrammars.Palm(sp, Href, crownScale, rng, new TreeGrammars.Options());
		}
		else if (sp.Method == GenMethod.LSystem)
		{
			sk = TreeGrammars.Monopodial(sp, Href, crownScale, rng, new TreeGrammars.Options());
		}
		else
		{
			sk = Colonisation.Grow(sp, Href, crownScale, rng, new Colonisation.Options());
		}
		if (sp.Form == GrowthForm.Palm || sp.Method == GenMethod.LSystem)
		{
			sk.FitCrownWidth(sp.CrownRatio * Href * crownScale);
		}
		sk.ScaleAll(Href / Math.Max(sk.MaxZ, 1e-9));
		double dbh = sp.DbhRatio * Href;
		sk.ComputeRadii(PipeExponent, dbh, Math.Min(1.3, 0.3 * Href));
		lock (Gate)
		{
			if (Cache.Count >= 48)
			{
				Cache.Clear();
			}
			Cache[key] = sk;
		}
		return sk.Clone();
	}

	public static TreeResult Generate(TreeSpec spec)
	{
		if (spec == null)
		{
			throw new ArgumentNullException("spec");
		}
		TreeSpecies sp = SpeciesLibrary.Get(spec.SpeciesId);
		if (spec.StateOverride == null && (!FM.Finite(spec.Latitude) || Math.Abs(spec.Latitude) > 90.0))
		{
			throw FloraErrors.Of(FloraMessages.NoLatitude());
		}
		if (!(spec.Height > 0.05) || !FM.Finite(spec.Height))
		{
			throw new ArgumentOutOfRangeException("spec", "tree height must be a positive number of metres");
		}
		double crownScale = FM.Clamp(spec.CrownScale, 0.5, 1.5);
		TreeSkeleton sk = Skeleton(sp, spec.Seed, crownScale);
		double scale = spec.Height / Math.Max(sk.MaxZ, 1e-9);
		sk.ScaleAll(scale);
		LeafState state = spec.StateOverride ?? Seasons.StateOn(sp, spec.Date, spec.Latitude);
		LeafState used = new LeafState();
		used.Density = FM.Clamp01(state.Density * FM.Clamp(spec.Vigour, 0.3, 1.0));
		used.LeafColour = state.LeafColour;
		used.Flower = state.Flower;
		used.Fruit = state.Fruit;
		used.Phase = state.Phase;
		TreeMeshBuilder.Request rq = new TreeMeshBuilder.Request();
		rq.Species = sp;
		rq.Skeleton = sk;
		rq.State = used;
		rq.Lod = spec.Lod;
		rq.Seed = spec.Seed ^ FM.Hash(sp.Id);
		rq.Height = spec.Height;
		double w = 0;
		foreach (SkelNode n in sk.Nodes)
		{
			w = Math.Max(w, Math.Max(Math.Abs(n.P.X), Math.Abs(n.P.Y)) * 2.0);
		}
		rq.CrownWidth = Math.Max(w, spec.Height * 0.05);
		rq.MaxTriangles = Math.Max(200, (spec.MaxTriangles > 0) ? spec.MaxTriangles : LodBudget.Triangles(spec.Lod));
		FMesh mesh = TreeMeshBuilder.Build(rq);
		if (mesh.VertexCount == 0)
		{
			mesh.AddFrustum(Vec3.Zero, 0.05, new Vec3(0, 0, spec.Height), 0.02, 4, Slot.Bark, true);
		}
		double f = mesh.NormaliseHeight(spec.Height);
		Bounds3 b = mesh.Bounds();
		TreeResult res = new TreeResult();
		res.Spec = spec;
		res.Species = sp;
		res.Mesh = mesh;
		res.State = used;
		res.Height = spec.Height;
		res.CrownWidth = Math.Max(b.SizeX, b.SizeY);
		res.Dbh = 2.0 * sk.TrunkRadiusAt(Math.Min(1.3, 0.3 * spec.Height) / f) * f;
		res.Branches = sk.SegmentCount;
		res.Tips = sk.TipCount;
		res.FoliagePoints = sk.Foliage.Count;
		return res;
	}
}

/// <summary>Height-age relation (Chapman-Richards curve calibrated so a tree reaches 90 percent of its typical height at the species' mature age).</summary>
public static class TreeGrowth
{
	private const double P = 1.6;

	private static double K(TreeSpecies sp)
	{
		// solve (1-exp(-k*age))^P = 0.9 * Htyp / Hasym with Hasym = 1.1 * Htyp
		double target = Math.Pow(0.9 / 1.1, 1.0 / P);
		return -Math.Log(1.0 - target) / sp.MatureAge;
	}

	public static double HeightAtAge(TreeSpecies sp, double ageYears)
	{
		if (ageYears <= 0)
		{
			return 0.0;
		}
		double asym = 1.1 * sp.HeightTypical;
		return asym * Math.Pow(1.0 - Math.Exp(-K(sp) * ageYears), P);
	}

	/// <summary>Age in years that gives the height (inverse of HeightAtAge); heights above the asymptote return +infinity.</summary>
	public static double AgeForHeight(TreeSpecies sp, double height)
	{
		double asym = 1.1 * sp.HeightTypical;
		if (height <= 0)
		{
			return 0;
		}
		if (height >= asym)
		{
			return double.PositiveInfinity;
		}
		double q = Math.Pow(height / asym, 1.0 / P);
		return -Math.Log(1.0 - q) / K(sp);
	}
}
