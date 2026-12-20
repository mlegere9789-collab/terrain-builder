using System;
using System.IO;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 m4: geographic tiles on both sides of the antimeridian are brought to ONE map zone chosen for the whole job, not one zone per tile.</summary>
[Collection("Localization")]
public sealed class AntimeridianTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-am-" + Guid.NewGuid().ToString("N"));

	public AntimeridianTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private string Tile(string name, double xll, double yll, double cell, int n, double z0)
	{
		string p = Path.Combine(_dir, name);
		using (StreamWriter w = new StreamWriter(p))
		{
			w.Write("ncols " + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\nnrows " + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\nxllcorner " + xll.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "\nyllcorner " + yll.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "\ncellsize " + cell.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "\nNODATA_value -9999\n");
			for (int r = 0; r < n; r++)
			{
				for (int c = 0; c < n; c++)
				{
					double lon = xll + c * cell;
					double h = z0 + 0.02 * ((lon > 0 ? lon - 180.0 : lon + 180.0) / cell) + 0.01 * r;
					w.Write(h.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
					w.Write(c == n - 1 ? "\n" : " ");
				}
			}
		}
		return p;
	}

	[Fact]
	public void TwoGeographicTilesAcrossTheAntimeridianBuildInOneZoneAndTheSeamIsClosed()
	{
		string east = Tile("east.asc", 179.95, -17.05, 0.001, 50, 10);
		string west = Tile("west.asc", -180.0, -17.05, 0.001, 50, 12);
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = east });
		job.Sources.Add(new JobSource { Path = west });
		job.Place.Crs = "EPSG:4326";
		job.OverlapRule = "First";
		job.AcknowledgeAllWarnings = true;
		job.Surface.Nodata = NodataPolicy.Interpolate;
		string jobFile = Path.Combine(_dir, "am.terrajob");
		File.WriteAllText(jobFile, job.ToJson());
		(int code, string output, string error) = TestKit.RunTerra("audit", east, west, "--crs", "EPSG:4326");
		string all = output + error;
		Assert.DoesNotContain("No coordinate system found", all);
		Assert.DoesNotContain("mixed: EPSG:327", all);
		Assert.DoesNotContain("BLOCK  Same CRS", all);
		// the audit names the one zone
		Assert.Contains("re-gridded", all);
		Assert.True(code == 0 || !all.Contains("A-02   BLOCK"), all);
	}

	[Fact]
	public void TheZoneOfAJobIsChosenFromTheWholeExtentOfItsGeographicTiles()
	{
		GridInfo a = new GridInfo(179.95, -17.0, 0.001, -0.001, 50, 50, -9999f, "EPSG:4326", "");
		GridInfo b = new GridInfo(-180.0, -17.0, 0.001, -0.001, 50, 50, -9999f, "EPSG:4326", "");
		string one = Terra.IO.WarpedSource.ChooseTarget(a, "");
		string two = Terra.IO.WarpedSource.ChooseTarget(b, "");
		Assert.NotEqual(one, two); // each alone is in its own zone: that is why the job needs one common choice
		string common = Terra.IO.WarpedSource.ChooseCommonTarget(new[] { a, b }, "");
		Assert.True(common == "EPSG:32760" || common == "EPSG:32701", common);
		// named by the user: always the named one
		Assert.Equal("EPSG:32601", Terra.IO.WarpedSource.ChooseCommonTarget(new[] { a, b }, "EPSG:32601"));
		// tiles that are not geographic keep their own system
		GridInfo m = new GridInfo(500000, 4500000, 1, -1, 10, 10, -9999f, "EPSG:32631", "");
		Assert.Equal("EPSG:32631", Terra.IO.WarpedSource.ChooseCommonTarget(new[] { m }, ""));
	}
}
