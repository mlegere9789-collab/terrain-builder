using System;
using System.Globalization;
using System.IO;
using System.Text;
using Xunit;

namespace Terra.Tests.FixF;

/// <summary>QC-3 M4: terra points never assumes a coordinate system (no Lambert-93, no IGN69): a file that states none needs --crs, or the command refuses with E1151 in English and French and exit code 2.</summary>
[Xunit.Collection("Localization")]
public sealed class PointsCliTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixf-pts-" + Guid.NewGuid().ToString("N"));

	public PointsCliTests()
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

	private string XyzFile(string name, double x0, double y0)
	{
		var sb = new StringBuilder();
		var rnd = new Random(7);
		for (int i = 0; i < 400; i++)
		{
			sb.Append((x0 + rnd.NextDouble() * 100).ToString("0.00", CultureInfo.InvariantCulture)).Append(' ');
			sb.Append((y0 + rnd.NextDouble() * 100).ToString("0.00", CultureInfo.InvariantCulture)).Append(' ');
			sb.Append((20 + rnd.NextDouble()).ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
		}
		string p = Path.Combine(_dir, name);
		File.WriteAllText(p, sb.ToString());
		return p;
	}

	[Theory]
	[InlineData(500000.0, 4500000.0)]
	[InlineData(240000.0, 5800000.0)]
	[InlineData(1500000.0, 500000.0)]
	public void AFileWithoutACoordinateSystemIsRefusedAndNoFrenchSystemIsNamed(double x0, double y0)
	{
		string f = XyzFile("p.xyz", x0, y0);
		(int code, string output, string error) = TestKit.RunTerra("points", f);
		Assert.Equal(2, code);
		string all = output + error;
		Assert.DoesNotContain("2154", all);
		Assert.DoesNotContain("5720", all);
		Assert.DoesNotContain("IGN69", all);
		Assert.Contains("E1151", all);
		Assert.Contains("--crs", all);
		Assert.Contains("p.xyz", all);
	}

	[Fact]
	public void TheRefusalIsInFrenchToo()
	{
		string f = XyzFile("q.xyz", 500000, 4500000);
		(int code, string output, string error) = TestKit.RunTerra(true, "points", f);
		Assert.Equal(2, code);
		Assert.Contains("E1151", output + error);
		Assert.Contains("système de coordonnées", output + error);
		Assert.Contains("BLOCAGE", output + error);
	}

	[Fact]
	public void TheNamedSystemIsUsedAndSaidSoNotCalledAnAssumption()
	{
		string f = XyzFile("r.xyz", 500000, 4500000);
		(int code, string output, string error) = TestKit.RunTerra("points", f, "--crs", "EPSG:32615");
		Assert.True(code == 0, code + "\n" + output + "\n" + error);
		Assert.Contains("CRS EPSG:32615", output);
		Assert.Contains("named by you", output);
		Assert.DoesNotContain("assumed", output);
		Assert.DoesNotContain("2154", output);
		// the same through the setting
		(int code2, string output2, string error2) = TestKit.RunTerra("points", f, "--set", "Place.Crs=EPSG:32615");
		Assert.True(code2 == 0, output2 + error2);
		Assert.Contains("CRS EPSG:32615", output2);
	}

	[Fact]
	public void ALasFileWithItsOwnSystemNeedsNoOption()
	{
		string las = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("tests", "data", "autzen_trim.las");
		(int code, string output, string error) = TestKit.RunTerra("points", las);
		Assert.DoesNotContain("2154", output + error);
		Assert.DoesNotContain("assumed", output);
		// the file carries its system as WKT text without an EPSG code: since the QC-2 F-05 fix the text is matched to the registry (Oregon, feet, EPSG:2994, converted to metres), never assumed and never reported as missing
		Assert.Equal(0, code);
		Assert.Contains("EPSG:2994", output);
		Assert.DoesNotContain("E1151", output + error);
	}
}
