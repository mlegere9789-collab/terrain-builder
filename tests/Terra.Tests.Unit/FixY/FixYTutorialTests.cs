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

	[Fact]
	public void MeasureTheTutorials()
	{
		string all = "";
		foreach (string id in new[] { "SyntheticMetres", "SyntheticAlbers" })
		{
			long faces = TutorialFaces(id, out bool ok, out string hash);
			long off = TutorialFaces(id, out bool ok2, out string hash2, cleanWalls: false);
			all += "OFF " + off + " " + ok2 + "\n";
			all += "MEASURED " + id + " faces=" + faces.ToString(CultureInfo.InvariantCulture) + " verified=" + ok + " hash=" + hash + "\n";
		}
		throw new Exception(all);
	}

	[Fact]
	public void MeasureTheProbe()
	{
		ReaderProbeResult r = ReaderProbe.GeoTiff(SourceTree.Path_("src/Terra.Plugin/Terra.Tutorial.Synthetic_UTM35S_metres.tif"));
		throw new Exception("PROBE " + r.Ok + " " + r.Detail);
	}
}
