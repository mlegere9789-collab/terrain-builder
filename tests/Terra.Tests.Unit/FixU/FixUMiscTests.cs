using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Style;
using Terra.Surface;
using Terra.Tests.City;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.FixU;

/// <summary>QC-7 m-10 and the weak rows of the matrix: vertical exaggeration (G-08), deterministic parallel computation (Z-01) and point-cloud input by area and class (I-08).</summary>
public sealed class FixUMiscTests
{
	// ---- G-08 vertical exaggeration --------------------------------------------------------------------------------------------------

	[Fact]
	public void TheModelTransform_MultipliesHeightsByTheExaggeration_AfterTheOffset_AndLeavesTheGroundPlanAlone()
	{
		ModelTransform one = new ModelTransform(OriginX: 500000.0, OriginY: 4100000.0, ZOffset: -100.0, Exaggeration: 1.0);
		Assert.Equal((12.0, 34.0, 25.0), one.Apply(500012.0, 4100034.0, 125.0));
		Assert.False(one.IsIdentityZ);                                      // an offset is not the identity either
		Assert.True(new ModelTransform().IsIdentityZ);
		ModelTransform three = one with { Exaggeration = 3.0 };
		Assert.Equal((12.0, 34.0, 75.0), three.Apply(500012.0, 4100034.0, 125.0));      // (125 - 100) * 3
		Assert.Equal((0.0, 0.0, 0.0), three.Apply(500000.0, 4100000.0, 100.0));
		Assert.Equal((12.0, 34.0, -75.0), three.Apply(500012.0, 4100034.0, 75.0));
		// a scale for printing multiplies all three; the exaggeration is not applied twice
		ModelTransform printed = three with { Scale = 0.001 };
		Assert.Equal((0.012, 0.034, 0.075), printed.Apply(500012.0, 4100034.0, 125.0));
	}

