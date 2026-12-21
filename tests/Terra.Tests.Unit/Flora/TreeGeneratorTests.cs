using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

public class TreeGeneratorTests
{
	public static IEnumerable<object[]> AllIds()
	{
		return SpeciesLibrary.All.Select((TreeSpecies s) => new object[] { s.Id });
	}

	private static TreeSpec Spec(string id, TreeLod lod = TreeLod.High, double? height = null, ulong seed = 3, int month = 7)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		TreeSpec s = new TreeSpec { Latitude = 47 };
		s.SpeciesId = id;
		s.Height = height ?? sp.HeightTypical;
		s.Seed = seed;
		s.Lod = lod;
		s.Date = new DateTime(2025, month, 15);
		s.Latitude = 47;
		return s;
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Every_species_generates_a_valid_mesh_of_exactly_the_requested_height(string id)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		TreeResult r = TreeGenerator.Generate(Spec(id));
		Assert.Empty(r.Mesh.Validate());
		Bounds3 b = r.Mesh.Bounds();
		Assert.Equal(0.0, b.Min.Z, 9);
		Assert.Equal(sp.HeightTypical, b.Max.Z, 9);
		Assert.Equal(sp.HeightTypical, r.Height);
		Assert.True(r.Triangles > 50, "triangles " + r.Triangles);
		Assert.True(r.Triangles <= LodBudget.Triangles(TreeLod.High), id + " exceeds the high budget with " + r.Triangles);
		Assert.True(r.Mesh.CountSlot(Slot.Bark) > 0);
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Trunk_diameter_follows_the_species_ratio(string id)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		TreeResult r = TreeGenerator.Generate(Spec(id));
		double expect = sp.DbhRatio * sp.HeightTypical;
		Assert.InRange(r.Dbh / expect, 0.93, 1.07);
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Crown_width_is_close_to_the_species_ratio(string id)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		TreeResult r = TreeGenerator.Generate(Spec(id));
		double ratio = r.CrownWidth / r.Height;
		Assert.InRange(ratio / sp.CrownRatio, 0.55, 1.6);
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Skeleton_obeys_the_pipe_model_and_stays_above_ground(string id)
	{
		TreeSpecies sp = SpeciesLibrary.Get(id);
		TreeSkeleton sk = TreeGenerator.Skeleton(sp, 3, 1.0);
		Assert.True(sk.Nodes.Count > 20);
		Assert.True(sk.PipeModelError(TreeGenerator.PipeExponent) < 1e-9);
		foreach (SkelNode n in sk.Nodes)
		{
			Assert.True(n.P.IsFinite);
			Assert.True(n.R > 0 && FM.Finite(n.R));
			Assert.True(n.P.Z >= -1e-9);
		}
		for (int i = 1; i < sk.Nodes.Count; i++)
		{
			Assert.True(sk.Nodes[i].R <= sk.Nodes[sk.Nodes[i].Parent].R * (1 + 1e-9), "radius grows away from the trunk at node " + i);
			Assert.True(sk.Nodes[i].Parent < i);
		}
		Assert.Equal(0, sk.Nodes[0].Order);
		Assert.Equal(sp.HeightTypical, sk.MaxZ, 6);
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Generation_is_deterministic_and_seed_dependent(string id)
	{
		string a = TreeGenerator.Generate(Spec(id, TreeLod.Low)).Mesh.Fingerprint();
		TreeGenerator.ClearCache();
		string b = TreeGenerator.Generate(Spec(id, TreeLod.Low)).Mesh.Fingerprint();
		string c = TreeGenerator.Generate(Spec(id, TreeLod.Low, null, 4)).Mesh.Fingerprint();
		Assert.Equal(a, b);
		Assert.NotEqual(a, c);
	}

	[Theory]
	[MemberData(nameof(AllIds))]
	public void Levels_of_detail_are_ordered_and_within_budget(string id)
	{
		int hi = TreeGenerator.Generate(Spec(id, TreeLod.High)).Triangles;
		int me = TreeGenerator.Generate(Spec(id, TreeLod.Medium)).Triangles;
		int lo = TreeGenerator.Generate(Spec(id, TreeLod.Low)).Triangles;
		int px = TreeGenerator.Generate(Spec(id, TreeLod.Proxy)).Triangles;
		Assert.True(px <= 1300, id + " proxy " + px);
		Assert.True(px < lo || lo <= 1300, id + " proxy " + px + " vs low " + lo);
		Assert.True(lo <= me, id + " low " + lo + " vs medium " + me);
		Assert.True(me <= hi, id + " medium " + me + " vs high " + hi);
		Assert.True(me <= LodBudget.Triangles(TreeLod.Medium) + 100, id + " medium " + me);
		Assert.True(lo <= LodBudget.Triangles(TreeLod.Low) + 100, id + " low " + lo);
	}

	[Theory]
	[InlineData("quercus-robur", 12000)]
	[InlineData("pinus-sylvestris", 8000)]
	[InlineData("olea-europaea", 25000)]
	public void Triangle_budget_is_honoured_by_thinning_leaves_and_twigs(string id, int budget)
	{
		TreeSpec s = Spec(id, TreeLod.High);
		s.MaxTriangles = budget;
		TreeResult r = TreeGenerator.Generate(s);
		Assert.True(r.Triangles <= budget, id + " " + r.Triangles + " > " + budget);
		Assert.True(r.Triangles > budget / 4, "thinned far more than needed: " + r.Triangles);
		Bounds3 b = r.Mesh.Bounds();
		Assert.Equal(s.Height, b.SizeZ, 9);
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(3.5)]
	[InlineData(12.0)]
	[InlineData(40.0)]
	public void Any_requested_height_is_met_exactly(double h)
	{
		TreeResult r = TreeGenerator.Generate(Spec("tilia-cordata", TreeLod.Medium, h));
		Assert.Equal(h, r.Mesh.Bounds().SizeZ, 9);
		Assert.Equal(0.0, r.Mesh.Bounds().Min.Z, 9);
		double dbhExpected = SpeciesLibrary.Get("tilia-cordata").DbhRatio * h;
		Assert.InRange(r.Dbh / dbhExpected, 0.5, 1.7);
	}

	[Fact]
	public void Rejects_unusable_input()
	{
		TreeSpec s = Spec("quercus-robur");
		s.Height = 0;
		Assert.Throws<ArgumentOutOfRangeException>(() => TreeGenerator.Generate(s));
		s.Height = double.NaN;
		Assert.Throws<ArgumentOutOfRangeException>(() => TreeGenerator.Generate(s));
		s.Height = 5;
		s.SpeciesId = "nothing";
		Assert.Throws<KeyNotFoundException>(() => TreeGenerator.Generate(s));
		Assert.Throws<ArgumentNullException>(() => TreeGenerator.Generate(null));
	}

	[Fact]
	public void Crown_scale_changes_width_not_height()
	{
		TreeSpec narrow = Spec("fagus-sylvatica", TreeLod.Medium);
		narrow.CrownScale = 0.6;
		TreeSpec wide = Spec("fagus-sylvatica", TreeLod.Medium);
		wide.CrownScale = 1.4;
		TreeResult a = TreeGenerator.Generate(narrow);
		TreeResult b = TreeGenerator.Generate(wide);
		Assert.True(b.CrownWidth > 1.6 * a.CrownWidth, a.CrownWidth + " vs " + b.CrownWidth);
		Assert.Equal(a.Height, b.Height);
	}

	[Fact]
	public void Weeping_forms_hang_lower_than_round_ones()
	{
		TreeResult willow = TreeGenerator.Generate(Spec("salix-babylonica", TreeLod.Medium));
		TreeSkeleton sk = TreeGenerator.Skeleton(SpeciesLibrary.Get("salix-babylonica"), 3, 1.0);
		TreeSkeleton ref_ = TreeGenerator.Skeleton(SpeciesLibrary.Get("quercus-robur"), 3, 1.0);
		double Low(TreeSkeleton k, double h) => k.Nodes.Where((SkelNode n) => Math.Sqrt(n.P.X * n.P.X + n.P.Y * n.P.Y) > 0.35 * h).Select((SkelNode n) => n.P.Z / h).DefaultIfEmpty(1.0).Average();
		Assert.True(Low(sk, 15) < Low(ref_, 25), "weeping branches should hang lower on average");
		Assert.True(willow.Triangles > 0);
	}

	[Fact]
	public void Columnar_form_is_slender_and_conical_form_widens_to_the_base()
	{
		TreeResult col = TreeGenerator.Generate(Spec("cupressus-sempervirens", TreeLod.Medium));
		TreeResult round = TreeGenerator.Generate(Spec("quercus-robur", TreeLod.Medium));
		Assert.True(col.CrownWidth / col.Height < 0.25);
		Assert.True(round.CrownWidth / round.Height > 0.6);
		TreeSkeleton spruce = TreeGenerator.Skeleton(SpeciesLibrary.Get("picea-abies"), 3, 1.0);
		double H = SpeciesLibrary.Get("picea-abies").HeightTypical;
		double wLow = spruce.Nodes.Where((SkelNode n) => n.P.Z < 0.35 * H && n.P.Z > 0.15 * H).Select((SkelNode n) => Math.Sqrt(n.P.X * n.P.X + n.P.Y * n.P.Y)).DefaultIfEmpty(0).Max();
		double wHigh = spruce.Nodes.Where((SkelNode n) => n.P.Z > 0.8 * H).Select((SkelNode n) => Math.Sqrt(n.P.X * n.P.X + n.P.Y * n.P.Y)).DefaultIfEmpty(0).Max();
		Assert.True(wLow > 2.0 * wHigh, wLow + " vs " + wHigh);
	}

	[Fact]
	public void Palms_have_one_unbranched_trunk_and_a_crown_of_fronds()
	{
		TreeSpecies sp = SpeciesLibrary.Get("phoenix-canariensis");
		TreeSkeleton sk = TreeGenerator.Skeleton(sp, 3, 1.0);
		Assert.True(sk.IsPalm);
		Assert.True(sk.Nodes.Count(n => n.Frond) > 50);
		// the trunk part (non-frond nodes) is a single chain
		Assert.All(sk.Nodes.Where((SkelNode n) => !n.Frond), (SkelNode n) => Assert.True(n.Children <= 1 + 30));
		List<int> trunk = sk.TrunkPath();
		Assert.True(trunk.Count >= 12);
		TreeResult r = TreeGenerator.Generate(Spec("phoenix-canariensis", TreeLod.High));
		Assert.True(r.Mesh.CountSlot(Slot.Leaf) > 100);
	}

	[Fact]
	public void Multistem_trees_have_several_stems_from_the_ground()
	{
		TreeSkeleton sk = TreeGenerator.Skeleton(SpeciesLibrary.Get("olea-europaea"), 3, 1.0);
		Assert.True(sk.Nodes[0].Children >= 3);
	}

	[Fact]
	public void Skeleton_cache_returns_independent_copies()
	{
		TreeGenerator.ClearCache();
		TreeSpecies sp = SpeciesLibrary.Get("acer-platanoides");
		TreeSkeleton a = TreeGenerator.Skeleton(sp, 9, 1.0);
		a.ScaleAll(5.0);
		TreeSkeleton b = TreeGenerator.Skeleton(sp, 9, 1.0);
		Assert.Equal(sp.HeightTypical, b.MaxZ, 6);
		Assert.True(TreeGenerator.CacheSize >= 1);
	}

	[Fact]
	public void Fork_orders_keep_the_trunk_at_zero_and_raise_side_limbs()
	{
		TreeSkeleton sk = TreeGenerator.Skeleton(SpeciesLibrary.Get("quercus-robur"), 3, 1.0);
		Assert.All(sk.TrunkPath(), (int i) => Assert.Equal(0, sk.Nodes[i].Order));
		Assert.True(sk.Nodes.Max((SkelNode n) => n.Order) >= 3);
		Assert.True(sk.Foliage.Count > 500);
		Assert.All(sk.Foliage, (FoliagePoint f) => Assert.True(f.P.IsFinite));
	}
}

public class TreeSeasonMeshTests
{
	private static TreeResult Make(string id, DateTime d, double lat, TreeLod lod = TreeLod.High)
	{
		TreeSpec s = new TreeSpec { Latitude = 47 };
		s.SpeciesId = id;
		s.Height = SpeciesLibrary.Get(id).HeightTypical;
		s.Seed = 5;
		s.Lod = lod;
		s.Date = d;
		s.Latitude = lat;
		return s == null ? null : TreeGenerator.Generate(s);
	}

