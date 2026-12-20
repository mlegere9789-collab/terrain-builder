using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Xunit;

namespace Terra.Tests.Plants;

public class MeshTests
{
	private static PlantGenSpec Spec(string id, double h, TreeLod lod = TreeLod.Medium, string month = "07")
	{
		PlantSpecies s = PlantLibrary.Get(id);
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		DateTime d = new DateTime(2025, int.Parse(month), 15);
		PlantGenSpec g = new PlantGenSpec();
		g.Species = s;
		g.Height = h;
		g.Lod = lod;
		g.State = PlantSeasons.StateOn(s, c, d);
		g.Latitude = 50;
		g.Date = d;
		g.Seed = 3;
		return g;
	}

	public static IEnumerable<object[]> FormSamples()
	{
		yield return new object[] { "ceanothus-thyrsiflorus", "shrub", 2.5 };
		yield return new object[] { "wisteria-sinensis", "column", 3.0 };
		yield return new object[] { "echinacea-purpurea", "clump", 0.9 };
		yield return new object[] { "tulipa-gesneriana", "clump", 0.4 };
		yield return new object[] { "solanum-lycopersicum", "clump", 1.5 };
		yield return new object[] { "dahlia-x-hortensis", "clump", 1.2 };
		yield return new object[] { "miscanthus-sinensis", "tuft", 1.8 };
		yield return new object[] { "carex-morrowii", "tuft", 0.4 };
		yield return new object[] { "phyllostachys-aurea", "bamboo", 4.5 };
		yield return new object[] { "dryopteris-filix-mas", "fern", 0.8 };
		yield return new object[] { "agave-americana", "rosette", 1.2 };
		yield return new object[] { "aloe-vera", "rosette", 0.6 };
		yield return new object[] { "vinca-minor", "mat", 0.15 };
		yield return new object[] { "ajuga-reptans", "mat", 0.1 };
		yield return new object[] { "nymphaea-alba", "pads", 0.2 };
		yield return new object[] { "typha-latifolia", "pads", 2.0 };
		yield return new object[] { "quercus-robur", "tree", 12.0 };
		yield return new object[] { "pinus-pinea", "tree", 9.0 };
		yield return new object[] { "arbutus-unedo", "tree", 4.0 };
		yield return new object[] { "chamaerops-humilis", "tree", 2.0 };
	}

	[Theory]
	[MemberData(nameof(FormSamples))]
	public void Every_family_makes_a_valid_mesh_of_exactly_the_requested_height(string id, string family, double height)
	{
		PlantGenResult r = PlantGenerator.Generate(Spec(id, height, TreeLod.Medium));
		Assert.Equal(family, r.Family);
		Assert.Empty(r.Mesh.Validate());
		Assert.True(r.Triangles >= 8, id + " has " + r.Triangles + " triangles");
		Bounds3 b = r.Mesh.Bounds();
		Assert.Equal(height, b.SizeZ, 4);
		Assert.Equal(0.0, b.Min.Z, 6);
		Assert.True(b.SizeX > 0 && b.SizeY > 0);
	}

	[Theory]
	[MemberData(nameof(FormSamples))]
	public void Generation_is_deterministic_and_the_seed_changes_the_shape(string id, string family, double height)
	{
		PlantGenSpec a = Spec(id, height, TreeLod.Low);
		string f1 = PlantGenerator.Generate(a).Mesh.Fingerprint();
		Assert.Equal(f1, PlantGenerator.Generate(a).Mesh.Fingerprint());
		PlantGenSpec b = Spec(id, height, TreeLod.Low);
		b.Seed = 4;
		Assert.NotEqual(f1, PlantGenerator.Generate(b).Mesh.Fingerprint());
	}

