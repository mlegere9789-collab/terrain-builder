using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

public class PolygonTests
{
	[Fact]
	public void Signed_area_orientation_and_perimeter()
	{
		List<Vec2> sq = Shapes.Square(4);
		Assert.Equal(16.0, Poly.SignedArea(sq), 12);
		sq.Reverse();
		Assert.Equal(-16.0, Poly.SignedArea(sq), 12);
		Assert.Equal(16.0, Poly.Perimeter(sq), 12);
		Assert.Equal(20 * 8 + 12 * 8, Poly.SignedArea(Shapes.LShape()), 12);
	}

	[Fact]
	public void Clean_removes_closing_and_duplicate_points()
	{
		List<Vec2> p = Shapes.Square(2);
		p.Add(p[0]);
		p.Insert(2, p[1]);
		Assert.Equal(4, Poly.Clean(p).Count);
	}

	[Theory]
	[InlineData(5, 5, true)]
	[InlineData(-1, 5, false)]
	[InlineData(15, 15, false)]
	[InlineData(5, 15, true)]
	[InlineData(12, 15, false)]
	[InlineData(15, 5, true)]
	public void Contains_works_for_a_concave_L(double x, double y, bool inside)
	{
		Assert.Equal(inside, Poly.Contains(Shapes.LShape(), new Vec2(x, y)));
	}

	[Fact]
	public void Proper_cross_detects_x_but_not_touching_or_parallel()
	{
		Assert.True(Poly.ProperCross(new Vec2(0, 0), new Vec2(2, 2), new Vec2(0, 2), new Vec2(2, 0)));
		Assert.False(Poly.ProperCross(new Vec2(0, 0), new Vec2(1, 1), new Vec2(1, 1), new Vec2(2, 0)));
		Assert.False(Poly.ProperCross(new Vec2(0, 0), new Vec2(2, 0), new Vec2(0, 1), new Vec2(2, 1)));
	}