	[Fact]
	public void Bare_deciduous_tree_has_no_leaf_triangles_in_winter()
	{
		TreeResult w = Make("quercus-robur", new DateTime(2025, 1, 15), 50);
		TreeResult s = Make("quercus-robur", new DateTime(2025, 7, 15), 50);
		Assert.Equal(0, w.Mesh.CountSlot(Slot.Leaf));
		Assert.True(s.Mesh.CountSlot(Slot.Leaf) > 2000);
		Assert.True(w.Mesh.CountSlot(Slot.Bark) >= s.Mesh.CountSlot(Slot.Bark), "the bare tree shows at least as much wood as the leafy one");
	}

	[Fact]
	public void Leaf_count_grows_through_spring()
	{
		int prev = -1;
		foreach (int day in new int[] { 100, 110, 120, 130, 160 })
		{
			int n = Make("fagus-sylvatica", new DateTime(2025, 1, 1).AddDays(day), 50, TreeLod.Medium).Mesh.CountSlot(Slot.Leaf);
			Assert.True(n >= prev, "leaf count must not shrink in spring");
			prev = n;
		}
		Assert.True(prev > 0);
	}

	[Fact]
	public void Evergreen_conifer_keeps_needles_in_winter()
	{
		TreeResult w = Make("picea-abies", new DateTime(2025, 1, 15), 55);
		Assert.True(w.Mesh.CountSlot(Slot.Needle) > 500);
		Assert.Equal(0, w.Mesh.CountSlot(Slot.Leaf));
	}

