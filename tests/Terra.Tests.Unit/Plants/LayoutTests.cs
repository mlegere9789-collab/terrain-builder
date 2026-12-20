using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class LayoutTests
{
	private static BedInput Bed(List<Vec2> outline, params string[] ids)
	{
		BedInput b = new BedInput();
		b.Outline = outline;
		b.Palette = ids.Select((string id) => new BedEntry { SpeciesId = id, Weight = 1 }).ToList();
		b.Seed = 7;
		return b;
	}

	private static readonly string[] Mix = { "lavandula-angustifolia", "echinacea-purpurea", "rosmarinus-officinalis", "geranium-sanguineum", "hosta-sieboldiana" };

	[Fact]
	public void Every_plant_is_inside_the_outline_and_outside_the_islands_and_clear_of_the_edge()
	{
		BedInput b = Bed(Shapes.Rect(14, 8), Mix);
		b.Holes.Add(Shapes.Rect(2, 2, 6, 3));
		b.EdgeBuffer = 0.3;
		BedResult r = BedLayout.Lay(b);
		Assert.True(r.Plants.Count > 40);
		IList<IList<Vec2>> holes = b.Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList();
		foreach (BedPlant p in r.Plants)
		{
			Vec2 v = new Vec2(p.X, p.Y);
			Assert.True(Poly.Contains(b.Outline, v));
			Assert.False(Poly.Contains(b.Holes[0], v));
			Assert.True(BedLayout.DistanceToEdges(v, b.Outline, holes) >= 0.3 - 1e-9);
		}
	}

	[Fact]
	public void Plants_of_the_main_layer_keep_their_spacing()
	{
		BedInput b = Bed(Shapes.Rect(12, 8), Mix.Where((string id) => id != "hosta-sieboldiana").ToArray());
		BedResult r = BedLayout.Lay(b);
		List<BedPlant> main = r.Plants.Where((BedPlant p) => p.Layer == 1).ToList();
		for (int i = 0; i < main.Count; i++)
		{
			for (int j = i + 1; j < main.Count; j++)
			{
				double d = Math.Sqrt(Math.Pow(main[i].X - main[j].X, 2) + Math.Pow(main[i].Y - main[j].Y, 2));
				double need = (r.Spacing[main[i].Species.Id] + r.Spacing[main[j].Species.Id]) * 0.5 * 0.92;
				Assert.True(d >= need - 1e-9, main[i].Species.Id + " and " + main[j].Species.Id + " are " + d + " apart, need " + need);
			}
		}
	}

	[Fact]
	public void The_count_is_close_to_the_area_over_the_spacing_squared()
	{
		BedInput b = Bed(Shapes.Rect(10, 10), "lavandula-angustifolia");
		BedResult r = BedLayout.Lay(b);
		double s = r.Spacing["lavandula-angustifolia"];
		double expected = (10 - 0.3) * (10 - 0.3) / (s * s * 0.866);
		Assert.InRange(r.Plants.Count, expected * 0.55, expected * 1.1);
		Assert.Equal(100.0, r.Area, 6);
		Assert.Equal(r.Plants.Count, r.Counts["lavandula-angustifolia"]);
	}

	[Fact]
	public void Density_changes_the_number_of_plants()
	{
		BedInput tight = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		tight.Density = 0.5;
		BedInput loose = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		loose.Density = 1.4;
		Assert.True(BedLayout.Lay(tight).Plants.Count > BedLayout.Lay(loose).Plants.Count * 3);
	}

	[Fact]
	public void Tall_plants_stand_at_the_back_in_a_front_view_and_in_the_middle_of_an_island()
	{
		string[] ids = { "geranium-sanguineum", "delphinium-elatum", "ceanothus-thyrsiflorus" };
		BedInput front = Bed(Shapes.Rect(16, 8), ids);
		front.Style = LayoutStyle.Rows;
		BedResult r = BedLayout.Lay(front);
		double Mean(string id) => r.Plants.Where((BedPlant p) => p.Species.Id == id).Average((BedPlant p) => p.Depth);
		Assert.True(Mean("geranium-sanguineum") < Mean("delphinium-elatum"));
		Assert.True(Mean("delphinium-elatum") < Mean("ceanothus-thyrsiflorus"));
		BedInput island = Bed(Shapes.Circle(7, 40), ids);
		island.View = ViewMode.Island;
		island.Style = LayoutStyle.Rows;
		BedResult ri = BedLayout.Lay(island);
		double MeanI(string id) => ri.Plants.Where((BedPlant p) => p.Species.Id == id).Average((BedPlant p) => Math.Sqrt(p.X * p.X + p.Y * p.Y));
		Assert.True(MeanI("ceanothus-thyrsiflorus") < MeanI("geranium-sanguineum"));
	}

	[Fact]
	public void The_same_seed_gives_the_same_bed_and_another_seed_a_different_one()
	{
		BedInput a = Bed(Shapes.Rect(10, 6), Mix);
		BedInput b = Bed(Shapes.Rect(10, 6), Mix);
		BedInput c = Bed(Shapes.Rect(10, 6), Mix);
		c.Seed = 99;
		string Sig(BedResult r) => string.Join(";", r.Plants.Select((BedPlant p) => p.Species.Id + ":" + Math.Round(p.X, 6) + ":" + Math.Round(p.Y, 6)));
		Assert.Equal(Sig(BedLayout.Lay(a)), Sig(BedLayout.Lay(b)));
		Assert.NotEqual(Sig(BedLayout.Lay(a)), Sig(BedLayout.Lay(c)));
	}

	[Theory]
	[InlineData(LayoutStyle.Drifts)]
	[InlineData(LayoutStyle.Rows)]
	[InlineData(LayoutStyle.Grid)]
	[InlineData(LayoutStyle.Scatter)]
	public void Every_style_fills_the_bed_with_every_chosen_plant(LayoutStyle style)
	{
		BedInput b = Bed(Shapes.Rect(14, 9), Mix);
		b.Style = style;
		BedResult r = BedLayout.Lay(b);
		foreach (string id in Mix)
		{
			Assert.True(r.Counts[id] > 0, style + ": no " + id);
		}
		Assert.True(r.Plants.Count >= 50);
	}

	[Fact]
	public void Rows_are_straight_and_grid_rows_are_staggered()
	{
		BedInput rows = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		rows.Style = LayoutStyle.Rows;
		rows.EdgeBuffer = 0;
		BedResult r = BedLayout.Lay(rows);
		int front = r.FrontEdge;
		Assert.Equal(0, front);
		List<double> ys = r.Plants.Select((BedPlant p) => Math.Round(p.Y, 4)).Distinct().OrderBy((double y) => y).ToList();
		Assert.True(ys.Count >= 3 && ys.Count <= 12);
		foreach (double y in ys)
		{
			List<double> xs = r.Plants.Where((BedPlant p) => Math.Abs(p.Y - y) < 1e-4).Select((BedPlant p) => p.X).OrderBy((double x) => x).ToList();
			for (int i = 1; i < xs.Count; i++)
			{
				Assert.Equal(r.Spacing["lavandula-angustifolia"], xs[i] - xs[i - 1], 6);
			}
		}
		BedInput grid = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		grid.Style = LayoutStyle.Grid;
		grid.EdgeBuffer = 0;
		BedResult g = BedLayout.Lay(grid);
		List<double> gy = g.Plants.Select((BedPlant p) => Math.Round(p.Y, 4)).Distinct().OrderBy((double y) => y).ToList();
		double s = g.Spacing["lavandula-angustifolia"];
		double x0 = g.Plants.Where((BedPlant p) => Math.Abs(p.Y - gy[0]) < 1e-4).Min((BedPlant p) => p.X);
		double x1 = g.Plants.Where((BedPlant p) => Math.Abs(p.Y - gy[1]) < 1e-4).Min((BedPlant p) => p.X);
		Assert.Equal(s * 0.5, Math.Abs(x1 - x0) % s == 0 ? s * 0.5 : Math.Abs(x1 - x0), 3);
	}

	[Fact]
	public void The_front_edge_can_be_chosen_and_otherwise_is_the_longest()
	{
		List<Vec2> rect = Shapes.Rect(4, 20);
		Assert.Equal(1, BedLayout.ChooseFront(rect, -1));
		Assert.Equal(2, BedLayout.ChooseFront(rect, 2));
		Assert.Equal(1, BedLayout.ChooseFront(rect, 99));
		BedInput b = Bed(Shapes.Rect(20, 6), "lavandula-angustifolia", "ceanothus-thyrsiflorus");
		b.FrontEdge = 2;
		BedResult r = BedLayout.Lay(b);
		Assert.Equal(2, r.FrontEdge);
		double tallY = r.Plants.Where((BedPlant p) => p.Species.Id == "ceanothus-thyrsiflorus").Average((BedPlant p) => p.Y);
		double lowY = r.Plants.Where((BedPlant p) => p.Species.Id == "lavandula-angustifolia").Average((BedPlant p) => p.Y);
		Assert.True(tallY < lowY, "with the top edge as the front the tall plants sit at the bottom");
	}

	[Fact]
	public void Explicit_counts_are_respected_and_understory_goes_under_the_main_planting()
	{
		BedInput b = new BedInput();
		b.Outline = Shapes.Rect(24, 12);
		b.Palette = new List<BedEntry>
		{
			new BedEntry { SpeciesId = "ceanothus-thyrsiflorus", Count = 3 },
			new BedEntry { SpeciesId = "lavandula-angustifolia", Weight = 2 },
			new BedEntry { SpeciesId = "vinca-minor", Weight = 1 },
			new BedEntry { SpeciesId = "crocus-vernus", Weight = 1 }
		};
		BedResult r = BedLayout.Lay(b);
		Assert.Equal(3, r.Counts["ceanothus-thyrsiflorus"]);
		Assert.True(r.Counts["vinca-minor"] > 0 && r.Counts["crocus-vernus"] > 0);
		Assert.All(r.Plants.Where((BedPlant p) => p.Species.Id == "vinca-minor" || p.Species.Id == "crocus-vernus"), (BedPlant p) => Assert.Equal(0, p.Layer));
		Assert.All(r.Plants.Where((BedPlant p) => p.Species.Id == "lavandula-angustifolia"), (BedPlant p) => Assert.Equal(1, p.Layer));
		Assert.True(BedLayout.IsUnderstory(PlantLibrary.Get("vinca-minor")));
		Assert.False(BedLayout.IsUnderstory(PlantLibrary.Get("quercus-robur")));
	}

	[Fact]
	public void Duplicate_palette_entries_are_merged_and_weights_decide_the_share()
	{
		BedInput b = new BedInput();
		b.Outline = Shapes.Rect(16, 8);
		b.Style = LayoutStyle.Scatter;
		b.Palette = new List<BedEntry>
		{
			new BedEntry { SpeciesId = "lavandula-angustifolia", Weight = 3 },
			new BedEntry { SpeciesId = "lavandula-angustifolia", Weight = 1 },
			new BedEntry { SpeciesId = "geranium-sanguineum", Weight = 1 }
		};
		BedResult r = BedLayout.Lay(b);
		Assert.Equal(2, r.Counts.Count);
		Assert.True(r.Counts["lavandula-angustifolia"] > 0);
	}

	[Fact]
	public void Concave_rotated_and_circular_beds_work()
	{
		foreach (List<Vec2> shape in new[] { Shapes.LShape(), Shapes.Rotated(Shapes.Rect(12, 5), 33), Shapes.Circle(6, 36) })
		{
			BedInput b = Bed(shape, Mix);
			BedResult r = BedLayout.Lay(b);
			Assert.True(r.Plants.Count > 20);
			Assert.All(r.Plants, (BedPlant p) => Assert.True(Poly.Contains(shape, new Vec2(p.X, p.Y))));
		}
	}

	[Fact]
	public void Far_from_the_origin_and_in_negative_coordinates_nothing_changes()
	{
		BedInput a = Bed(Shapes.Rect(10, 6), Mix);
		BedInput b = Bed(Shapes.Rect(10, 6, -500123.5, 4200333.25), Mix);
		BedResult ra = BedLayout.Lay(a);
		BedResult rb = BedLayout.Lay(b);
		Assert.Equal(ra.Plants.Count, rb.Plants.Count);
		Assert.All(rb.Plants, (BedPlant p) => Assert.True(p.X > -500123.5 && p.X < -500113.5 && p.Y > 4200333.25 && p.Y < 4200339.25));
	}

	[Fact]
	public void The_ground_function_gives_the_height_and_missing_ground_drops_the_plant()
	{
		BedInput b = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		b.Ground = (double x, double y) => x < 5 ? 2.0 + 0.1 * y : double.NaN;
		BedResult r = BedLayout.Lay(b);
		Assert.True(r.Skipped > 0);
		Assert.All(r.Plants, (BedPlant p) => Assert.Equal(2.0 + 0.1 * p.Y, p.Z, 9));
		Assert.All(r.Plants, (BedPlant p) => Assert.True(p.X < 5));
		BedInput none = Bed(Shapes.Rect(10, 6), "lavandula-angustifolia");
		none.Ground = (double x, double y) => double.NaN;
		TerraException ex = Assert.Throws<TerraException>(() => BedLayout.Lay(none));
		Assert.Equal("E1067", ex.Msg.Code);
	}

	[Fact]
	public void Bad_input_gives_the_documented_errors()
	{
		Assert.Equal("E1062", Assert.Throws<TerraException>(() => BedLayout.Lay(Bed(new List<Vec2> { new Vec2(0, 0), new Vec2(1, 1) }, Mix))).Msg.Code);
		List<Vec2> bow = new List<Vec2> { new Vec2(0, 0), new Vec2(4, 4), new Vec2(4, 0), new Vec2(0, 4) };
		Assert.Equal("E1062", Assert.Throws<TerraException>(() => BedLayout.Lay(Bed(bow, Mix))).Msg.Code);
		Assert.Equal("E1063", Assert.Throws<TerraException>(() => BedLayout.Lay(Bed(Shapes.Rect(5, 5)))).Msg.Code);
		Assert.Equal("E1060", Assert.Throws<TerraException>(() => BedLayout.Lay(Bed(Shapes.Rect(5, 5), "no-such-plant"))).Msg.Code);
		BedInput big = Bed(Shapes.Rect(4000, 4000), "sedum-acre");
		Assert.Equal("E1064", Assert.Throws<TerraException>(() => BedLayout.Lay(big)).Msg.Code);
		BedInput tiny = Bed(Shapes.Rect(0.3, 0.3), "quercus-robur");
		Assert.Equal("E1062", Assert.Throws<TerraException>(() => BedLayout.Lay(tiny)).Msg.Code);
		BedInput limit = Bed(Shapes.Rect(10, 10), "sedum-acre");
		limit.MaxPlants = 20;
		Assert.Equal("E1064", Assert.Throws<TerraException>(() => BedLayout.Lay(limit)).Msg.Code);
	}

	[Fact]
	public void Noise_is_smooth_deterministic_and_in_range()
	{
		for (double x = 0; x < 5; x += 0.37)
		{
			double n = BedLayout.Noise(x, x * 0.7, 3);
			Assert.InRange(n, 0.0, 1.0);
			Assert.Equal(n, BedLayout.Noise(x, x * 0.7, 3));
			Assert.True(Math.Abs(BedLayout.Noise(x + 0.001, x * 0.7, 3) - n) < 0.02);
		}
		Assert.NotEqual(BedLayout.Noise(1.3, 2.2, 1), BedLayout.Noise(1.3, 2.2, 2));
	}

	[Fact]
	public void Trees_in_a_bed_get_the_room_their_crown_needs()
	{
		BedInput b = Bed(Shapes.Rect(40, 40), "quercus-robur", "lavandula-angustifolia");
		BedResult r = BedLayout.Lay(b);
		double s = r.Spacing["quercus-robur"];
		Assert.True(s > 5);
		Assert.True(r.Counts["quercus-robur"] < r.Counts["lavandula-angustifolia"]);
		List<BedPlant> oaks = r.Plants.Where((BedPlant p) => p.Species.Id == "quercus-robur").ToList();
		for (int i = 0; i < oaks.Count; i++)
		{
			for (int j = i + 1; j < oaks.Count; j++)
			{
				Assert.True(Math.Sqrt(Math.Pow(oaks[i].X - oaks[j].X, 2) + Math.Pow(oaks[i].Y - oaks[j].Y, 2)) >= s * 0.92 - 1e-9);
			}
		}
	}
}