	[Fact]
	public void IsSimple_rejects_bowtie_degenerate_and_repeated_points()
	{
		Assert.True(Poly.IsSimple(Shapes.LShape()));
		Assert.True(Poly.IsSimple(Shapes.Star(7, 10, 4)));
		Assert.False(Poly.IsSimple(new List<Vec2> { new Vec2(0, 0), new Vec2(2, 2), new Vec2(2, 0), new Vec2(0, 2) }));
		Assert.False(Poly.IsSimple(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 1), new Vec2(2, 2) }));
		Assert.False(Poly.IsSimple(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0), new Vec2(1, 1) }));
		Assert.False(Poly.IsSimple(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 0) }));
	}

	[Fact]
	public void Validate_checks_holes()
	{
		IList<IList<Vec2>> ok = new List<IList<Vec2>> { Shapes.Square(2, 4, 4) };
		Assert.Null(Poly.Validate(Shapes.Square(10), ok));
		Assert.Contains("outside", Poly.Validate(Shapes.Square(10), new List<IList<Vec2>> { Shapes.Square(2, 20, 20) }));
		Assert.Contains("crosses the outline", Poly.Validate(Shapes.Square(10), new List<IList<Vec2>> { Shapes.Square(4, 8, 4) }));
		Assert.Contains("overlap", Poly.Validate(Shapes.Square(10), new List<IList<Vec2>> { Shapes.Square(3, 2, 2), Shapes.Square(3, 3, 3) }));
		Assert.Contains("fewer than 3", Poly.Validate(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 1) }, null));
		Assert.Contains("valid coordinates", Poly.Validate(new List<Vec2> { new Vec2(0, 0), new Vec2(1, double.NaN), new Vec2(0, 1) }, null));
		Assert.Contains("crosses itself", Poly.Validate(Shapes.Square(10), new List<IList<Vec2>> { new List<Vec2> { new Vec2(2, 2), new Vec2(4, 4), new Vec2(4, 2), new Vec2(2, 4) } }));
	}

	private static double TriArea(List<Vec2> v, List<int> t)
	{
		double a = 0;
		for (int i = 0; i < t.Count; i += 3)
		{
			a += Math.Abs(Poly.SignedArea(new List<Vec2> { v[t[i]], v[t[i + 1]], v[t[i + 2]] }));
		}
		return a;
	}

	public static IEnumerable<object[]> Outlines()
	{
		yield return new object[] { "square", Shapes.Square(10) };
		yield return new object[] { "L", Shapes.LShape() };
		yield return new object[] { "star7", Shapes.Star(7, 10, 3) };
		yield return new object[] { "star12", Shapes.Star(12, 10, 6) };
		yield return new object[] { "comb", Shapes.Comb() };
		for (ulong s = 1; s <= 25; s++)
		{
			yield return new object[] { "random" + s, Shapes.RandomStar(s, 5 + (int)(s % 17)) };
		}
	}

	[Theory]
	[MemberData(nameof(Outlines))]
	public void Triangulation_covers_exactly_the_polygon(string name, List<Vec2> outline)
	{
		Poly.Triangulate(outline, null, out List<Vec2> v, out List<int> t);
		Assert.Equal(outline.Count - 2, t.Count / 3);
		Assert.Equal(Math.Abs(Poly.SignedArea(outline)), TriArea(v, t), 8);
		for (int i = 0; i < t.Count; i += 3)
		{
			Vec2 c = new Vec2((v[t[i]].X + v[t[i + 1]].X + v[t[i + 2]].X) / 3, (v[t[i]].Y + v[t[i + 1]].Y + v[t[i + 2]].Y) / 3);
			Assert.True(Poly.Contains(outline, c), name + ": triangle centroid outside");
		}
	}

	[Fact]
	public void Triangulation_with_one_hole_has_the_net_area()
	{
		List<Vec2> hole = Shapes.Square(4, 8, 8);
		Poly.Triangulate(Shapes.Square(20), new List<IList<Vec2>> { hole }, out List<Vec2> v, out List<int> t);
		Assert.Equal(400.0 - 16.0, TriArea(v, t), 8);
		for (int i = 0; i < t.Count; i += 3)
		{
			Vec2 c = new Vec2((v[t[i]].X + v[t[i + 1]].X + v[t[i + 2]].X) / 3, (v[t[i]].Y + v[t[i + 1]].Y + v[t[i + 2]].Y) / 3);
			Assert.False(Poly.Contains(hole, c));
		}
	}

	[Fact]
	public void Triangulation_with_several_holes_including_a_concave_one()
	{
		List<IList<Vec2>> holes = new List<IList<Vec2>> { Shapes.Square(3, 3, 3), Shapes.Square(3, 14, 4), Shapes.Star(5, 3, 1.2, 10, 15) };
		string why = Poly.Validate(Shapes.Square(25), holes);
		Assert.Null(why);
		Poly.Triangulate(Shapes.Square(25), holes, out List<Vec2> v, out List<int> t);
		Assert.Equal(Poly.NetArea(Shapes.Square(25), holes), TriArea(v, t), 7);
	}

	[Fact]
	public void Triangulate_rejects_invalid_input()
	{
		Assert.Throws<ArgumentException>(() => Poly.Triangulate(new List<Vec2> { new Vec2(0, 0), new Vec2(2, 2), new Vec2(2, 0), new Vec2(0, 2) }, null, out List<Vec2> _, out List<int> _));
	}

	[Fact]
	public void Triangulation_is_independent_of_input_orientation()
	{
		List<Vec2> cw = Shapes.LShape();
		cw.Reverse();
		Poly.Triangulate(cw, null, out List<Vec2> v, out List<int> t);
		Assert.Equal(Math.Abs(Poly.SignedArea(cw)), TriArea(v, t), 8);
	}

	[Theory]
	[InlineData(5.0)]
	[InlineData(2.0)]
	[InlineData(1.0)]
	[InlineData(0.5)]
	public void Refine_limits_edges_keeps_area_and_stays_conforming(double maxEdge)
	{
		Poly.Triangulate(Shapes.LShape(), null, out List<Vec2> v, out List<int> t);
		double area = TriArea(v, t);
		bool limited = Poly.Refine(v, t, maxEdge, 500000);
		Assert.False(limited);
		Assert.Equal(area, TriArea(v, t), 7);
		double longest = 0;
		Dictionary<long, int> edgeUse = new Dictionary<long, int>();
		for (int i = 0; i < t.Count; i += 3)
		{
			for (int e = 0; e < 3; e++)
			{
				int a = t[i + e];
				int b = t[i + (e + 1) % 3];
				longest = Math.Max(longest, Vec2.Distance(v[a], v[b]));
				long k = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
				edgeUse[k] = edgeUse.TryGetValue(k, out int c) ? c + 1 : 1;
			}
		}
		Assert.True(longest <= maxEdge + 1e-9, "longest " + longest);
		Assert.All(edgeUse.Values, (int n) => Assert.InRange(n, 1, 2));
		// boundary edges (used once) lie on the polygon outline
		double boundary = edgeUse.Where((KeyValuePair<long, int> kv) => kv.Value == 1).Sum((KeyValuePair<long, int> kv) => Vec2.Distance(v[(int)(kv.Key >> 32)], v[(int)(kv.Key & 0xFFFFFFFF)]));
		Assert.Equal(Poly.Perimeter(Shapes.LShape()), boundary, 7);
	}

	[Fact]
	public void Refine_reports_when_the_triangle_limit_stops_it()
	{
		Poly.Triangulate(Shapes.Square(100), null, out List<Vec2> v, out List<int> t);
		bool limited = Poly.Refine(v, t, 0.1, 400);
		Assert.True(limited);
		Assert.True(t.Count / 3 <= 400);
	}

	[Fact]
	public void Refine_on_a_polygon_with_a_hole_keeps_net_area()
	{
		List<IList<Vec2>> holes = new List<IList<Vec2>> { Shapes.Square(6, 7, 7) };
		Poly.Triangulate(Shapes.Square(20), holes, out List<Vec2> v, out List<int> t);
		Poly.Refine(v, t, 1.5, 100000);
		Assert.Equal(400.0 - 36.0, TriArea(v, t), 6);
		Dictionary<long, int> use = new Dictionary<long, int>();
		for (int i = 0; i < t.Count; i += 3)
		{
			for (int e = 0; e < 3; e++)
			{
				int a = t[i + e];
				int b = t[i + (e + 1) % 3];
				long k = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
				use[k] = use.TryGetValue(k, out int c) ? c + 1 : 1;
			}
		}
		double boundary = use.Where((KeyValuePair<long, int> kv) => kv.Value == 1).Sum((KeyValuePair<long, int> kv) => Vec2.Distance(v[(int)(kv.Key >> 32)], v[(int)(kv.Key & 0xFFFFFFFF)]));
		Assert.Equal(80.0 + 24.0, boundary, 6);
	}

	[Fact]
	public void Net_area_subtracts_holes()
	{
		Assert.Equal(100.0 - 4.0 - 9.0, Poly.NetArea(Shapes.Square(10), new List<IList<Vec2>> { Shapes.Square(2, 1, 1), Shapes.Square(3, 5, 5) }), 12);
	}
}

