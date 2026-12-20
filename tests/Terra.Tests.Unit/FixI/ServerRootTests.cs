using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Terra.Core;
using Terra.Pipeline;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 m4: <c>terra serve --root R</c> answered 403 "The path '/tmp/terra-serve/..' is outside the allowed folder" to a build or verify that gave no outDir, a path the caller never gave. The server's own work folder is now
/// inside the root (or the operator's --work), only a folder the caller gives is checked, and /verify, which writes nothing, never asks for one. The flag is called --root everywhere (code, help, documents).
/// </summary>
public sealed class ServerRootTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixi-srv-" + Guid.NewGuid().ToString("N"));
	private readonly string _root;
	private readonly string _outside;

	public ServerRootTests()
	{
		_root = Path.Combine(_dir, "root");
		_outside = Path.Combine(_dir, "outside");
		Directory.CreateDirectory(_root);
		Directory.CreateDirectory(_outside);
	}

	public void Dispose()
	{
		if (Directory.Exists(_dir))
		{
			Directory.Delete(_dir, true);
		}
	}

	private string WriteJob()
	{
		string dem = Path.Combine(_root, "dem.asc");
		var sb = new StringBuilder();
		sb.Append("ncols 40\nnrows 40\nxllcorner 330000\nyllcorner 4200000\ncellsize 1\nNODATA_value -9999\n");
		for (int r = 0; r < 40; r++)
		{
			for (int c = 0; c < 40; c++)
			{
				double z = 40 + 5 * Math.Exp(-((c - 20) * (c - 20) + (r - 20) * (r - 20)) / 150.0);
				sb.Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(c == 39 ? "\n" : " ");
			}
		}
		File.WriteAllText(dem, sb.ToString());
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = dem });
		job.Place.Crs = "EPSG:32634";
		job.Aoi = Aoi.Rect(330005, 4200005, 330035, 4200035);
		job.AcknowledgeAllWarnings = true;
		string path = Path.Combine(_root, "athens.terrajob");
		File.WriteAllText(path, job.ToJson());
		return path;
	}

	private static (int status, string body) Post(TerraServer server, string path, string json)
	{
		using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
		using var req = new HttpRequestMessage(HttpMethod.Post, server.BaseUrl.TrimEnd('/') + path);
		req.Headers.Add("X-Terra-Token", server.Token);
		req.Content = new StringContent(json, Encoding.UTF8, "application/json");
		using HttpResponseMessage r = http.SendAsync(req).GetAwaiter().GetResult();
		return ((int)r.StatusCode, r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
	}

	[Theory]
	[InlineData("/build")]
	[InlineData("/verify")]
	public void ABuildOrVerifyWithoutOutDirIsNotRefusedForAPathTheCallerNeverGave(string endpoint)
	{
		string jobPath = WriteJob();
		// no --work: the server picks its own folder
		using TerraServer server = new TerraServer(0, "127.0.0.1", "tok-fixi", false, null, _root).Start();
		var body = new JsonObject { ["jobPath"] = jobPath };
		(int status, string text) = Post(server, endpoint, body.ToJsonString());
		Assert.True(status == 200, status + ": " + text);
		Assert.DoesNotContain("outside the allowed folder", text);
		// nothing was written outside the root by the server's choice of a folder
		Assert.Empty(Directory.GetFileSystemEntries(_outside));
	}

	[Fact]
	public void TheServersOwnWorkFolderLiesInsideTheRootWhenNoneIsGiven()
	{
		string jobPath = WriteJob();
		using TerraServer server = new TerraServer(0, "127.0.0.1", "tok-fixi", false, null, _root).Start();
		(int status, string text) = Post(server, "/build", new JsonObject { ["jobPath"] = jobPath }.ToJsonString());
		Assert.Equal(200, status);
		Assert.True(Directory.Exists(Path.Combine(_root, ".terra-serve")), "the work folder is a sub-folder of the root");
	}

	[Fact]
	public void AFolderTheCallerGivesIsStillCheckedAgainstTheRoot()
	{
		string jobPath = WriteJob();
		using TerraServer server = new TerraServer(0, "127.0.0.1", "tok-fixi", false, null, _root).Start();
		(int outsideStatus, string outsideText) = Post(server, "/build", new JsonObject { ["jobPath"] = jobPath, ["outDir"] = Path.Combine(_outside, "out") }.ToJsonString());
		Assert.Equal(403, outsideStatus);
		Assert.Contains("outside the allowed folder", outsideText);
		Assert.Empty(Directory.GetFileSystemEntries(_outside));
		(int insideStatus, string insideText) = Post(server, "/build", new JsonObject { ["jobPath"] = jobPath, ["outDir"] = Path.Combine(_root, "out") }.ToJsonString());
		Assert.True(insideStatus == 200, insideStatus + ": " + insideText);
	}

	[Fact]
	public void TheFlagIsCalledRootEverywhere()
	{
		string repo = AppContext.BaseDirectory;
		while (repo != null && !File.Exists(Path.Combine(repo, "Terrain.sln")))
		{
			repo = Path.GetDirectoryName(repo);
		}
		Assert.NotNull(repo);
		foreach (string rel in new[] { "src/Terra.Pipeline/Terra.Pipeline/ServerPaths.cs", "src/Terra.Pipeline/Terra.Pipeline/TerraServer.cs", "src/Terra.Cli/CliHelp.cs", "docs/traceability_expansion.json", "docs/recovered_1.0.0/integration/dataops.md" })
		{
			Assert.DoesNotContain("allowed-root", File.ReadAllText(Path.Combine(repo, rel)));
		}
		Assert.Contains("[--root dir]", File.ReadAllText(Path.Combine(repo, "src/Terra.Cli/CliHelp.cs")));
	}
}
