using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Terra.Surface;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Property;

/// <summary>
/// Properties of the surface and solid builders and of the verifier (plan 10.5: order independence, split-and-merge identity, translation invariance, monotonic error bound,
/// rotation and scale of the model, and the verifier's answer to a single damaged vertex). Each runs for many seeds; the failure message names the seed.
/// </summary>
public class GeometryPropertyTests
{
	/// <summary>A random smooth analytic surface on a grid of 10 to 24 cells a side with a step from {0.25, 0.5, 1, 2}.</summary>
	internal sealed record Scene(string Name, Func<double, double, double> F, int Cols, int Rows, double Step, double BaseZ);

	internal static Scene RandomScene(Gen g)
	{
		int cols = g.Int(10, 24) + 1, rows = g.Int(10, 24) + 1;
		double step = g.Pick(new[] { 0.25, 0.5, 1.0, 2.0 });
		double L = (cols - 1) * step, W = (rows - 1) * step;
		double z0 = g.Dyadic(60, 140);
		double a = g.Dyadic(-0.5, 0.5), b = g.Dyadic(-0.5, 0.5);
		switch (g.Int(0, 3))
		{
			case 0:
				return new Scene("plane", (p, q) => z0 + a * p + b * q, cols, rows, step, z0 - 20 - Math.Abs(a) * L - Math.Abs(b) * W);
			case 1:
			{
				double k = g.Dyadic(0.0625, 0.5) / 8;
				return new Scene("paraboloid", (p, q) => z0 + k * ((p - L / 2) * (p - L / 2) + (q - W / 2) * (q - W / 2)) + a * p, cols, rows, step, z0 - 20 - Math.Abs(a) * L);
			}
			case 2:
			{
				double amp = g.Dyadic(0.5, 4);
				double wv = g.Pick(new[] { 1.0, 1.5, 2.0, 2.5 });
				return new Scene("sinusoid", (p, q) => z0 + amp * Math.Sin(2 * Math.PI * wv * p / L) * Math.Cos(2 * Math.PI * wv * q / W) + a * p + b * q, cols, rows, step, z0 - amp - 20 - Math.Abs(a) * L - Math.Abs(b) * W);
			}
			default:
			{
				double k = g.Dyadic(0.0625, 0.5) / 8;
				return new Scene("saddle", (p, q) => z0 + k * ((p - L / 2) * (p - L / 2) - (q - W / 2) * (q - W / 2)) + a * p + b * q, cols, rows, step, z0 - 20 - k * W * W / 4 - Math.Abs(a) * L - Math.Abs(b) * W);
			}
		}
	}

	private static ArraySource Build(Scene s, double x0 = MKit.X0, double yTop = MKit.YTop, double dz = 0.0)
	{
		return MKit.Grid(s.Cols, s.Rows, s.Step, (p, q) => s.F(p, q) + dz, null, x0, yTop);
	}

	private static (SurfaceResult top, SolidResult solid) Solid(ArraySource src, double baseZ, DiagonalRule rule = DiagonalRule.FixedNW, bool clean = true)
	{
		SurfaceResult top = MKit.Exact(src, rule);
		return (top, SolidBuilder.Build(top, new SolidOptions { BaseElevation = baseZ, CleanWalls = clean }));
	}

	[Fact]
	public void Translation_OfTheGridInPlan_NeverChangesTheModelsShape()
	{
		Property.Cases(30, g =>
		{
			Scene s = RandomScene(g);
			double dx = g.Real(-3e5, 3e5), dy = g.Real(-1e6, 1e6);
			ArraySource a = Build(s), b = Build(s, MKit.X0 + dx, MKit.YTop + dy);
			var (ta, sa) = Solid(a, s.BaseZ);
			var (tb, sb) = Solid(b, s.BaseZ);
			Assert.Equal(ta.TriangleCount, tb.TriangleCount);
			Assert.Equal(sa.Triangles, sb.Triangles);
			double va = MKit.SignedVolume(sa.Vertices, sa.Triangles), vb = MKit.SignedVolume(sb.Vertices, sb.Triangles);
			Assert.InRange(Math.Abs(va - vb) / va, 0.0, 1e-9);
			double aa = MKit.Area(ta.Vertices, ta.Triangles), ab = MKit.Area(tb.Vertices, tb.Triangles);
			Assert.InRange(Math.Abs(aa - ab) / aa, 0.0, 1e-9);
		});
	}

