using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Terra.AnyPlace;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixA;

/// <summary>AUD-3 B1, m3, m4, m7: unique file names, honest "already have", size and space limits, hosts and redirects, keys.</summary>
public class FixDownloadTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixa-" + Guid.NewGuid().ToString("N"));

	public FixDownloadTests()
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

	private sealed class Blob : IBlobGet
	{
		public List<string> Calls = new List<string>();
		public Func<string, byte[]> Body = u => new byte[10];

		public async Task<BlobResult> GetAsync(Uri url, IReadOnlyDictionary<string, string> headers, long resumeFrom, Stream destination, CancellationToken ct)
		{
			Calls.Add(url.AbsoluteUri);
			byte[] b = Body(url.AbsoluteUri);
			await destination.WriteAsync(b, 0, b.Length, ct);
			return new BlobResult(200, b.Length);
		}
	}

	private DownloadSettings Settings(IBlobGet blob)
	{
		return new DownloadSettings { OnlineAllowed = true, Folder = _dir, Http = blob, MinIntervalSeconds = 0, Delay = (t, c) => Task.CompletedTask, RestrictHosts = false };
	}

	private static byte[] Bytes(string s)
	{
		return System.Text.Encoding.UTF8.GetBytes(s);
	}

	[Fact]
	public async Task MapTilesOfOneAreaAllGetTheirOwnFileAndAreAllDownloaded()
	{
		// the AUD-3 B1 repro: the Kyoto box on the GSI elevation map tiles
		Provider p = ProviderRegistry.ById("jp-gsi-dem");
		TileSelection sel = await TileSelector.SelectAsync(p, new GeoBox(135.70, 34.95, 135.82, 35.05), new SelectionContext { OnlineAllowed = false }, default(CancellationToken), ProviderKind.Dem);
		Assert.True(sel.Tiles.Count > 20, "tiles " + sel.Tiles.Count);
		// the old name (last address segment) collided: far fewer names than tiles
		Assert.True(sel.Tiles.Select(t => t.FileName).Distinct().Count() < sel.Tiles.Count / 2);
		Assert.Equal(sel.Tiles.Count, sel.Tiles.Select(TileDownloader.StoreName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
		Blob blob = new Blob { Body = u => Bytes(u) };
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(sel.Tiles, Settings(blob));
		Assert.All(r, o => Assert.Equal(DownloadState.Downloaded, o.State));
		Assert.Equal(sel.Tiles.Count, blob.Calls.Count);
		Assert.Equal(sel.Tiles.Count, Directory.GetFiles(_dir, "*.png").Length);
		// a second run finds every tile there, from the record that names the same address
		IReadOnlyList<DownloadOutcome> again = await TileDownloader.DownloadAsync(sel.Tiles, Settings(blob));
		Assert.All(again, o => Assert.Equal(DownloadState.AlreadyHave, o.State));
		Assert.Equal(sel.Tiles.Count, blob.Calls.Count);
	}

	[Fact]
	public async Task TwoAddressesWithTheSameLastSegmentKeepBothFiles()
	{
		TileRef a = new TileRef("a", "https://data.test/survey1/tile.tif", "x", ProviderKind.Dem, null);
		TileRef b = new TileRef("b", "https://data.test/survey2/tile.tif", "x", ProviderKind.Dem, null);
		Blob blob = new Blob { Body = u => Bytes(u) };
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { a, b }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal(DownloadState.Downloaded, r[1].State);
		Assert.NotEqual(r[0].Path, r[1].Path);
		Assert.Equal(Bytes(a.Url), File.ReadAllBytes(r[0].Path));
		Assert.Equal(Bytes(b.Url), File.ReadAllBytes(r[1].Path));
		// and in a later run each is recognised by its own address
		IReadOnlyList<DownloadOutcome> again = await TileDownloader.DownloadAsync(new[] { b, a }, Settings(blob));
		Assert.All(again, o => Assert.Equal(DownloadState.AlreadyHave, o.State));
		Assert.Equal(2, blob.Calls.Count);
	}

	[Fact]
	public async Task AFileOfAnotherAddressIsNeverTakenForThisOne()
	{
		File.WriteAllBytes(Path.Combine(_dir, "t.tif"), Bytes("somebody else's file"));
		new ProvenanceFile { Provider = "x", Url = "https://other.test/t.tif", Sha256 = "00" }.Write(Path.Combine(_dir, "t.tif"));
		Blob blob = new Blob { Body = u => Bytes("mine") };
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { new TileRef("t", "https://data.test/t.tif", "x", ProviderKind.Dem, null) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Single(blob.Calls);
		Assert.Equal(Bytes("somebody else's file"), File.ReadAllBytes(Path.Combine(_dir, "t.tif")));
		Assert.Equal(Bytes("mine"), File.ReadAllBytes(r[0].Path));
	}

	[Fact]
	public async Task AFileWithTheRightAddressButADifferentHashIsDownloadedAgain()
	{
		Blob blob = new Blob { Body = u => Bytes("first") };
		string url = "https://data.test/h.tif";
		await TileDownloader.DownloadAsync(new[] { new TileRef("h", url, "x", ProviderKind.Dem, null) }, Settings(blob));
		File.WriteAllBytes(Path.Combine(_dir, "h.tif"), Bytes("damaged!"));
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { new TileRef("h", url, "x", ProviderKind.Dem, null) }, Settings(blob));
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Equal(2, blob.Calls.Count);
		Assert.Equal(Bytes("first"), File.ReadAllBytes(Path.Combine(_dir, "h.tif")));
	}

	[Theory]
	[InlineData("https://data.test/con.tif")]
	[InlineData("https://data.test/NUL")]
	[InlineData("https://data.test/com1.txt")]
	public void WindowsDeviceNamesAreNotUsedAsFileNames(string url)
	{
		string name = TileDownloader.SafeName(new TileRef("t", url, "x", ProviderKind.Dem, null).FileName);
		Assert.StartsWith("_", name);
	}

	[Fact]
	public async Task AnAnswerLargerThanAnnouncedIsStoppedAndNothingIsKept()
	{
		Blob blob = new Blob { Body = u => new byte[5 * 1024 * 1024] };
		DownloadSettings s = Settings(blob);
		s.SlackBytes = 1000;
		TileRef t = new TileRef("big", "https://data.test/big.laz", "x", ProviderKind.Lidar, null, 2000);
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { t }, s);
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Equal("E1045", r[0].Problem.Code);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task NoFreeSpaceMeansNoRequestAndNoFile()
	{
		Blob blob = new Blob();
		DownloadSettings s = Settings(blob);
		long asked = -1;
		s.HasSpace = (need, folder) =>
		{
			asked = need;
			return false;
		};
		TileRef t = new TileRef("t", "https://data.test/t.tif", "x", ProviderKind.Dem, null, 5000);
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { t }, s);
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.True(asked >= 5000);
		Assert.Empty(blob.Calls);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task TheDiskFillingUpWhileWritingStopsTheDownload()
	{
		Blob blob = new Blob { Body = u => new byte[80 * 1024 * 1024] };
		DownloadSettings s = Settings(blob);
		int calls = 0;
		s.HasSpace = (need, folder) => ++calls < 2; // the first check passes, the check at 64 MB fails
		TileRef t = new TileRef("t", "https://data.test/t.laz", "x", ProviderKind.Lidar, null);
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { t }, s);
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task ATileOnAHostTheProviderDoesNotNameIsRefused()
	{
		Blob blob = new Blob();
		DownloadSettings s = Settings(blob);
		s.RestrictHosts = true;
		Provider swiss = ProviderRegistry.ById("ch-swisstopo-swissalti3d");
		Assert.NotNull(swiss);
		TileRef evil = new TileRef("t", "https://attacker.example/t.tif", swiss.Id, ProviderKind.Dem, null);
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(new[] { evil }, s);
		Assert.Equal(DownloadState.Failed, r[0].State);
		Assert.Empty(blob.Calls);
		// the provider's own host and common open-data storage are fine
		Assert.True(ProviderHosts.IsAllowedFor(swiss, new Uri(swiss.Endpoint.Replace("{", "").Replace("}", "")).Host));
		Assert.True(ProviderHosts.IsAllowedFor(swiss, "some-bucket.s3.eu-central-1.amazonaws.com"));
		Assert.False(ProviderHosts.IsAllowedFor(swiss, "attacker.example"));
	}

	[Fact]
	public void RedirectsOnlyGoToHttpsAndToKnownSites()
	{
		Uri from = new Uri("https://data.example.org/a");
		Assert.True(ProviderHosts.RedirectAllowed(from, new Uri("https://files.example.org/a")));
		Assert.False(ProviderHosts.RedirectAllowed(from, new Uri("http://data.example.org/a")));
		Assert.False(ProviderHosts.RedirectAllowed(from, new Uri("https://attacker.example/a")));
		Assert.True(ProviderHosts.RedirectAllowed(from, new Uri("https://x.s3.amazonaws.com/a")));
		Assert.True(ProviderHosts.RedirectAllowed(new Uri("https://x.co.uk/"), new Uri("https://y.x.co.uk/")));
		Assert.False(ProviderHosts.RedirectAllowed(new Uri("https://x.co.uk/"), new Uri("https://y.co.uk/")));
	}

	private sealed class Handler : HttpMessageHandler
	{
		public Func<HttpRequestMessage, HttpResponseMessage> Respond;
		public List<string> Seen = new List<string>();

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Seen.Add(request.RequestUri.AbsoluteUri);
			return Task.FromResult(Respond(request));
		}
	}

	private static HttpResponseMessage Redirect(string to)
	{
		HttpResponseMessage m = new HttpResponseMessage(HttpStatusCode.Found);
		m.Headers.Location = new Uri(to);
		return m;
	}

	[Fact]
	public async Task TheBlobClientDoesNotFollowARedirectToAnotherSiteOrToHttp()
	{
		NetworkGate.SetOnlineDataSource(() => true); // the client is injected here, so the gate is not asked; this keeps the test independent
		Handler h = new Handler { Respond = r => r.RequestUri.Host == "data.example.org" ? Redirect("https://attacker.example/x") : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[3]) } };
		HttpBlobGet get = new HttpBlobGet(new HttpClient(h));
		using (MemoryStream ms = new MemoryStream())
		{
			BlobResult res = await get.GetAsync(new Uri("https://data.example.org/a"), new Dictionary<string, string>(), 0, ms, default(CancellationToken));
			Assert.Equal(495, res.Status);
			Assert.Equal(0, ms.Length);
		}
		Assert.Single(h.Seen);
		Handler h2 = new Handler { Respond = r => r.RequestUri.Scheme == "https" && r.RequestUri.AbsolutePath == "/a" ? Redirect("https://files.example.org/b") : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[3]) } };
		using (MemoryStream ms = new MemoryStream())
		{
			BlobResult res = await new HttpBlobGet(new HttpClient(h2)).GetAsync(new Uri("https://data.example.org/a"), new Dictionary<string, string>(), 0, ms, default(CancellationToken));
			Assert.Equal(200, res.Status);
			Assert.Equal(3, ms.Length);
		}
		NetworkGate.SetOnlineDataSource(() => false);
	}

	[Fact]
	public async Task AnApiKeyIsNeverInTheStoredAddressOnlyInTheRequest()
	{
		Provider p = new Provider { Id = "keyed", Name = "Keyed", Access = "BoxRequest", Endpoint = "https://keys.test/dem?bbox={west},{south},{east},{north}&token={key}", KeyRequired = true, Kinds = new[] { "Dem" }, Crs = "EPSG:4326" };
		SelectionContext ctx = new SelectionContext();
		ctx.ApiKeys["keyed"] = "SECRET-KEY-123";
		TileSelection sel = await TileSelector.SelectAsync(p, new GeoBox(5.0, 52.0, 5.01, 52.01), ctx, default(CancellationToken), ProviderKind.Dem);
		Assert.Single(sel.Tiles);
		Assert.DoesNotContain("SECRET-KEY-123", sel.Tiles[0].Url);
		Assert.Contains(TileDownloader.KeyPlaceholder, sel.Tiles[0].Url);
		Blob blob = new Blob { Body = u => Bytes("data") };
		DownloadSettings s = Settings(blob);
		s.ProviderOf = id => p;
		s.ApiKeys["keyed"] = "SECRET-KEY-123";
		IReadOnlyList<DownloadOutcome> r = await TileDownloader.DownloadAsync(sel.Tiles, s);
		Assert.Equal(DownloadState.Downloaded, r[0].State);
		Assert.Contains("SECRET-KEY-123", blob.Calls[0]);
		ProvenanceFile pf = ProvenanceFile.TryRead(r[0].Path);
		Assert.DoesNotContain("SECRET-KEY-123", pf.Url);
		Assert.DoesNotContain("SECRET-KEY-123", string.Join("|", Directory.GetFiles(_dir)));
		// no key given: no request, a clear message
		s.ApiKeys.Clear();
		File.Delete(r[0].Path);
		blob.Calls.Clear();
		IReadOnlyList<DownloadOutcome> none = await TileDownloader.DownloadAsync(sel.Tiles, s);
		Assert.Equal(DownloadState.Failed, none[0].State);
		Assert.Empty(blob.Calls);
	}
}
