using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Terra.IO.Download;
using Xunit;

namespace Terra.Tests.Residuals;

/// <summary>
/// R6: the IGN tile downloader has the same limits as the finder's TileDownloader (FixDownloadTests): a byte cap (announced size plus slack, 20 GB when nobody announced a size),
/// a free-space check before the request and again every 64 MB, and no file left behind when a limit is hit.
/// </summary>
public sealed class IgnDownloaderLimitTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-ign-limits-" + Guid.NewGuid().ToString("N"));

	public IgnDownloaderLimitTests()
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

	/// <summary>A stream of zeros that costs no memory; the length can be hidden from the client like a chunked answer.</summary>
	private sealed class ZeroStream : Stream
	{
		private readonly long _length;
		private long _pos;

		public ZeroStream(long length) { _length = length; }

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => _length;
		public override long Position { get => _pos; set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override int Read(byte[] buffer, int offset, int count)
		{
			int n = (int)Math.Min(count, _length - _pos);
			Array.Clear(buffer, offset, n);
			_pos += n;
			return n;
		}
	}

	private sealed class GeneratedContent : HttpContent
	{
		private readonly long _length;
		private readonly bool _announce;

		public GeneratedContent(long length, bool announce) { _length = length; _announce = announce; }

		protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext context)
		{
			throw new NotSupportedException();
		}

		protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new ZeroStream(_length));

		protected override bool TryComputeLength(out long length)
		{
			length = _length;
			return _announce;
		}
	}

	private sealed class Handler : HttpMessageHandler
	{
		public int Requests;
		public long AnswerBytes = 10;
		public bool Announce = true;

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests++;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new GeneratedContent(AnswerBytes, Announce) });
		}
	}

	private static IgnTile Tile(long? size, string name = "t.bin")
	{
		return new IgnTile(name, "https://data.test/" + name, null, null, size, 0, 0, 1, 1, IgnProduct.Mnt, new Dictionary<string, string>());
	}

	private IgnDownloader Downloader(Handler h, DownloadOptions o)
	{
		return new IgnDownloader(new HttpClient(h), o, (t, c) => Task.CompletedTask, null, new RequestThrottle(0));
	}

	private static DownloadOptions Options(Action<DownloadOptions> more = null)
	{
		var o = new DownloadOptions { MaxAttempts = 3, HasSpace = (need, folder) => true };
		more?.Invoke(o);
		return o;
	}

	[Fact]
	public void TheLimitsHaveTheValuesOfTheFinderDownloader()
	{
		var o = new DownloadOptions();
		Assert.Equal(1024 * 1024, o.SlackBytes);
		Assert.Equal(20L * 1024 * 1024 * 1024, o.MaxUnknownBytes);
		Assert.Equal(64L * 1024 * 1024, o.KeepFreeBytes);
		Assert.NotNull(o.HasSpace);
		Assert.Equal(2000 + 1024 * 1024, IgnDownloader.CapFor(Tile(2000), o));
		Assert.Equal(20L * 1024 * 1024 * 1024, IgnDownloader.CapFor(Tile(null), o));
		Assert.Equal(5000 + 64L * 1024 * 1024, IgnDownloader.SpaceNeeded(Tile(5000), o));
		Assert.Equal(64L * 1024 * 1024, IgnDownloader.SpaceNeeded(Tile(null), o));
		// the same numbers as the finder's downloader
		var s = new Terra.AnyPlace.DownloadSettings();
		Assert.Equal(s.SlackBytes, o.SlackBytes);
		Assert.Equal(s.MaxUnknownBytes, o.MaxUnknownBytes);
		Assert.Equal(s.KeepFreeBytes, o.KeepFreeBytes);
		// the real check works on the real drive of the temporary folder, and a request for more than any disk holds is refused
		Assert.True(o.HasSpace(1, _dir));
		Assert.False(o.HasSpace(long.MaxValue, _dir));
	}

	[Fact]
	public async Task AnAnswerThatAnnouncesMoreThanTheCapIsRefusedBeforeAByteIsWritten()
	{
		var h = new Handler { AnswerBytes = 5 * 1024 * 1024, Announce = true };
		DownloadOptions o = Options(x => x.SlackBytes = 1000);
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(2000), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Failed, r.Status);
		Assert.Equal(1, h.Requests); // a limit is not retried
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task AnAnswerLargerThanAnnouncedIsStoppedAndNothingIsKept()
	{
		// the server does not say how long its answer is (chunked), so only the byte count can stop it
		var h = new Handler { AnswerBytes = 5 * 1024 * 1024, Announce = false };
		DownloadOptions o = Options(x => x.SlackBytes = 1000);
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(2000), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Failed, r.Status);
		Assert.Equal("E601", r.Message.Code);
		Assert.Contains("larger than announced", r.Message.Text);
		Assert.Equal(1, h.Requests);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task ATileOfUnknownSizeIsStoppedAtItsOwnCap()
	{
		var h = new Handler { AnswerBytes = 300 * 1024, Announce = false };
		DownloadOptions o = Options(x => x.MaxUnknownBytes = 100 * 1024);
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(null), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Failed, r.Status);
		Assert.Empty(Directory.GetFiles(_dir));
		// and under its cap the same tile is downloaded
		var ok = new Handler { AnswerBytes = 50 * 1024, Announce = false };
		DownloadResult good = await Downloader(ok, o).DownloadOneAsync(Tile(null), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Downloaded, good.Status);
		Assert.Equal(50 * 1024, new FileInfo(good.Path).Length);
	}

	[Fact]
	public async Task AnAnswerOfTheAnnouncedSizeIsStillDownloaded()
	{
		var h = new Handler { AnswerBytes = 4000, Announce = true };
		DownloadResult r = await Downloader(h, Options()).DownloadOneAsync(Tile(4000), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Downloaded, r.Status);
		Assert.Equal(4000, new FileInfo(r.Path).Length);
		Assert.Equal(new[] { "t.bin" }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray());
	}

	[Fact]
	public async Task NoFreeSpaceMeansNoRequestAndNoFile()
	{
		var h = new Handler();
		long asked = -1;
		string where = null;
		DownloadOptions o = Options(x => x.HasSpace = (need, folder) => { asked = need; where = folder; return false; });
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(5000), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Failed, r.Status);
		Assert.Equal("E601", r.Message.Code);
		Assert.Contains("not enough free disk space", r.Message.Text);
		Assert.True(asked >= 5000);
		Assert.Equal(5000 + 64L * 1024 * 1024, asked);
		Assert.Equal(_dir, where);
		Assert.Equal(0, h.Requests);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task TheDiskFillingUpWhileWritingStopsTheDownloadAtTheNext64MbAndKeepsNothing()
	{
		var h = new Handler { AnswerBytes = 200L * 1024 * 1024, Announce = true };
		var asks = new List<long>();
		DownloadOptions o = Options(x => x.HasSpace = (need, folder) => { asks.Add(need); return asks.Count < 2; }); // the first check passes, the check at 64 MB fails
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(200L * 1024 * 1024), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Failed, r.Status);
		Assert.Contains("the disk is full", r.Message.Text);
		Assert.Equal(2, asks.Count); // before the request, and once at 64 MB, not again
		Assert.Equal(64L * 1024 * 1024, asks[1]);
		Assert.Equal(1, h.Requests);
		Assert.Empty(Directory.GetFiles(_dir));
	}

	[Fact]
	public async Task ASlowFillingDiskIsCheckedEvery64MbWhileTheDownloadGoesOn()
	{
		var h = new Handler { AnswerBytes = 150L * 1024 * 1024, Announce = true };
		int asks = 0;
		DownloadOptions o = Options(x => x.HasSpace = (need, folder) => { asks++; return true; });
		DownloadResult r = await Downloader(h, o).DownloadOneAsync(Tile(150L * 1024 * 1024), _dir, null, default(CancellationToken));
		Assert.Equal(DownloadStatus.Downloaded, r.Status);
		Assert.Equal(1 + 2, asks); // before the request, then at 64 MB and at 128 MB
		Assert.Equal(150L * 1024 * 1024, new FileInfo(r.Path).Length);
	}

	[Fact]
	public async Task TheLimitsApplyToEveryTileOfADownloadAndOtherTilesStillGo()
	{
		var h = new Handler { AnswerBytes = 3000, Announce = false };
		DownloadOptions o = Options(x => x.SlackBytes = 100);
		IReadOnlyList<DownloadResult> r = await Downloader(h, o).DownloadAsync(new[] { Tile(3000, "a.bin"), Tile(10, "b.bin") }, _dir);
		Assert.Equal(2, r.Count);
		Assert.Equal(DownloadStatus.Downloaded, r.Single(x => x.Tile.Name == "a.bin").Status);
		Assert.Equal(DownloadStatus.Failed, r.Single(x => x.Tile.Name == "b.bin").Status);
		Assert.Equal(new[] { "a.bin" }, Directory.GetFiles(_dir).Select(Path.GetFileName).ToArray());
	}
}
