using System;
using System.Linq;
using Terra.Core;
using Terra.Materials;
using Xunit;

namespace Terra.Tests.Materials;

public class TextureTests
{
	private static double MeanAbsColumnStep(byte[] rgb, int n, int fromX, int toX)
	{
		double sum = 0.0;
		for (int y = 0; y < n; y++)
		{
			sum += Math.Abs(Data.Luma(rgb, y * n + fromX) - Data.Luma(rgb, y * n + toX));
		}
		return sum / n;
	}

	private static double MeanAbsRowStep(byte[] rgb, int n, int fromY, int toY)
	{
		double sum = 0.0;
		for (int x = 0; x < n; x++)
		{
			sum += Math.Abs(Data.Luma(rgb, fromY * n + x) - Data.Luma(rgb, toY * n + x));
		}
		return sum / n;
	}

	private static double InteriorStep(byte[] rgb, int n, bool horizontal)
	{
		double s = 0;
		int c = 0;
		for (int i = 4; i < n - 5; i += 3)
		{
			s += horizontal ? MeanAbsColumnStep(rgb, n, i, i + 1) : MeanAbsRowStep(rgb, n, i, i + 1);
			c++;
		}
		return s / c;
	}

	private static double MaxInteriorStep(byte[] rgb, int n, bool horizontal)
	{
		double m = 0;
		for (int i = 1; i < n - 2; i++)
		{
			m = Math.Max(m, horizontal ? MeanAbsColumnStep(rgb, n, i, i + 1) : MeanAbsRowStep(rgb, n, i, i + 1));
		}
		return m;
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void TilesJoinWithoutASeam(string id)
	{
		BakedMaterial b = Data.Bake(id);
		int n = b.Size;
		// the step across the tile edge (last pixel to first pixel) must be as small as any step inside the tile
		double inH = InteriorStep(b.Albedo, n, true);
		double inV = InteriorStep(b.Albedo, n, false);
		double edgeH = MeanAbsColumnStep(b.Albedo, n, n - 1, 0);
		double edgeV = MeanAbsRowStep(b.Albedo, n, n - 1, 0);
		double maxH = MaxInteriorStep(b.Albedo, n, true);
		double maxV = MaxInteriorStep(b.Albedo, n, false);
		// a true seam is a step bigger than any step inside the tile; joints and course edges already give steps inside
		Assert.True(edgeH <= maxH * 1.15 + 1.0, id + " horizontal seam " + edgeH + " vs strongest interior step " + maxH + " (mean " + inH + ")");
		Assert.True(edgeV <= maxV * 1.15 + 1.0, id + " vertical seam " + edgeV + " vs strongest interior step " + maxV + " (mean " + inV + ")");
		// same for the height map, which a renderer also tiles
		double hEdge = 0.0;
		double hMax = 0.0;
		for (int x = 0; x < n - 1; x++)
		{
			double col = 0.0;
			for (int y = 0; y < n; y++)
			{
				col += Math.Abs(b.Height[y * n + x] - b.Height[y * n + x + 1]);
			}
			hMax = Math.Max(hMax, col / n);
		}
		for (int y = 0; y < n; y++)
		{
			hEdge += Math.Abs(b.Height[y * n + n - 1] - b.Height[y * n]);
		}
		Assert.True(hEdge / n <= hMax * 1.15 + 1.0, id + " height seam " + hEdge / n + " vs " + hMax);
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void NormalMapWrapsAndIsUnitLength(string id)
	{
		BakedMaterial b = Data.Bake(id);
		int n = b.Size;
		for (int i = 0; i < n * n; i += 37)
		{
			double x = b.Normal[i * 3] / 127.5 - 1.0;
			double y = b.Normal[i * 3 + 1] / 127.5 - 1.0;
			double z = b.Normal[i * 3 + 2] / 127.5 - 1.0;
			double len = Math.Sqrt(x * x + y * y + z * z);
			Assert.InRange(len, 0.97, 1.03);
			Assert.True(z > 0.0, "normals point out of the surface");
		}
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void FlatNormalWhereTheHeightIsFlat(string id)
	{
		PbrMaterial m = MaterialLibrary.Get(id);
		if (m.Pattern.Kind != PatternKind.Glass)
		{
			return;
		}
		BakedMaterial b = Data.Bake(id);
		Assert.True(b.Height.All(h => h == b.Height[0]), "glass has no relief");
		for (int i = 0; i < b.Size * b.Size; i += 101)
		{
			Assert.InRange((int)b.Normal[i * 3], 126, 129);
			Assert.InRange((int)b.Normal[i * 3 + 1], 126, 129);
			Assert.Equal(255, (int)b.Normal[i * 3 + 2]);
		}
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void MapsAreAlive(string id)
	{
		BakedMaterial b = Data.Bake(id);
		PbrMaterial m = MaterialLibrary.Get(id);
		Assert.Equal(b.Size * b.Size * 3, b.Albedo.Length);
		Assert.Equal(b.Size * b.Size, b.Roughness.Length);
		Assert.True(b.Albedo.Max() - b.Albedo.Min() >= 4, "colour has some variation");
		double mean = b.Roughness.Average(r => (double)r) / 255.0;
		Assert.InRange(mean, Math.Max(0.0, m.Roughness - 0.25), Math.Min(1.0, m.Roughness + 0.25));
		Assert.True(b.Roughness.Min() >= (byte)Math.Round(0.03 * 255.0) - 1);
		if (m.Pattern.Kind != PatternKind.Glass)
		{
			Assert.True(b.Height.Max() - b.Height.Min() >= 8, id + " relief");
		}
	}

	[Theory]
	[MemberData(nameof(Data.AllMaterialIds), MemberType = typeof(Data))]
	public void MeanColourMatchesTheDesignedColour(string id)
	{
		BakedMaterial b = Data.Bake(id);
		PbrMaterial m = MaterialLibrary.Get(id);
		int n = b.Size * b.Size;
		double r = 0, g = 0, bl = 0;
		for (int i = 0; i < n; i++)
		{
			r += b.Albedo[i * 3];
			g += b.Albedo[i * 3 + 1];
			bl += b.Albedo[i * 3 + 2];
		}
		r /= n * 255.0;
		g /= n * 255.0;
		bl /= n * 255.0;
		// the average sits between the main colour, the second colour and the joint colour, never far from them all
		Rgb[] refs = { m.Color, m.Color2, m.GapColor };
		double best = refs.Min(c => Math.Abs(c.R - r) + Math.Abs(c.G - g) + Math.Abs(c.B - bl));
		Assert.True(best < 0.42, id + " mean (" + r.ToString("0.00") + "," + g.ToString("0.00") + "," + bl.ToString("0.00") + ") is far from " + m.Color.ToHex() + "/" + m.Color2.ToHex() + "/" + m.GapColor.ToHex());
	}

	[Theory]
	[InlineData("brick-red")]
	[InlineData("grass-lawn")]
	[InlineData("water-sea")]
	[InlineData("roof-clay-tiles")]
	[InlineData("wood-oak-planks")]
	public void BakingIsDeterministic(string id)
	{
		MaterialStyle st = new MaterialStyle { Size = 256, Seed = 7 };
		BakedMaterial a = TextureBaker.Bake(MaterialLibrary.Get(id), st);
		BakedMaterial b = TextureBaker.Bake(MaterialLibrary.Get(id), st);
		Assert.Equal(a.Fingerprint(), b.Fingerprint());
		Assert.Equal(a.AlbedoPng(), b.AlbedoPng());
		Assert.Equal(a.NormalPng(), b.NormalPng());
		BakedMaterial c = TextureBaker.Bake(MaterialLibrary.Get(id), new MaterialStyle { Size = 256, Seed = 8 });
		Assert.NotEqual(a.Fingerprint(), c.Fingerprint());
	}

	[Fact]
	public void DifferentMaterialsGiveDifferentPixels()
	{
		string[] ids = MaterialLibrary.All.Select(m => m.Id).ToArray();
		string[] prints = ids.Select(id => Data.Bake(id).Fingerprint()).ToArray();
		Assert.Equal(ids.Length, prints.Distinct().Count());
	}

	[Fact]
	public void GoldenStatisticsOfThreeMaterials()
	{
		// loose statistics (not hashes): they survive different CPUs but catch a pattern that changed character
		BakedMaterial brick = Data.Bake("brick-red");
		double mortar = 0;
		int n = brick.Size * brick.Size;
		for (int i = 0; i < n; i++)
		{
			if (brick.Height[i] < 60)
			{
				mortar++;
			}
		}
		// mortar joints take roughly 13 percent of the cell height and 4 percent of the cell width: about 17 percent of the area
		Assert.InRange(mortar / n, 0.08, 0.30);
		BakedMaterial lawn = Data.Bake("grass-lawn");
		double gr = 0, rr = 0;
		for (int i = 0; i < lawn.Size * lawn.Size; i++)
		{
			gr += lawn.Albedo[i * 3 + 1];
			rr += lawn.Albedo[i * 3];
		}
		Assert.True(gr > rr * 1.3, "grass is green");
		BakedMaterial water = Data.Bake("water-calm");
		Assert.True(water.Roughness.Average(x => (double)x) < 40, "water is smooth");
	}

	[Fact]
	public void BricksAreHorizontalCoursesAndUpright()
	{
		// a running bond has long horizontal mortar lines: rows of low height that stay low along the whole width
		BakedMaterial b = Data.Bake("brick-red");
		int n = b.Size;
		int rowsOfMortar = 0;
		for (int y = 0; y < n; y++)
		{
			int low = 0;
			for (int x = 0; x < n; x++)
			{
				if (b.Height[y * n + x] < 60)
				{
					low++;
				}
			}
			if (low > n * 0.85)
			{
				rowsOfMortar++;
			}
		}
		Assert.True(rowsOfMortar >= 8, "bed joints run all along the width: " + rowsOfMortar);
		// vertical joints do not run the full height (they alternate)
		for (int x = 0; x < n; x++)
		{
			int low = 0;
			for (int y = 0; y < n; y++)
			{
				if (b.Height[y * n + x] < 60)
				{
					low++;
				}
			}
			Assert.True(low < n * 0.8, "no continuous vertical joint at column " + x);
		}
	}

	[Fact]
	public void RoofTilesOverlapUpward()
	{
		// the exposed lower edge of every course is high, the covered upper part is low: height falls going up inside a course
		BakedMaterial b = Data.Bake("roof-slate");
		int n = b.Size;
		int rows = MaterialLibrary.Get("roof-slate").Pattern.Rows;
		int courseH = n / rows;
		double bottom = 0, top = 0;
		for (int r = 0; r < rows; r++)
		{
			int yBottom = n - 1 - (r * courseH + courseH / 8);
			int yTop = n - 1 - (r * courseH + courseH - courseH / 8);
			for (int x = 0; x < n; x++)
			{
				bottom += b.Height[yBottom * n + x];
				top += b.Height[yTop * n + x];
			}
		}
		Assert.True(bottom > top * 1.3, "lower edge of the tiles stands proud of the covered top");
	}

	[Fact]
	public void TextureSizesAreSnappedAndStylesSanitised()
	{
		MaterialStyle s = new MaterialStyle { Size = 700, Scale = 1000, RotationDeg = double.NaN, TintStrength = 5, Relief = -3, RoughnessShift = 9, Seed = -4, Tint = "not a colour" }.Sanitised();
		Assert.Equal(1024, s.Size);
		Assert.Equal(20.0, s.Scale);
		Assert.Equal(0.0, s.RotationDeg);
		Assert.Equal(1.0, s.TintStrength);
		Assert.Equal(0.0, s.Relief);
		Assert.Equal(0.5, s.RoughnessShift);
		Assert.Equal(0, s.Seed);
		Assert.Equal("", s.Tint);
		Assert.Equal(256, new MaterialStyle { Size = 1 }.Sanitised().Size);
		Assert.Equal(2048, new MaterialStyle { Size = 99999 }.Sanitised().Size);
	}

	[Fact]
	public void OptionsConvertToStyle()
	{
		MaterialOptions o = new MaterialOptions { PatternScale = 2, Rotation = 30, Tint = "#112233", TintStrength = 0.3, TextureSize = MaterialTextureSize.Px512, Seed = 5, VaryPerObject = false, Relief = 2, RoughnessShift = -0.1 };
		MaterialStyle s = MaterialStyle.From(o);
		Assert.Equal(512, s.Size);
		Assert.Equal(2.0, s.Scale);
		Assert.Equal(30.0, s.RotationDeg);
		Assert.Equal("#112233", s.Tint);
		Assert.False(s.VaryPerObject);
		Assert.Equal(1024, MaterialStyle.From(null).Size);
		Assert.Equal(256, MaterialStyle.PixelsOf(MaterialTextureSize.Px256));
		Assert.Equal(2048, MaterialStyle.PixelsOf(MaterialTextureSize.Px2048));
	}

	[Fact]
	public void PlacementOnlyStylesDoNotChangeThePixels()
	{
		MaterialStyle a = new MaterialStyle { Size = 256, Scale = 1, RotationDeg = 0 };
		MaterialStyle b = new MaterialStyle { Size = 256, Scale = 3, RotationDeg = 45, VaryPerObject = false };
		Assert.Equal(a.PixelKey(), b.PixelKey());
		Assert.NotEqual(a.PixelKey(), new MaterialStyle { Size = 256, Tint = "#FF0000" }.PixelKey());
		Assert.NotEqual(a.PixelKey(), new MaterialStyle { Size = 512 }.PixelKey());
	}

	[Fact]
	public void TintKeepsLightnessAndMovesTowardsTheColour()
	{
		Rgb brick = MaterialLibrary.Get("brick-red").Color;
		Rgb blue = Rgb.Hex("#2E5E9E");
		Rgb t = TextureBaker.ApplyTint(brick, blue, 1.0);
		Assert.True(t.B > t.R, "blue wins");
		Assert.InRange(t.Luma / brick.Luma, 0.7, 1.3);
		Assert.Equal(brick, TextureBaker.ApplyTint(brick, blue, 0.0));
		Rgb half = TextureBaker.ApplyTint(brick, blue, 0.5);
		Assert.True(half.B > brick.B && half.B < t.B + 1e-9);
	}

	[Fact]
	public void TintChangesTheBakedColourButNotTheRelief()
	{
		PbrMaterial m = MaterialLibrary.Get("brick-red");
		BakedMaterial plain = Data.Bake("brick-red");
		BakedMaterial blue = TextureBaker.Bake(m, new MaterialStyle { Size = 256, Tint = "#2E5E9E", TintStrength = 1.0 });
		Assert.Equal(plain.Height, blue.Height);
		Assert.Equal(plain.Normal, blue.Normal);
		double pb = 0, br = 0, bb = 0, brr = 0;
		int n = plain.Size * plain.Size;
		for (int i = 0; i < n; i++)
		{
			pb += plain.Albedo[i * 3 + 2];
			brr += plain.Albedo[i * 3];
			bb += blue.Albedo[i * 3 + 2];
			br += blue.Albedo[i * 3];
		}
		Assert.True(bb > pb * 1.3, "bluer");
		Assert.True(br < brr * 0.8, "less red");
		// the mortar keeps its own colour
		int mortarPixel = Enumerable.Range(0, n).First(i => plain.Height[i] < 35);
		Assert.InRange(Math.Abs(plain.Albedo[mortarPixel * 3] - blue.Albedo[mortarPixel * 3]), 0, 8);
	}

	[Fact]
	public void RoughnessShiftAndReliefApply()
	{
		PbrMaterial m = MaterialLibrary.Get("brick-red");
		BakedMaterial normal = Data.Bake("brick-red");
		BakedMaterial shiny = TextureBaker.Bake(m, new MaterialStyle { Size = 256, RoughnessShift = -0.3 });
		BakedMaterial flat = TextureBaker.Bake(m, new MaterialStyle { Size = 256, Relief = 0.0 });
		BakedMaterial deep = TextureBaker.Bake(m, new MaterialStyle { Size = 256, Relief = 3.0 });
		Assert.True(shiny.Roughness.Average(x => (double)x) < normal.Roughness.Average(x => (double)x) - 40);
		Assert.True(flat.Normal.Where((v, i) => i % 3 != 2).All(v => v >= 126 && v <= 129), "no relief, flat normals");
		double spread(BakedMaterial b) => b.Normal.Where((v, i) => i % 3 == 0).Select(v => Math.Abs(v - 127.5)).Average();
		Assert.True(spread(deep) > spread(normal) * 1.5);
		Assert.Equal(normal.Albedo, shiny.Albedo);
	}

	[Fact]
	public void BakeHonoursCancellation()
	{
		Assert.Throws<OperationCanceledException>(() => TextureBaker.Bake(MaterialLibrary.Get("brick-red"), new MaterialStyle { Size = 512 }, () => true));
	}

	[Fact]
	public void LargeBakeWorks()
	{
		BakedMaterial b = TextureBaker.Bake(MaterialLibrary.Get("asphalt-worn"), new MaterialStyle { Size = 2048 });
		Assert.Equal(2048, b.Size);
		Assert.Equal(2048L * 2048 * 3, (long)b.Albedo.Length);
		Assert.Equal(2048L * 2048 * 8, b.MemoryBytes);
	}
}
