using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Flora;
using Xunit;

namespace Terra.Tests.Flora;

public class FloraMathTests
{
	[Fact]
	public void Rng_SplitMix64_matches_reference_sequence()
	{
		// reference values of SplitMix64 for seed 1234567 (published test vector of the algorithm)
		Rng r = new Rng(1234567UL);
		Assert.Equal(6457827717110365317UL, r.NextU64());
		Assert.Equal(3203168211198807973UL, r.NextU64());
		Assert.Equal(9817491932198370423UL, r.NextU64());
		Assert.Equal(4593380528125082431UL, r.NextU64());
		Assert.Equal(16408922859458223821UL, r.NextU64());
	}

	[Fact]
	public void Rng_is_deterministic_and_seed_sensitive()
	{
		Rng a = new Rng(7UL);
		Rng b = new Rng(7UL);
		Rng c = new Rng(8UL);
		for (int i = 0; i < 100; i++)
		{
			Assert.Equal(a.NextU64(), b.NextU64());
		}
		Assert.NotEqual(new Rng(7UL).NextU64(), c.NextU64());
	}

	[Fact]
	public void Rng_uniform_stays_in_unit_interval_and_has_mean_half()
	{
		Rng r = new Rng(99UL);
		double sum = 0;
		for (int i = 0; i < 20000; i++)
		{
			double v = r.Next();
			Assert.InRange(v, 0.0, 0.9999999999999999);
			sum += v;
		}
		Assert.InRange(sum / 20000, 0.49, 0.51);
	}

	[Fact]
	public void Rng_gauss_has_mean_zero_and_sd_one()
	{
		Rng r = new Rng(5UL);
		double s = 0;
		double s2 = 0;
		int n = 40000;
		for (int i = 0; i < n; i++)
		{
			double g = r.Gauss();
			s += g;
			s2 += g * g;
		}
		double mean = s / n;
		double sd = Math.Sqrt(s2 / n - mean * mean);
		Assert.InRange(mean, -0.03, 0.03);
		Assert.InRange(sd, 0.97, 1.03);
	}

	[Fact]
	public void Rng_int_covers_range_without_leaving_it()
	{
		Rng r = new Rng(3UL);
		HashSet<int> seen = new HashSet<int>();
		for (int i = 0; i < 2000; i++)
		{
			int v = r.Int(3, 9);
			Assert.InRange(v, 3, 8);
			seen.Add(v);
		}
		Assert.Equal(6, seen.Count);
		Assert.Equal(4, r.Int(4, 4));
	}

	[Fact]
	public void Rng_in_sphere_is_inside_unit_sphere()
	{
		Rng r = new Rng(11UL);
		for (int i = 0; i < 500; i++)
		{
			Assert.True(r.InSphere().LengthSq <= 1.0);
		}
	}

	[Fact]
	public void Hash_is_fnv1a_64()
	{
		Assert.Equal(14695981039346656037UL, FM.Hash(""));
		Assert.Equal(12638187200555641996UL, FM.Hash("a"));
		Assert.Equal(9625390261332436968UL, FM.Hash("foobar"));
	}

	[Theory]
	[InlineData(-1.0, 0.0, 1.0, 0.0)]
	[InlineData(0.5, 0.0, 1.0, 0.5)]
	[InlineData(3.0, 0.0, 1.0, 1.0)]
	public void Clamp_behaves(double v, double lo, double hi, double expect)
	{
		Assert.Equal(expect, FM.Clamp(v, lo, hi));
	}

	[Fact]
	public void Smooth_is_monotone_with_fixed_ends()
	{
		Assert.Equal(0.0, FM.Smooth(0));
		Assert.Equal(1.0, FM.Smooth(1));
		Assert.Equal(0.5, FM.Smooth(0.5), 12);
		double prev = -1;
		for (int i = 0; i <= 100; i++)
		{
			double v = FM.Smooth(i / 100.0);
			Assert.True(v >= prev);
			prev = v;
		}
	}

