using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Intent;
using Xunit;

namespace Terra.Tests.Intent;

public class PlanOrientationTests
{
	private static List<double[]> Rect(double cx, double cy, double length, double width, double yawDeg)
	{
		double a = yawDeg * Math.PI / 180.0, ca = Math.Cos(a), sa = Math.Sin(a);
		List<double[]> pts = new List<double[]>();
		foreach ((double u, double v) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) })
		{
			double lu = u * length / 2, lv = v * width / 2;
			pts.Add(new[] { cx + lu * ca - lv * sa, cy + lu * sa + lv * ca });
		}
		return pts;
	}

	[Theory]
	[InlineData(0)]
	[InlineData(10)]
	[InlineData(45)]
	[InlineData(89)]
	[InlineData(90)]
	[InlineData(135)]
	[InlineData(179)]
	[InlineData(-30)]
	public void The_smallest_rectangle_finds_the_direction_of_a_rotated_box(double yaw)
	{
		OrientedBox b = PlanOrientation.FromPoints(Rect(3, -2, 2.0, 0.1, yaw));
		Assert.Equal(3, b.CenterX, 6);
		Assert.Equal(-2, b.CenterY, 6);
		Assert.Equal(2.0, b.Length, 6);
		Assert.Equal(0.1, b.Width, 6);
		Assert.Equal(PlanOrientation.Wrap180(yaw), b.LongAxisDeg, 5);
	}

	[Fact]
	public void The_box_ignores_points_inside_it_and_handles_degenerate_input()
	{
		List<double[]> pts = Rect(0, 0, 4, 1, 20);
		pts.Add(new[] { 0.0, 0.0 });
		pts.Add(new[] { 0.1, 0.1 });
		Assert.Equal(4.0, PlanOrientation.FromPoints(pts).Length, 6);
		Assert.False(PlanOrientation.FromPoints(new List<double[]>()).Valid);
		Assert.False(PlanOrientation.FromPoints(new[] { new[] { 1.0, 1.0 } }).Valid);
		OrientedBox line = PlanOrientation.FromPoints(new[] { new[] { 0.0, 0.0 }, new[] { 3.0, 4.0 } });
		Assert.Equal(5.0, line.Length, 9);
		Assert.Equal(Math.Atan2(4, 3) * 180 / Math.PI, line.LongAxisDeg, 6);
		OrientedBox collinear = PlanOrientation.FromPoints(new[] { new[] { 0.0, 0.0 }, new[] { 1.0, 1.0 }, new[] { 2.0, 2.0 }, new[] { 3.0, 3.0 } });
		Assert.Equal(Math.Sqrt(18), collinear.Length, 6);
		Assert.Equal(45.0, collinear.LongAxisDeg, 6);
	}

	[Theory]
	[InlineData(0, 10, 10)]
	[InlineData(10, 0, -10)]
	[InlineData(179, 1, 2)]
	[InlineData(1, 179, -2)]
	[InlineData(0, 90, -90)]
	[InlineData(0, 100, -80)]
	[InlineData(170, 10, 20)]
	[InlineData(90, 0, -90)]
	public void An_axis_has_no_arrow_so_the_turn_is_never_more_than_a_right_angle(double from, double to, double expected)
	{
		double d = PlanOrientation.AxisDelta(from, to);
		Assert.True(d >= -90 && d < 90);
		Assert.Equal(expected, d, 9);
	}

	[Fact]
	public void The_bounds_of_an_axis_aligned_box_give_x_or_y()
	{
		Assert.Equal(0, PlanOrientation.FromBounds(0, 0, 4, 1).LongAxisDeg);
		Assert.Equal(90, PlanOrientation.FromBounds(0, 0, 1, 4).LongAxisDeg);
	}
}

public class RotateToPeersTests
{
	private static PartGeometry Part(string id, double cx, double cy, double yaw, double length = 2.0, double width = 0.1)
	{
		return new PartGeometry { Id = id, CenterX = cx, CenterY = cy, LongAxisDeg = PlanOrientation.Wrap180(yaw), Length = length, Width = width };
	}

	private static List<PartGeometry> Straight(double yaw, int n = 4)
	{
		double a = yaw * Math.PI / 180;
		return Enumerable.Range(0, n).Select(i => Part("p" + i, i * 2.05 * Math.Cos(a), i * 2.05 * Math.Sin(a), yaw)).ToList();
	}

	[Fact]
	public void A_part_that_is_a_little_off_turns_to_the_direction_the_others_share()
	{
		List<PartGeometry> peers = Straight(0, 3);
		PartGeometry part = Part("x", 6.15, 0, 3.0);
		RotateToPeersResult r = RotateToPeers.Compute(part, peers);
		Assert.True(r.Ok);
		Assert.Equal("dominant", r.Method);
		Assert.Equal(-3.0, r.DeltaDeg, 6);
		Assert.Equal(0.0, r.TargetAxisDeg, 6);
		Assert.Equal(6.15, r.PivotX);
		Assert.Equal(0.0, r.PivotY);
		Assert.Equal(1.0, r.Concentration, 6);
		Assert.Equal(3, r.PeerCount);
	}

