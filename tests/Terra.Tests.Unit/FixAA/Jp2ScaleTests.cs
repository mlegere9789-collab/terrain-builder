using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.IO.Jp2;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>A raster of about 20,000 x 20,000 samples in 6,084 tiles read through a window of 1,000 x 1,000, the index kept for the second open, a tile walked with checkpoints: time and memory.</summary>
[Collection("WorkingFolder")]
public sealed class Jp2ScaleTests
{
	private const int T = 256;
	private const int Tiles = 78;

	private static byte[] U32(long v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

	/// <summary>Writes a codestream of Tiles x Tiles tiles of 256 x 256 whose every tile is the tile of the fixture (a tile of 2^8 with 5 levels and 64 x 64 code-blocks is coded the same wherever it sits).</summary>
	private static string BuildBig(string dir)
	{
		byte[] src = File.ReadAllBytes(Path.Combine(Jp2Fixtures.Dir, "perf", "tile256.j2k"));
		int sot = -1;
		for (int i = 2; i + 1 < src.Length; i++) if (src[i] == 0xFF && src[i + 1] == 0x90) { sot = i; break; }
		byte[] header = new byte[sot];
		Array.Copy(src, header, sot);
		long full = (long)Tiles * T;
		Array.Copy(U32(full), 0, header, 8, 4);
		Array.Copy(U32(full), 0, header, 12, 4);
		int psot = (int)((uint)src[sot + 6] << 24 | (uint)src[sot + 7] << 16 | (uint)src[sot + 8] << 8 | src[sot + 9]);
		int end = psot == 0 ? src.Length - 2 : sot + psot;
		byte[] body = new byte[end - sot - 12];
		Array.Copy(src, sot + 12, body, 0, body.Length);
		string path = Path.Combine(dir, "big.j2k");
		using (FileStream fs = File.Create(path))
		{
			fs.Write(header, 0, header.Length);
			byte[] sotBytes = new byte[12];
			sotBytes[0] = 0xFF; sotBytes[1] = 0x90; sotBytes[3] = 10;
			Array.Copy(U32(body.Length + 12), 0, sotBytes, 6, 4);
			sotBytes[11] = 1;
			for (int i = 0; i < Tiles * Tiles; i++)
			{
				sotBytes[4] = (byte)(i >> 8);
				sotBytes[5] = (byte)i;
				fs.Write(sotBytes, 0, 12);
				fs.Write(body, 0, body.Length);
			}
			fs.WriteByte(0xFF);
			fs.WriteByte(0xD9);
		}
		return path;
	}

	[Fact]
	public void AWindowOfAThousandSquareOutOfTwentyThousandSquareReadsInSecondsWithBoundedMemory()
	{
		string dir = Jp2Fixtures.NewTemp("scale");
		try
		{
			string path = BuildBig(dir);
			Assert.True(new FileInfo(path).Length > 32L << 20, "the file is large enough for the index cache");
			int[] tile;
			using (Jp2Image one = Jp2Image.Open(Path.Combine(Jp2Fixtures.Dir, "perf", "tile256.j2k"), new J2kOptions { IndexCacheFolder = "" }))
			{
				tile = one.ReadAll(0);
			}
			string cache = Path.Combine(dir, "cache");
			long peak0 = Process.GetCurrentProcess().PeakWorkingSet64;
			long alloc0 = GC.GetTotalAllocatedBytes(true);
			Stopwatch sw = Stopwatch.StartNew();
			using (Jp2Image img = Jp2Image.Open(path, new J2kOptions { IndexCacheFolder = cache }))
			{
				double open = sw.Elapsed.TotalSeconds;
				Assert.Equal(Tiles * T, img.Width);
				Assert.Equal(Tiles * Tiles, img.Codestream.TileCount);
				Assert.Equal("scan", img.Codestream.IndexSource);
				sw.Restart();
				int x0 = 9500, y0 = 9800;
				int[] w = img.ReadWindow(0, x0, y0, 1000, 1000);
				double read = sw.Elapsed.TotalSeconds;
				for (int y = 0; y < 1000; y += 37)
				{
					for (int x = 0; x < 1000; x += 41)
					{
						Assert.Equal(tile[((y0 + y) % T) * T + (x0 + x) % T], w[y * 1000 + x]);
					}
				}
				Assert.Equal(tile[(y0 % T) * T + x0 % T], w[0]);
				Assert.True(read < 8.0, "a window of 1,000 x 1,000 reads in " + read.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s");
				Assert.True(open < 20.0, "the index of 6,084 tile-parts is built in " + open.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s");
				long alloc = GC.GetTotalAllocatedBytes(true) - alloc0;
				Assert.True(alloc < 700L << 20, "the read allocated " + (alloc >> 20) + " MB; the whole image would need 1.6 GB");
			}
			long peak = Process.GetCurrentProcess().PeakWorkingSet64 - peak0;
			Assert.True(peak < 900L << 20, "the working set grew by " + (peak >> 20) + " MB");
			// the second open takes the index from the cache
			sw.Restart();
			using (Jp2Image again = Jp2Image.Open(path, new J2kOptions { IndexCacheFolder = cache }))
			{
				Assert.Equal("cache", again.Codestream.IndexSource);
				Assert.Equal(Tiles * Tiles, again.Codestream.TilePartCount);
				int[] w2 = again.ReadWindow(0, T * 77, T * 77, T, T);
				Assert.Equal(tile, w2);
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void AReducedViewOfTheWholeBigRasterTouchesEveryTileButDecodesOnlyTheLowResolutions()
	{
		string dir = Jp2Fixtures.NewTemp("scale2");
		try
		{
			string path = BuildBig(dir);
			using (Jp2Image img = Jp2Image.Open(path, new J2kOptions { IndexCacheFolder = "" }))
			{
				int red = 5;
				int w = img.Codestream.ComponentWidth(0, red);
				Assert.Equal(Tiles * T / 32, w);
				Stopwatch sw = Stopwatch.StartNew();
				int[] ov = img.ReadWindow(0, 0, 0, w, w, red);
				Assert.True(sw.Elapsed.TotalSeconds < 20.0);
				Assert.Equal(w * w, ov.Length);
				// each tile of 256 is 8 x 8 samples at 1/32: the picture repeats with that period
				Assert.Equal(ov[1 * w + 1], ov[9 * w + 9]);
				Assert.Equal(ov[3 * w + 5], ov[3 * w + 5 + 8 * 20]);
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void ATileWalkedWithCheckpointsKeepsItsCheckpointsInTheCacheFolderForTheNextOpen()
	{
		string dir = Jp2Fixtures.NewTemp("ckpt");
		try
		{
			string src = Path.Combine(Jp2Fixtures.Codec("walk_rpcl_small_precincts.j2k"));
			string path = Path.Combine(dir, "single.j2k");
			File.Copy(src, path);
			string cache = Path.Combine(dir, "cache");
			J2kOptions o = new J2kOptions { IndexCacheFolder = cache, IndexCacheMinBytes = 0, RetainAllBlockLimit = 1 };
			int[] first;
			using (Jp2Image a = Jp2Image.Open(path, o))
			{
				first = a.ReadWindow(0, 40, 30, 100, 80);
				Assert.True(a.Codestream.PacketsParsed > 0, "the first window walked the tile once");
				Assert.True(a.Codestream.CheckpointSeconds >= 0);
			}
			Assert.NotEmpty(Directory.GetFiles(cache, "*.tjc"));
			using (Jp2Image b = Jp2Image.Open(path, o))
			{
				int[] second = b.ReadWindow(0, 40, 30, 100, 80);
				Assert.Equal(first, second);
				Assert.Equal(0, b.Codestream.PacketsParsed);
			}
			// the same samples as a tile that is kept in memory
			using (Jp2Image c = Jp2Image.Open(path, new J2kOptions { IndexCacheFolder = "" }))
			{
				Assert.Equal(first, c.ReadWindow(0, 40, 30, 100, 80));
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}
}
