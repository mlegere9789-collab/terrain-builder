using System;
using System.IO;
using System.Linq;
using Terra.AnyPlace;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class PlaceMatrixTests
{
	internal static string RepoFile(params string[] parts)
	{
		string dir = AppContext.BaseDirectory;
		while (dir != null && !File.Exists(Path.Combine(dir, "Terrain.sln")))
		{
			dir = Path.GetDirectoryName(dir);
		}
		Assert.NotNull(dir);
		return Path.Combine(new[] { dir }.Concat(parts).ToArray());
	}

	[Fact]
	public void EveryPlaceOnTheListResolvesAndGetsAnAnswer()
	{
		var rows = PlaceMatrix.Rows();
		Assert.True(rows.Count >= 40);
		Assert.True(rows.Select(r => r.Country).Where(c => c.Length > 0).Distinct().Count() >= 25, "countries");
		foreach (var r in rows)
		{
			Assert.NotEmpty(r.Zone);
			Assert.StartsWith("EPSG:", r.Crs);
			if (r.Label.Contains("open ocean") || r.Label.Contains("North Pole"))
			{
				continue;
			}
			// every inhabited place gets at least a world-wide elevation source
			Assert.NotEqual("none listed", r.Elevation);
		}
		Assert.Contains(rows, r => r.Label.StartsWith("Valpara") && r.Elevation.StartsWith("cl-ciren-lidar"));
		Assert.Contains(ProviderRegistry.For(-33.0472, -71.6127, ProviderKind.Dem), p => p.Id == "xx-copernicus-glo30"); // the world-wide fallback is always behind it
		Assert.Contains(rows, r => r.Label.StartsWith("Nairobi") && r.Lidar.StartsWith("world: xx-opentopography-lidar"));
		Assert.Contains(rows, r => r.Label.StartsWith("Bern") && r.Elevation.StartsWith("ch-swisstopo-swissalti3d"));
		Assert.Contains(rows, r => r.Label.StartsWith("Utrecht") && r.Elevation.StartsWith("nl-pdok-ahn-dtm"));
		Assert.Contains(rows, r => r.Label.StartsWith("Bergen") && r.Zone == "32V");
		Assert.Contains(rows, r => r.Label.StartsWith("Longyearbyen") && r.Zone == "33X");
		Assert.Contains(rows, r => r.Label.StartsWith("Geographic North Pole") && r.Crs == "EPSG:5041");
		Assert.Contains(rows, r => r.Label.StartsWith("Amundsen") && r.Crs == "EPSG:5042"); Assert.Contains(rows, r => r.Label.StartsWith("McMurdo") && r.Crs == "EPSG:32758");
	}

	[Fact]
	public void DocumentIsUpToDate()
	{
		string path = RepoFile("docs", "ANYPLACE_COVERAGE.md");
		string expected = PlaceMatrix.ToMarkdown();
		if (Environment.GetEnvironmentVariable("TERRA_UPDATE_DOCS") == "1")
		{
			File.WriteAllText(path, expected, new System.Text.UTF8Encoding(false));
		}
		Assert.True(File.Exists(path), "docs/ANYPLACE_COVERAGE.md is missing; run with TERRA_UPDATE_DOCS=1");
		Assert.Equal(expected.Replace("\r\n", "\n"), File.ReadAllText(path).Replace("\r\n", "\n"));
	}
}