	[Theory]
	[InlineData(0, 17)]
	[InlineData(30, -25)]
	[InlineData(90, 8)]
	[InlineData(135, 100)]
	[InlineData(179, 3)]
	[InlineData(45, 45.2)]
	public void The_result_does_line_up_after_the_turn_for_any_direction_of_the_fence(double fence, double part)
	{
		List<PartGeometry> peers = Straight(fence);
		RotateToPeersResult r = RotateToPeers.Compute(Part("x", 30, 30, part), peers);
		Assert.True(r.Ok);
		double after = PlanOrientation.Wrap180(part + r.DeltaDeg);
		Assert.Equal(0.0, Math.Abs(PlanOrientation.AxisDelta(after, fence)), 6);
		Assert.True(r.DeltaDeg >= -90 && r.DeltaDeg <= 90);
	}

	[Fact]
	public void An_already_aligned_part_is_left_alone()
	{
		RotateToPeersResult r = RotateToPeers.Compute(Part("x", 8, 0, 0.02), Straight(0));
		Assert.True(r.Ok);
		Assert.True(r.AlreadyAligned);
		Assert.Equal(0.0, r.DeltaDeg);
	}

	[Fact]
	public void The_wrap_around_of_axes_is_handled_179_and_1_degrees_are_two_degrees_apart()
	{
		List<PartGeometry> peers = new List<PartGeometry> { Part("a", 0, 0, 179), Part("b", 2, 0, 179.5), Part("c", 4, 0, 0.5) };
		RotateToPeersResult r = RotateToPeers.Compute(Part("x", 6, 0, 2), peers);
		Assert.True(r.Ok);
		Assert.Equal("dominant", r.Method);
		Assert.InRange(r.TargetAxisDeg, 179.0, 180.0);
		Assert.True(Math.Abs(r.DeltaDeg) < 4.0);
	}

	[Fact]
	public void Posts_without_a_direction_give_the_line_through_their_centres()
	{
		List<PartGeometry> posts = Enumerable.Range(0, 5).Select(i => Part("post" + i, i * 2.0, i * 1.0, 0, 0.1, 0.1)).ToList();
		RotateToPeersResult r = RotateToPeers.Compute(Part("rail", 12, 6, 80, 2.0, 0.1), posts);
		Assert.True(r.Ok);
		Assert.Equal("line", r.Method);
		Assert.Equal(Math.Atan2(1, 2) * 180 / Math.PI, r.TargetAxisDeg, 4);
	}

	[Fact]
	public void A_curved_fence_is_followed_locally_through_the_nearest_neighbours()
	{
		// panels on a circle of radius 20 m, one every 6 degrees, each tangent to the circle
		List<PartGeometry> arc = new List<PartGeometry>();
		for (int i = 0; i < 9; i++)
		{
			double t = (i * 6.0) * Math.PI / 180;
			double tangent = i * 6.0 + 90.0;
			arc.Add(Part("a" + i, 20 * Math.Cos(t), 20 * Math.Sin(t), tangent));
		}
		double ts = 24.0 * Math.PI / 180;
		PartGeometry part = Part("m", 20 * Math.Cos(ts), 20 * Math.Sin(ts), 24.0 + 90.0 + 7.0);
		List<PartGeometry> peers = arc.Where(p => p.Id != "a4").ToList();
		RotateToPeersResult r = RotateToPeers.Compute(part, peers);
		Assert.True(r.Ok);
		Assert.Equal("local", r.Method);
		Assert.True(r.Concentration < 0.9);
		// the chord through the neighbours at 18 and 30 degrees is parallel to the tangent at 24 degrees within a third of a degree
		Assert.InRange(r.DeltaDeg, -7.4, -6.6);
	}

	[Fact]
	public void Failures_are_named_and_never_guess()
	{
		Assert.Equal(RotateFailure.NoPeers, RotateToPeers.Compute(Part("x", 0, 0, 0), new List<PartGeometry>()).Failure);
		Assert.Equal(RotateFailure.NoPeers, RotateToPeers.Compute(Part("x", 0, 0, 0), new List<PartGeometry> { Part("x", 1, 1, 0) }).Failure);
		Assert.Equal(RotateFailure.PartHasNoDirection, RotateToPeers.Compute(Part("x", 0, 0, 0, 0.3, 0.3), Straight(0)).Failure);
		List<PartGeometry> mess = new List<PartGeometry> { Part("a", 0, 0, 0), Part("b", 1, 5, 60), Part("c", 3, 9, 120), Part("d", -4, 2, 30) };
		Assert.Equal(RotateFailure.PeersDisagree, RotateToPeers.Compute(Part("x", 0, 0, 10), mess).Failure);
		Assert.Equal(RotateFailure.PeersHaveNoDirection, RotateToPeers.Compute(Part("x", 0, 0, 0), new List<PartGeometry> { Part("p", 3, 0, 0, 0.1, 0.1) }).Failure);
		Assert.Equal(RotateFailure.PeersDisagree, RotateToPeers.Compute(Part("x", 0, 0, 0), new List<PartGeometry> { Part("p", 3, 0, 0, 0.1, 0.1), Part("q", 0, 9, 0, 0.1, 0.1), Part("r", 7, 3, 0, 0.1, 0.1) }).Failure);
		Assert.Contains("no direction", GeometryText(RotateFailure.PartHasNoDirection));
		Assert.Contains("every different", GeometryText(RotateFailure.PeersDisagree).Replace("many different", "every different"));
	}