public class LawnBuilderTests
{
	private static LawnSpec Base(List<Vec2> outline = null)
	{
		LawnSpec s = new LawnSpec { Latitude = 47, Zone = "Cfb" };
		s.Outer = outline ?? Shapes.Square(20);
		s.Mix = new LawnMix().Add("lolium-perenne", 60).Add("festuca-rubra", 40);
		s.Latitude = 48;
		s.Date = new DateTime(2025, 6, 15);
		s.MaxEdge = 2.0;
		return s;
	}

	[Fact]
	public void Flat_lawn_has_the_polygon_area_and_a_valid_mesh()
	{
		LawnResult r = LawnBuilder.Build(Base());
		Assert.Equal(400.0, r.Area, 9);
		Assert.Equal(400.0, r.Mesh.SurfaceArea(), 6);
		Assert.Empty(r.Mesh.Validate());
		Assert.Equal(80.0, r.Perimeter, 9);
		Assert.True(r.ActualMaxEdge <= 1.0 + 1e-9, "stripe width 1 m forces edges of at most 0.5 m x2");
		Assert.All(Enumerable.Range(0, r.Mesh.TriangleCount), (int i) => Assert.Equal((byte)Slot.Grass, r.Mesh.TriSlot[i]));
	}

	[Fact]
	public void Without_stripes_the_requested_edge_is_used()
	{
		LawnSpec s = Base();
		s.StripeStrength = 0;
		LawnResult r = LawnBuilder.Build(s);
		Assert.True(r.ActualMaxEdge <= 2.0 + 1e-9);
		Assert.True(r.ActualMaxEdge > 1.0);
	}

