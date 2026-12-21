using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.FixM;

/// <summary>
/// The documented results of the original 1.0.0 release (docs/recovered_1.0.0), asserted directly.
/// THE SAMPLE: docs/recovered_1.0.0/tutorial/E-1027_MNT_300m.tif is the ORIGINAL 1.0.0 SAMPLE, a 300 m crop of a real LiDAR HD elevation tile of a villa on a coast (Lambert-93, IGN69 heights).
/// It is a test and tutorial case, not a default place: nothing in the product assumes it or its country. The numbers below are the 1.0.0 release's own figures
/// (plan section 5.12, docs/recovered_1.0.0/PLAN_CONFLICTS.md C-1 and integration/net48.md).
/// The owner's own 14 full tiles of that programme are NOT in this repository (they are 55.9 million nodes of the owner's data), so the tile-level figure of the 1.0.0 audit (136,525 nodata nodes)
/// cannot be reproduced on them here; it is tested on a labelled synthetic replica of the same census in <see cref="TheNodataCensusReproducesThe1_0_0AuditFigures_OnASyntheticReplica"/>.
/// </summary>
public class Original100SampleTests : IDisposable
{
	private const string Sample = "docs/recovered_1.0.0/tutorial/E-1027_MNT_300m.tif";
	private static readonly double[] Area = { 1059242.0, 6305757.0, 1059342.0, 6305857.0 };   // the 100 m x 100 m area of the 1.0.0 tutorial

	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixm-e1027-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public Original100SampleTests() { Directory.CreateDirectory(_dir); }

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	private static string SamplePath() => Terra.Tests.Fix.SourceTree.Path_(Sample);