	[Fact]
	public void Translation_OfTheHeightsAndTheBaseTogether_ChangesNothingButTheLevel()
	{
		Property.Cases(30, g =>
		{
			Scene s = RandomScene(g);
			double dz = g.Dyadic(-50, 800);
			var (ta, sa) = Solid(Build(s), s.BaseZ);
			var (tb, sb) = Solid(Build(s, dz: dz), s.BaseZ + dz);
			Assert.Equal(sa.Triangles, sb.Triangles);
			double va = MKit.SignedVolume(sa.Vertices, sa.Triangles), vb = MKit.SignedVolume(sb.Vertices, sb.Triangles);
			Assert.InRange(Math.Abs(va - vb) / va, 0.0, 1e-7);   // float32 heights near 900 round differently from heights near 100: a few parts in 1e8 of volume
			Assert.InRange(Math.Abs(MKit.Area(ta.Vertices, ta.Triangles) - MKit.Area(tb.Vertices, tb.Triangles)) / MKit.Area(ta.Vertices, ta.Triangles), 0.0, 1e-4);   // float32 heights near 900 m are 6e-5 m apart: over a quarter-metre step that is a slope change of 2e-4
		});
	}

	[Fact]
	public void Scaling_TheWholeSceneByK_ScalesVolumeByKCubedAndAreaByKSquared_AndKeepsTheTriangulation()
	{
		Property.Cases(30, g =>
		{
			Scene s = RandomScene(g);
			double k = g.Pick(new[] { 0.5, 2.0, 4.0 });   // powers of two: the scaled heights are as exact in float32 as the original ones
			Scene big = new Scene(s.Name, (p, q) => k * s.F(p / k, q / k), s.Cols, s.Rows, s.Step * k, s.BaseZ * k);
			var (ta, sa) = Solid(Build(s), s.BaseZ, DiagonalRule.FixedNE);
			var (tb, sb) = Solid(Build(big), s.BaseZ * k, DiagonalRule.FixedNE);
			Assert.Equal(sa.Triangles, sb.Triangles);
			double va = MKit.SignedVolume(sa.Vertices, sa.Triangles), vb = MKit.SignedVolume(sb.Vertices, sb.Triangles);
			Assert.InRange(Math.Abs(vb / (k * k * k) - va) / va, 0.0, 1e-6);
			double aa = MKit.Area(ta.Vertices, ta.Triangles), ab = MKit.Area(tb.Vertices, tb.Triangles);
			Assert.InRange(Math.Abs(ab / (k * k) - aa) / aa, 0.0, 1e-6);
		});
	}

