using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Env;
using Terra.Geodesy;
using Terra.Tests.AnyPlace;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Residuals;

/// <summary>Tests that change the environment of the process (the folders the operating system hands out) must not run beside other tests.</summary>
[CollectionDefinition("ProcessEnvironment", DisableParallelization = true)]
public sealed class ProcessEnvironmentCollection
{
}

/// <summary>
/// R9: what the finder and the site report keep for later (answers, listings, catalogues) lives in the profile of the user, never in the shared temporary folder (%TEMP%), where any cleaner
/// or other program can delete or read it. The tests change the folders the operating system hands out for the length of one test and look at where the files really go.
/// </summary>
[Collection("ProcessEnvironment")]
public sealed class CacheLocationTests
{
	private static string NewDir(string label)
	{
		string d = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "terra-res-" + label + "-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	private static bool IsUnder(string path, string root)
	{
		string p = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		string r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		return p.StartsWith(r, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
	}

	[Fact]
	public void TheDefaultFolderOfTheFinderAndOfTheSiteReportAreInTheUserProfile()
	{
		string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		Assert.False(string.IsNullOrEmpty(local));
		Assert.Equal(Path.Combine(local, "TerrainBuilder", "finder-cache"), SelectionContext.DefaultCacheFolder());
		Assert.Equal(Path.Combine(local, "TerrainBuilder", "envcache"), EnvCache.DefaultFolder());
		// the command uses the default folder, not a folder of its own making
		string providers = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/TerrainProviders.cs");
		Assert.Contains("SelectionContext.DefaultCacheFolder()", providers);
		Assert.DoesNotContain("GetTempPath", providers);
	}

	[Fact]
	public void TheFinderNeverFallsBackToTheTemporaryFolder_andTheSiteReportOnlyWhenThereIsNoProfileAtAll()
	{
		// the finder: no mention of the temporary folder anywhere in the project
		foreach (string f in SourceTree.Files("src/Terra.AnyPlace"))
		{
			Assert.DoesNotContain("GetTempPath", File.ReadAllText(f));
		}
		// the site report: the temporary folder is named once, in the branch that is taken only when the system has no per-user data folder
		string env = SourceTree.Read("src/Terra.Env/Terra.Env/EnvCache.cs");
		int open = env.IndexOf("public static string DefaultFolder()", StringComparison.Ordinal);
		string body = env.Substring(open, env.IndexOf("Normalize(string url)", open, StringComparison.Ordinal) - open);
		Assert.Equal(1, body.Split(new[] { "GetTempPath" }, StringSplitOptions.None).Length - 1);
		Assert.True(body.IndexOf("IsNullOrEmpty(baseDir)", StringComparison.Ordinal) < body.IndexOf("GetTempPath", StringComparison.Ordinal));
		Assert.Contains("LocalApplicationData", body.Substring(0, body.IndexOf("IsNullOrEmpty(baseDir)", StringComparison.Ordinal)));
	}

	private static FakeHttp NzHttp()
	{
		const string root = "https://nz-elevation.s3.ap-southeast-2.amazonaws.com/";
		return new FakeHttp().When(u => u.StartsWith(root, StringComparison.Ordinal), u =>
		{
			string rel = u.Substring(root.Length);
			try
			{
				return Fx.Text("nz/" + (rel == "catalog.json" ? "catalog.json" : rel));
			}
			catch (InvalidOperationException)
			{
				return null;
			}
		});
	}

	[Fact]
	public async Task AFinderSearchWritesItsAnswersToTheProfileFolderAndNothingToTheTemporaryFolder()
	{
		if (OperatingSystem.IsWindows())
		{
			return; // the folders are redirected through the XDG_DATA_HOME and TMPDIR variables; the Windows paths are covered by the structure tests above
		}
		string home = NewDir("home");
		string temp = NewDir("temp");
		string oldXdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
		string oldTmp = Environment.GetEnvironmentVariable("TMPDIR");
		try
		{
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", home);
			Environment.SetEnvironmentVariable("TMPDIR", temp);
			Assert.True(IsUnder(Path.GetTempPath(), temp), "the test could not redirect the temporary folder");
			string cache = SelectionContext.DefaultCacheFolder();
			Assert.True(IsUnder(cache, home), cache);
			Assert.False(IsUnder(cache, temp), cache);
			FakeHttp http = NzHttp();
			SelectionContext ctx = Fx.Online(http);
			ctx.CacheDir = cache;
			TileSelection a = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), GeoBox.Around(-36.20, 174.44, 300, 300), ctx);
			Assert.NotEmpty(a.Tiles);
			Assert.True(http.Requested.Count >= 3);
			// the answers are in the profile folder, each with its checksum file ...
			string[] kept = Directory.GetFiles(cache, "*.txt");
			Assert.True(kept.Length >= 3, "cached answers: " + kept.Length);
			Assert.All(kept, f => Assert.True(File.Exists(f + ".sha256"), f));
			// ... and the temporary folder holds nothing at all
			Assert.Empty(Directory.GetFileSystemEntries(temp, "*", SearchOption.AllDirectories));
			// a second search is answered from the profile folder without a request
			FakeHttp again = NzHttp();
			SelectionContext ctx2 = Fx.Online(again);
			ctx2.CacheDir = SelectionContext.DefaultCacheFolder();
			TileSelection b = await TileSelector.SelectAsync(Fx.P("nz-linz-elevation"), GeoBox.Around(-36.20, 174.44, 300, 300), ctx2);
			Assert.Empty(again.Requested);
			Assert.Equal(a.Tiles.Select(t => t.Url), b.Tiles.Select(t => t.Url));
			Assert.Empty(Directory.GetFileSystemEntries(temp, "*", SearchOption.AllDirectories));
		}
		finally
		{
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", oldXdg);
			Environment.SetEnvironmentVariable("TMPDIR", oldTmp);
			Directory.Delete(home, true);
			Directory.Delete(temp, true);
		}
	}

	[Fact]
	public void TheSiteReportCacheWritesToTheProfileFolderAndNothingToTheTemporaryFolder()
	{
		if (OperatingSystem.IsWindows())
		{
			return;
		}
		string home = NewDir("home");
		string temp = NewDir("temp");
		string oldXdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
		string oldTmp = Environment.GetEnvironmentVariable("TMPDIR");
		try
		{
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", home);
			Environment.SetEnvironmentVariable("TMPDIR", temp);
			EnvCache cache = new EnvCache(null); // no folder chosen: the default
			Assert.True(IsUnder(cache.Folder, home), cache.Folder);
			cache.Put(new EnvCacheEntry { ProviderId = "p", Url = "https://api.open-meteo.com/v1/forecast?latitude=1&longitude=2", Body = "{\"a\":1}", RetrievedUtc = "2026-12-01T10:00:00Z" });
			Assert.Equal(1, cache.Count());
			Assert.NotEmpty(Directory.GetFileSystemEntries(home, "*", SearchOption.AllDirectories));
			Assert.Empty(Directory.GetFileSystemEntries(temp, "*", SearchOption.AllDirectories));
		}
		finally
		{
			Environment.SetEnvironmentVariable("XDG_DATA_HOME", oldXdg);
			Environment.SetEnvironmentVariable("TMPDIR", oldTmp);
			Directory.Delete(home, true);
			Directory.Delete(temp, true);
		}
	}
}