	private static PipelineResult Build(bool cleanWalls)
	{
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, SamplePath());
		TerraApi.SetRectangle(job, Area[0], Area[1], Area[2], Area[3]);
		string err = TerraApi.Set(job, "Surface.Mode=ExactGrid;Solid.Enabled=true;Solid.CleanWalls=" + (cleanWalls ? "true" : "false") + ";AcknowledgeAllWarnings=true;Style.ContourInterval=0");
		Assert.True(string.IsNullOrEmpty(err), err);
		return PipelineRunner.Run(job);
	}

	[Fact]
	public void TheSampleFile_IsTheOriginalCrop_601By601NodesOfHalfAMetre_AndItsBytesAreUnchanged()
	{
		string path = SamplePath();
		using SHA256 sha = SHA256.Create();
		string hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
		Assert.Equal("3ef0c204254a611fd5af091706bad9b2ead73df4df6c6a477faabeadcf410007", hash);
		using GeoTiffSource s = new GeoTiffSource(path);
		Assert.Equal(601, s.Info.Cols);
		Assert.Equal(601, s.Info.Rows);
		Assert.Equal(0.5, s.Info.Dx);
		Assert.Equal(-0.5, s.Info.Dy);
		Assert.Equal(1059141.0, s.Info.X0);
		Assert.Equal(6305957.0, s.Info.Y0);
		Assert.Equal("EPSG:2154", s.Info.Horizontal);
		string attribution = File.ReadAllText(Terra.Tests.Fix.SourceTree.Path_("docs/recovered_1.0.0/tutorial/ATTRIBUTION.txt"));
		Assert.Contains("Licence Ouverte", attribution);
		Assert.Contains("values are unchanged", attribution);
		// the copy inside the plug-in is the same file
		using SHA256 sha2 = SHA256.Create();
		Assert.Equal(hash, BitConverter.ToString(sha2.ComputeHash(File.ReadAllBytes(Terra.Tests.Fix.SourceTree.Path_("src/Terra.Plugin/Terra.Tutorial.E-1027_MNT_300m.tif")))).Replace("-", "").ToLowerInvariant());
	}

	[Fact]
	public void TheSampleAudit_ReportsTheDocumentedNumbers_NoNodata_AndTheElevationRange()
	{
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, SamplePath());
		string[] lines = TerraApi.Audit(job);
		Assert.Contains(lines, l => l.StartsWith("A-04 PASS", StringComparison.Ordinal) && l.Contains("0.500 m"));
		Assert.Contains(lines, l => l.StartsWith("A-11 PASS", StringComparison.Ordinal) && l.Contains("no nodata nodes"));
		Assert.Contains(lines, l => l.StartsWith("A-12 PASS", StringComparison.Ordinal) && l.Contains("min -0.36 m, max 118.01 m, mean 26.04 m"));
		Assert.Contains(lines, l => l.StartsWith("A-02 PASS", StringComparison.Ordinal) && l.Contains("EPSG:2154"));
	}

	[Fact]
	public void TheSampleSolid_WithOneWallQuadPerEdge_Has82398Faces_EulerTwo_TheDocumentedVolumeAndHash()
	{
		using PipelineResult res = Build(cleanWalls: false);
		ModelPart part = Assert.Single(res.Parts);
		VerificationReport v = part.Verification;
		Assert.Equal(82398, part.Triangles.Length / 3);                     // 80,000 top + 1,600 walls + 798 base: the plan's milestone solid
		Assert.Equal(41201, part.Vertices.Length / 3);                      // 40,401 nodes + 800 base vertices
		Assert.Equal(2, v.Topology.EulerCharacteristic);
		Assert.True(v.Topology.IsValidSolid);
		Assert.True(v.Verified, string.Join("; ", v.Guarantees.Where(g => g.Failed).Select(g => g.Id + " " + g.Detail)));
		Assert.Equal(199151.53137083226, v.VolumeMesh, 6);
		Assert.InRange(Math.Abs(v.VolumeMesh - 199151.53137083226) / 199151.53137083226, 0.0, 1e-12);
		Assert.Equal("c6866ad2d47d5b5518d7e21538a25a38d8c574ee21d4e961c7118413d3a13b3b", v.GeometryHash);
		Assert.StartsWith("c6866ad2d47d5b55", v.GeometryHash);
		Assert.Equal(0.0, v.Nodes.MaxAbs, 12);   // an exact grid reproduces every source node to the bit
		// the closed formula of C-1: faces = 2 * 200 * 200 + 3 * B - 2 with B = 800 boundary edges
		Assert.Equal(2 * 200 * 200 + 3 * 800 - 2, part.Triangles.Length / 3);
	}

	[Fact]
	public void TheSampleSolid_WithTheDefaultCleanWalls_Has80806Faces_TheSameVolume_AndTheDocumentedHash()
	{
		using PipelineResult clean = Build(cleanWalls: true);
		using PipelineResult raw = Build(cleanWalls: false);
		ModelPart part = Assert.Single(clean.Parts);
		VerificationReport v = part.Verification;
		Assert.Equal(80806, part.Triangles.Length / 3);                     // top + B + 2C - 2 = 80,000 + 800 + 8 - 2
		Assert.Equal(40405, part.Vertices.Length / 3);                      // 40,401 nodes + 4 base corners
		Assert.Equal(2, v.Topology.EulerCharacteristic);
		Assert.True(v.Verified);
		Assert.StartsWith("3a28da455502a211", v.GeometryHash);
		Assert.Equal("3a28da455502a211718658b9d787bdcf6a16c8309b54c4b67aa2fa3fcc4c6566", v.GeometryHash);
		// merging coplanar wall faces changes the triangles, never the shape: same volume to rounding
		Assert.InRange(Math.Abs(v.VolumeMesh - raw.Parts[0].Verification.VolumeMesh) / v.VolumeMesh, 0.0, 1e-12);
		Assert.InRange(Math.Abs(MKit.Area(part.Vertices, part.Triangles) - MKit.Area(raw.Parts[0].Vertices, raw.Parts[0].Triangles)) / v.VolumeMesh, 0.0, 1e-9);
		Assert.Equal(2 * 200 * 200 + 800 + 2 * 4 - 2, part.Triangles.Length / 3);
	}

	[Fact]
	public void TheTenGuaranteesOfTheSampleBuild_AreAllPassOrNotApplicable_WithTheSingleTileOnesNA()
	{
		using PipelineResult res = Build(cleanWalls: true);
		Dictionary<string, string> status = res.Parts[0].Verification.Guarantees.ToDictionary(g => g.Id, g => g.Status);
		foreach (string id in new[] { "AC-1", "AC-4", "AC-5", "AC-6", "AC-7", "AC-9", "AC-10" }) Assert.Equal("PASS", status[id]);
		Assert.Equal("NA", status["AC-2"]);   // one tile with no name or sidecar to cross-check
		Assert.Equal("NA", status["AC-3"]);   // one tile: no seams
		Assert.Contains(status["AC-8"], new[] { "INFO", "PASS" });
		Assert.DoesNotContain(status.Values, st => st == "FAIL");
	}

	[Fact]
	public void TheNodataCensusReproducesThe1_0_0AuditFigures_OnASyntheticReplica()
	{
		// SYNTHETIC REPLICA: the 1.0.0 audit of the owner's coastal tile read "136,525 nodes (3.41%), bounding box cols 1754-1999, rows 880-1999" (docs/recovered_1.0.0/AUDIT_OF_USER_ZIP.md).
		// That tile is not in the repository. Here a 2000 x 2000 tile with the same census is made up: a sea along the east edge, rows 880 to 1999, widths chosen so that the count is exactly 136,525.
		const int n = 2000;
		GridInfo info = new GridInfo(MKit.X0, MKit.YTop, 0.5, -0.5, n, n, MKit.NoData, MKit.Crs, "");
		float[] z = new float[n * n];
		for (int r = 0; r < n; r++)
		{
			int w = r < 880 ? 0 : (r >= 1000 && r <= 1551) ? 246 : (r == 1552) ? 166 : 1;
			for (int c = 0; c < n; c++) z[r * n + c] = c >= n - w ? MKit.NoData : (float)(10 + 0.01 * c + 0.005 * r);
		}
		Assert.Equal(136525, z.Count(v => v == MKit.NoData));
		string tif = Path.Combine(_dir, "coastal_replica_2000x2000.tif");
		GeoTiffWriter.Write(tif, new ArraySource(info, z), info.Full);
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, tif);
		string census = TerraApi.Audit(job).Single(l => l.StartsWith("A-11", StringComparison.Ordinal));
		Assert.StartsWith("A-11 WARN", census);
		Assert.Contains("136,525 nodes (3.41%), bounding box cols 1754-1999, rows 880-1999", census);
		Assert.Equal(136525.0 / (n * n) * 100.0, 3.413125, 6);   // the percentage printed is that count over the 4 million nodes
	}
}
