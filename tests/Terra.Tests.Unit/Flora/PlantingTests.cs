using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

public class BlockPlannerTests
{
	private static List<PlantRequest> Requests(int n, ulong seed = 1, string[] species = null)
	{
		species = species ?? new string[] { "quercus-robur", "tilia-cordata", "pinus-sylvestris", "acer-platanoides", "betula-pendula" };
		Rng r = new Rng(seed);
		List<PlantRequest> l = new List<PlantRequest>();
		for (int i = 0; i < n; i++)
		{
			PlantRequest p = new PlantRequest();
			p.SpeciesId = species[i % species.Length];
			p.Position = new Vec3(r.Range(0, 500), r.Range(0, 500), r.Range(0, 20));
			p.Height = r.Range(4, 28);
			p.RotationDeg = r.Range(0, 360);
			l.Add(p);
		}
		return l;
	}

	[Fact]
	public void Thousand_trees_share_a_small_number_of_blocks()
	{
		BlockSettings bs = new BlockSettings { Latitude = 47 };
		BlockPlan plan = BlockPlanner.Plan(Requests(1000), bs);
		Assert.Equal(1000, plan.Instances.Count);
		double ratio = BlockPlanner.BucketRatio(bs.HeightTolerancePercent);
		int buckets = BlockPlanner.BucketIndex(28, ratio) - BlockPlanner.BucketIndex(4, ratio) + 1;
		Assert.True(plan.Blocks.Count <= 5 * bs.Variants * buckets, "blocks " + plan.Blocks.Count);
		Assert.True(plan.Blocks.Count * 2 < plan.Instances.Count, "blocks should be shared by at least two trees on average");
		Assert.Equal(plan.Blocks.Count, plan.Blocks.Select((BlockDef b) => b.Name).Distinct().Count());
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(5.0)]
	[InlineData(10.0)]
	[InlineData(25.0)]
	public void Instance_scale_stays_within_the_tolerance(double tol)
	{
		BlockSettings bs = new BlockSettings { Latitude = 47, HeightTolerancePercent = tol };
		BlockPlan plan = BlockPlanner.Plan(Requests(600, 7), bs);
		double max = 1.0 + tol / 100.0;
		foreach (InstancePlan i in plan.Instances)
		{
			Assert.InRange(i.Scale, 1.0 / max - 1e-9, max + 1e-9);
			BlockDef def = plan.Blocks.First((BlockDef b) => b.Name == i.BlockName);
			Assert.Equal(i.Source.Height, def.NominalHeight * i.Scale, 9);
		}
	}