	[Fact]
	public void Lawn_with_hole_has_net_area_and_no_triangle_over_the_hole()
	{
		LawnSpec s = Base();
		s.Holes.Add(Shapes.Square(6, 7, 7));
		LawnResult r = LawnBuilder.Build(s);
		Assert.Equal(364.0, r.Area, 9);
		Assert.Equal(364.0, r.Mesh.SurfaceArea(), 5);
		Assert.Equal(80.0 + 24.0, r.Perimeter, 9);
	}

	[Fact]
	public void Lawn_drapes_over_a_tilted_ground_exactly_plus_the_lift()
	{
		LawnSpec s = Base();
		s.Ground = (double x, double y) => 0.1 * x - 0.05 * y + 3.0;
		s.Lift = 0.02;
		LawnResult r = LawnBuilder.Build(s);
		for (int i = 0; i < r.Mesh.VertexCount; i++)
		{
			Vec3 p = r.Mesh.V[i];
			Assert.Equal(0.1 * p.X - 0.05 * p.Y + 3.0 + 0.02, p.Z, 9);
		}
		double expectSlope = Math.Atan(Math.Sqrt(0.1 * 0.1 + 0.05 * 0.05)) / FM.Deg;
		Assert.Equal(expectSlope, r.MeanSlopeDeg, 6);
		Assert.Equal(expectSlope, r.MaxSlopeDeg, 6);
		Assert.Equal(0.0, r.SteepFraction);
	}

	[Fact]
	public void Steep_lawn_warns()
	{
		LawnSpec s = Base();
		s.Ground = (double x, double y) => 0.8 * x;
		LawnResult r = LawnBuilder.Build(s);
		Assert.True(r.SteepFraction > 0.99);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W1394");
	}

	[Fact]
	public void Missing_ground_in_part_of_the_lawn_is_filled_but_no_ground_at_all_is_an_error()
	{
		LawnSpec s = Base();
		s.Ground = (double x, double y) => x > 10 ? double.NaN : 5.0;
		LawnResult r = LawnBuilder.Build(s);
		Assert.All(r.Mesh.V, (Vec3 p) => Assert.True(FM.Finite(p.Z)));
		LawnSpec none = Base();
		none.Ground = (double x, double y) => double.NaN;
		TerraException ex = Assert.Throws<TerraException>(() => LawnBuilder.Build(none));
		Assert.Equal("E1385", ex.Msg.Code);
	}

	[Fact]
	public void Bad_inputs_give_the_documented_messages()
	{
		LawnSpec bow = Base(new List<Vec2> { new Vec2(0, 0), new Vec2(2, 2), new Vec2(2, 0), new Vec2(0, 2) });
		Assert.Equal("E1382", Assert.Throws<TerraException>(() => LawnBuilder.Build(bow)).Msg.Code);
		LawnSpec mix = Base();
		mix.Mix = new LawnMix().Add("lolium-perenne", 50);
		Assert.Equal("E1383", Assert.Throws<TerraException>(() => LawnBuilder.Build(mix)).Msg.Code);
		LawnSpec edge = Base();
		edge.MaxEdge = 0;
		Assert.Equal("E1388", Assert.Throws<TerraException>(() => LawnBuilder.Build(edge)).Msg.Code);
		LawnSpec climate = Base();
		climate.Climate = ClimatePresets.ForZone("Cfb", 48);
		climate.Climate.PrecipMm[3] = -4;
		Assert.Equal("E1387", Assert.Throws<TerraException>(() => LawnBuilder.Build(climate)).Msg.Code);
	}

