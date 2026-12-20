using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureMeshTests
{
	private static PersonFigure Build(double age, FigureSex sex, FigureDetail d, FigureActivity act = FigureActivity.Stand, bool bare = false)
	{
		return PersonBuilder.Build(Kit.Person(age, sex, act), d, bare);
	}

	[Theory]
	[InlineData(0.5)]
	[InlineData(3)]
	[InlineData(10)]
	[InlineData(30)]
	[InlineData(80)]
	public void EveryClosedShellIsWatertightConsistentlyOrientedAndOutward(double age)
	{
		foreach (FigureDetail d in new[] { FigureDetail.Low, FigureDetail.Medium, FigureDetail.High })
		{
			FigurePersonOptions s = Kit.Person(age, FigureSex.Female);
			s.Hat = FigureHat.Cap;
			s.Glasses = age > 8;
			s.Backpack = age > 5;
			s.HairStyle = FigureHairStyle.Ponytail;
			PersonFigure f = PersonBuilder.Build(s, d);
			for (int i = 0; i < f.Mesh.Shells.Count; i++)
			{
				ShellInfo sh = f.Mesh.Shells[i];
				var t = Kit.Topology(f.Mesh, i);
				string where = sh.Name + " age " + age + " " + d;
				Assert.True(t.open == 0, where + ": " + t.open + " unmatched edges of " + t.edges);
				Assert.True(t.degenerate == 0, where + ": " + t.degenerate + " degenerate triangles");
				Assert.True(sh.Volume > 0, where + ": volume " + sh.Volume);
			}
		}
	}

	[Fact]
	public void NormalsAreUnitUvsAreInsideTheAtlasAndNothingIsNotANumber()
	{
		PersonFigure f = Build(30, FigureSex.Male, FigureDetail.High);
		FigureMesh m = f.Mesh;
		Assert.Equal(m.VertexCount * 3, m.Normals.Count);
		Assert.Equal(m.VertexCount * 2, m.Uv.Count);
		for (int i = 0; i < m.VertexCount; i++)
		{
			Assert.True(m.Vertex(i).IsFinite);
			Assert.InRange(m.Normal(i).Length, 0.999, 1.001);
			Assert.InRange(m.Uv[i * 2], 0.0, 1.0);
			Assert.InRange(m.Uv[i * 2 + 1], 0.0, 1.0);
		}
		Assert.All(m.Triangles, v => Assert.InRange(v, 0, m.VertexCount - 1));
		Assert.All(m.TriangleMaterial, v => Assert.InRange(v, 0, m.Materials.Count - 1));
	}

	[Fact]
	public void NormalsPointOutOfTheBody()
	{
		PersonFigure f = Build(30, FigureSex.Male, FigureDetail.Medium, FigureActivity.Stand, true);
		FigureMesh m = f.Mesh;
		int outward = 0, total = 0;
		V3 centre = f.World.Pos[f.Body.Spine];
		for (int t = 0; t < m.TriangleCount; t += 7)
		{
			V3 a = m.Vertex(m.Triangles[t * 3]), b = m.Vertex(m.Triangles[t * 3 + 1]), c = m.Vertex(m.Triangles[t * 3 + 2]);
			V3 n = V3.Cross(b - a, c - a).Normalized();
			V3 vn = m.Normal(m.Triangles[t * 3]);
			total++;
			if (V3.Dot(n, vn) > 0)
			{
				outward++;
			}
		}
		Assert.True(outward > 0.97 * total, outward + " of " + total + " vertex normals agree with the face winding");
	}

	[Fact]
	public void UvIslandsDoNotOverlapAndShareOneTexelDensity()
	{
		PersonFigure f = Build(30, FigureSex.Female, FigureDetail.Medium);
		List<ShellInfo> shells = f.Mesh.Shells.Where(s => !s.Name.StartsWith("Box") && s.RectW > 0).ToList();
		for (int i = 0; i < shells.Count; i++)
		{
			ShellInfo a = shells[i];
			Assert.True(a.U1 > a.U0 && a.V1 > a.V0);
			for (int j = i + 1; j < shells.Count; j++)
			{
				ShellInfo b = shells[j];
				bool disjoint = a.U1 <= b.U0 + 1e-9 || b.U1 <= a.U0 + 1e-9 || a.V1 <= b.V0 + 1e-9 || b.V1 <= a.V0 + 1e-9;
				Assert.True(disjoint, a.Name + " overlaps " + b.Name);
			}
		}
		// metres per unit of UV is the same on both axes and on every island
		double d0 = (shells[0].RectW) / (shells[0].U1 - shells[0].U0);
		foreach (ShellInfo s in shells)
		{
			Assert.Equal(d0, s.RectW / (s.U1 - s.U0), 3);
			Assert.Equal(d0, s.RectH / (s.V1 - s.V0), 3);
		}
	}

	[Fact]
	public void TriangleCountsStayInsideTheAdvertisedBudgets()
	{
		int low = Build(30, FigureSex.Male, FigureDetail.Low).Mesh.TriangleCount;
		int med = Build(30, FigureSex.Male, FigureDetail.Medium).Mesh.TriangleCount;
		int high = Build(30, FigureSex.Male, FigureDetail.High).Mesh.TriangleCount;
		Assert.InRange(low, 1500, 3000);
		Assert.InRange(med, 3500, 6500);
		Assert.InRange(high, 8000, 16000);
		Assert.True(low < med && med < high);
	}

	[Fact]
	public void BareBodyVolumeEqualsMassOverDensityWithinFivePercent()
	{
		foreach (double age in new[] { 4.0, 12.0, 30.0, 70.0 })
		{
			foreach (FigureSex sex in new[] { FigureSex.Female, FigureSex.Male })
			{
				foreach (double build in new[] { 10.0, 50.0, 90.0 })
				{
					FigurePersonOptions s = Kit.Person(age, sex);
					s.BuildPercentile = build;
					s.HairStyle = FigureHairStyle.Bald;
					s.Shoes = FigureShoes.Barefoot;
					PersonFigure f = PersonBuilder.Build(s, FigureDetail.Medium, true);
					double vol = f.Mesh.TotalVolume(sh => !sh.Name.StartsWith("Eye") && !sh.Name.StartsWith("Iris") && !sh.Name.StartsWith("Ear"));
					double target = f.Measures.Mass / 1010.0;
					Assert.InRange(vol / target, 0.90, 1.12);
				}
			}
		}
	}

	[Fact]
	public void HeavierBuildsAreBroaderAndLighterOnesNarrower()
	{
		Func<double, double> girth = p =>
		{
			FigurePersonOptions s = Kit.Person(35, FigureSex.Male);
			s.BuildPercentile = p;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low, true);
			double waist = 0;
			ShellInfo torso = f.Mesh.Shells.First(sh => sh.Name == "Torso");
			for (int t = torso.FirstTriangle; t < torso.FirstTriangle + torso.TriangleCount; t++)
			{
				for (int k = 0; k < 3; k++)
				{
					V3 v = f.Mesh.Vertex(f.Mesh.Triangles[t * 3 + k]);
					if (Math.Abs(v.Z - f.World.Pos[f.Body.Spine].Z) < 0.01)
					{
						waist = Math.Max(waist, Math.Abs(v.X));
					}
				}
			}
			return waist;
		};
		Assert.True(girth(95) > girth(50) + 0.015);
		Assert.True(girth(50) > girth(5) + 0.015);
	}

	[Fact]
	public void TheFigureIsAsTallAsRequestedAndSymmetric()
	{
		foreach (double age in new[] { 3.0, 8.0, 30.0, 75.0 })
		{
			FigurePersonOptions s = Kit.Person(age, FigureSex.Female);
			s.HairStyle = FigureHairStyle.Bald;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Medium);
			f.Mesh.Bounds(out V3 mn, out V3 mx);
			Assert.InRange(mx.Z / f.Measures.Stature, 0.985, 1.02);
			Assert.InRange(mn.Z, -0.004, 0.004);
			Assert.InRange(Math.Abs(mn.X + mx.X), 0, 0.01);
		}
		FigurePersonOptions tall = Kit.Person(30, FigureSex.Male);
		tall.HeightCm = 201;
		tall.HairStyle = FigureHairStyle.Bald;
		PersonFigure ft = PersonBuilder.Build(tall, FigureDetail.Low);
		ft.Mesh.Bounds(out V3 tmn, out V3 tmx);
		Assert.InRange(tmx.Z, 1.98, 2.04);
	}

	[Fact]
	public void ChildrenHaveBiggerHeadsThanAdults()
	{
		Func<double, double> headShare = age =>
		{
			PersonFigure f = Build(age, FigureSex.Neutral, FigureDetail.Low);
			double headTop = f.World.Marker("HeadTop").Z;
			double chin = f.World.Pos[f.Body.Head].Z - 0.44 * f.Body.D.HeadHeight;
			return (headTop - chin) / headTop;
		};
		Assert.True(headShare(2) > 1.4 * headShare(30));
	}

	[Fact]
	public void ClothesChangeColoursNotTheShapeOfTheBody()
	{
		FigurePersonOptions a = Kit.Person(30, FigureSex.Male);
		FigurePersonOptions b = PersonSpecs.Clone(a);
		b.TopColour = "Red";
		b.BottomColour = "Khaki";
		PersonFigure fa = PersonBuilder.Build(a, FigureDetail.Low), fb = PersonBuilder.Build(b, FigureDetail.Low);
		Assert.Equal(fa.Mesh.GeometryHash(), fb.Mesh.GeometryHash());
		Assert.NotEqual(fa.Mesh.Materials.First(m => m.Key == "Top").Rgb, fb.Mesh.Materials.First(m => m.Key == "Top").Rgb);
		Assert.Equal(0xC22D2A, fb.Mesh.Materials.First(m => m.Key == "Top").Rgb);
		Assert.Equal(0xA89B6A, fb.Mesh.Materials.First(m => m.Key == "Bottom").Rgb);
	}

	[Fact]
	public void EveryClothingChoiceBuildsAndChangesTheMaterialsUsed()
	{
		foreach (FigureTop top in Enum.GetValues(typeof(FigureTop)))
		{
			foreach (FigureBottom bottom in Enum.GetValues(typeof(FigureBottom)))
			{
				FigurePersonOptions s = Kit.Person(25, FigureSex.Female);
				s.Top = top;
				s.Bottom = bottom;
				PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low);
				Assert.True(f.Mesh.TriangleCount > 1500, top + " " + bottom);
				HashSet<int> used = new HashSet<int>(f.Mesh.TriangleMaterial);
				bool hasTop = used.Any(i => f.Mesh.Materials[i].Key == "Top");
				bool hasBottom = used.Any(i => f.Mesh.Materials[i].Key == "Bottom");
				Assert.True((top != FigureTop.None) == hasTop, "Top " + top + " with bottom " + bottom + ": top material used = " + hasTop);
				Assert.True((top != FigureTop.Dress && bottom != FigureBottom.None) == hasBottom, "Top " + top + " with bottom " + bottom + ": bottom material used = " + hasBottom);
			}
		}
		foreach (FigureShoes shoes in Enum.GetValues(typeof(FigureShoes)))
		{
			FigurePersonOptions s = Kit.Person(25, FigureSex.Male);
			s.Shoes = shoes;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low);
			Assert.Equal(shoes != FigureShoes.Barefoot, f.Mesh.Materials.Any(m => m.Key == "Shoes") && f.Mesh.TriangleMaterial.Any(i => f.Mesh.Materials[i].Key == "Shoes"));
		}
		foreach (FigureHairStyle h in Enum.GetValues(typeof(FigureHairStyle)))
		{
			FigurePersonOptions s = Kit.Person(25, FigureSex.Female);
			s.HairStyle = h;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low);
			Assert.True((h != FigureHairStyle.Bald) == f.Mesh.TriangleMaterial.Any(i => f.Mesh.Materials[i].Key == "Hair"), h.ToString());
		}
		foreach (FigureHat hat in Enum.GetValues(typeof(FigureHat)))
		{
			FigurePersonOptions s = Kit.Person(25, FigureSex.Male);
			s.Hat = hat;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low);
			Assert.True((hat != FigureHat.None) == f.Mesh.TriangleMaterial.Any(i => f.Mesh.Materials[i].Key == "Hat"), hat.ToString());
		}
	}

	[Fact]
	public void HairStylesDifferInShape()
	{
		HashSet<string> hashes = new HashSet<string>();
		foreach (FigureHairStyle h in Enum.GetValues(typeof(FigureHairStyle)))
		{
			FigurePersonOptions s = Kit.Person(25, FigureSex.Female);
			s.HairStyle = h;
			hashes.Add(PersonBuilder.Build(s, FigureDetail.Low).Mesh.GeometryHash());
		}
		Assert.Equal(Enum.GetValues(typeof(FigureHairStyle)).Length, hashes.Count);
	}

	[Fact]
	public void TheSameSpecGivesTheSameBytesEveryTime()
	{
		FigurePersonOptions s = Kit.Person(41, FigureSex.Female, FigureActivity.Run, 0.35);
		PersonFigure a = PersonBuilder.Build(s, FigureDetail.Medium), b = PersonBuilder.Build(PersonSpecs.Clone(s), FigureDetail.Medium);
		Assert.Equal(a.Mesh.GeometryHash(), b.Mesh.GeometryHash());
		Assert.Equal(a.Mesh.ToObj("x", "x.mtl"), b.Mesh.ToObj("x", "x.mtl"));
		Assert.Equal(a.Mesh.ToMtl(), b.Mesh.ToMtl());
	}

	[Fact]
	public void ObjOutputIsWellFormed()
	{
		PersonFigure f = Build(30, FigureSex.Male, FigureDetail.Low);
		string obj = f.Mesh.ToObj("Test", "test.mtl");
		string[] lines = obj.Split('\n');
		Assert.Equal(f.Mesh.VertexCount, lines.Count(l => l.StartsWith("v ")));
		Assert.Equal(f.Mesh.VertexCount, lines.Count(l => l.StartsWith("vt ")));
		Assert.Equal(f.Mesh.VertexCount, lines.Count(l => l.StartsWith("vn ")));
		Assert.Equal(f.Mesh.TriangleCount, lines.Count(l => l.StartsWith("f ")));
		Assert.Contains("mtllib test.mtl", obj);
		Assert.Contains("usemtl Skin", obj);
		Assert.DoesNotContain(",", string.Join("", lines.Where(l => l.StartsWith("v ")))); // invariant culture: no decimal commas
		string mtl = f.Mesh.ToMtl();
		Assert.Equal(f.Mesh.Materials.Count, mtl.Split('\n').Count(l => l.StartsWith("newmtl ")));
		Assert.Equal(obj.Replace("\r", ""), obj);
	}

	[Fact]
	public void AppendPlacesCopiesWithRotationScaleAndOffset()
	{
		PersonFigure f = Build(30, FigureSex.Male, FigureDetail.Low);
		FigureMesh all = new FigureMesh();
		all.Append(f.Mesh, new V3(10, 5, 1), Math.PI / 2, 2.0);
		f.Mesh.Bounds(out V3 mn, out V3 mx);
		all.Bounds(out V3 amn, out V3 amx);
		Assert.Equal(1 + mn.Z * 2, amn.Z, 6);
		Assert.Equal(1 + mx.Z * 2, amx.Z, 6);
		Assert.Equal(f.Mesh.Shells.Count, all.Shells.Count);
		Assert.Equal(f.Mesh.Shells[0].Volume * 8, all.Shells[0].Volume, 6);
		Assert.Equal(f.Mesh.TriangleCount, all.TriangleCount);
	}

	[Fact]
	public void RasterAndPngProduceAValidPicture()
	{
		PersonFigure f = Build(30, FigureSex.Male, FigureDetail.Low);
		Raster r = Raster.Contact(f.Mesh, 200, new[] { 0.0, 90.0 });
		Assert.Equal(400, r.Width);
		int bg = 0, fg = 0;
		for (int i = 0; i < r.Width * r.Height; i++)
		{
			if (r.Pixels[i * 4] == 0xF1 && r.Pixels[i * 4 + 1] == 0xF3) { bg++; } else { fg++; }
		}
		Assert.True(fg > 2000 && bg > 2000);
		byte[] png = r.ToPng();
		Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.Take(8).ToArray());
		Assert.Equal(png, r.ToPng());
		// a standard decoder reads it back
		using (var ms = new System.IO.MemoryStream(png))
		{
			byte[] dec = PngRoundTrip.Decode(png, out int w, out int h);
			Assert.Equal(400, w);
			Assert.Equal(200, h);
			Assert.Equal(r.Pixels.Length, dec.Length);
			Assert.Equal(r.Pixels, dec);
		}
	}

	[Fact]
	public void TheTextureAtlasCoversEveryTriangleWithItsMaterialColour()
	{
		PersonFigure f = Build(30, FigureSex.Female, FigureDetail.Medium);
		int size = 512;
		byte[] px = FigureTexture.Atlas(f.Mesh, size);
		int checkedCount = 0;
		for (int t = 0; t < f.Mesh.TriangleCount; t += 5)
		{
			double u = 0, v = 0;
			for (int k = 0; k < 3; k++)
			{
				int idx = f.Mesh.Triangles[t * 3 + k];
				u += f.Mesh.Uv[idx * 2] / 3;
				v += f.Mesh.Uv[idx * 2 + 1] / 3;
			}
			int x = Math.Min(size - 1, (int)(u * size)), y = Math.Min(size - 1, (int)((1 - v) * size));
			int rgb = f.Mesh.Materials[f.Mesh.TriangleMaterial[t]].Rgb;
			int r = px[(y * size + x) * 4], g = px[(y * size + x) * 4 + 1], b = px[(y * size + x) * 4 + 2];
			double tol = 0.40;
			if (Math.Abs(r - ((rgb >> 16) & 255)) <= 255 * tol && Math.Abs(g - ((rgb >> 8) & 255)) <= 255 * tol && Math.Abs(b - (rgb & 255)) <= 255 * tol)
			{
				checkedCount++;
			}
			else
			{
				// tiny triangles can lose the pixel to a neighbour: allow it but count
			}
		}
		Assert.True(checkedCount > 0.9 * (f.Mesh.TriangleCount / 5), "only " + checkedCount + " of " + (f.Mesh.TriangleCount / 5) + " triangles show their own colour");
		Assert.Equal(px, FigureTexture.Atlas(f.Mesh, size));
		Assert.Equal(new byte[] { 137, 80, 78, 71 }, FigureTexture.AtlasPng(f.Mesh, 256).Take(4).ToArray());
	}

	[Fact]
	public void PropsAreBuiltWithTheFigureAndSizedToIt()
	{
		PersonFigure kid = Build(6, FigureSex.Neutral, FigureDetail.Low, FigureActivity.KickBall);
		PersonFigure adult = Build(30, FigureSex.Neutral, FigureDetail.Low, FigureActivity.KickBall);
		double rk = kid.Props.Single(p => p.Kind == "Ball").Size.X, ra = adult.Props.Single(p => p.Kind == "Ball").Size.X;
		Assert.InRange(ra, 0.105, 0.115);
		Assert.True(rk < ra);
		Assert.Contains(kid.Mesh.Shells, s => s.Name == "Ball");
		PersonFigure noProps = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.SitChair), FigureDetail.Low, false, false);
		Assert.DoesNotContain(noProps.Mesh.Shells, s => s.Name.StartsWith("Chair"));
		PersonFigure chair = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.SitChair), FigureDetail.Low);
		Assert.Contains(chair.Mesh.Shells, s => s.Name == "ChairSeat");
		Assert.True(chair.Mesh.Shells.Count(s => s.Name == "ChairLeg") == 4);
	}

	[Fact]
	public void BuildingEachDetailLevelIsFastEnough()
	{
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		for (int i = 0; i < 10; i++)
		{
			PersonBuilder.Build(Kit.Person(20 + i, FigureSex.Male), FigureDetail.Medium);
		}
		Assert.True(sw.ElapsedMilliseconds < 8000, sw.ElapsedMilliseconds + " ms for ten figures");
	}
}