	[Fact]
	public void Lower_tolerance_makes_more_blocks()
	{
		List<PlantRequest> r = Requests(500, 3);
		int loose = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47, HeightTolerancePercent = 20 }).Blocks.Count;
		int tight = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47, HeightTolerancePercent = 2 }).Blocks.Count;
		Assert.True(tight > loose);
	}

	[Fact]
	public void More_variants_make_more_blocks_but_at_most_the_variant_count_per_class()
	{
		List<PlantRequest> r = Requests(800, 5, new string[] { "quercus-robur" });
		BlockPlan one = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47, Variants = 1 });
		BlockPlan eight = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47, Variants = 8 });
		Assert.True(eight.Blocks.Count > one.Blocks.Count);
		Assert.True(eight.Blocks.Count <= 8 * one.Blocks.Count);
	}

	[Fact]
	public void Planning_is_deterministic_and_names_are_stable()
	{
		List<PlantRequest> r = Requests(100, 9);
		BlockPlan a = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47 });
		BlockPlan b = BlockPlanner.Plan(r, new BlockSettings { Latitude = 47 });
		Assert.Equal(a.Blocks.Select((BlockDef x) => x.Name), b.Blocks.Select((BlockDef x) => x.Name));
		Assert.Equal(a.Instances.Select((InstancePlan x) => x.BlockName), b.Instances.Select((InstancePlan x) => x.BlockName));
		Assert.All(a.Blocks, (BlockDef d) => Assert.StartsWith(BlockPlanner.Prefix, d.Name));
	}

	[Fact]
	public void Same_tree_in_a_different_season_or_detail_uses_a_different_block()
	{
		List<PlantRequest> r = Requests(1, 2, new string[] { "quercus-robur" });
		BlockSettings summer = new BlockSettings { Date = new DateTime(2025, 7, 1), Latitude = 50 };
		BlockSettings winter = new BlockSettings { Date = new DateTime(2025, 1, 1), Latitude = 50 };
		BlockSettings high = new BlockSettings { Date = new DateTime(2025, 7, 1), Latitude = 50, Lod = TreeLod.High };
		string a = BlockPlanner.Plan(r, summer).Blocks[0].Name;
		Assert.NotEqual(a, BlockPlanner.Plan(r, winter).Blocks[0].Name);
		Assert.NotEqual(a, BlockPlanner.Plan(r, high).Blocks[0].Name);
	}

	[Fact]
	public void Block_spec_generates_a_tree_of_the_nominal_height()
	{
		BlockPlan plan = BlockPlanner.Plan(Requests(5, 4), new BlockSettings { Latitude = 47, Lod = TreeLod.Low });
		foreach (BlockDef d in plan.Blocks)
		{
			TreeResult t = TreeGenerator.Generate(d.Spec);
			Assert.Equal(d.NominalHeight, t.Mesh.Bounds().SizeZ, 9);
		}
	}

	[Fact]
	public void Errors_for_unknown_species_bad_heights_and_too_many_trees()
	{
		PlantRequest bad = new PlantRequest { SpeciesId = "nothing", Height = 5 };
		Assert.Equal("E1380", Assert.Throws<TerraException>(() => BlockPlanner.Plan(new[] { bad }, new BlockSettings { Latitude = 47 })).Msg.Code);
		PlantRequest tiny = new PlantRequest { SpeciesId = "quercus-robur", Height = 0.1 };
		Assert.Equal("E1381", Assert.Throws<TerraException>(() => BlockPlanner.Plan(new[] { tiny }, new BlockSettings { Latitude = 47 })).Msg.Code);
		PlantRequest huge = new PlantRequest { SpeciesId = "quercus-robur", Height = 500 };
		Assert.Equal("E1381", Assert.Throws<TerraException>(() => BlockPlanner.Plan(new[] { huge }, new BlockSettings { Latitude = 47 })).Msg.Code);
		PlantRequest nan = new PlantRequest { SpeciesId = "quercus-robur", Height = double.NaN };
		Assert.Equal("E1381", Assert.Throws<TerraException>(() => BlockPlanner.Plan(new[] { nan }, new BlockSettings { Latitude = 47 })).Msg.Code);
		Assert.Equal("E1384", Assert.Throws<TerraException>(() => BlockPlanner.Plan(Requests(50), new BlockSettings { Latitude = 47, MaxInstances = 10 })).Msg.Code);
	}

	[Fact]
	public void Bucket_helpers_are_inverse_and_geometric()
	{
		double ratio = BlockPlanner.BucketRatio(5);
		Assert.Equal(1.05 * 1.05, ratio, 12);
		for (int k = -3; k <= 30; k++)
		{
			Assert.Equal(k, BlockPlanner.BucketIndex(BlockPlanner.NominalHeight(k, ratio), ratio));
		}
		Assert.Equal(BlockPlanner.BucketRatio(0.5), BlockPlanner.BucketRatio(0.0));
		Assert.Equal(BlockPlanner.BucketRatio(40), BlockPlanner.BucketRatio(90));
	}

	[Fact]
	public void Overriding_the_state_applies_to_every_species()
	{
		LeafState st = new LeafState { Density = 0.5, LeafColour = new Rgb(1, 2, 3) };
		BlockPlan p = BlockPlanner.Plan(Requests(20), new BlockSettings { Latitude = 47, StateOverride = st });
		Assert.All(p.Blocks, (BlockDef d) => Assert.Same(st, d.Spec.StateOverride));
	}
}

public class TreePlacerTests
{
	private static TreePlacer.Mix Mix()
	{
		return new TreePlacer.Mix().Add("quercus-robur", 3).Add("tilia-cordata", 1);
	}