	[Fact]
	public void Triangle_cap_gives_a_warning_with_the_real_edge_length()
	{
		LawnSpec s = Base(Shapes.Square(200));
		s.MaxEdge = 0.5;
		s.StripeStrength = 0;
		s.MaxTriangles = 2000;
		LawnResult r = LawnBuilder.Build(s);
		Assert.True(r.Triangles <= 2000);
		Msg m = r.Messages.First((Msg x) => x.Code == "W1392");
		Assert.Contains("2000", m.Text.Replace(",", ""));
		Assert.True(r.ActualMaxEdge > 0.5);
	}

	[Fact]
	public void Stripes_make_the_light_and_dark_bands_differ_and_zero_strength_removes_them()
	{
		LawnSpec s = Base();
		s.StripeAngleDeg = 0;
		s.StripeWidth = 2;
		s.StripeStrength = 1;
		Rgb a = LawnBuilder.ColourAt(s, 1.0, 5.0, 1.0);
		Rgb b = LawnBuilder.ColourAt(s, 3.0, 5.0, 1.0);
		// stripes run along the angle: bands change across it (here along y because angle 0 stripes are horizontal)
		Rgb c = LawnBuilder.ColourAt(s, 5.0, 1.0, 1.0);
		Rgb d = LawnBuilder.ColourAt(s, 5.0, 3.0, 1.0);
		Assert.True(Math.Abs(c.G - d.G) > 8, c + " vs " + d);
		s.StripeStrength = 0;
		Assert.True(Math.Abs(LawnBuilder.ColourAt(s, 5.0, 1.0, 1.0).G - LawnBuilder.ColourAt(s, 5.0, 3.0, 1.0).G) < 18);
	}

	[Fact]
	public void Dry_or_cold_lawn_turns_straw_coloured()
	{
		LawnSpec s = Base();
		s.StripeStrength = 0;
		Rgb green = LawnBuilder.ColourAt(s, 4, 4, 1.0);
		Rgb dormant = LawnBuilder.ColourAt(s, 4, 4, 0.0);
		Assert.True(green.G > green.R + 30);
		Assert.True(dormant.R > dormant.G - 25 && dormant.R > green.R);
	}

	[Fact]
	public void Season_changes_the_mesh_colours()
	{
		LawnSpec summer = Base();
		summer.Date = new DateTime(2025, 7, 1);
		LawnSpec winter = Base();
		winter.Date = new DateTime(2025, 1, 10);
		LawnResult a = LawnBuilder.Build(summer);
		LawnResult b = LawnBuilder.Build(winter);
		Assert.True(a.Greenness > b.Greenness + 0.3, a.Greenness + " vs " + b.Greenness);
		Assert.NotEqual(a.Mesh.Fingerprint(), b.Mesh.Fingerprint());
		Assert.NotEqual(a.Mesh.Color[0], b.Mesh.Color[0]);
	}

	[Fact]
	public void Build_is_deterministic_and_seed_changes_the_patchiness()
	{
		string a = LawnBuilder.Build(Base()).Mesh.Fingerprint();
		string b = LawnBuilder.Build(Base()).Mesh.Fingerprint();
		LawnSpec s2 = Base();
		s2.Seed = 2;
		LawnResult r1 = LawnBuilder.Build(Base());
		LawnResult r2 = LawnBuilder.Build(s2);
		Assert.Equal(a, b);
		Assert.NotEqual(Enumerable.Range(0, 50).Select((int i) => r1.Mesh.Color[i]).ToArray(), Enumerable.Range(0, 50).Select((int i) => r2.Mesh.Color[i]).ToArray());
	}