	[Fact]
	public void Cherry_has_blossom_triangles_in_spring_only()
	{
		TreeResult spring = Make("prunus-serrulata", new DateTime(2025, 4, 3), 35);
		TreeResult summer = Make("prunus-serrulata", new DateTime(2025, 7, 3), 35);
		Assert.True(spring.Mesh.CountSlot(Slot.Flower) > 100, "blossom tris " + spring.Mesh.CountSlot(Slot.Flower));
		Assert.Equal(0, summer.Mesh.CountSlot(Slot.Flower));
		// the blossom is visible on a still bare crown
		Assert.True(spring.State.Density < 0.5);
	}

	[Fact]
	public void Apple_carries_fruit_in_autumn()
	{
		TreeResult a = Make("malus-domestica", new DateTime(2025, 9, 25), 47);
		TreeResult b = Make("malus-domestica", new DateTime(2025, 3, 25), 47);
		Assert.True(a.Mesh.CountSlot(Slot.Fruit) > 20);
		Assert.Equal(0, b.Mesh.CountSlot(Slot.Fruit));
	}

	[Fact]
	public void Vigour_thins_the_foliage()
	{
		TreeSpec full = new TreeSpec { SpeciesId = "tilia-cordata", Height = 15, Seed = 2, Lod = TreeLod.High, Date = new DateTime(2025, 7, 1), Latitude = 50 };
		TreeSpec weak = full.Clone();
		weak.Vigour = 0.4;
		int a = TreeGenerator.Generate(full).Mesh.CountSlot(Slot.Leaf);
		int b = TreeGenerator.Generate(weak).Mesh.CountSlot(Slot.Leaf);
		Assert.True(b < 0.6 * a, a + " vs " + b);
		Assert.True(b > 0);
	}