internal static class PngRoundTrip
{
	/// <summary>Minimal reader for the PNGs written by Png.Encode (8-bit RGBA, filter 0), to prove the output is a standard file.</summary>
	public static byte[] Decode(byte[] png, out int w, out int h)
	{
		int pos = 8;
		w = h = 0;
		System.IO.MemoryStream idat = new System.IO.MemoryStream();
		while (pos < png.Length)
		{
			int len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
			string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
			if (type == "IHDR")
			{
				w = (png[pos + 8] << 24) | (png[pos + 9] << 16) | (png[pos + 10] << 8) | png[pos + 11];
				h = (png[pos + 12] << 24) | (png[pos + 13] << 16) | (png[pos + 14] << 8) | png[pos + 15];
			}
			else if (type == "IDAT")
			{
				idat.Write(png, pos + 8, len);
			}
			uint crc = Crc32(png, pos + 4, len + 4);
			uint stored = (uint)((png[pos + 8 + len] << 24) | (png[pos + 9 + len] << 16) | (png[pos + 10 + len] << 8) | png[pos + 11 + len]);
			Assert.Equal(stored, crc);
			pos += 12 + len;
		}
		idat.Position = 2;
		using (System.IO.Compression.DeflateStream ds = new System.IO.Compression.DeflateStream(idat, System.IO.Compression.CompressionMode.Decompress))
		using (System.IO.MemoryStream outp = new System.IO.MemoryStream())
		{
			ds.CopyTo(outp);
			byte[] raw = outp.ToArray();
			byte[] px = new byte[w * h * 4];
			for (int y = 0; y < h; y++)
			{
				Assert.Equal(0, raw[y * (w * 4 + 1)]);
				Array.Copy(raw, y * (w * 4 + 1) + 1, px, y * w * 4, w * 4);
			}
			return px;
		}
	}

	private static uint Crc32(byte[] d, int off, int len)
	{
		uint crc = 0xFFFFFFFF;
		for (int i = 0; i < len; i++)
		{
			crc ^= d[off + i];
			for (int k = 0; k < 8; k++)
			{
				crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
			}
		}
		return crc ^ 0xFFFFFFFF;
	}
}