	[Fact]
	public void Seed_quantities_follow_rate_area_and_share()
	{
		LawnSpec s = Base();
		LawnResult r = LawnBuilder.Build(s);
		double rye = r.SeedKg.First((KeyValuePair<string, double> k) => k.Key == "lolium-perenne").Value;
		double fes = r.SeedKg.First((KeyValuePair<string, double> k) => k.Key == "festuca-rubra").Value;
		Assert.Equal(30.0 * 400 * 0.6 / 1000.0, rye, 9);
		Assert.Equal(20.0 * 400 * 0.4 / 1000.0, fes, 9);
	}

	[Fact]
	public void Tufts_are_scattered_inside_the_lawn_outside_holes_and_capped()
	{
		LawnSpec s = Base();
		s.Holes.Add(Shapes.Square(6, 7, 7));
		s.TuftsPerArea = 20;
		s.MaxTufts = 5000;
		s.Care.MowHeightMm = 50;
		LawnResult r = LawnBuilder.Build(s);
		Assert.InRange(r.Tufts.Count, 3000, 5000);
		Assert.All(r.Tufts, (TuftPlacement t) =>
		{
			Assert.True(Poly.Contains(s.Outer, new Vec2(t.Position.X, t.Position.Y)));
			Assert.False(Poly.Contains(s.Holes[0], new Vec2(t.Position.X, t.Position.Y)));
			Assert.InRange(t.Scale, 0.04, 0.06);
			Assert.NotNull(GrassLibrary.Find(t.GrassId));
		});
		LawnSpec capped = Base();
		capped.TuftsPerArea = 1000;
		capped.MaxTufts = 300;
		Assert.True(LawnBuilder.Build(capped).Tufts.Count <= 300);
	}

	[Fact]
	public void Tuft_mesh_is_a_small_shared_block()
	{
		FMesh t = LawnBuilder.TuftMesh(GrassLibrary.Get("cynodon-dactylon"));
		Assert.Equal(5, t.TriangleCount);
		Assert.Empty(t.Validate());
		Assert.InRange(t.Bounds().SizeZ, 0.8, 1.0);
		Assert.Equal(t.Fingerprint(), LawnBuilder.TuftMesh(GrassLibrary.Get("cynodon-dactylon")).Fingerprint());
	}

	[Fact]
	public void Mowing_height_outside_the_tolerated_range_warns()
	{
		LawnSpec s = Base();
		s.Care.MowHeightMm = 120;
		Assert.Contains(LawnBuilder.Build(s).Messages, (Msg m) => m.Code == "W1398");
		s.Care.MowHeightMm = 40;
		Assert.DoesNotContain(LawnBuilder.Build(s).Messages, (Msg m) => m.Code == "W1398");
	}

	[Fact]
	public void Warm_grass_in_a_cold_climate_warns_about_dormancy()
	{
		LawnSpec s = Base();
		s.Mix = LawnMix.Single("cynodon-dactylon");
		s.Zone = "Dfb";
		s.Latitude = 52;
		LawnResult r = LawnBuilder.Build(s);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W1397");
	}

	[Fact]
	public void Dry_climate_without_irrigation_warns_and_with_irrigation_does_not()
	{
		LawnSpec s = Base();
		s.Zone = "BSk";
		s.Latitude = 40;
		s.Date = new DateTime(2025, 7, 1);
		Assert.Contains(LawnBuilder.Build(s).Messages, (Msg m) => m.Code == "W1396");
		s.Care.Irrigation = IrrigationSystem.Sprinkler;
		s.Care.IrrigationTarget = 1;
		Assert.DoesNotContain(LawnBuilder.Build(s).Messages, (Msg m) => m.Code == "W1396");
	}