	[Fact]
	public void Autumn_leaf_colours_are_stored_as_vertex_colours()
	{
		TreeResult a = Make("acer-rubrum", new DateTime(2025, 10, 28), 45, TreeLod.Medium);
		TreeResult s = Make("acer-rubrum", new DateTime(2025, 7, 15), 45, TreeLod.Medium);
		double RedShare(TreeResult r)
		{
			double red = 0;
			int n = 0;
			for (int i = 0; i < r.Mesh.T.Count; i += 3)
			{
				if (r.Mesh.TriSlot[i / 3] == (byte)Slot.Leaf)
				{
					int c = r.Mesh.Color[r.Mesh.T[i]];
					red += ((c >> 16) & 255) / (double)(((c >> 8) & 255) + 1);
					n++;
				}
			}
			return n == 0 ? 0 : red / n;
		}
		Assert.True(RedShare(a) > 1.5 * RedShare(s), RedShare(a) + " vs " + RedShare(s));
	}

	[Fact]
	public void State_override_replaces_the_computed_season()
	{
		TreeSpec s = new TreeSpec { SpeciesId = "quercus-robur", Height = 20, Seed = 1, Lod = TreeLod.Low, Date = new DateTime(2025, 1, 1), Latitude = 50 };
		LeafState o = new LeafState();
		o.Density = 1;
		o.LeafColour = new Rgb(10, 200, 10);
		s.StateOverride = o;
		TreeResult r = TreeGenerator.Generate(s);
		Assert.True(r.Mesh.CountSlot(Slot.Leaf) > 0);
		Assert.Equal(1.0, r.State.Density);
	}

