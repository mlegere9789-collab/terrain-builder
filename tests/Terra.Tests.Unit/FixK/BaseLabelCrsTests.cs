using System.IO;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 M-1: the text engraved on the base of a printed model names the coordinate system of the job (it printed "L93", Lambert-93, for every place). These tests run the whole
/// pipeline from the command line on a tile in each system and read the label back from the log, the reports and the label drawing.
/// </summary>
[Collection("WorkingFolder")]
public sealed class BaseLabelCrsTests
{
	private static (int Code, string Out, string Err, string Dir) BuildWithLabels(string crs, double x0, double y0, string lang = null)
	{
		string dir = KTestKit.NewFolder("lab");
		KTestKit.WriteTile(dir, "tile.asc", x0, y0);
		File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText("tile.asc", crs, x0, y0));
		string[] args = lang == null
			? new[] { "build", "j.terrajob", "--out", "out", "--set", "Solid.Enabled=true", "--set", "Solid.Extras.Labels.Enabled=true", "--set", "Solid.Extras.Labels.SiteName=Test" }
			: new[] { "build", "j.terrajob", "--out", "out", "--set", "Solid.Enabled=true", "--set", "Solid.Extras.Labels.Enabled=true", "--set", "Solid.Extras.Labels.SiteName=Test", "--lang", lang };
		var r = KTestKit.RunTerra(dir, args);
		return (r.Code, r.Out, r.Err, dir);
	}

	[Theory]
	[InlineData("EPSG:32735", 420000.0, 7210000.0, "EPSG:32735")]    // UTM zone 35 south (the synthetic tutorial system)
	[InlineData("EPSG:28992", 155000.0, 463000.0, "EPSG:28992")]    // Amersfoort / RD New, around Utrecht
	[InlineData("EPSG:2056", 2600000.0, 1199000.0, "EPSG:2056")]    // Swiss LV95, around Bern
	[InlineData("EPSG:26986", 230000.0, 900000.0, "EPSG:26986")]    // a US state plane system (Massachusetts Mainland)
	public void TheEngravedCoordinateTextNamesTheCoordinateSystemOfTheJob(string crs, double x0, double y0, string expectedTag)
	{
		var r = BuildWithLabels(crs, x0, y0);
		try
		{
			Assert.True(r.Code == 0, r.Out + r.Err);
			string line = null;
			foreach (string l in r.Out.Split('\n'))
			{
				if (l.TrimStart().StartsWith("labels ", System.StringComparison.Ordinal)) { line = l; }
			}
			Assert.NotNull(line);
			Assert.Contains(" E ", line);
			Assert.Contains(" N ", line);
			Assert.EndsWith(expectedTag, line.Split('|')[line.Split('|').Length - 1].Split(';')[0].Trim());
			Assert.DoesNotContain("L93", r.Out);
			foreach (string f in Directory.GetFiles(Path.Combine(r.Dir, "out")))
			{
				if (f.EndsWith(".html", System.StringComparison.Ordinal) || f.EndsWith(".svg", System.StringComparison.Ordinal) || f.EndsWith(".json", System.StringComparison.Ordinal))
				{
					Assert.DoesNotContain("L93", File.ReadAllText(f));
				}
			}
		}
		finally { Directory.Delete(r.Dir, true); }
	}

	[Fact]
	public void ACustomCoordinateSystemIsNamedShortlyAndNeutrally()
	{
		var r = BuildWithLabels("+proj=utm +zone=18 +datum=WGS84 +units=m +no_defs", 580000.0, 4510000.0);
		try
		{
			Assert.True(r.Code == 0, r.Out + r.Err);
			Assert.DoesNotContain("L93", r.Out);
			string line = null;
			foreach (string l in r.Out.Split('\n'))
			{
				if (l.TrimStart().StartsWith("labels ", System.StringComparison.Ordinal)) { line = l; }
			}
			Assert.NotNull(line);
			string text = line.Split('|')[line.Split('|').Length - 1].Split(';')[0].Trim();
			// "E 580060.00 N 4510060.00 <name>": a name of at most 28 characters, never a country and never the PROJ text
			Assert.Matches(@"^E -?\d+\.\d\d N -?\d+\.\d\d \S.{0,27}$", text);
			Assert.DoesNotContain("+proj", text);
		}
		finally { Directory.Delete(r.Dir, true); }
	}

	[Fact]
	public void TheFrenchRunPrintsTheSameCoordinateSystemName()
	{
		var r = BuildWithLabels("EPSG:32735", 420000.0, 7210000.0, "fr");
		try
		{
			Assert.True(r.Code == 0, r.Out + r.Err);
			Assert.Contains("EPSG:32735", r.Out);
			Assert.DoesNotContain("L93", r.Out);
		}
		finally { Directory.Delete(r.Dir, true); }
	}
}