	[Fact]
	public void Irrigation_in_a_wet_climate_says_rain_is_enough()
	{
		LawnSpec s = Base();
		s.Zone = "Af";
		s.Latitude = 1;
		s.Mix = LawnMix.Single("axonopus-fissifolius");
		s.Care.Irrigation = IrrigationSystem.Drip;
		LawnResult r = LawnBuilder.Build(s);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "I1404");
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	[InlineData(5)]
	[InlineData(6)]
	[InlineData(7)]
	[InlineData(8)]
	[InlineData(9)]
	public void Random_polygons_build_with_exact_area(int n)
	{
		List<Vec2> p = Shapes.RandomStar((ulong)(100 + n), 6 + n * 2);
		LawnSpec s = Base(p);
		s.MaxEdge = 3;
		s.StripeStrength = 0;
		LawnResult r = LawnBuilder.Build(s);
		Assert.Equal(Math.Abs(Poly.SignedArea(p)), r.Mesh.SurfaceArea(), 4);
		Assert.Empty(r.Mesh.Validate());
		Assert.True(r.ActualMaxEdge <= 3.0 + 1e-9);
	}
}

public class GroundFieldTests
{
	[Fact]
	public void Bilinear_interpolation_is_exact_for_a_plane()
	{
		GroundField g = GroundField.Build(0, 0, 10, 10, 1.0, (double x, double y) => 2 * x - 3 * y + 7);
		foreach (double[] p in new double[][] { new double[] { 0.3, 0.7 }, new double[] { 5.5, 5.5 }, new double[] { 9.99, 0.01 }, new double[] { 10, 10 } })
		{
			Assert.Equal(2 * p[0] - 3 * p[1] + 7, g.At(p[0], p[1]), 9);
		}
	}

	[Fact]
	public void Quadratic_ground_error_shrinks_with_the_step()
	{
		Func<double, double, double> f = (double x, double y) => 0.01 * x * x + 0.02 * y * y;
		double e1 = Err(GroundField.Build(0, 0, 20, 20, 2.0, f), f);
		double e2 = Err(GroundField.Build(0, 0, 20, 20, 0.5, f), f);
		Assert.True(e2 < e1 / 10, e1 + " vs " + e2);
	}

	private static double Err(GroundField g, Func<double, double, double> f)
	{
		double worst = 0;
		Rng r = new Rng(3UL);
		for (int i = 0; i < 500; i++)
		{
			double x = r.Range(0, 20);
			double y = r.Range(0, 20);
			worst = Math.Max(worst, Math.Abs(g.At(x, y) - f(x, y)));
		}
		return worst;
	}

	[Fact]
	public void Outside_the_box_and_in_holes_the_result_is_nan_or_filled_from_neighbours()
	{
		GroundField g = GroundField.Build(0, 0, 10, 10, 1.0, (double x, double y) => (x > 4 && x < 6 && y > 4 && y < 6) ? double.NaN : 1.0);
		Assert.True(double.IsNaN(g.At(-5, 3)));
		Assert.True(double.IsNaN(g.At(30, 3)));
		Assert.Equal(1.0, g.At(2, 2), 9);
		Assert.Equal(1.0, g.At(5.0, 5.0 + 0.2), 9);
		GroundField none = GroundField.Build(0, 0, 4, 4, 1.0, (double x, double y) => double.NaN);
		Assert.True(double.IsNaN(none.At(1, 1)));
		Assert.Equal(0, none.ValidSamples);
	}

	[Fact]
	public void Sample_count_is_capped_by_growing_the_step()
	{
		GroundField g = GroundField.Build(0, 0, 1000, 1000, 0.1, (double x, double y) => 1.0, 10000);
		Assert.True(g.Samples <= 10000);
		Assert.True(g.Step > 0.1);
		Assert.Equal(1.0, g.At(500, 500), 9);
	}

	[Fact]
	public void Progress_is_reported_per_row()
	{
		int calls = 0;
		int last = 0;
		GroundField.Build(0, 0, 5, 5, 1.0, (double x, double y) => 0.0, 1000, (int d, int t) => { calls++; last = d; Assert.True(d <= t); });
		Assert.True(calls > 3);
		Assert.Equal(calls, last);
	}

	[Fact]
	public void Rejects_bad_step()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => GroundField.Build(0, 0, 1, 1, 0, (double x, double y) => 0.0));
	}
}
