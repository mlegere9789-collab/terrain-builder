using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.FixY;

/// <summary>
/// The tutorial and the samples of the product hold only invented data (fix round Y): the face counts that the guides state are the ones the pipeline gives for the synthetic examples, and the self-test reads a synthetic tile.
/// </summary>
public sealed class FixYTutorialTests
{
	/// <summary>The faces of the solid that TerrainTutorial builds for one example (the same settings: exact grid, solid on, clean walls as the example says, every warning acknowledged).</summary>
	internal static long TutorialFaces(string id, out bool verified, out string hash, bool? cleanWalls = null)
	{
		TutorialEntry e = TutorialCatalog.Find(id);
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixy-tut-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		try
		{
			Job job = TerraApi.NewJob();
			TerraApi.AddSource(job, SourceTree.Path_("src/Terra.Plugin/" + e.EmbeddedName));
			TerraApi.SetRectangle(job, e.XMin, e.YMin, e.XMax, e.YMax);
			string err = TerraApi.Set(job, "Surface.Mode=ExactGrid;Solid.Enabled=true;Solid.CleanWalls=" + ((cleanWalls ?? e.CleanWalls) ? "true" : "false") + ";AcknowledgeAllWarnings=true");
			Assert.True(string.IsNullOrEmpty(err), err);
			BuildSummary s = TerraApi.Build(job, dir, "");
			verified = s.Verified;
			hash = s.GeometryHash;
			return s.Faces;
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, true);
			}
		}
	}

	[Theory]
	[InlineData("SyntheticMetres", 20004L, 20788L)]
	[InlineData("SyntheticAlbers", 16204L, 16908L)]
	public void TheSyntheticTutorialsVerifyAndGiveTheFaceCountsThatTheGuidesState(string id, long clean, long raw)
	{
		bool ok;
		string hash;
		Assert.Equal(clean, TutorialFaces(id, out ok, out hash));
		Assert.True(ok, id + " must verify");
		Assert.Equal(64, hash.Length);
		Assert.Equal(raw, TutorialFaces(id, out ok, out hash, cleanWalls: false));
		Assert.True(ok);
	}

	[Fact]
	public void TheSelfTestProbeReadsTheSyntheticTileAndKnowsItsChecksum()
	{
		ReaderProbeResult r = ReaderProbe.GeoTiff(SourceTree.Path_("src/Terra.Plugin/Terra.Tutorial.Synthetic_UTM35S_metres.tif"));
		Assert.True(r.Ok, r.Detail);
		Assert.Equal("92a9d0d298dfd3e092d4fe86348cbc77042b5e72b534a4c2ce0bba80537c0906", ReaderProbe.TutorialGridSha256);
		// the tile of the other example does not pass for it
		Assert.False(ReaderProbe.GeoTiff(SourceTree.Path_("src/Terra.Plugin/Terra.Tutorial.Synthetic_Albers_metres.tif")).Ok);
	}
}
