using System.IO;
using Terra.IO;
using Xunit;

namespace Terra.Tests.Neutral;

/// <summary>
/// The differential suite found two defaults of 1.0.0 that name the French systems (EPSG:5720 for the vertical system of an XYZ lattice, EPSG:2154 / EPSG:5720 for the description of a raster in the file list):
/// a lattice or a raster without a stated system must not be given one, whatever place it comes from.
/// </summary>
public class NoCountryDefaultInIoTests
{
	[Fact]
	public void AnXyzLatticeHasNoVerticalSystemUntilTheJobOrTheFileSaysOne()
	{
		Assert.Equal("", new XyzOptions().Vertical);
		Assert.Equal("", new XyzOptions().Horizontal);
	}

	[Fact]
	public void TheFileListDescriptionOfARasterNamesNoCoordinateSystem()
	{
		string root = Terra.Tests.AnyPlace.PlaceMatrixTests.RepoFile("src", "Terra.IO", "Terra.IO", "RasterOpener.cs");
		string text = File.ReadAllText(root);
		int at = text.IndexOf("public static string Describe(", System.StringComparison.Ordinal);
		Assert.True(at > 0);
		string body = text.Substring(at, text.IndexOf("public static string Name(", at, System.StringComparison.Ordinal) - at);
		Assert.DoesNotContain("EPSG:", body);
		Assert.Contains("probeOnly: true", body);
	}
}