	[Fact]
	public void Scatter_stays_inside_the_outline_outside_holes_and_respects_spacing()
	{
		List<Vec2> outer = Shapes.LShape().Select((Vec2 p) => p * 5).ToList();
		IList<IList<Vec2>> holes = new List<IList<Vec2>> { Shapes.Square(20, 30, 10) };
		TreePlacer.Result r = TreePlacer.Scatter(outer, holes, 25, Mix(), 11UL, 0.6, null);
		Assert.True(r.Trees.Count >= 15, "placed " + r.Trees.Count);
		Assert.Equal(25 - r.Trees.Count, r.Skipped);
		foreach (PlantRequest t in r.Trees)
		{
			Vec2 p = new Vec2(t.Position.X, t.Position.Y);
			Assert.True(Poly.Contains(outer, p));
			Assert.False(Poly.Contains(holes[0], p));
		}
		for (int i = 0; i < r.Trees.Count; i++)
		{
			for (int j = i + 1; j < r.Trees.Count; j++)
			{
				double d = Vec2.Distance(new Vec2(r.Trees[i].Position.X, r.Trees[i].Position.Y), new Vec2(r.Trees[j].Position.X, r.Trees[j].Position.Y));
				Assert.True(d >= 0.6 * (TreePlacer.CrownRadius(r.Trees[i]) + TreePlacer.CrownRadius(r.Trees[j])) - 1e-9);
			}
		}
	}

	[Fact]
	public void Scatter_is_deterministic_and_seed_dependent()
	{
		List<Vec2> sq = Shapes.Square(200);
		TreePlacer.Result a = TreePlacer.Scatter(sq, null, 20, Mix(), 5UL, 0.5, null);
		TreePlacer.Result b = TreePlacer.Scatter(sq, null, 20, Mix(), 5UL, 0.5, null);
		TreePlacer.Result c = TreePlacer.Scatter(sq, null, 20, Mix(), 6UL, 0.5, null);
		Assert.Equal(a.Trees.Select((PlantRequest t) => t.Position.X), b.Trees.Select((PlantRequest t) => t.Position.X));
		Assert.NotEqual(a.Trees.Select((PlantRequest t) => t.Position.X), c.Trees.Select((PlantRequest t) => t.Position.X));
	}