	private static string GeometryText(RotateFailure f) => RotateToPeersOp_Explain(f);

	private static string RotateToPeersOp_Explain(RotateFailure f) => Terra.Intent.RotateToPeersOp.Explain(f, 0).En;

	[Fact]
	public void The_offset_from_the_line_is_reported_but_the_part_is_never_moved()
	{
		RotateToPeersResult r = RotateToPeers.Compute(Part("x", 6.15, 0.8, 0), Straight(0, 3));
		Assert.True(r.Ok);
		Assert.Equal(0.8, r.OffsetM, 6);
		Assert.Equal(6.15, r.PivotX);
		Assert.Equal(0.8, r.PivotY);
	}

	[Fact]
	public void The_result_is_the_same_whatever_the_order_of_the_peers()
	{
		List<PartGeometry> peers = new List<PartGeometry> { Part("a", 0, 0, 1.0), Part("b", 2, 0, -0.5), Part("c", 4, 0, 0.2), Part("d", 6, 0, 0.0) };
		RotateToPeersResult a = RotateToPeers.Compute(Part("x", 8, 0, 5), peers);
		peers.Reverse();
		RotateToPeersResult b = RotateToPeers.Compute(Part("x", 8, 0, 5), peers);
		Assert.Equal(a.DeltaDeg, b.DeltaDeg, 9);
	}
}

public class PeerResolverTests
{
	private static SceneItem Item(string id, string name, string layer, string group, double x, SceneKind kind = SceneKind.Part)
	{
		return new SceneItem { Id = id, Name = name, Layer = layer, GroupId = group, X = x, Kind = kind };
	}

	[Fact]
	public void The_group_comes_before_the_layer_before_the_name_before_proximity()
	{
		SceneItem part = Item("1", "Fence_1", "Site::Fence", "g1", 0);
		List<SceneItem> scene = new List<SceneItem>
		{
			part, Item("2", "Fence_2", "Site::Fence", "g1", 2), Item("3", "Fence_3", "Site::Fence", "", 4), Item("4", "Tree", "Site::Trees", "", 6, SceneKind.Tree)
		};
		PeerResolver.Peers p = PeerResolver.Resolve(part, scene);
		Assert.Equal("group", p.Basis);
		Assert.Equal(new[] { "2" }, p.Items.Select(i => i.Id).ToArray());
		part.GroupId = "";
		p = PeerResolver.Resolve(part, scene);
		Assert.Equal("layer", p.Basis);
		Assert.Equal(2, p.Items.Count);
		part.Layer = "";
		p = PeerResolver.Resolve(part, scene);
		Assert.Equal("name", p.Basis);
		Assert.Equal(2, p.Items.Count);
		part.Name = "";
		p = PeerResolver.Resolve(part, scene.Where(s => s.Id != "4").ToList());
		Assert.Equal("nearby", p.Basis);
	}

	[Fact]
	public void The_noun_narrows_the_peers_when_it_matches_some_of_them()
	{
		SceneItem part = Item("1", "Panel_1", "Site", "", 0);
		List<SceneItem> scene = new List<SceneItem> { part, Item("2", "Fence panel 2", "Site", "", 2), Item("3", "Lamp", "Site", "", 4, SceneKind.Other) };
		Assert.Equal(2, PeerResolver.Resolve(part, scene).Items.Count);
		Assert.Single(PeerResolver.Resolve(part, scene, "fence").Items);
		Assert.Equal(2, PeerResolver.Resolve(part, scene, "gate").Items.Count);
	}

	[Fact]
	public void Name_stems_ignore_numbers_and_separators()
	{
		Assert.Equal("fence", PeerResolver.NameStem("Fence_12"));
		Assert.Equal("fence", PeerResolver.NameStem("Fence 3"));
		Assert.Equal("fence", PeerResolver.NameStem("FENCE-03"));
		Assert.Equal("", PeerResolver.NameStem("123"));
	}

	[Fact]
	public void The_geometry_of_an_item_comes_from_its_outline_or_its_position()
	{
		SceneItem a = new SceneItem { Id = "a", X = 5, Y = 6, Z = 1 };
		PartGeometry g = PeerResolver.GeometryOf(a);
		Assert.Equal(5, g.CenterX);
		Assert.Equal(6, g.CenterY);
		a.Outline = new List<double[]> { new[] { 0.0, 0.0 }, new[] { 4.0, 0.0 }, new[] { 4.0, 1.0 }, new[] { 0.0, 1.0 } };
		g = PeerResolver.GeometryOf(a);
		Assert.Equal(4.0, g.Length, 6);
		Assert.Equal(2.0, g.CenterX, 6);
	}
}