	[Fact]
	public void Invariant_formatting_ignores_current_culture()
	{
		System.Globalization.CultureInfo old = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
			Assert.Equal("1.5", FM.Inv(1.5));
			Assert.Equal(1.5, FM.ParseInv("1.5"));
			Assert.False(FM.TryParseInv("1,5x", out double _));
		}
		finally
		{
			System.Globalization.CultureInfo.CurrentCulture = old;
		}
	}

	[Fact]
	public void Vec3_algebra()
	{
		Vec3 a = new Vec3(1, 2, 3);
		Vec3 b = new Vec3(-2, 0.5, 4);
		Assert.Equal(1 * -2 + 2 * 0.5 + 3 * 4, Vec3.Dot(a, b), 12);
		Vec3 c = Vec3.Cross(a, b);
		Assert.Equal(0.0, Vec3.Dot(c, a), 12);
		Assert.Equal(0.0, Vec3.Dot(c, b), 12);
		Assert.Equal(1.0, a.Unit().Length, 12);
		Assert.Equal(Math.Sqrt(14), a.Length, 12);
		Assert.Equal(new Vec3(0, 0, 1).Z, Vec3.Zero.Unit().Z);
	}

	[Fact]
	public void Vec3_rotation_preserves_length_and_turns_by_angle()
	{
		Vec3 v = new Vec3(1, 0, 0);
		Vec3 r = Vec3.Rotate(v, Vec3.UnitZ, Math.PI / 2);
		Assert.Equal(0.0, r.X, 12);
		Assert.Equal(1.0, r.Y, 12);
		Vec3 w = new Vec3(0.3, -1.2, 2.2);
		Assert.Equal(w.Length, Vec3.Rotate(w, new Vec3(1, 1, 1), 0.7).Length, 12);
	}

	[Theory]
	[InlineData(0, 0, 1)]
	[InlineData(1, 0, 0)]
	[InlineData(0.3, 0.4, 0.5)]
	public void Perpendicular_is_unit_and_orthogonal(double x, double y, double z)
	{
		Vec3 v = new Vec3(x, y, z);
		Vec3 p = v.Perpendicular();
		Assert.Equal(1.0, p.Length, 12);
		Assert.Equal(0.0, Vec3.Dot(p, v.Unit()), 12);
	}
}

public class SpeciesTableTests
{
	public static IEnumerable<object[]> Ids()
	{
		return SpeciesLibrary.All.Select((TreeSpecies s) => new object[] { s.Id });
	}

	[Fact]
	public void Table_has_at_least_90_species_with_unique_ids()
	{
		Assert.True(SpeciesLibrary.All.Count >= 90, "species: " + SpeciesLibrary.All.Count);
		Assert.Equal(SpeciesLibrary.All.Count, SpeciesLibrary.All.Select((TreeSpecies s) => s.Id).Distinct().Count());
		Assert.Equal(SpeciesLibrary.All.Count, SpeciesLibrary.All.Select((TreeSpecies s) => s.Latin).Distinct().Count());
	}

	[Theory]
	[MemberData(nameof(Ids))]
	public void Species_row_is_internally_consistent(string id)
	{
		TreeSpecies s = SpeciesLibrary.Get(id);
		Assert.Matches("^[a-z]+(-[a-z]+)*$", s.Id);
		Assert.True(s.HeightMin > 0 && s.HeightMin < s.HeightTypical && s.HeightTypical <= s.HeightMax, id + " heights");
		Assert.InRange(s.HeightMax, 3, 110);
		Assert.InRange(s.CrownRatio, 0.08, 2.0);
		Assert.InRange(s.ClearTrunk, 0.0, 0.85);
		Assert.InRange(s.DbhRatio, 0.01, 0.2);
		Assert.InRange(s.LeafSize, 0.01, 5.0);
		Assert.InRange(s.BranchAngle, 10, 90);
		Assert.InRange(s.Droop, 0, 1);
		Assert.InRange(s.MatureAge, 10, 400);
		Assert.True(s.NameEn.Length > 2 && s.NameFr.Length > 2 && s.Latin.Contains(" "));
		Assert.True(s.Zones.Count >= 1);
		foreach (string z in s.Zones)
		{
			Assert.True(Koppen.IsValid(z), id + " has unknown zone " + z);
		}
		Assert.False(string.IsNullOrWhiteSpace(s.Origin));
		if (s.HasFlower)
		{
			Assert.InRange(s.FlowerDoy, 1, 365);
			Assert.InRange(s.FlowerDays, 7, 120);
		}
	}

	[Theory]
	[MemberData(nameof(Ids))]
	public void Form_leaf_method_combinations_make_sense(string id)
	{
		TreeSpecies s = SpeciesLibrary.Get(id);
		Assert.Equal(s.Form == GrowthForm.Palm, s.Leaf == LeafKind.Frond);
		if (s.Form == GrowthForm.Palm)
		{
			Assert.Equal(GenMethod.LSystem, s.Method);
			Assert.Equal(Phenology.Evergreen, s.Phen);
		}
		if (s.Leaf == LeafKind.Needle || s.Leaf == LeafKind.Scale)
		{
			Assert.True(s.LeafSize <= 0.2);
		}
		if (s.Phen == Phenology.Deciduous)
		{
			Assert.NotEqual(LeafKind.Frond, s.Leaf);
		}
	}