	[Theory]
	[InlineData("ceanothus-thyrsiflorus", 2.5)]
	[InlineData("echinacea-purpurea", 0.9)]
	[InlineData("miscanthus-sinensis", 1.8)]
	[InlineData("dryopteris-filix-mas", 0.8)]
	[InlineData("vinca-minor", 0.15)]
	public void Lower_levels_of_detail_use_fewer_triangles(string id, double h)
	{
		int high = PlantGenerator.Generate(Spec(id, h, TreeLod.High)).Triangles;
		int med = PlantGenerator.Generate(Spec(id, h, TreeLod.Medium)).Triangles;
		int low = PlantGenerator.Generate(Spec(id, h, TreeLod.Low)).Triangles;
		int proxy = PlantGenerator.Generate(Spec(id, h, TreeLod.Proxy)).Triangles;
		Assert.True(high > med && med > low && low > proxy, id + ": " + high + " " + med + " " + low + " " + proxy);
		Assert.True(proxy < 200);
	}

	[Fact]
	public void Flowers_and_fruit_appear_only_when_the_state_says_so()
	{
		PlantGenSpec inBloom = Spec("ceanothus-thyrsiflorus", 2.5, TreeLod.High, "04");
		PlantGenSpec noBloom = Spec("ceanothus-thyrsiflorus", 2.5, TreeLod.High, "12");
		Assert.True(inBloom.State.Flower > 0.3);
		Assert.True(PlantGenerator.Generate(inBloom).Mesh.CountSlot(Slot.Flower) > 0);
		Assert.Equal(0, PlantGenerator.Generate(noBloom).Mesh.CountSlot(Slot.Flower));
		PlantGenSpec lav = Spec("lavandula-angustifolia", 0.6, TreeLod.High, "07");
		Assert.True(PlantGenerator.Generate(lav).Mesh.CountSlot(Slot.Flower) > 0);
	}

	[Fact]
	public void A_dormant_or_leafless_plant_has_fewer_leaf_triangles()
	{
		PlantGenSpec summer = Spec("ceanothus-thyrsiflorus", 2.5, TreeLod.High, "07");
		PlantGenSpec winter = Spec("hydrangea-paniculata", 1.8, TreeLod.High, "01");
		PlantGenSpec hydrangeaSummer = Spec("hydrangea-paniculata", 1.8, TreeLod.High, "07");
		int leafSummer = PlantGenerator.Generate(hydrangeaSummer).Mesh.CountSlot(Slot.Leaf);
		int leafWinter = PlantGenerator.Generate(winter).Mesh.CountSlot(Slot.Leaf);
		Assert.True(leafWinter < leafSummer / 3, leafWinter + " vs " + leafSummer);
		Assert.True(PlantGenerator.Generate(summer).Mesh.CountSlot(Slot.Bark) > 0);
		PlantGenSpec hostaWinter = Spec("hosta-sieboldiana", 0.6, TreeLod.High, "01");
		PlantGenSpec hostaSummer = Spec("hosta-sieboldiana", 0.6, TreeLod.High, "07");
		Assert.True(PlantGenerator.Generate(hostaWinter).Triangles < PlantGenerator.Generate(hostaSummer).Triangles);
	}

	[Fact]
	public void Colours_follow_the_state_of_the_plant()
	{
		PlantGenSpec g = Spec("echinacea-purpurea", 0.9, TreeLod.High, "07");
		g.State.FlowerColour = Rgb.FromHex("112233");
		FMesh m = PlantGenerator.Generate(g).Mesh;
		bool found = false;
		for (int t = 0; t < m.TriangleCount; t++)
		{
			if (m.TriSlot[t] == (byte)Slot.Flower)
			{
				Assert.Equal(0x112233, m.Color[m.T[3 * t]]);
				found = true;
			}
		}
		Assert.True(found);
	}

	[Fact]
	public void Trees_with_a_flora_species_use_it_and_other_trees_use_the_best_archetype()
	{
		PlantGenResult oak = PlantGenerator.Generate(Spec("quercus-robur", 12, TreeLod.Proxy));
		Assert.Equal("", oak.ProxyFloraId);
		PlantSpecies strawberryTree = PlantLibrary.Get("arbutus-unedo");
		string proxy = TreeArchetypes.For(strawberryTree);
		Assert.NotNull(SpeciesLibrary.Find(proxy));
		PlantGenResult r = PlantGenerator.Generate(Spec("arbutus-unedo", 4, TreeLod.Proxy));
		Assert.Equal(proxy, r.ProxyFloraId);
		Assert.Equal(4.0, r.Mesh.Bounds().SizeZ, 3);
	}