	[Fact]
	public void Scatter_reports_trees_that_do_not_fit()
	{
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(30), null, 400, Mix(), 1UL, 1.0, null);
		Assert.True(r.Skipped > 300);
		Assert.Equal(400, r.Requested);
	}

	[Fact]
	public void Scatter_respects_existing_trees()
	{
		PlantRequest e = new PlantRequest { SpeciesId = "quercus-robur", Height = 25, Position = new Vec3(50, 50, 0) };
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(100), null, 30, Mix(), 1UL, 1.0, null, new[] { e });
		Assert.All(r.Trees, (PlantRequest t) => Assert.True(Vec2.Distance(new Vec2(t.Position.X, t.Position.Y), new Vec2(50, 50)) >= TreePlacer.CrownRadius(e) + TreePlacer.CrownRadius(t) - 1e-9));
	}

	[Fact]
	public void Heights_are_within_the_species_range_and_ground_is_sampled()
	{
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(300), null, 20, Mix(), 2UL, 0.2, (double x, double y) => 0.1 * x);
		foreach (PlantRequest t in r.Trees)
		{
			TreeSpecies s = SpeciesLibrary.Get(t.SpeciesId);
			Assert.InRange(t.Height, s.HeightTypical * 0.7 - 1e-9, s.HeightTypical * 1.05 + 1e-9);
			Assert.Equal(0.1 * t.Position.X, t.Position.Z, 9);
		}
	}

	[Fact]
	public void Trees_over_missing_ground_are_not_planted()
	{
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(100), null, 30, Mix(), 3UL, 0.2, (double x, double y) => x < 50 ? double.NaN : 1.0);
		Assert.All(r.Trees, (PlantRequest t) => Assert.True(t.Position.X >= 50));
	}

	[Fact]
	public void Row_places_trees_at_exact_spacing_along_the_line()
	{
		List<Vec2> line = new List<Vec2> { new Vec2(0, 0), new Vec2(30, 0), new Vec2(30, 20) };
		TreePlacer.Result r = TreePlacer.Row(line, 5.0, Mix(), 1UL, null);
		Assert.Equal(11, r.Trees.Count);
		Assert.Equal(new Vec3(0, 0, 0).X, r.Trees[0].Position.X);
		Assert.Equal(30.0, r.Trees[6].Position.X, 9);
		Assert.Equal(0.0, r.Trees[6].Position.Y, 9);
		Assert.Equal(20.0, r.Trees[10].Position.Y, 9);
		Assert.Equal(5.0, Vec2.Distance(new Vec2(r.Trees[0].Position.X, r.Trees[0].Position.Y), new Vec2(r.Trees[1].Position.X, r.Trees[1].Position.Y)), 9);
		Assert.Equal(5.0, Vec2.Distance(new Vec2(r.Trees[5].Position.X, r.Trees[5].Position.Y), new Vec2(r.Trees[6].Position.X, r.Trees[6].Position.Y)), 9);
	}

	[Fact]
	public void Row_rejects_short_lines_and_bad_spacing()
	{
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => TreePlacer.Row(new List<Vec2> { new Vec2(0, 0) }, 5, Mix(), 1UL, null)).Msg.Code);
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => TreePlacer.Row(new List<Vec2> { new Vec2(0, 0), new Vec2(5, 0) }, 0, Mix(), 1UL, null)).Msg.Code);
	}

	[Fact]
	public void Grid_covers_the_square_regularly()
	{
		TreePlacer.Result r = TreePlacer.Grid(Shapes.Square(40), null, 10, Mix(), 1UL, null);
		Assert.Equal(16, r.Trees.Count);
		Assert.All(r.Trees, (PlantRequest t) => Assert.Equal(0.0, ((t.Position.X - 5) % 10 + 10) % 10, 9));
	}

	[Fact]
	public void Grid_skips_holes_and_bad_spacing_is_rejected()
	{
		TreePlacer.Result r = TreePlacer.Grid(Shapes.Square(40), new List<IList<Vec2>> { Shapes.Square(18, 11, 11) }, 10, Mix(), 1UL, null);
		Assert.Equal(12, r.Trees.Count);
		Assert.Equal("E1388", Assert.Throws<TerraException>(() => TreePlacer.Grid(Shapes.Square(40), null, 0, Mix(), 1UL, null)).Msg.Code);
	}

	[Fact]
	public void Invalid_outline_is_reported()
	{
		List<Vec2> bow = new List<Vec2> { new Vec2(0, 0), new Vec2(2, 2), new Vec2(2, 0), new Vec2(0, 2) };
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => TreePlacer.Scatter(bow, null, 3, Mix(), 1UL, 0.5, null)).Msg.Code);
	}

	[Fact]
	public void Crowded_trees_are_counted()
	{
		PlantRequest a = new PlantRequest { SpeciesId = "quercus-robur", Height = 25, Position = new Vec3(0, 0, 0) };
		PlantRequest b = new PlantRequest { SpeciesId = "quercus-robur", Height = 25, Position = new Vec3(3, 0, 0) };
		PlantRequest c = new PlantRequest { SpeciesId = "quercus-robur", Height = 25, Position = new Vec3(80, 0, 0) };
		Assert.Equal(2, TreePlacer.CountCrowded(new[] { a, b, c }));
		Assert.Equal(0, TreePlacer.CountCrowded(new[] { a, c }));
	}
}