	[Fact]
	public void All_five_climate_families_and_all_origins_are_covered()
	{
		foreach (string fam in new string[] { "A", "B", "C", "D", "E" })
		{
			Assert.Contains(SpeciesLibrary.All, (TreeSpecies s) => s.Zones.Any((string z) => z.StartsWith(fam, StringComparison.Ordinal)));
		}
		foreach (string origin in new string[] { "Europe", "Asia", "North America", "South America", "Africa", "Oceania" })
		{
			Assert.True(SpeciesLibrary.All.Count((TreeSpecies s) => s.Origin == origin) >= 3, origin);
		}
	}

	[Fact]
	public void Every_form_phenology_and_leaf_kind_is_present()
	{
		foreach (GrowthForm f in Enum.GetValues(typeof(GrowthForm)))
		{
			Assert.Contains(SpeciesLibrary.All, (TreeSpecies s) => s.Form == f);
		}
		foreach (Phenology p in Enum.GetValues(typeof(Phenology)))
		{
			Assert.Contains(SpeciesLibrary.All, (TreeSpecies s) => s.Phen == p);
		}
		foreach (LeafKind k in Enum.GetValues(typeof(LeafKind)))
		{
			Assert.Contains(SpeciesLibrary.All, (TreeSpecies s) => s.Leaf == k);
		}
	}

	[Fact]
	public void Palms_exist_for_tropical_and_warm_temperate_climates()
	{
		Assert.True(SpeciesLibrary.All.Count((TreeSpecies s) => s.Form == GrowthForm.Palm) >= 6);
	}

	[Theory]
	[InlineData("oak", "quercus-robur")]
	[InlineData("chêne", "quercus-robur")]
	[InlineData("chene", "quercus-robur")]
	[InlineData("QUERCUS ROBUR", "quercus-robur")]
	[InlineData("cerisier du japon", "prunus-serrulata")]
	[InlineData("japanese cherry", "prunus-serrulata")]
	[InlineData("jacaranda", "jacaranda-mimosifolia")]
	[InlineData("baobab", "adansonia-digitata")]
	[InlineData("palmier des canaries", "phoenix-canariensis")]
	public void Search_finds_species_in_both_languages_ignoring_accents_and_case(string query, string expectedAmongFirst)
	{
		List<TreeSpecies> hits = SpeciesLibrary.Search(query);
		Assert.Contains(hits.Take(5), (TreeSpecies s) => s.Id == expectedAmongFirst);
	}

	[Fact]
	public void Search_empty_returns_everything_sorted_and_nonsense_returns_nothing()
	{
		Assert.Equal(SpeciesLibrary.All.Count, SpeciesLibrary.Search("").Count);
		Assert.Empty(SpeciesLibrary.Search("zzzzqqq"));
	}

	[Fact]
	public void Search_exact_name_ranks_first()
	{
		Assert.Equal("ginkgo-biloba", SpeciesLibrary.Search("ginkgo")[0].Id);
		Assert.Equal("salix-babylonica", SpeciesLibrary.Search("weeping willow")[0].Id);
	}

	[Fact]
	public void Find_accepts_id_or_latin_name_and_rejects_unknown()
	{
		Assert.Equal("quercus-robur", SpeciesLibrary.Find("Quercus robur").Id);
		Assert.Null(SpeciesLibrary.Find("nothing"));
		Assert.Null(SpeciesLibrary.Find(null));
		Assert.Throws<KeyNotFoundException>(() => SpeciesLibrary.Get("nothing"));
	}

	[Fact]
	public void Parse_rejects_malformed_rows()
	{
		Assert.Throws<FormatException>(() => SpeciesLibrary.Parse("a|b|c"));
		Assert.Throws<FormatException>(() => SpeciesLibrary.Parse("a|b|c|d|Round|Broad|Evergreen|Colonisation|1|2|3|0.5|0.1|0.02|0.1|XYZ|000000|000000|000000|-|0|0|-|Cfb|50|0|50|Europe"));
	}

	[Fact]
	public void Parse_rejects_duplicate_ids()
	{
		string row = "dup-id|Dup id|a|b|Round|Broad|Evergreen|Colonisation|1|2|3|0.5|0.1|0.02|0.1|101010|202020|303030|404040|-|0|0|-|Cfb|50|0|50|Europe";
		Assert.Throws<FormatException>(() => SpeciesLibrary.Parse(row + "\n" + row));
		Assert.Single(SpeciesLibrary.Parse(row));
	}

	[Fact]
	public void Rgb_hex_roundtrip_and_lerp()
	{
		Rgb c = Rgb.FromHex("1A2B3C");
		Assert.Equal("1A2B3C", c.Hex);
		Assert.Equal(0x1A2B3C, c.Packed);
		Assert.Equal("808080", Rgb.Lerp(Rgb.FromHex("000000"), Rgb.FromHex("FFFFFF"), 0.5).Hex);
		Assert.Throws<FormatException>(() => Rgb.FromHex("12"));
	}
}