	[Fact]
	public void Archetypes_match_conifers_palms_and_broadleaf_trees_by_habit()
	{
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x) => x.IsTreeLike && x.FloraId.Length == 0).Where((PlantSpecies x, int i) => i % 4 == 0))
		{
			TreeSpecies t = SpeciesLibrary.Get(TreeArchetypes.For(s));
			if (s.Form == PlantForm.Palm)
			{
				Assert.Equal(LeafKind.Frond, t.Leaf);
			}
			else
			{
				Assert.NotEqual(LeafKind.Frond, t.Leaf);
			}
			if (s.Form == PlantForm.Conifer)
			{
				Assert.True(t.Leaf == LeafKind.Needle || t.Leaf == LeafKind.Scale, s.Id + " -> " + t.Id);
			}
		}
		Assert.Equal(TreeArchetypes.For(PlantLibrary.Get("arbutus-unedo")), TreeArchetypes.For(PlantLibrary.Get("arbutus-unedo")));
	}

	[Fact]
	public void Width_defaults_to_the_species_proportions_and_can_be_set()
	{
		PlantGenResult narrow = PlantGenerator.Generate(Spec("lavandula-angustifolia", 0.6));
		PlantGenSpec wide = Spec("lavandula-angustifolia", 0.6);
		wide.Width = 2.0;
		PlantGenResult w = PlantGenerator.Generate(wide);
		Assert.True(w.Mesh.Bounds().SizeX > narrow.Mesh.Bounds().SizeX * 1.5);
		Assert.Equal(2.0, w.Width);
		Assert.Equal(PlantTraits.SpreadTypical(PlantLibrary.Get("lavandula-angustifolia")) * 0.6 / PlantTraits.HeightTypical(PlantLibrary.Get("lavandula-angustifolia")), narrow.Width, 6);
	}

	[Fact]
	public void Bad_heights_are_rejected_with_the_setting_error()
	{
		Assert.Equal("E1065", Assert.Throws<TerraException>(() => PlantGenerator.Generate(Spec("lavandula-angustifolia", 0.001))).Msg.Code);
		Assert.Equal("E1065", Assert.Throws<TerraException>(() => PlantGenerator.Generate(Spec("lavandula-angustifolia", double.NaN))).Msg.Code);
		Assert.Equal("E1065", Assert.Throws<TerraException>(() => PlantGenerator.Generate(Spec("lavandula-angustifolia", 500))).Msg.Code);
		Assert.Throws<ArgumentNullException>(() => PlantGenerator.Generate(null));
	}

	[Fact]
	public void A_missing_state_gives_a_green_default_plant()
	{
		PlantGenSpec g = new PlantGenSpec { Species = PlantLibrary.Get("vinca-minor"), Height = 0.2 };
		Assert.Empty(PlantGenerator.Generate(g).Mesh.Validate());
	}

	[Fact]
	public void A_sample_of_the_whole_table_generates_valid_meshes_in_every_season()
	{
		ISiteClimate c = new KoppenPresetClimate("Cfb", 50);
		int n = 0;
		foreach (PlantSpecies s in PlantLibrary.All.Where((PlantSpecies x, int i) => i % 23 == 0))
		{
			foreach (int month in new[] { 1, 4, 7, 10 })
			{
				DateTime d = new DateTime(2025, month, 15);
				PlantGenSpec g = new PlantGenSpec();
				g.Species = s;
				g.Height = Math.Max(0.05, PlantTraits.HeightTypical(s));
				g.Lod = s.IsTreeLike ? TreeLod.Proxy : TreeLod.Medium;
				g.State = PlantSeasons.StateOn(s, c, d);
				g.Date = d;
				g.Latitude = 50;
				PlantGenResult r = PlantGenerator.Generate(g);
				Assert.Empty(r.Mesh.Validate());
				Assert.True(r.Triangles > 0, s.Id);
				Assert.Equal(g.Height, r.Mesh.Bounds().SizeZ, 3);
				n++;
			}
		}
		Assert.True(n > 500);
	}
}