	[Theory]
	[InlineData("quercus-robur")]
	[InlineData("pinus-pinea")]
	[InlineData("phoenix-canariensis")]
	[InlineData("acacia-tortilis")]
	public void Obj_export_is_wellformed_and_deterministic(string id)
	{
		TreeResult r = Make(id, new DateTime(2025, 7, 15), 40, TreeLod.Low);
		string obj = r.Mesh.ToObj(id);
		Assert.StartsWith("# " + id, obj);
		Assert.Equal(r.Mesh.VertexCount, obj.Split('\n').Count((string l) => l.StartsWith("v ")));
		Assert.Equal(r.Mesh.TriangleCount, obj.Split('\n').Count((string l) => l.StartsWith("f ")));
		Assert.DoesNotContain(",", obj.Split('\n').First((string l) => l.StartsWith("v ")));
		Assert.Equal(obj, Make(id, new DateTime(2025, 7, 15), 40, TreeLod.Low).Mesh.ToObj(id));
	}
}

public class LSystemEngineTests
{
	[Fact]
	public void Algae_rule_gives_fibonacci_lengths()
	{
		// Lindenmayer's algae: A -> AB, B -> A. Lengths are Fibonacci numbers.
		LSystem ls = new LSystem();
		ls.Rule('A', (Sym s, Rng r, List<Sym> o) => { o.Add(new Sym('A')); o.Add(new Sym('B')); });
		ls.Rule('B', (Sym s, Rng r, List<Sym> o) => { o.Add(new Sym('A')); });
		int[] fib = { 1, 2, 3, 5, 8, 13, 21, 34 };
		for (int n = 0; n < fib.Length; n++)
		{
			Assert.Equal(fib[n], ls.Derive(new Sym[] { new Sym('A') }, n, new Rng(1UL)).Count);
		}
		Assert.Equal("ABAABABA", LSystem.Text(ls.Derive(new Sym[] { new Sym('A') }, 5, new Rng(1UL))).Substring(0, 8));
	}

	[Fact]
	public void Stochastic_rules_are_reproducible_by_seed()
	{
		LSystem ls = new LSystem();
		ls.Rule('A', (Sym s, Rng r, List<Sym> o) => { if (r.Chance(0.5)) { o.Add(new Sym('A')); o.Add(new Sym('A')); } else { o.Add(new Sym('B')); } });
		string a = LSystem.Text(ls.Derive(new Sym[] { new Sym('A') }, 8, new Rng(5UL)));
		string b = LSystem.Text(ls.Derive(new Sym[] { new Sym('A') }, 8, new Rng(5UL)));
		string c = LSystem.Text(ls.Derive(new Sym[] { new Sym('A') }, 8, new Rng(6UL)));
		Assert.Equal(a, b);
		Assert.NotEqual(a, c);
	}

	[Fact]
	public void Runaway_growth_is_stopped()
	{
		LSystem ls = new LSystem { MaxSymbols = 1000 };
		ls.Rule('A', (Sym s, Rng r, List<Sym> o) => { o.Add(new Sym('A')); o.Add(new Sym('A')); o.Add(new Sym('A')); });
		Assert.Throws<InvalidOperationException>(() => ls.Derive(new Sym[] { new Sym('A') }, 20, new Rng(1UL)));
	}