	private static (PipelineResult r, ModelPart p) Build(string tif, ArraySource src, string extra)
	{
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, tif);
		TerraApi.SetRectangle(job, src.Info.X0 + 1, src.Info.Y(src.Info.Rows - 1) + 1, src.Info.X(src.Info.Cols - 1) - 1, src.Info.Y0 - 1);
		Assert.True(string.IsNullOrEmpty(TerraApi.Set(job, "Surface.Mode=ExactGrid;Solid.Enabled=true;Solid.BaseElevation=0;AcknowledgeAllWarnings=true;Style.ContourInterval=0" + extra)));
		PipelineResult r = PipelineRunner.Run(job);
		return (r, r.Parts.Single());
	}

	[Fact]
	public void AnExaggeratedModel_IsStretchedInHeightByExactlyTheFactor_StampedOnItsNames_AndStillVerified()
	{
		string dir = FixUKit.NewDir("exag");
		try
		{
			ArraySource src = MKit.Plane(15, 15, 1.0, 0.25, 0.125, 20.0);
			string tif = FixUKit.WriteTile(dir, "slope", src, 0);
			var (r1, p1) = Build(tif, src, "");
			var (r2, p2) = Build(tif, src, ";Origin.Exaggeration=2.5");
			using (r1)
			using (r2)
			{
				Assert.Equal(1.0, r1.Transform.Exaggeration);
				Assert.Equal(2.5, r2.Transform.Exaggeration);
				Assert.Equal(p1.Vertices.Length, p2.Vertices.Length);
				for (int i = 0; i < p1.Vertices.Length; i += 3)
				{
					Assert.Equal(p1.Vertices[i], p2.Vertices[i], 12);                 // nothing moves sideways
					Assert.Equal(p1.Vertices[i + 1], p2.Vertices[i + 1], 12);
					Assert.Equal(2.5 * p1.Vertices[i + 2], p2.Vertices[i + 2], 9);   // every height is 2.5 times as large
				}
				Assert.Equal(2.5 * MKit.SignedVolume(p1.Vertices, p1.Triangles), MKit.SignedVolume(p2.Vertices, p2.Triangles), 6);
				Assert.DoesNotContain("EXAG", p1.LayerName);
				Assert.Contains("::EXAG 2.5::", p2.LayerName);
				Assert.Contains("EXAG 2.5", p2.ObjectName);
				Assert.True(p1.Verification.Verified);
				Assert.True(p2.Verification.Verified, string.Join("; ", p2.Verification.Guarantees.Where(g => g.Failed).Select(g => g.Id + " " + g.Detail)));
				Assert.Equal("PASS", p2.Verification.Guarantees.Single(g => g.Id == "AC-7").Status);
				Assert.Contains("2.5", p2.Verification.Guarantees.Single(g => g.Id == "AC-7").Detail);
			}
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	// ---- Z-01 deterministic parallel computation ----------------------------------------------------------------------------------------------

	[Fact]
	public void ParallelLoops_GiveTheSameBitsWhatEverTheNumberOfThreads()
	{
		// a reduction over 1,000,000 values whose float sum depends on the order of the additions: blocks are combined in index order, so one thread and eight give the same sum
		double Sum(int degree)
		{
			using (Par.Scope(degree))
			{
				return Par.Reduce(1_000_000L, 4096, 0.0, (a, b) => { double s = 0; for (long i = a; i < b; i++) { s += 1.0 / (1.0 + i) + Math.Sin(i * 0.001) * 1e-9; } return s; }, (x, y) => x + y);
			}
		}
		double one = Sum(1);
		Assert.Equal(BitConverter.DoubleToInt64Bits(one), BitConverter.DoubleToInt64Bits(Sum(2)));
		Assert.Equal(BitConverter.DoubleToInt64Bits(one), BitConverter.DoubleToInt64Bits(Sum(8)));
		Assert.Equal(BitConverter.DoubleToInt64Bits(one), BitConverter.DoubleToInt64Bits(Sum(0)));       // 0 = every processor
		// the loop really runs in blocks: each index is visited exactly once
		int[] seen = new int[100_000];
		using (Par.Scope(4))
		{
			Par.ForBlocks(seen.Length, 777, (a, b) => { for (long i = a; i < b; i++) { System.Threading.Interlocked.Increment(ref seen[i]); } });
		}
		Assert.All(seen, c => Assert.Equal(1, c));
	}

	[Fact]
	public void TheSurfaceTheColoursAndTheSmoothing_AreTheSameBitForBit_WithOneThreadAndWithFour()
	{
		ArraySource src = MKit.Sinusoid(301, 301, 0.5, 3.0, 6.0, 100.0);          // 180,000 triangles: more than the blocks of the parallel loops
		SurfaceOptions so = new SurfaceOptions { Diagonal = DiagonalRule.BestFit, FaceBudget = long.MaxValue };
		string Hash(int degree, out int[] colours, out float[] smooth)
		{
			using (Par.Scope(degree))
			{
				SurfaceResult s = ExactGrid.Build(src, MKit.Whole(src), so);
				colours = VertexColors.Compute(s.Vertices, s.Triangles, new StyleOptions(), ColorMode.HypsoHillshade, 90, 110);
				float[] z = MKit.ReadAll(src);
				smooth = Smoothing.Apply(z, 301, 301, -9999f, new SmoothingOptions { Method = SmoothingMethod.Gaussian, Strength = 1.5 });
				return CanonicalMesh.Hash(s.Vertices, s.Triangles);
			}
		}
		long runsBefore = Par.ParallelRuns;
		string h1 = Hash(1, out int[] c1, out float[] s1);
		string h4 = Hash(4, out int[] c4, out float[] s4);
		Assert.Equal(h1, h4);
		Assert.Equal(c1, c4);
		Assert.Equal(s1, s4);
		Assert.True(Par.ParallelRuns > runsBefore, "the four-thread run really ran blocks in parallel");
	}

	// ---- I-08 point-cloud input by area and class -------------------------------------------------------------------------------------------------

	private static string LasWith(string dir, out PointSet all)
	{
		// a 40 x 40 m site: ground (class 2) on a 1 m lattice at z = 100 + 0.1 (x - x0), a building (class 6) with a roof at 112 m over 8 x 8 m, trees (class 5) at 125 m, water (class 9) in a corner at 98 m
		all = new PointSet();
		double x0 = 500000.0, y0 = 4100000.0;
		for (int i = 0; i <= 40; i++)
		{
			for (int j = 0; j <= 40; j++)
			{
				double x = x0 + i, y = y0 + j;
				bool inWater = i <= 3 && j <= 3;
				all.Add(x, y, inWater ? 98.0 : 100.0 + 0.1 * i, inWater ? (byte)9 : (byte)2, 1, 1, 100);
			}
		}
		for (int i = 15; i <= 22; i++)
		{
			for (int j = 15; j <= 22; j++)
			{
				all.Add(x0 + i + 0.25, y0 + j + 0.25, 112.0, 6, 1, 1, 200);
			}
		}
		for (int k = 0; k < 30; k++)
		{
			all.Add(x0 + 30 + k % 5 + 0.5, y0 + 30 + k / 5 + 0.5, 125.0, 5, 1, 2, 50);
		}
		string path = Path.Combine(dir, "site.las");
		LasTestWriter.Write(path, all, 32631);
		return path;
	}

	[Fact]
	public void PointCloudInput_IsReadByAreaAndByClass_AndTheDefaultClassesAreTheGroundOnes()
	{
		string dir = FixUKit.NewDir("las");
		try
		{
			string path = LasWith(dir, out PointSet all);
			using PointCloudSet set = PointCloudSet.Open(new[] { path }, census: true);
			Aoi aoi = Aoi.Rect(500005.0, 4100005.0, 500025.0, 4100025.0);
			// the plan's default classes: ground (2), bridges (66) and water (9)
			HashSet<int> defaults = new PointCloudOptions().ClassSet();
			Assert.Equal(new[] { 2, 9, 66 }, defaults.OrderBy(c => c).ToArray());
			PointSet ground = set.Read(PointQuery.ForAoi(aoi, defaults, 0.0));
			Assert.Equal(21 * 21, ground.Count);                             // the 1 m lattice inside the 20 m square, edges included
			Assert.All(Enumerable.Range(0, ground.Count), i => Assert.Equal((byte)2, ground.Class[i]));
			Assert.All(Enumerable.Range(0, ground.Count), i => Assert.InRange(ground.X[i], 500005.0 - 1e-9, 500025.0 + 1e-9));
			Assert.DoesNotContain(Enumerable.Range(0, ground.Count).Select(i => ground.Z[i]), z => z > 105.0);           // neither the roof nor the trees
			// the margin brings in the ring around the area
			Assert.Equal(25 * 25, set.Read(PointQuery.ForAoi(aoi, defaults, 2.0)).Count);
			// another class set takes the building and the trees
			PointSet withBuilding = set.Read(PointQuery.ForAoi(aoi, new HashSet<int> { 2, 6 }, 0.0));
			Assert.Equal(21 * 21 + 64, withBuilding.Count);
			Assert.Equal(64, Enumerable.Range(0, withBuilding.Count).Count(i => withBuilding.Class[i] == 6 && withBuilding.Z[i] == 112.0));
			PointSet trees = set.Read(PointQuery.ForAoi(Aoi.Rect(500000.0, 4100000.0, 500040.0, 4100040.0), new HashSet<int> { 5 }, 0.0));
			Assert.Equal(30, trees.Count);
			// water in the south-west corner is class 9 and is a default class
			PointSet water = set.Read(PointQuery.ForAoi(Aoi.Rect(500000.0, 4100000.0, 500003.0, 4100003.0), defaults, 0.0));
			Assert.Equal(16, water.Count);
			Assert.All(Enumerable.Range(0, water.Count), i => Assert.Equal((byte)9, water.Class[i]));
			// a circle takes the points inside it only
			PointSet disc = set.Read(PointQuery.ForAoi(Aoi.Circle(500010.0, 4100010.0, 3.0), new HashSet<int> { 2 }, 0.0));
			int expected = 0;
			for (int i = 0; i <= 40; i++)
			{
				for (int j = 0; j <= 40; j++)
				{
					if ((i - 10) * (i - 10) + (j - 10) * (j - 10) <= 9)
					{
						expected++;
					}
				}
			}
			Assert.Equal(expected, disc.Count);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}

	[Fact]
	public void ATerrainBuiltFromTheGroundPoints_FollowsTheGroundNotTheRoofNorTheTrees()
	{
		string dir = FixUKit.NewDir("las2");
		try
		{
			string path = LasWith(dir, out PointSet all);
			using PointCloudSet set = PointCloudSet.Open(new[] { path }, census: true);
			Aoi aoi = Aoi.Rect(500006.0, 4100006.0, 500034.0, 4100034.0);
			Job job = new Job();
			job.Points.Classes = new[] { 2, 66, 9 };
			job.Points.Margin = 3.0;
			job.Points.RasterStep = 1.0;
			job.Surface.MaxError = 0.01;
			PointTinModel model = PointCloudStage.BuildModel(set, aoi, job, null, new BuildLog());
			Assert.True(model.TriangleCount > 0);
			ArraySource raster = PointCloudStage.Rasterize(model, aoi, 1.0, set);
			float[] z = MKit.ReadAll(raster);
			int checkedNodes = 0;
			for (int r = 0; r < raster.Info.Rows; r++)
			{
				for (int c = 0; c < raster.Info.Cols; c++)
				{
					double x = raster.Info.X(c), y = raster.Info.Y(r);
					if (x < aoi.XMin || x > aoi.XMax || y < aoi.YMin || y > aoi.YMax || z[r * raster.Info.Cols + c] == raster.Info.NoData)
					{
						continue;
					}
					// the ground: 100 + 0.1 (x - x0); under the building the TIN spans the gap between ground points, so the plane is still that plane
					Assert.True(Math.Abs(z[r * raster.Info.Cols + c] - (100.0 + 0.1 * (x - 500000.0))) < 0.01, "node " + x + ", " + y + ": " + z[r * raster.Info.Cols + c]);
					checkedNodes++;
				}
			}
			Assert.True(checkedNodes > 600, "nodes checked: " + checkedNodes);
		}
		finally
		{
			FixUKit.TryDelete(dir);
		}
	}
}

/// <summary>F-10: the compact copy of the heights of the area that is embedded in the model, so that it can be re-verified without the original tiles.</summary>
public sealed class FixUSnapshotTests
{
	private static string Sha256OfFloats(float[] z)
	{
		byte[] bytes = new byte[z.Length * 4];
		for (int i = 0; i < z.Length; i++)
		{
			BitConverter.GetBytes(z[i]).CopyTo(bytes, 4 * i);
		}
		using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
		{
			return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
		}
	}

	[Fact]
	public void TheSnapshot_GivesBackTheHeightsOfTheWindowBitForBit_WithTheirPlaceAndTheirChecksum()
	{
		ArraySource src = MKit.Sinusoid(60, 50, 0.5, 3.0, 2.0, 120.0);
		GridWindow win = new GridWindow(7, 5, 40, 30);
		byte[] data = SourceSnapshot.Encode(src, win, null, new[] { "aa", "bb" }, "Data credit: a survey of Utrecht");
		SnapshotSource snap = SourceSnapshot.Decode(data);
		Assert.Equal(40, snap.Info.Cols);
		Assert.Equal(30, snap.Info.Rows);
		Assert.Equal(src.Info.X(7), snap.Info.X0);
		Assert.Equal(src.Info.Y(5), snap.Info.Y0);
		Assert.Equal(src.Info.Dx, snap.Info.Dx);
		Assert.Equal(src.Info.Dy, snap.Info.Dy);
		Assert.Equal(src.Info.Horizontal, snap.Info.Horizontal);
		Assert.Equal(7, snap.OriginalCol0);
		Assert.Equal(5, snap.OriginalRow0);
		Assert.Contains("Data credit: a survey of Utrecht", snap.Credit);      // the stored text is the credit with a label in front
		float[] all = MKit.ReadAll(src);
		float[] expected = new float[40 * 30];
		for (int r = 0; r < 30; r++)
		{
			for (int c = 0; c < 40; c++)
			{
				expected[r * 40 + c] = all[(5 + r) * 60 + 7 + c];
			}
		}
		float[] got = MKit.ReadAll(snap);
		Assert.Equal(expected.Length, got.Length);
		for (int i = 0; i < got.Length; i++)
		{
			Assert.Equal(BitConverter.SingleToInt32Bits(expected[i]), BitConverter.SingleToInt32Bits(got[i]));
		}
		Assert.Equal(Sha256OfFloats(expected), snap.Sha256);
		// the same input, the same bytes; a smooth surface packs to well under half of its raw size
		Assert.Equal(data, SourceSnapshot.Encode(src, win, null, new[] { "aa", "bb" }, "Data credit: a survey of Utrecht"));
		SnapshotInfo info = SourceSnapshot.Describe(data);
		Assert.Equal(40L * 30 * 4, info.RawBytes);
		Assert.True(info.Ratio < 0.5, "ratio " + info.Ratio);
		Assert.Equal(snap.Sha256, info.Sha256);
	}

	[Fact]
	public void ASnapshotWithAnAreaMask_KeepsOnlyTheNodesInsideIt_AndNodataElsewhere()
	{
		ArraySource src = MKit.Plane(30, 30, 1.0, 0.1, 0.2, 40.0);
		Aoi circle = Aoi.Circle(src.Info.X(15), src.Info.Y(15), 6.0);
		SnapshotSource snap = SourceSnapshot.Decode(SourceSnapshot.Encode(src, src.Info.Full, circle));
		float[] z = MKit.ReadAll(snap);
		float[] all = MKit.ReadAll(src);
		int inside = 0;
		for (int r = 0; r < 30; r++)
		{
			for (int c = 0; c < 30; c++)
			{
				bool inCircle = (c - 15) * (c - 15) + (r - 15) * (r - 15) <= 36;
				if (inCircle)
				{
					inside++;
					Assert.Equal(all[r * 30 + c], z[r * 30 + c]);
				}
				else
				{
					Assert.Equal(snap.Info.NoData, z[r * 30 + c]);
				}
			}
		}
		Assert.InRange(inside, 100, 130);
	}

	[Fact]
	public void ADamagedOrCutSnapshot_IsRefused_E788_AndTheUserTextCarriesItInNumberedParts()
	{
		ArraySource src = MKit.Plane(40, 40, 1.0, 0.3, 0.1, 10.0);
		byte[] data = SourceSnapshot.Encode(src, src.Info.Full);
		Assert.Equal("E788", Assert.Throws<TerraException>(() => SourceSnapshot.Decode(data.Take(data.Length / 2).ToArray())).Msg.Code);
		byte[] wrongHeader = (byte[])data.Clone();
		wrongHeader[0] ^= 0xFF;
		Assert.Equal("E788", Assert.Throws<TerraException>(() => SourceSnapshot.Decode(wrongHeader)).Msg.Code);
		for (int k = data.Length - 40; k < data.Length - 20; k += 5)
		{
			byte[] bad = (byte[])data.Clone();
			bad[k] ^= 0x55;
			try
			{
				SnapshotSource ok = SourceSnapshot.Decode(bad);
				Assert.True(false, "a changed byte at " + k + " was not noticed: " + ok.Sha256);
			}
			catch (TerraException e)
			{
				Assert.Equal("E788", e.Msg.Code);
			}
			catch (Exception e) when (e is not Xunit.Sdk.XunitException)
			{
				Assert.Fail("a damaged snapshot must be refused cleanly, not " + e.GetType().Name);
			}
		}
		// the text that goes into the document: base64 in parts of at most the chunk
		var kv = SourceSnapshot.ToUserText(data, "terra.snapshot", 100);
		int parts = (SourceSnapshot.ToBase64(data).Length + 99) / 100;
		Assert.Equal(parts.ToString(), kv["terra.snapshot.count"]);
		Assert.Equal("TSNP1 base64", kv["terra.snapshot.format"]);
		Assert.Equal(parts + 2, kv.Count);
		Assert.All(kv.Where(p => p.Key.StartsWith("terra.snapshot.0")), p => Assert.True(p.Value.Length <= 100));
		Assert.Equal(data, SourceSnapshot.FromUserText(kv));
		var missing = new Dictionary<string, string>(kv);
		missing.Remove("terra.snapshot.0002");
		Assert.Equal("E788", Assert.Throws<TerraException>(() => SourceSnapshot.FromUserText(missing)).Msg.Code);
		Assert.Equal("E788", Assert.Throws<TerraException>(() => SourceSnapshot.FromUserText(new Dictionary<string, string>())).Msg.Code);
		Assert.Equal("E788", Assert.Throws<TerraException>(() => SourceSnapshot.FromBase64("not base64!")).Msg.Code);
	}
}