public class ScalingTests
{
	[Fact]
	public void Five_thousand_trees_are_scattered_quickly_and_never_closer_than_asked()
	{
		TreePlacer.Mix mix = new TreePlacer.Mix().Add("quercus-robur", 1).Add("tilia-cordata", 1);
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(3000), null, 5000, mix, 4UL, 0.5, null);
		Assert.True(sw.Elapsed.TotalSeconds < 10, "took " + sw.Elapsed);
		Assert.Equal(5000, r.Trees.Count);
		// check the spacing rule with an independent brute-force test on a sample
		Rng rng = new Rng(1UL);
		for (int n = 0; n < 400; n++)
		{
			int i = rng.Int(0, r.Trees.Count);
			for (int j = 0; j < r.Trees.Count; j += 7)
			{
				if (i == j)
				{
					continue;
				}
				double d = Vec2.Distance(new Vec2(r.Trees[i].Position.X, r.Trees[i].Position.Y), new Vec2(r.Trees[j].Position.X, r.Trees[j].Position.Y));
				Assert.True(d >= 0.5 * (TreePlacer.CrownRadius(r.Trees[i]) + TreePlacer.CrownRadius(r.Trees[j])) - 1e-9);
			}
		}
	}

	[Fact]
	public void A_full_area_stops_in_reasonable_time_and_reports_the_rest()
	{
		TreePlacer.Mix mix = new TreePlacer.Mix().Add("quercus-robur", 1);
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(300), null, 3000, mix, 2UL, 1.0, null);
		Assert.True(sw.Elapsed.TotalSeconds < 15, "took " + sw.Elapsed);
		Assert.True(r.Skipped > 2000);
		Assert.Equal(3000, r.Trees.Count + r.Skipped);
	}

	[Fact]
	public void Zero_spacing_factor_still_works_with_the_hash()
	{
		TreePlacer.Mix mix = new TreePlacer.Mix().Add("tilia-cordata", 1);
		TreePlacer.Result r = TreePlacer.Scatter(Shapes.Square(50), null, 100, mix, 2UL, 0.0, null);
		Assert.Equal(100, r.Trees.Count);
	}

	[Fact]
	public void Outlines_with_collinear_points_and_huge_offsets_triangulate_exactly()
	{
		List<Vec2> sq = new List<Vec2> { new Vec2(0, 0), new Vec2(5, 0), new Vec2(10, 0), new Vec2(10, 5), new Vec2(10, 10), new Vec2(5, 10), new Vec2(0, 10), new Vec2(0, 5) };
		foreach (double off in new double[] { 0, 1e3, 6.3e6, -2.5e6 })
		{
			List<Vec2> p = sq.Select((Vec2 v) => new Vec2(v.X + off, v.Y + off * 0.37)).ToList();
			Poly.Triangulate(p, null, out List<Vec2> verts, out List<int> tris);
			double area = 0;
			for (int i = 0; i < tris.Count; i += 3)
			{
				area += Math.Abs(Poly.SignedArea(new List<Vec2> { verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]] }));
			}
			Assert.Equal(100.0, area, 3);
		}
	}

	[Fact]
	public void A_lawn_at_projected_coordinates_keeps_its_area()
	{
		LawnSpec s = new LawnSpec { Latitude = 47, Zone = "Cfb" };
		s.Outer = Shapes.LShape().Select((Vec2 v) => new Vec2(v.X + 1059200, v.Y + 6305700)).ToList();
		s.Mix = LawnMix.Single("lolium-perenne");
		s.MaxEdge = 2;
		s.StripeStrength = 0;
		s.Ground = (double x, double y) => 100 + 0.01 * (x - 1059200);
		LawnResult r = LawnBuilder.Build(s);
		Assert.Equal(256.0, r.Area, 6);
		Assert.Equal(256.0, r.Mesh.SurfaceArea() * Math.Cos(Math.Atan(0.01)), 1);
	}

	[Fact]
	public void Lawn_outlines_pasted_closed_with_a_repeated_first_point_are_accepted()
	{
		List<Vec2> p = Shapes.Square(10);
		p.Add(p[0]);
		LawnSpec s = new LawnSpec { Latitude = 47, Zone = "Cfb", Outer = p, Mix = LawnMix.Single("lolium-perenne"), MaxEdge = 3, StripeStrength = 0 };
		Assert.Equal(100.0, LawnBuilder.Build(s).Area, 9);
		List<Vec2> q = Shapes.Square(10);
		q.Add(q[0]);
		Assert.Equal(10, TreePlacer.Scatter(q, null, 10, new TreePlacer.Mix().Add("tilia-cordata", 1), 1UL, 0.0, null).Trees.Count);
		Assert.Equal(1, TreePlacer.Grid(q, null, 10, new TreePlacer.Mix().Add("tilia-cordata", 1), 1UL, null).Trees.Count);
	}
}