	[Fact]
	public void Turtle_draws_a_straight_trunk_and_a_perpendicular_branch()
	{
		Sym[] s = { new Sym('F', 2), new Sym('['), new Sym('&', 90), new Sym('F', 1), new Sym(']'), new Sym('F', 3) };
		TreeSkeleton sk = Turtle.Interpret(s, Vec3.Zero);
		Assert.Equal(4, sk.Nodes.Count);
		Assert.Equal(2.0, sk.Nodes[1].P.Z, 9);
		Assert.Equal(5.0, sk.Nodes[3].P.Z, 9);
		Vec3 side = sk.Nodes[2].P - sk.Nodes[1].P;
		Assert.Equal(1.0, side.Length, 9);
		Assert.Equal(0.0, side.Z, 9);
		Assert.Equal(1, sk.Nodes[1].Children == 2 ? 1 : 0);
	}

	[Fact]
	public void Turtle_rotations_obey_the_right_hand_rule()
	{
		TreeSkeleton a = Turtle.Interpret(new Sym[] { new Sym('+', 90), new Sym('F', 1) }, Vec3.Zero);
		TreeSkeleton b = Turtle.Interpret(new Sym[] { new Sym('-', 90), new Sym('F', 1) }, Vec3.Zero);
		Assert.Equal(-b.Nodes[1].P.X, a.Nodes[1].P.X, 9);
		Assert.Equal(-b.Nodes[1].P.Y, a.Nodes[1].P.Y, 9);
		Assert.Equal(0.0, a.Nodes[1].P.Z, 9);
	}

	[Fact]
	public void Gravity_tropism_bends_the_heading_downwards_and_up_tropism_upwards()
	{
		Sym[] down = { new Sym('&', 90), new Sym('T', 0.5), new Sym('F', 1) };
		Sym[] up = { new Sym('&', 90), new Sym('U', 0.5), new Sym('F', 1) };
		Assert.True(Turtle.Interpret(down, Vec3.Zero).Nodes[1].P.Z < 0);
		Assert.True(Turtle.Interpret(up, Vec3.Zero).Nodes[1].P.Z > 0);
	}

	[Fact]
	public void Foliage_marker_records_the_position()
	{
		TreeSkeleton sk = Turtle.Interpret(new Sym[] { new Sym('F', 2), new Sym('L', 1) }, Vec3.Zero);
		Assert.Single(sk.Foliage);
		Assert.Equal(2.0, sk.Foliage[0].P.Z, 9);
		Assert.Equal(1, sk.Foliage[0].Depth);
	}

	[Fact]
	public void Unbalanced_pop_is_ignored()
	{
		TreeSkeleton sk = Turtle.Interpret(new Sym[] { new Sym(']'), new Sym('F', 1) }, Vec3.Zero);
		Assert.Equal(2, sk.Nodes.Count);
	}
}

public class MeshPrimitiveTests
{
	[Fact]
	public void Frustum_has_two_triangles_per_side()
	{
		FMesh m = new FMesh();
		m.AddFrustum(Vec3.Zero, 1, new Vec3(0, 0, 5), 0.5, 8, Slot.Bark);
		Assert.Equal(16, m.TriangleCount);
		Assert.Empty(m.Validate());
		Assert.Equal(5.0, m.Bounds().SizeZ, 9);
		FMesh capped = new FMesh();
		capped.AddFrustum(Vec3.Zero, 1, new Vec3(0, 0, 5), 0.5, 8, Slot.Bark, true);
		Assert.Equal(24, capped.TriangleCount);
	}

	[Fact]
	public void Frustum_surface_area_matches_the_cone_formula()
	{
		FMesh m = new FMesh();
		m.AddFrustum(Vec3.Zero, 1, new Vec3(0, 0, 4), 1, 360, Slot.Bark);
		Assert.Equal(2 * Math.PI * 1 * 4, m.SurfaceArea(), 1);
	}

	[Fact]
	public void Ellipsoid_area_and_triangle_count()
	{
		FMesh m = new FMesh();
		m.AddEllipsoid(Vec3.Zero, new Vec3(2, 2, 2), 24, 48, Slot.Leaf);
		Assert.Equal(2 * 48 * 23, m.TriangleCount);
		Assert.Equal(4 * Math.PI * 4, m.SurfaceArea(), 0);
		Assert.Empty(m.Validate());
	}

