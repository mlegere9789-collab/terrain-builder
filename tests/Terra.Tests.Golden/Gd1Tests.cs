using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Tests.FixM;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>
/// GD1 is the owner's 14 real LiDAR HD tiles. They are not in this repository, so the plan's tile-level tests (T-A11-GD1: 136,525 nodata nodes in tile 1061_6307; T-AC3-seams-GD1) cannot run here:
/// this class says so in code, runs the plan's GD1 tests that DO apply to the one real tile that is here (the 1.0.0 tutorial crop), and tests content detection (T-I02) on generated files with no extension.
/// </summary>
public class Gd1Tests : IDisposable
{
	private readonly GoldenKit _kit = new GoldenKit();

	public void Dispose() => _kit.Dispose();

	[Fact]
	public void TheOwnersFourteenTiles_AreNotInTheRepository_AndTheReadmeSaysSo()
	{
		string readme = File.ReadAllText(Terra.Tests.Fix.SourceTree.Path_("tests/Terra.Tests.Golden/README.md"));
		Assert.Contains("The 14 tiles are NOT in this repository", readme);
		Assert.False(Directory.Exists(Terra.Tests.Fix.SourceTree.Path_("tests/data/gd1")));
		Assert.Equal(new[] { "PROVENANCE.md", "autzen_trim.las" }, Directory.GetFiles(Terra.Tests.Fix.SourceTree.Path_("tests/data")).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray());   // no tile sits here under another name
	}

	[Fact]
	public void TheTutorialCrop_IsTheOnlyRealTile_AndItMeetsTheGd1Acceptance_AC1Exact_Euler2_OneBlock()
	{
		// the ORIGINAL 1.0.0 SAMPLE (docs/recovered_1.0.0/tutorial): a test case, not a default place
		string tif = Terra.Tests.Fix.SourceTree.Path_("docs/recovered_1.0.0/tutorial/E-1027_MNT_300m.tif");
		using PipelineResult r = GoldenKit.Build(new[] { tif }, new[] { 1059242.0, 6305757.0, 1059342.0, 6305857.0 }, GoldenKit.Exact + ";Solid.CleanWalls=false");
		GoldenKit.AssertAccepted(r, 0.0, "T-AC1-exact on the tutorial crop");
		Assert.Equal(82398, r.Parts[0].Triangles.Length / 3);
		Assert.StartsWith("c6866ad2d47d5b55", GoldenKit.Verification(r).GeometryHash);
	}

	[Fact]
	public void T_I02_FilesWithNoExtension_AreRecognisedByTheirContent()
	{
		ArraySource src = MKit.Plane(11, 11, 1.0, 0.125, 0, 100);
		string tif = _kit.Tif("data", src);
		string noext = Path.Combine(_kit.Dir, "tile_without_extension");
		File.Copy(tif, noext);
		Assert.Equal(FileKind.TiffLittle, FileDetect.DetectFile(noext));
		string asc = Path.Combine(_kit.Dir, "grid_no_extension");
		File.WriteAllText(asc, "ncols 3\nnrows 3\nxllcorner 0\nyllcorner 0\ncellsize 1\nNODATA_value -9999\n1 2 3\n4 5 6\n7 8 9\n");
		Assert.Equal(FileKind.EsriAscii, FileDetect.DetectFile(asc));
		string las = Path.Combine(_kit.Dir, "cloud_no_extension");
		File.Copy(Terra.Tests.Fix.SourceTree.Path_("tests/data/autzen_trim.las"), las);
		Assert.Equal(FileKind.Las, FileDetect.DetectFile(las));
		string junk = Path.Combine(_kit.Dir, "junk_no_extension");
		File.WriteAllBytes(junk, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });
		Assert.Equal(FileKind.Unknown, FileDetect.DetectFile(junk));
		// and the extensionless tile is usable as a source
		Job job = TerraApi.NewJob();
		TerraApi.AddSource(job, noext);
		Assert.Contains(TerraApi.Audit(job), l => l.StartsWith("A-01 PASS", StringComparison.Ordinal));
	}
}
