using System;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class LibraryTests
{
	[Fact]
	public void HasAtLeastFortyMaterials()
	{
		Assert.True(MaterialLibrary.All.Count >= 40, "count " + MaterialLibrary.All.Count);
	}

	[Fact]
	public void HasEveryFamilyTheSpecNames()
	{
		string[] needed = { "grass", "concrete", "brick", "water", "glass", "asphalt", "wood", "steel", "roof", "stone", "sand", "soil", "plaster" };
		foreach (string n in needed)
		{
			Assert.Contains(MaterialLibrary.All, m => m.Id.Contains(n) || m.KeywordsEn.Any(k => k.Contains(n)));
		}
	}

	[Fact]
	public void EveryCategoryHasMaterials()
	{
		foreach (MaterialCategory c in MaterialPicker.Categories)
		{
			Assert.True(MaterialLibrary.InCategory(c).Count() >= 3, c.ToString());
		}
	}

	[Fact]
	public void IdsAreUniqueSlugs()
	{
		Assert.Equal(MaterialLibrary.All.Count, MaterialLibrary.All.Select(m => m.Id).Distinct().Count());
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			Assert.Matches("^[a-z0-9][a-z0-9-]{0,47}$", m.Id);
		}
	}

	[Fact]
	public void NamesExistInBothLanguagesAndAreUnique()
	{
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			Assert.False(string.IsNullOrWhiteSpace(m.NameEn), m.Id);
			Assert.False(string.IsNullOrWhiteSpace(m.NameFr), m.Id);
			Assert.True(m.KeywordsEn.Length >= 2, m.Id + " english keywords");
			Assert.True(m.KeywordsFr.Length >= 2, m.Id + " french keywords");
		}
		Assert.Equal(MaterialLibrary.All.Count, MaterialLibrary.All.Select(m => m.NameEn).Distinct().Count());
		Assert.Equal(MaterialLibrary.All.Count, MaterialLibrary.All.Select(m => m.NameFr).Distinct().Count());
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void PhysicalValuesAreSane(string id)
	{
		PbrMaterial m = MaterialLibrary.Get(id);
		Assert.InRange(m.Roughness, 0.0, 1.0);
		Assert.InRange(m.Metallic, 0.0, 1.0);
		Assert.InRange(m.Transparency, 0.0, 0.95);
		Assert.InRange(m.Ior, 1.0, 2.5);
		Assert.InRange(m.Relief, 0.0, 3.0);
		Assert.InRange(m.ColorVariation, 0.0, 1.0);
		Assert.InRange(m.ToneVariation, 0.0, 1.0);
		Assert.InRange(m.TileWidthM, 0.1, 30.0);
		Assert.InRange(m.TileHeightM, 0.1, 30.0);
		Assert.True(m.Pattern.Cols >= 1 && m.Pattern.Rows >= 1);
		if (m.Metallic > 0.5)
		{
			Assert.True(m.Roughness < 0.7, "a metal that is fully rough would look like plastic");
		}
		if (m.Transparency > 0.01)
		{
			Assert.True(m.Ior >= 1.3, "transparent materials refract");
		}
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void StaggeredPatternsHaveAnEvenNumberOfRows(string id)
	{
		PbrMaterial m = MaterialLibrary.Get(id);
		PatternKind k = m.Pattern.Kind;
		if ((k == PatternKind.Bricks || k == PatternKind.RoofTiles) && Math.Abs(m.Pattern.Stagger) > 1e-9)
		{
			Assert.True(m.Pattern.Rows % 2 == 0, id + " rows " + m.Pattern.Rows + ": an odd count breaks the running bond across the tile edge");
		}
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void BrickLikePatternsHaveTheRealAspectRatio(string id)
	{
		PbrMaterial m = MaterialLibrary.Get(id);
		PatternSpec p = m.Pattern;
		if (p.Kind == PatternKind.Bricks && !p.Vertical)
		{
			double cellW = m.TileWidthM / p.Cols;
			double cellH = m.TileHeightM / p.Rows;
			Assert.Equal(cellW / cellH, p.Aspect, 1);
		}
	}

	[Fact]
	public void RealBrickIsTheRightSize()
	{
		PbrMaterial b = MaterialLibrary.Get("brick-red");
		Assert.Equal(0.225, b.TileWidthM / b.Pattern.Cols, 3);
		Assert.Equal(0.075, b.TileHeightM / b.Pattern.Rows, 3);
	}

	[Fact]
	public void DefaultSurfaceMaterialsMatchTheSpecExample()
	{
		Assert.StartsWith("brick", MaterialLibrary.DefaultFor(SurfaceUse.Wall).Id);
		Assert.StartsWith("roof", MaterialLibrary.DefaultFor(SurfaceUse.Roof).Id);
		Assert.StartsWith("grass", MaterialLibrary.DefaultFor(SurfaceUse.Ground).Id);
		Assert.StartsWith("water", MaterialLibrary.DefaultFor(SurfaceUse.Water).Id);
		Assert.StartsWith("glass", MaterialLibrary.DefaultFor(SurfaceUse.Glass).Id);
		Assert.True(MaterialLibrary.DefaultFor(SurfaceUse.Wall).Uses.HasFlag(SurfaceUse.Wall));
		Assert.True(MaterialLibrary.DefaultFor(SurfaceUse.Roof).Uses.HasFlag(SurfaceUse.Roof));
	}

	[Fact]
	public void FindIsCaseInsensitiveAndGetThrows()
	{
		Assert.Equal("brick-red", MaterialLibrary.Find("  BRICK-RED ").Id);
		Assert.Null(MaterialLibrary.Find("nope"));
		Assert.Null(MaterialLibrary.Find(null));
		Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => MaterialLibrary.Get("nope"));
	}

	[Fact]
	public void CloneIsDeep()
	{
		PbrMaterial a = MaterialLibrary.Get("brick-red");
		PbrMaterial c = a.Clone();
		c.Pattern.Cols = 99;
		c.Roughness = 0.1;
		Assert.Equal(8, a.Pattern.Cols);
		Assert.NotEqual(0.1, a.Roughness);
	}

	[Fact]
	public void NothingIsSpecificToOneCountry()
	{
		string[] banned = { "IGN", "Lambert", "France", "Paris", "Lyon", "Marseille" };
		foreach (PbrMaterial m in MaterialLibrary.All)
		{
			string all = string.Join(" ", new[] { m.Id, m.NameEn, m.NameFr }.Concat(m.KeywordsEn).Concat(m.KeywordsFr));
			foreach (string b in banned)
			{
				Assert.DoesNotContain(b, all);
			}
		}
		foreach (SkySpec s in SkyLibrary.All)
		{
			string all = string.Join(" ", new[] { s.Id, s.NameEn, s.NameFr }.Concat(s.KeywordsEn).Concat(s.KeywordsFr));
			foreach (string b in banned)
			{
				Assert.DoesNotContain(b, all);
			}
		}
	}

	[Fact]
	public void ColourParsing()
	{
		Rgb c;
		Assert.True(Rgb.TryParse("#B03A2E", out c));
		Assert.Equal("#B03A2E", c.ToHex());
		Assert.True(Rgb.TryParse("b03a2e", out c));
		Assert.False(Rgb.TryParse("#12345", out c));
		Assert.False(Rgb.TryParse("#GGGGGG", out c));
		Assert.False(Rgb.TryParse(null, out c));
		Assert.Throws<FormatException>(() => Rgb.Hex("red"));
	}
}