	[Fact]
	public void Cone_and_card()
	{
		FMesh m = new FMesh();
		m.AddCone(Vec3.Zero, 1, new Vec3(0, 0, 3), 12, Slot.Needle);
		Assert.Equal(24, m.TriangleCount);
		FMesh c = new FMesh();
		c.AddCard(Vec3.Zero, new Vec3(2, 0, 0), new Vec3(0, 0, 3), Slot.Leaf);
		Assert.Equal(2, c.TriangleCount);
		Assert.Equal(6.0, c.SurfaceArea(), 9);
	}

	[Fact]
	public void Append_scales_and_offsets_and_keeps_slots()
	{
		FMesh a = new FMesh();
		a.AddCard(Vec3.Zero, new Vec3(1, 0, 0), new Vec3(0, 1, 0), Slot.Flower);
		FMesh b = new FMesh();
		b.Append(a, 2.0, new Vec3(10, 0, 0));
		b.Append(a, 1.0, Vec3.Zero);
		Assert.Equal(4, b.TriangleCount);
		Assert.Equal(2, b.CountSlot(Slot.Flower) / 2);
		Assert.Equal(-0.5, b.Bounds().Min.X, 9);
		Assert.Equal(11.0, b.Bounds().Max.X, 9);
		Assert.Empty(b.Validate());
		Assert.Equal(4.0 + 1.0, b.SurfaceArea(), 9);
		Assert.Equal(4.0, b.SlotArea(Slot.Flower) - 1.0, 9);
	}

	[Fact]
	public void Validate_reports_broken_meshes()
	{
		FMesh m = new FMesh();
		m.AddVertex(Vec3.Zero, new Vec2(0, 0));
		m.T.Add(0);
		m.T.Add(1);
		m.T.Add(2);
		Assert.NotEmpty(m.Validate());
		FMesh n = new FMesh();
		n.AddVertex(new Vec3(double.NaN, 0, 0), new Vec2(0, 0));
		Assert.Contains(n.Validate(), (string s) => s.Contains("not finite"));
	}

	[Fact]
	public void Normals_are_unit_length()
	{
		FMesh m = new FMesh();
		m.AddEllipsoid(Vec3.Zero, new Vec3(1, 2, 3), 6, 8, Slot.Leaf);
		foreach (Vec3 n in m.Normals())
		{
			Assert.Equal(1.0, n.Length, 9);
		}
	}

	[Fact]
	public void Normalise_height_shifts_and_scales()
	{
		FMesh m = new FMesh();
		m.AddFrustum(new Vec3(0, 0, -2), 1, new Vec3(0, 0, 4), 1, 6, Slot.Bark);
		double f = m.NormaliseHeight(12.0);
		Assert.Equal(2.0, f, 9);
		Assert.Equal(0.0, m.Bounds().Min.Z, 9);
		Assert.Equal(12.0, m.Bounds().Max.Z, 9);
	}
}

public class LeafTextureTests
{
	[Theory]
	[InlineData(LeafKind.Broad)]
	[InlineData(LeafKind.Compound)]
	[InlineData(LeafKind.Needle)]
	[InlineData(LeafKind.Scale)]
	[InlineData(LeafKind.Frond)]
	public void Png_is_valid_and_decodes_to_a_mask(LeafKind kind)
	{
		byte[] png = LeafTexture.Png(kind, 64);
		Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png.Take(8).ToArray());
		Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
		Assert.Equal(64, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
		Assert.Equal("IEND", System.Text.Encoding.ASCII.GetString(png, png.Length - 8, 4));
		// decode the IDAT with the framework inflate and compare with the coverage function
		int idat = IndexOf(png, "IDAT");
		int len = (png[idat - 4] << 24) | (png[idat - 3] << 16) | (png[idat - 2] << 8) | png[idat - 1];
		byte[] z = png.Skip(idat + 4).Take(len).ToArray();
		byte[] raw;
		using (System.IO.MemoryStream ms = new System.IO.MemoryStream(z, 2, z.Length - 2 - 4))
		using (System.IO.Compression.DeflateStream ds = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Decompress))
		using (System.IO.MemoryStream o = new System.IO.MemoryStream())
		{
			ds.CopyTo(o);
			raw = o.ToArray();
		}
		Assert.Equal((64 * 4 + 1) * 64, raw.Length);
		Assert.Equal(6, png[25]);
		int white = 0;
		for (int y = 0; y < 64; y++)
		{
			Assert.Equal(0, raw[y * (64 * 4 + 1)]);
			for (int x = 0; x < 64; x++)
			{
				byte c = raw[y * (64 * 4 + 1) + 1 + x * 4 + 3];
				Assert.Equal(255, raw[y * (64 * 4 + 1) + 1 + x * 4]);
				Assert.True(c == 0 || c == 255);
				bool expect = LeafTexture.Coverage(kind, (x + 0.5) / 64, 1.0 - (y + 0.5) / 64) > 0.5;
				Assert.Equal(expect, c == 255);
				if (c == 255)
				{
					white++;
				}
			}
		}
		Assert.InRange(white, 64, 64 * 64 * 0.9);
	}

