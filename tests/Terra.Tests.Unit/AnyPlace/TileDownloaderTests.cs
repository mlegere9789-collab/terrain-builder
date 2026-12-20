using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.AnyPlace;

public class TileDownloaderTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-dl-" + Guid.NewGuid().ToString("N"));

	public TileDownloaderTests()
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

	private sealed class FakeBlob : IBlobGet
	{
		public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
		public List<(string Url, long Resume)> Calls = new List<(string, long)>();
		public bool SupportsRange = true;
		public int FailFirst;
		public int Status = 200;
		public Action<int> OnCall;

		public async Task<BlobResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, long resumeFrom, Stream destination, CancellationToken ct)
		{
			Calls.Add((url.AbsoluteUri, resumeFrom));
			OnCall?.Invoke(Calls.Count);
			if (Calls.Count <= FailFirst)
			{
				return new BlobResult(503, -1);
			}
			if (Status != 200)
			{
				return new BlobResult(Status, -1);
			}
			byte[] data;
			if (!Files.TryGetValue(url.AbsoluteUri, out data))
			{
				return new BlobResult(404, -1);
			}
			if (resumeFrom > 0 && SupportsRange)
			{
				await destination.WriteAsync(data, (int)resumeFrom, data.Length - (int)resumeFrom, ct);
				return new BlobResult(206, data.Length);
			}
			await destination.WriteAsync(data, 0, data.Length, ct);
			return new BlobResult(200, data.Length);
		}
	}

	private static byte[] Data(int n, int seed = 1)
	{
		byte[] b = new byte[n];
		new Random(seed).NextBytes(b);
		return b;
	}

	private static string Sha(byte[] b)
	{
		using (SHA256 s = SHA256.Create())
		{
			return TileDownloader.Hex(s.ComputeHash(b));
		}
	}

	private DownloadSettings Settings(FakeBlob blob)
	{
		return new DownloadSettings { OnlineAllowed = true, Folder = _dir, Http = blob, MinIntervalSeconds = 0, Delay = (t, c) => Task.CompletedTask, RestrictHosts = false };
	}

	private static TileRef Tile(string url, byte[] data, bool publishSha = true, long size = long.MinValue, string provider = "ch-swisstopo-swissalti3d")
	{
		return new TileRef("t", url, provider, ProviderKind.Dem, null, size == long.MinValue ? data.Length : size, publishSha ? Sha(data) : "", "2025", "EPSG:2056");
	}

	[Fact]
	public async Task DownloadsVerifiesAndWritesProvenance()
	{
		byte[] d = Data(100000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/a/tile_1.tif"] = d;
		List<DownloadProgress> progress = new List<DownloadProgress>();
		DownloadSettings s = Settings(blob);
		s.OnProgress = progress.Add;
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/a/tile_1.tif", d) }, s);
		Assert.Single(r);
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal(Path.Combine(_dir, "tile_1.tif"), r[0].Path);
		Assert.Equal(d, File.ReadAllBytes(r[0].Path));
		Assert.False(File.Exists(r[0].Path + ".part"));
		ProvenanceFile pf = ProvenanceFile.TryRead(r[0].Path);
		Assert.NotNull(pf);
		Assert.Equal("ch-swisstopo-swissalti3d", pf.Provider);
		Assert.Contains("swisstopo", pf.Credit);
		Assert.Equal(Sha(d), pf.Sha256);
		Assert.True(pf.ChecksumPublished);
		Assert.Equal(100000, pf.Bytes);
		Assert.Equal(1, progress.Count);
		Assert.Equal(1, progress[0].Index);
		Assert.Equal("tile_1.tif", progress[0].File);
		Assert.Contains("swisstopo", ProvenanceFile.CreditFor(new[] { r[0].Path }));
	}

	[Fact]
	public async Task ChecksumMismatchDeletesTheFileAndSaysE1048()
	{
		byte[] d = Data(5000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/x.tif"] = Data(5000, 2); // a different file than the one published
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/x.tif", d) }, Settings(blob));
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Equal("E1048", r[0].Problem.Code);
		Assert.False(File.Exists(Path.Combine(_dir, "x.tif")));
		Assert.False(File.Exists(Path.Combine(_dir, "x.tif.part")));
		Assert.False(File.Exists(Path.Combine(_dir, "x.tif" + ProvenanceFile.Suffix)));
	}

	[Fact]
	public async Task SizeMismatchIsRefusedEvenWithoutAChecksum()
	{
		byte[] d = Data(5000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/y.tif"] = d;
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/y.tif", d, publishSha: false, size: 6000) }, Settings(blob));
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Equal("E1048", r[0].Problem.Code);
		Assert.False(File.Exists(Path.Combine(_dir, "y.tif")));
	}

	[Fact]
	public async Task WithoutAPublishedChecksumTheComputedOneIsRecorded()
	{
		byte[] d = Data(7000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/z.tif"] = d;
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/z.tif", d, publishSha: false, size: -1) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		ProvenanceFile pf = ProvenanceFile.TryRead(r[0].Path);
		Assert.False(pf.ChecksumPublished);
		Assert.Equal(Sha(d), pf.Sha256);
	}

	[Fact]
	public async Task AnInterruptedDownloadResumesFromThePartFile()
	{
		byte[] d = Data(200000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/big.laz"] = d;
		File.WriteAllBytes(Path.Combine(_dir, "big.laz.part"), d.Take(60000).ToArray());
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/big.laz", d) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal((("https://data.test/big.laz"), 60000L), blob.Calls[0]);
		Assert.Equal(d, File.ReadAllBytes(r[0].Path));
	}

	[Fact]
	public async Task AServerThatIgnoresRangeStillGivesTheRightFile()
	{
		byte[] d = Data(80000);
		FakeBlob blob = new FakeBlob { SupportsRange = false };
		blob.Files["https://data.test/r.tif"] = d;
		File.WriteAllBytes(Path.Combine(_dir, "r.tif.part"), d.Take(30000).ToArray());
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/r.tif", d) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal(d, File.ReadAllBytes(r[0].Path));
	}

	[Fact]
	public async Task AFileWeAlreadyHaveIsNotDownloadedAgain()
	{
		byte[] d = Data(3000);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/k.tif"] = d;
		await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/k.tif", d) }, Settings(blob));
		Assert.Single(blob.Calls);
		IReadOnlyList<DownloadOutcome> again = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/k.tif", d) }, Settings(blob));
		Assert.Single(blob.Calls);
		Assert.Equal(DownloadState.AlreadyHave, again[0].State);
		// a damaged copy is replaced
		File.WriteAllBytes(Path.Combine(_dir, "k.tif"), Data(3000, 9));
		IReadOnlyList<DownloadOutcome> fixedUp = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/k.tif", d) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, fixedUp[0].State);
		Assert.Equal(d, File.ReadAllBytes(Path.Combine(_dir, "k.tif")));
	}

	[Fact]
	public async Task NoConsentNoNetwork()
	{
		FakeBlob blob = new FakeBlob();
		DownloadSettings s = Settings(blob);
		s.OnlineAllowed = false;
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileDownloader.DownloadAsync(new[] { Tile("https://data.test/a.tif", Data(10)) }, s));
		Assert.Equal("W1044", ex.Msg.Code);
		Assert.Empty(blob.Calls);
	}

	[Fact]
	public async Task OnlyHttpsAddresses()
	{
		FakeBlob blob = new FakeBlob();
		TerraException ex = await Assert.ThrowsAsync<TerraException>(() => TileDownloader.DownloadAsync(new[] { Tile("http://data.test/a.tif", Data(10)) }, Settings(blob)));
		Assert.Equal("E1045", ex.Msg.Code);
		Assert.Empty(blob.Calls);
	}

	[Theory]
	[InlineData("https://data.test/../../etc/passwd", "passwd")]
	[InlineData("https://data.test/a%2F..%2Fb.tif", "a_2F.._2Fb.tif")]
	[InlineData("https://data.test/.hidden", "hidden")]
	[InlineData("https://data.test/ünï.tif", "ünï.tif")]
	public async Task FileNamesAreMadeSafe(string url, string expectedName)
	{
		FakeBlob blob = new FakeBlob();
		byte[] d = Data(100);
		blob.Files[new Uri(url).AbsoluteUri] = d;
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile(url, d) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal(_dir, Path.GetDirectoryName(r[0].Path));
		Assert.Equal(expectedName, Path.GetFileName(r[0].Path).Replace("%", "_").Length > 0 ? Path.GetFileName(r[0].Path) : "");
	}

	[Fact]
	public async Task NotFoundIsNotRetriedButServerErrorsAre()
	{
		FakeBlob nf = new FakeBlob();
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/none.tif", Data(10)) }, Settings(nf));
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Equal("E1045", r[0].Problem.Code);
		Assert.Single(nf.Calls);
		byte[] d = Data(500);
		FakeBlob flaky = new FakeBlob { FailFirst = 2 };
		flaky.Files["https://data.test/f.tif"] = d;
		IReadOnlyList<DownloadOutcome> r2 = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/f.tif", d) }, Settings(flaky));
		Assert.Equal(DownloadState.Downloaded, r2[0].State);
		Assert.Equal(3, flaky.Calls.Count);
		FakeBlob dead = new FakeBlob { FailFirst = 99 };
		IReadOnlyList<DownloadOutcome> r3 = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/g.tif", d) }, Settings(dead));
		Assert.Equal(DownloadState.Failed, r3[0].State);
		Assert.Equal(3, dead.Calls.Count);
	}

	[Fact]
	public async Task CancellationKeepsThePartFileAndMarksTheRestCancelled()
	{
		byte[] d = Data(1000);
		using (CancellationTokenSource cts = new CancellationTokenSource())
		{
			FakeBlob blob = new FakeBlob { OnCall = n => cts.Cancel() };
			blob.Files["https://data.test/c1.tif"] = d;
			blob.Files["https://data.test/c2.tif"] = d;
			IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/c1.tif", d), Tile("https://data.test/c2.tif", d) }, Settings(blob), cts.Token);
			Assert.Equal(2, r.Count);
			Assert.Equal(DownloadState.Cancelled, r[0].State); // cancelled while the first file was arriving: its .part stays for the next run
			Assert.Equal(DownloadState.Cancelled, r[1].State);
			Assert.Single(blob.Calls);
			Assert.True(File.Exists(Path.Combine(_dir, "c1.tif.part")));
			Assert.False(File.Exists(Path.Combine(_dir, "c1.tif")));
			Assert.False(File.Exists(Path.Combine(_dir, "c2.tif.part")));
		}
	}

	[Fact]
	public async Task RequestsAreSpacedOut()
	{
		List<double> waits = new List<double>();
		DateTime t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		byte[] d = Data(50);
		FakeBlob blob = new FakeBlob();
		blob.Files["https://data.test/p1.tif"] = d;
		blob.Files["https://data.test/p2.tif"] = d;
		DownloadSettings s = Settings(blob);
		s.MinIntervalSeconds = 2.0;
		s.Now = () => t;
		s.Delay = (w, c) => { waits.Add(w.TotalSeconds); t = t.Add(w); return Task.CompletedTask; };
		await TileDownloader.DownloadAsync(new[] { Tile("https://data.test/p1.tif", d), Tile("https://data.test/p2.tif", d) }, s);
		Assert.Equal(new[] { 2.0 }, waits.ToArray());
	}

	[Fact]
	public void ProvenanceCreditsAreJoinedWithoutRepeats()
	{
		string a = Path.Combine(_dir, "a.tif");
		string b = Path.Combine(_dir, "b.tif");
		string c = Path.Combine(_dir, "c.tif");
		new ProvenanceFile { Credit = "Credit A", RecordChecked = "2026-12-20 ok" }.Write(a);
		new ProvenanceFile { Credit = "Credit A", RecordChecked = "2026-12-20 ok" }.Write(b);
		new ProvenanceFile { Credit = "Credit B", RecordChecked = "2026-12-20 ok" }.Write(c);
		Assert.Equal("Credit A; Credit B", ProvenanceFile.CreditFor(new[] { a, b, c }));
		Assert.Equal("", ProvenanceFile.CreditFor(new[] { Path.Combine(_dir, "none.tif") }));
		File.WriteAllText(ProvenanceFile.PathFor(a), "not json");
		Assert.Null(ProvenanceFile.TryRead(a));
	}

	[Fact]
	public async Task ThePipelineTakesItsCreditFromTheRecordBesideTheFile()
	{
		string p = NoCountryDefaultsTests.WriteTile(_dir, "swiss_like.tif", "EPSG:2056", 2600000, 1199000);
		new ProvenanceFile { Provider = "ch-swisstopo-swissalti3d", Credit = "Source: Federal Office of Topography swisstopo (swissALTI3D)", RecordChecked = "2026-12-20 items answered" }.Write(p);
		Job job = Terra.Pipeline.TerraApi.NewJob();
		Terra.Pipeline.TerraApi.AddSource(job, p);
		Terra.Pipeline.TerraApi.SetRectangle(job, 2600010, 1199010, 2600050, 1199050);
		job.Verify.OpenReport = false;
		job.Solid.Enabled = false;
		job.AcknowledgeAllWarnings = true;
		using (Terra.Pipeline.PipelineResult res = Terra.Pipeline.PipelineRunner.Run(job))
		{
			Assert.Equal("Source: Federal Office of Topography swisstopo (swissALTI3D)", res.Job.Verify.EffectiveAttribution());
			Assert.Equal("Source: Federal Office of Topography swisstopo (swissALTI3D)", res.Audit.Attribution);
			Assert.Contains(res.Audit.Items, i => i.Id == "A-16" && i.Status == "INFO");
		}
	}
}
