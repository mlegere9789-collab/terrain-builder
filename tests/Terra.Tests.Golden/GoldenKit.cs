using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Tests.FixM;
using Terra.Verify;
using Xunit;

namespace Terra.Tests.Golden;

/// <summary>
/// The golden datasets are generated, never stored: a dataset is a function of its parameters, so it can be regenerated bit for bit anywhere.
/// Grid coordinates are arbitrary metres in a UTM-like frame; no place is implied (EPSG:32631 is only a label for a metre grid).
/// </summary>
internal sealed class GoldenKit : IDisposable
{
	public const string Exact = "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0";
	public const double X0 = MKit.X0, YTop = MKit.YTop;

	public string Dir { get; } = Path.Combine(Path.GetTempPath(), "terra-golden-" + Guid.NewGuid().ToString("N").Substring(0, 8));

	public GoldenKit() { Directory.CreateDirectory(Dir); }

	public void Dispose()
	{
		try { Directory.Delete(Dir, true); } catch (IOException) { }
	}

	public string Tif(string name, ArraySource src, bool pixelIsArea = true)
	{
		string path = Path.Combine(Dir, name + ".tif");
		GeoTiffWriter.Write(path, src, src.Info.Full, pixelIsArea);
		return path;
	}

	/// <summary>A tile of the scene g(x, y) on its own lattice.</summary>
	public static ArraySource Tile(int cols, int rows, double step, double x0, double yTop, Func<double, double, double> g, Func<int, int, bool> hole = null, string crs = MKit.Crs) => MKit.Tile(cols, rows, step, x0, yTop, g, hole, crs);

	public static Job MakeJob(IEnumerable<string> sources, double[] rect, string settings)
	{
		Job job = TerraApi.NewJob();
		foreach (string s in sources) TerraApi.AddSource(job, s);
		TerraApi.SetRectangle(job, rect[0], rect[1], rect[2], rect[3]);
		string err = TerraApi.Set(job, settings);
		Assert.True(string.IsNullOrEmpty(err), err);
		return job;
	}

	public static PipelineResult Build(IEnumerable<string> sources, double[] rect, string settings) => PipelineRunner.Run(MakeJob(sources, rect, settings));

	/// <summary>The rectangle of a whole grid, as the job takes it.</summary>
	public static double[] Whole(ArraySource s) => new[] { s.Info.X0, s.Info.Y(s.Info.Rows - 1), s.Info.X(s.Info.Cols - 1), s.Info.Y0 };

	public static VerificationReport Verification(PipelineResult r) => Assert.Single(r.Parts).Verification;

	public static string Status(VerificationReport v, string id) => v.Guarantees.Single(g => g.Id == id).Status;

	public static string Why(VerificationReport v) => string.Join("; ", v.Guarantees.Where(g => g.Failed).Select(g => g.Id + " " + g.Detail));

	public static string Code(Action a)
	{
		try { a(); }
		catch (TerraException e) { return e.Msg.Code; }
		return "none";
	}

	/// <summary>The plan's acceptance for any solid built from a golden dataset: verified, every node exact (or within e), V - E + F = 2 for one block, independent volume within 1e-9.</summary>
	public static void AssertAccepted(PipelineResult r, double nodeTolerance, string what)
	{
		VerificationReport v = Verification(r);
		Assert.True(v.Verified, what + ": " + Why(v));
		Assert.True(v.Nodes.MaxAbs <= nodeTolerance + 1e-12, what + ": node difference " + v.Nodes.MaxAbs + " above " + nodeTolerance);
		Assert.True(v.Topology.IsValidSolid, what);
		Assert.Equal(2, v.Topology.EulerCharacteristic);
		Assert.True(v.VolumeRelDiff <= 1e-9, what + ": independent volume differs by " + v.VolumeRelDiff);
	}
}