	[Fact]
	public void RotationScaleAndOffsetOfTheModel_AreVerifiedAgainstTheSameTransformOfTheSource()
	{
		Property.Cases(25, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			var (top, solid) = Solid(src, s.BaseZ);
			GridInfo info = src.Info;
			ModelTransform xf = new ModelTransform(OriginX: info.X0 + g.Real(0, 5), OriginY: info.Y0 - g.Real(0, 5), ZOffset: g.Real(-10, 10), RotationDeg: g.Real(-180, 180), Scale: g.Pick(new[] { 0.001, 0.01, 0.1, 1.0, 3.0 }));
			double[] model = new double[solid.Vertices.Length];
			for (int i = 0; i < model.Length; i += 3)
			{
				(double x, double y, double z) = xf.Apply(solid.Vertices[i], solid.Vertices[i + 1], solid.Vertices[i + 2]);
				model[i] = x; model[i + 1] = y; model[i + 2] = z;
			}
			VerificationReport r = Verifier.Verify(src, MKit.Whole(src), model, solid.Triangles, xf, new VerifyContext { Mode = "EXACT", Tolerance = 1e-9, TerrainTriangleCount = top.TriangleCount }, true);
			Assert.True(r.Verified, "scene " + s.Name + "; " + string.Join("; ", r.Guarantees.Where(x => x.Failed).Select(x => x.Id + " " + x.Detail)));
			double expected = MKit.SignedVolume(solid.Vertices, solid.Triangles) * Math.Pow(xf.Scale, 3);
			Assert.InRange(Math.Abs(MKit.SignedVolume(model, solid.Triangles) - expected) / expected, 0.0, 1e-9);
		});
	}

	[Fact]
	public void TheVolumeOfAPlaneIsTheMeanHeightTimesTheAreaWhateverTheDiagonalRule()
	{
		Property.Cases(40, g =>
		{
			int nx = g.Int(4, 20), ny = g.Int(4, 20);
			double step = g.Pick(new[] { 0.5, 1.0, 2.0 }), a = g.Dyadic(-1, 1), b = g.Dyadic(-1, 1), z0 = g.Dyadic(100, 200);
			ArraySource src = MKit.Plane(nx + 1, ny + 1, step, a, b, z0);
			double L = nx * step, W = ny * step;
			double baseZ = z0 - Math.Abs(a) * L - Math.Abs(b) * W - 10;
			DiagonalRule rule = g.Pick(new[] { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.Alternating, DiagonalRule.Shortest, DiagonalRule.BestFit });
			var (top, solid) = Solid(src, baseZ, rule);
			double expected = (z0 + a * L / 2 + b * W / 2 - baseZ) * L * W;
			Assert.InRange(Math.Abs(MKit.SignedVolume(solid.Vertices, solid.Triangles) - expected) / expected, 0.0, 1e-12);
			Assert.InRange(Math.Abs(MKit.Area(top.Vertices, top.Triangles) - Math.Sqrt(1 + a * a + b * b) * L * W) / (L * W), 0.0, 1e-12);
			MKit.Topo t = MKit.Topology(solid.Triangles);
			Assert.True(t.ClosedManifold);
			Assert.Equal(2, t.Euler);
		});
	}

	[Fact]
	public void TheExactGrid_ReproducesEverySourceNodeToTheBit_ForAnySceneRuleAndAreaInside()
	{
		Property.Cases(30, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			GridInfo info = src.Info;
			int c0 = g.Int(0, 3), r0 = g.Int(0, 3), c1 = info.Cols - 1 - g.Int(0, 3), r1 = info.Rows - 1 - g.Int(0, 3);
			Aoi aoi = Aoi.Rect(info.X(c0), info.Y(r1), info.X(c1), info.Y(r0));
			DiagonalRule rule = g.Pick(new[] { DiagonalRule.FixedNE, DiagonalRule.FixedNW, DiagonalRule.Alternating, DiagonalRule.Shortest, DiagonalRule.BestFit });
			SurfaceResult top = ExactGrid.Build(src, aoi, new SurfaceOptions { Diagonal = rule, FaceBudget = long.MaxValue });
			Assert.Equal((c1 - c0 + 1) * (r1 - r0 + 1), top.VertexCount);
			Assert.Equal(2 * (c1 - c0) * (r1 - r0), top.TriangleCount);
			float[] all = MKit.ReadAll(src);
			for (int r = r0; r <= r1; r++)
			{
				for (int c = c0; c <= c1; c++)
				{
					int v = top.NodeToVertex.Get(c, r);
					Assert.Equal((double)all[r * info.Cols + c], top.Vertices[3 * v + 2]);
				}
			}
		});
	}

	// ---- order independence and split-and-merge --------------------------------------------------------------------------------------------

	[Fact]
	public void AMosaicOfAnyTilingInAnyOrder_IsTheWholeSurface_AtEveryNode()
	{
		Property.Cases(30, g =>
		{
			Scene s = RandomScene(g);
			double x0 = MKit.X0, yTop = MKit.YTop;
			Func<double, double, double> abs = (x, y) => s.F(x - x0, y - (yTop - (s.Rows - 1) * s.Step));
			int tilesX = g.Int(1, 4), tilesY = g.Int(1, 4);
			int[] cutC = Cuts(g, s.Cols, tilesX), cutR = Cuts(g, s.Rows, tilesY);
			List<(IElevationSource, string)> tiles = new List<(IElevationSource, string)>();
			for (int ty = 0; ty < tilesY; ty++)
			{
				for (int tx = 0; tx < tilesX; tx++)
				{
					int c0 = cutC[tx], c1 = cutC[tx + 1], r0 = cutR[ty], r1 = cutR[ty + 1];
					tiles.Add((MKit.Tile(c1 - c0, r1 - r0, s.Step, x0 + c0 * s.Step, yTop - r0 * s.Step, abs), "tile_" + ty + "_" + tx));
				}
			}
			ArraySource whole = MKit.Tile(s.Cols, s.Rows, s.Step, x0, yTop, abs);
			float[] expected = MKit.ReadAll(whole);
			float[] first = null;
			for (int trial = 0; trial < 3; trial++)
			{
				int[] order = g.Shuffled(tiles.Count);
				MosaicSource m = new MosaicSource(order.Select(i => tiles[i]).ToList(), OverlapRule.Ask);
				Assert.Equal(whole.Info, m.Info);
				float[] z = MKit.ReadAll(m);
				Assert.Equal(expected, z);
				if (first != null) Assert.Equal(first, z);
				first = z;
			}
		});
	}

	private static int[] Cuts(Gen g, int nodes, int parts)
	{
		parts = Math.Min(parts, Math.Max(1, nodes / 3));
		SortedSet<int> cuts = new SortedSet<int> { 0, nodes };
		while (cuts.Count < parts + 1) cuts.Add(g.Int(2, nodes - 2));
		int[] a = cuts.ToArray();
		if (a.Length < 2) a = new[] { 0, nodes };
		int[] full = new int[Math.Max(a.Length, 2)];
		a.CopyTo(full, 0);
		return full.Length == parts + 1 ? full : a;
	}

	[Fact]
	public void BuildingTheMosaicOfFourTiles_EqualsBuildingTheWhole_AndSplittingTheWholeEqualsTheFourBuilds()
	{
		Property.Cases(20, g =>
		{
			Scene s = RandomScene(g);
			ArraySource whole = Build(s);
			GridInfo info = whole.Info;
			int cc = (info.Cols - 1) / 2, rr = (info.Rows - 1) / 2;   // the shared grid lines of the 2 x 2 split: the tiles share their border nodes
			Func<double, double, double> abs = (x, y) => s.F(x - info.X0, y - info.Y(info.Rows - 1));
			// four tiles that share no node: columns 0..cc and cc+1.. (the plan's 2 x 2 block)
			var tiles = new List<(IElevationSource, string)>
			{
				(MKit.Tile(cc + 1, rr + 1, s.Step, info.X(0), info.Y(0), abs), "a"), (MKit.Tile(info.Cols - cc - 1, rr + 1, s.Step, info.X(cc + 1), info.Y(0), abs), "b"),
				(MKit.Tile(cc + 1, info.Rows - rr - 1, s.Step, info.X(0), info.Y(rr + 1), abs), "c"), (MKit.Tile(info.Cols - cc - 1, info.Rows - rr - 1, s.Step, info.X(cc + 1), info.Y(rr + 1), abs), "d"),
			};
			MosaicSource mosaic = new MosaicSource(tiles, OverlapRule.Ask);
			SurfaceResult a = MKit.Exact(whole), b = MKit.Exact(mosaic);
			Assert.Equal(a.Vertices, b.Vertices);
			Assert.Equal(a.Triangles, b.Triangles);
			// splitting the whole into 2 x 2 printable tiles: the pieces carry exactly the triangles of the whole
			List<Aoi> aois = Terra.Pipeline.PipelineRunner.SplitAois(MKit.Whole(whole), info, 2, 2);
			List<SurfaceResult> parts = TileSplit.Partition(a, info, aois, 2, 2);
			Assert.Equal(a.TriangleCount, parts.Sum(p => p.TriangleCount));
			Assert.InRange(Math.Abs(parts.Sum(p => MKit.Area(p.Vertices, p.Triangles)) - MKit.Area(a.Vertices, a.Triangles)) / MKit.Area(a.Vertices, a.Triangles), 0.0, 1e-12);
			double vWhole = MKit.SignedVolume(SolidBuilder.Build(a, new SolidOptions { BaseElevation = s.BaseZ, CleanWalls = false }).Vertices, SolidBuilder.Build(a, new SolidOptions { BaseElevation = s.BaseZ, CleanWalls = false }).Triangles);
			double vParts = parts.Sum(p => { SolidResult sr = TileSplit.BuildTileSolid(p, s.BaseZ, new List<KeySpec>(), false, new BuildLog()); return MKit.SignedVolume(sr.Vertices, sr.Triangles); });
			Assert.InRange(Math.Abs(vParts - vWhole) / vWhole, 0.0, 1e-9);
		});
	}

	[Fact]
	public void OverlappingTilesWithTheSameValues_GiveTheSameMosaicWhicheverRuleIsChosen()
	{
		Property.Cases(25, g =>
		{
			Scene s = RandomScene(g);
			double x0 = MKit.X0, yTop = MKit.YTop;
			Func<double, double, double> abs = (x, y) => s.F(x - x0, y - (yTop - (s.Rows - 1) * s.Step));
			int ov = g.Int(1, 4), cut = g.Int(ov + 2, s.Cols - ov - 2);
			ArraySource a = MKit.Tile(cut + ov, s.Rows, s.Step, x0, yTop, abs);
			ArraySource b = MKit.Tile(s.Cols - cut, s.Rows, s.Step, x0 + cut * s.Step, yTop, abs);
			float[] reference = null;
			foreach (OverlapRule rule in new[] { OverlapRule.First, OverlapRule.Last, OverlapRule.Average })
			{
				float[] z = MKit.ReadAll(new MosaicSource(new List<(IElevationSource, string)> { (a, "a"), (b, "b") }, rule));
				if (reference != null) Assert.Equal(reference, z);
				reference = z;
			}
			Assert.Equal(MKit.ReadAll(MKit.Tile(s.Cols, s.Rows, s.Step, x0, yTop, abs)), reference);
		});
	}

	// ---- resampling ------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void ResamplingOntoTheSameLattice_IsTheIdentity_ForEveryPolicy()
	{
		Property.Cases(20, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			float[] a = MKit.ReadAll(src);
			foreach (ResamplePolicy policy in new[] { ResamplePolicy.Nearest, ResamplePolicy.Bilinear, ResamplePolicy.Bicubic })
			{
				ResampledSource r = new ResampledSource(src, src.Info.Step, src.Info.X0, src.Info.Y0, policy);
				Assert.Equal(src.Info.Cols, r.Info.Cols);
				Assert.Equal(src.Info.Rows, r.Info.Rows);
				float[] b = MKit.ReadAll(r);
				for (int i = 0; i < a.Length; i++) Assert.InRange(Math.Abs(a[i] - b[i]), 0.0, 1e-4);
			}
		});
	}

	[Fact]
	public void ResamplingTwiceOntoTheSameCoarserLattice_GivesTheSameAsOnce()
	{
		Property.Cases(20, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			double step = src.Info.Step * g.Pick(new[] { 1.5, 2.0, 3.0 });
			foreach (ResamplePolicy policy in new[] { ResamplePolicy.Nearest, ResamplePolicy.Bilinear })
			{
				ResampledSource once = new ResampledSource(src, step, src.Info.X0, src.Info.Y0, policy);
				ResampledSource twice = new ResampledSource(once, step, src.Info.X0, src.Info.Y0, policy);
				Assert.Equal(once.Info, twice.Info);
				float[] a = MKit.ReadAll(once), b = MKit.ReadAll(twice);
				for (int i = 0; i < a.Length; i++) Assert.InRange(Math.Abs(a[i] - b[i]), 0.0, 1e-4);
			}
		});
	}

	[Fact]
	public void BilinearResamplingOfAPlane_IsThePlaneAtTheNewNodes_AnywhereInsideTheOldOnes()
	{
		Property.Cases(30, g =>
		{
			int cols = g.Int(8, 20), rows = g.Int(8, 20);
			double a = g.Dyadic(-1, 1), b = g.Dyadic(-1, 1), z0 = g.Dyadic(50, 150);
			ArraySource src = MKit.Plane(cols, rows, 1.0, a, b, z0);
			double f = g.Pick(new[] { 0.5, 0.25, 0.75, 1.5, 2.5 });
			ResampledSource r = new ResampledSource(src, f, src.Info.X0, src.Info.Y0, ResamplePolicy.Bilinear);
			float[] z = MKit.ReadAll(r);
			int checkedNodes = 0;
			for (int row = 0; row < r.Info.Rows; row++)
			{
				for (int col = 0; col < r.Info.Cols; col++)
				{
					float v = z[row * r.Info.Cols + col];
					if (v == MKit.NoData) continue;
					double expected = z0 + a * (r.Info.X(col) - src.Info.X0) + b * (r.Info.Y(row) - src.Info.Y(rows - 1));
					Assert.InRange(Math.Abs(v - expected), 0.0, 2e-4);
					checkedNodes++;
				}
			}
			Assert.True(checkedNodes > 20);
		});
	}

	// ---- the verifier and a damaged vertex -------------------------------------------------------------------------------------------------

	[Fact]
	public void AnySingleDamagedTopVertex_MakesTheVerifierRefuseTheModel()
	{
		Property.Cases(40, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			var (top, solid) = Solid(src, s.BaseZ);
			int col = g.Int(0, s.Cols - 1), row = g.Int(0, s.Rows - 1);
			int vertex = top.NodeToVertex.Get(col, row);
			Assert.True(vertex >= 0);
			double[] v = (double[])solid.Vertices.Clone();
			double d = g.Pick(new[] { -1.0, 1.0 }) * g.Real(0.01, 2.0);
			v[3 * vertex + 2] += d;   // the height of a terrain vertex
			VerifyContext ctx = new VerifyContext { Mode = "EXACT", Tolerance = 0.0, TerrainTriangleCount = top.TriangleCount };
			VerificationReport r = Verifier.Verify(src, MKit.Whole(src), v, solid.Triangles, new ModelTransform(), ctx, true);
			Assert.False(r.Verified, "a vertex " + d + " m off its node at col " + col + ", row " + row + " was accepted");
			Assert.Equal("FAIL", r.Guarantees.Single(x => x.Id == "AC-5").Status);
			Assert.InRange(Math.Abs(r.Nodes.MaxAbs - Math.Abs(d)), 0.0, 1e-3);
			Assert.Equal(col, r.Nodes.WorstCol);
			Assert.Equal(row, r.Nodes.WorstRow);
		});
	}

	[Fact]
	public void ATopVertexSlidSideways_OnATiltedSurface_IsRefusedToo()
	{
		Property.Cases(30, g =>
		{
			int n = g.Int(8, 16);
			double step = g.Pick(new[] { 0.5, 1.0 }), a = g.Pick(new[] { -1.0, -0.5, -0.25, 0.25, 0.5, 1.0 }), z0 = g.Dyadic(80, 120);
			ArraySource src = MKit.Plane(n + 1, n + 1, step, a, 0.0, z0);   // it falls or rises along x: sliding a vertex east or west changes the height the mesh gives at its node
			var (top, solid) = Solid(src, z0 - 2 * n * step);
			int col = g.Int(1, n - 1), row = g.Int(1, n - 1);   // an interior vertex
			int vertex = top.NodeToVertex.Get(col, row);
			double[] v = (double[])solid.Vertices.Clone();
			double d = g.Pick(new[] { -1.0, 1.0 }) * g.Real(0.01, step / 2);
			v[3 * vertex] += d;
			VerifyContext ctx = new VerifyContext { Mode = "EXACT", Tolerance = 0.0, TerrainTriangleCount = top.TriangleCount };
			VerificationReport r = Verifier.Verify(src, MKit.Whole(src), v, solid.Triangles, new ModelTransform(), ctx, true);
			Assert.False(r.Verified, "a vertex slid " + d + " m was accepted");
		});
	}

	[Fact]
	public void AnySingleCoordinateChangeOfAnyVertex_ChangesTheGeometryHash()
	{
		Property.Cases(40, g =>
		{
			Scene s = RandomScene(g);
			var (_, solid) = Solid(Build(s), s.BaseZ);
			string before = Hashing.GeometryHash(solid.Vertices, solid.Triangles);
			double[] v = (double[])solid.Vertices.Clone();
			int slot = g.Int(0, v.Length - 1);
			v[slot] += g.Pick(new[] { -1.0, 1.0 }) * 1e-6;
			Assert.NotEqual(before, Hashing.GeometryHash(v, solid.Triangles));
			Assert.Equal(before, Hashing.GeometryHash(solid.Vertices, solid.Triangles));
		});
	}

	[Fact]
	public void TheGeometryHash_DoesNotDependOnHowManyThreadsBuildTheModel()
	{
		Property.Cases(10, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			string[] hashes = new string[3];
			int[] degrees = { 1, 2, 4 };
			for (int i = 0; i < degrees.Length; i++)
			{
				using (Par.Scope(degrees[i]))
				{
					var (_, solid) = Solid(src, s.BaseZ, DiagonalRule.BestFit);
					hashes[i] = Hashing.GeometryHash(solid.Vertices, solid.Triangles);
				}
			}
			Assert.Equal(hashes[0], hashes[1]);
			Assert.Equal(hashes[0], hashes[2]);
		});
	}

	[Fact]
	public void TheAdaptiveTin_NeverExceedsItsErrorBound_AndASmallerBoundNeverGivesFewerFacesOrALargerError()
	{
		Property.Cases(12, g =>
		{
			Scene s = RandomScene(g);
			ArraySource src = Build(s);
			double[] bounds = { 4.0, 1.0, 0.25, 0.06 };
			long previousFaces = 0;
			double previousWorst = double.MaxValue;
			foreach (double e in bounds)
			{
				SurfaceResult t = MKit.Tin(src, e);
				double worst = MKit.MaxNodeError(src, t.Vertices, t.Triangles);
				Assert.True(worst <= e + 1e-9, s.Name + ": worst " + worst + " above e " + e);
				Assert.True(t.TriangleCount >= previousFaces, "faces fell from " + previousFaces + " to " + t.TriangleCount + " as e fell to " + e);
				Assert.True(worst <= previousWorst + 1e-9 || worst <= e, "error grew as the bound tightened");
				previousFaces = t.TriangleCount;
				previousWorst = worst;
			}
		});
	}
}