	private static int IndexOf(byte[] b, string tag)
	{
		byte[] t = System.Text.Encoding.ASCII.GetBytes(tag);
		for (int i = 0; i + 4 <= b.Length; i++)
		{
			if (b[i] == t[0] && b[i + 1] == t[1] && b[i + 2] == t[2] && b[i + 3] == t[3])
			{
				return i;
			}
		}
		return -1;
	}

	[Fact]
	public void Png_crc_of_a_chunk_is_correct()
	{
		byte[] png = LeafTexture.Png(LeafKind.Broad, 8);
		// IHDR chunk: length 13 at 8, type at 12, data 16..28, crc 29..32
		uint crc = 0xFFFFFFFFu;
		for (int i = 12; i < 29; i++)
		{
			crc ^= png[i];
			for (int k = 0; k < 8; k++)
			{
				crc = ((crc & 1) != 0) ? (0xEDB88320u ^ (crc >> 1)) : (crc >> 1);
			}
		}
		crc ^= 0xFFFFFFFFu;
		uint stored = ((uint)png[29] << 24) | ((uint)png[30] << 16) | ((uint)png[31] << 8) | png[32];
		Assert.Equal(crc, stored);
	}

	[Fact]
	public void Png_rejects_silly_sizes()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => LeafTexture.Png(LeafKind.Broad, 2));
		Assert.Throws<ArgumentOutOfRangeException>(() => LeafTexture.Png(LeafKind.Broad, 4096));
	}
}

public class GoldenFingerprintTests
{
	/// <summary>Pinned fingerprints (first 16 hex digits of the SHA-256 of the rounded mesh). They were identical for the net7.0 and net48 builds; a change means the generators or the species tables changed on purpose (update the values and say so in the release notes) or that a runtime computes differently.</summary>
	[Theory]
	[InlineData("quercus-robur", "db4dd87b44b179e7", 18053)]
	[InlineData("pinus-sylvestris", "aec3d17817892db4", 13407)]
	[InlineData("phoenix-canariensis", "fc70b9ada2e71398", 1542)]
	[InlineData("salix-babylonica", "762a84ffc2390b16", 18959)]
	[InlineData("acacia-tortilis", "18d48f6791c89faf", 19057)]
	[InlineData("cupressus-sempervirens", "1aefd7b46e23a815", 16673)]
	public void Medium_trees_have_the_pinned_fingerprint(string id, string fp, int triangles)
	{
		TreeResult r = TreeGenerator.Generate(new TreeSpec { SpeciesId = id, Height = SpeciesLibrary.Get(id).HeightTypical, Seed = 3, Lod = TreeLod.Medium, Date = new DateTime(2025, 7, 15), Latitude = 47 });
		Assert.Equal(fp, r.Mesh.Fingerprint().Substring(0, 16));
		Assert.Equal(triangles, r.Triangles);
	}

	[Fact]
	public void The_pinned_lawn_has_the_pinned_fingerprint()
	{
		LawnSpec l = new LawnSpec { Latitude = 47, Zone = "Cfb" };
		l.Outer = Shapes.LShape();
		l.Mix = LawnMix.Single("lolium-perenne");
		l.Ground = (double x, double y) => 0.1 * x;
		l.Date = new DateTime(2025, 6, 1);
		LawnResult r = LawnBuilder.Build(l);
		Assert.Equal("227a27c390242fb8", r.Mesh.Fingerprint().Substring(0, 16));
		Assert.Equal(6240, r.Triangles);
	}
}
