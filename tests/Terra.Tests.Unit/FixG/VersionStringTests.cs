using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>QC-2 F-09: every reader of the product version prints the one version (ProductVersion), never a literal 1.0.0 or 1.0.</summary>
[Collection("WorkingFolder")]
public sealed class VersionStringTests
{
	[Fact]
	public void ANewJobTheApiAndTheManualHeadingCarryTheProductVersion()
	{
		Assert.Equal(ProductVersion.Short, new Job().Plugin);
		Assert.Equal(ProductVersion.Short, Terra.Pipeline.TerraApi.Version);
		Assert.NotEqual("1.0.0", ProductVersion.Short);
		string dir = CliHarness.NewFolder("ver");
		try
		{
			var manual = CliHarness.Run(dir, "manual");
			Assert.Equal(0, manual.Code);
			Assert.Contains("Terrain Builder " + ProductVersion.Short, manual.Out);
			Assert.DoesNotContain("Terrain Builder 1.0.0", manual.Out);
			string jobFile = Path.Combine(dir, "new.terrajob");
			Terra.Pipeline.TerraApi.SaveJob(Terra.Pipeline.TerraApi.NewJob(), jobFile);
			Assert.Contains("\"Plugin\": \"" + ProductVersion.Short + "\"", File.ReadAllText(jobFile));
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheHttpUserAgentsCarryTheProductVersion()
	{
		Assert.Equal("TerrainBuilder/" + ProductVersion.Short + " (IGN LiDAR HD download assistant)", new Terra.IO.Download.IgnServiceOptions().UserAgent);
		Assert.StartsWith("TerrainBuilder/" + ProductVersion.Short + " ", new Terra.IO.Download.IgnImageryOptions().UserAgent);
		Assert.Equal("TerrainBuilder-Env/" + ProductVersion.Short, new Terra.Env.EnvClientOptions().UserAgent);
	}

	[Fact]
	public void NoSourceFileOfTheProductWritesALiteralOldVersionAsADefault()
	{
		// the three places the QC found (job default, API version, manual heading) and the user agents: none keeps a literal version
		string[] files = { "src/Terra.Core/Terra.Core/Job.cs", "src/Terra.Pipeline/Terra.Pipeline/TerraApi.cs", "src/Terra.Cli/OptionsCli.cs", "src/Terra.IO/Terra.IO.Download/IgnServiceOptions.cs", "src/Terra.IO/Terra.IO.Download/IgnImageryOptions.cs", "src/Terra.Env/Terra.Env/EnvClient.cs" };
		foreach (string f in files)
		{
			string text = File.ReadAllText(Path.Combine(Terra.Tests.Ux.RepoRoot.Path, f));
			Assert.False(Regex.IsMatch(text, "\"1\\.0\\.0\"|TerrainBuilder(-Env)?/1\\.0[ \"]"), f + " still names a literal old version");
		}
	}
}
