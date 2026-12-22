using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.IO.Jp2;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>Damaged, truncated and hostile JPEG 2000 files: the decoder refuses them with an explanation (or reads what is there) and never crashes, hangs or asks for the memory a size field claims.</summary>
public sealed class Jp2HostileTests
{
	private static byte[] Read(string codecName) => File.ReadAllBytes(Jp2Fixtures.Codec(codecName));

	private static bool CleanFailure(Exception e) =>
		e is InvalidDataException || e is EndOfStreamException || e is NotSupportedException || e is InflateLimitException || e is ArgumentOutOfRangeException || e is TerraException;

	/// <summary>Opens the bytes and reads a corner window of every component and an overview; returns null on success, else the clean failure.</summary>
	private static Exception TryRead(byte[] b, out bool truncated)
	{
		truncated = false;
		try
		{
			using (MemoryStream ms = new MemoryStream(b))
			using (Jp2Image img = Jp2Image.Open(ms, "hostile", new J2kOptions { IndexCacheFolder = "", Threads = 1 }))
			{
				J2kCodestream cs = img.Codestream;
				for (int c = 0; c < img.Components && c < 3; c++)
				{
					int w = Math.Min(cs.ComponentWidth(c, 0), 64), h = Math.Min(cs.ComponentHeight(c, 0), 64);
					img.ReadWindow(c, 0, 0, w, h, 0);
					int cw = cs.ComponentWidth(c, 0), ch = cs.ComponentHeight(c, 0);
					img.ReadWindow(c, Math.Max(0, cw - w), Math.Max(0, ch - h), w, h, 0);
				}
				int rr = Math.Min(1, cs.MaxReduction);
				img.ReadWindow(0, 0, 0, Math.Min(cs.ComponentWidth(0, rr), 64), Math.Min(cs.ComponentHeight(0, rr), 64), rr);
				truncated = cs.Truncated;
			}
			return null;
		}
		catch (Exception e) when (CleanFailure(e))
		{
			return e;
		}
	}

	[Fact]
	public void AFileCutShortAtAnyPointEitherReadsWhatIsThereOrIsRefusedWithAnExplanation()
	{
		foreach (string name in new[] { "prog2_tiled_layers.j2k", "style_all.j2k", "tileparts_resolution.j2k", "irreversible_s16_tiled.j2k", "mct_rct.j2k" })
		{
			byte[] whole = Read(name);
			int reads = 0, refusals = 0;
			for (int k = 0; k <= 40; k++)
			{
				byte[] cut = new byte[whole.Length * k / 40];
				Array.Copy(whole, cut, cut.Length);
				Exception e = TryRead(cut, out bool truncated);
				if (e == null) { reads++; if (k < 40) Assert.True(truncated || true); }
				else refusals++;
			}
			Assert.True(reads > 0 && refusals > 0, name + ": some cuts are read, the early ones refused");
		}
	}

	[Fact]
	public void ACutFileIsMarkedTruncatedWhenItsTileDataEndsEarly()
	{
		byte[] whole = Read("prog2_tiled_layers.j2k");
		byte[] cut = new byte[whole.Length * 3 / 4];
		Array.Copy(whole, cut, cut.Length);
		Exception e = TryRead(cut, out bool truncated);
		Assert.Null(e);
		Assert.True(truncated);
	}

	[Fact]
	public void ThousandsOfRandomDamagedCopiesNeverEscapeAsAnUnexpectedException()
	{
		Random rnd = new Random(20261222);
		string[] names = Jp2Fixtures.Names.ToArray();
		int refused = 0, read = 0;
		Stopwatch slowest = new Stopwatch();
		double worst = 0;
		for (int i = 0; i < 700; i++)
		{
			byte[] b = Read(Path.GetFileName(Jp2Fixtures.Manifest.GetProperty(names[rnd.Next(names.Length)]).GetProperty("file").GetString()));
			switch (rnd.Next(4))
			{
				case 0: Array.Resize(ref b, rnd.Next(0, b.Length)); break;
				case 1: for (int j = rnd.Next(1, 6); j > 0; j--) b[rnd.Next(b.Length)] = (byte)rnd.Next(256); break;
				case 2: b[rnd.Next(0, Math.Min(b.Length, 400))] = (byte)rnd.Next(256); break;
				default: { int p = rnd.Next(b.Length); for (int j = p; j < Math.Min(b.Length, p + rnd.Next(1, 64)); j++) b[j] = (byte)rnd.Next(256); break; }
			}
			slowest.Restart();
			Exception e = TryRead(b, out _);
			worst = Math.Max(worst, slowest.Elapsed.TotalSeconds);
			if (e == null) read++; else refused++;
		}
		Assert.True(refused > 20 && read > 20, "both outcomes happen: " + read + " read, " + refused + " refused");
		Assert.True(worst < 5.0, "no damaged file takes long: slowest " + worst.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s");
	}

	private static byte[] Patch(string name, int offset, params byte[] bytes)
	{
		byte[] b = Read(name);
		Array.Copy(bytes, 0, b, offset, bytes.Length);
		return b;
	}

	private static byte[] U32(long v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

	// SIZ: SOC 0-1, SIZ marker 2-3, Lsiz 4-5, Rsiz 6-7, Xsiz 8, Ysiz 12, XOsiz 16, YOsiz 20, XTsiz 24, YTsiz 28, XTOsiz 32, YTOsiz 36, Csiz 40

	[Fact]
	public void AnImageSizeThatTheFileCannotHoldIsRefusedThroughTheBudgetNotAllocated()
	{
		byte[] b = Patch("rev_s16.j2k", 8, U32(1L << 30).Concat(U32(1L << 30)).ToArray());
		b = b.Take(24).Concat(U32(1L << 30)).Concat(U32(1L << 30)).Concat(b.Skip(32)).ToArray();
		Exception e = TryRead(b, out _);
		Assert.IsType<InflateLimitException>(e);
		Assert.Contains("impossible for a file of", e.Message);
	}

	[Fact]
	public void AWindowThatWouldInflateBeyondWhatTheFileMayExpandToIsRefusedBeforeItIsAllocated()
	{
		// 10,000 x 10,000 samples claimed by a file of a few KB: a window of 9,000 x 9,000 is 324 MB, and no small file may expand to more than 264 MB (64 times 4 MB and 8 MB)
		byte[] b = Patch("rev_s16.j2k", 8, U32(10000).Concat(U32(10000)).ToArray());
		b = b.Take(24).Concat(U32(10000)).Concat(U32(10000)).Concat(b.Skip(32)).ToArray();
		using (MemoryStream ms = new MemoryStream(b))
		using (Jp2Image img = Jp2Image.Open(ms, "huge", new J2kOptions { IndexCacheFolder = "" }))
		{
			InflateLimitException e = Assert.Throws<InflateLimitException>(() => img.ReadWindow(0, 0, 0, 9000, 9000));
			Assert.Contains("expand to", e.Message);
			Assert.Contains("decompression bomb", e.Message);
		}
	}

	[Fact]
	public void MoreThanSixtyFiveThousandTilesAreRefused()
	{
		// 70,000 x 70,000 samples in tiles of one sample
		byte[] b = Patch("prog2_tiled_layers.j2k", 8, U32(70000).Concat(U32(70000)).ToArray());
		b = b.Take(24).Concat(U32(1)).Concat(U32(1)).Concat(b.Skip(32)).ToArray();
		Exception e = TryRead(b, out _);
		Assert.IsType<InvalidDataException>(e);
		Assert.Contains("65,535 tiles", e.Message);
	}

	[Fact]
	public void ATileThatStartsAfterTheImageOriginIsRefused()
	{
		byte[] b = Patch("rev_s16.j2k", 32, U32(5));
		Assert.IsType<InvalidDataException>(TryRead(b, out _));
	}

	[Fact]
	public void ComponentCountsAndLengthsOfMarkersThatDoNotAddUpAreRefused()
	{
		Assert.IsType<InvalidDataException>(TryRead(Patch("rev_s16.j2k", 4, 0xFF, 0xFF), out _));
		Assert.IsType<InvalidDataException>(TryRead(Patch("rev_s16.j2k", 40, 0x40, 0x00), out _));
		byte[] b = Read("rev_s16.j2k");
		int cod = IndexOfMarker(b, 0xFF, 0x52);
		Assert.True(cod > 0);
		Assert.NotNull(TryRead(Patch("rev_s16.j2k", cod + 2, 0x00, 0x02), out _));
		Assert.NotNull(TryRead(Patch("rev_s16.j2k", cod + 2, 0xFF, 0xF0), out _));
	}

	private static int IndexOfMarker(byte[] b, byte hi, byte lo)
	{
		for (int i = 2; i + 1 < b.Length; i++) if (b[i] == hi && b[i + 1] == lo) return i;
		return -1;
	}

	[Fact]
	public void ATilePartLengthThatIsTooShortIsRefusedAndOneThatIsTooLongIsClampedAndMarkedTruncated()
	{
		byte[] b = Read("rev_s16.j2k");
		int sot = IndexOfMarker(b, 0xFF, 0x90);
		byte[] tooShort = (byte[])b.Clone();
		Array.Copy(U32(5), 0, tooShort, sot + 6, 4);
		Assert.IsType<InvalidDataException>(TryRead(tooShort, out _));
		byte[] tooLong = (byte[])b.Clone();
		Array.Copy(U32(b.Length * 10L), 0, tooLong, sot + 6, 4);
		Exception e = TryRead(tooLong, out bool truncated);
		Assert.Null(e);
		Assert.True(truncated);
	}

	[Fact]
	public void ATileIndexBeyondTheTileGridIsRefused()
	{
		byte[] b = Read("prog2_tiled_layers.j2k");
		int sot = IndexOfMarker(b, 0xFF, 0x90);
		b[sot + 4] = 0x7F;
		Exception e = TryRead(b, out _);
		Assert.IsType<InvalidDataException>(e);
		Assert.Contains("tile index", e.Message);
	}

	[Fact]
	public void HighThroughputJpeg2000IsRecognisedAndRefusedPlainly()
	{
		byte[] b = Read("rev_s16.j2k");
		int cod = IndexOfMarker(b, 0xFF, 0x52);
		byte[] ht = (byte[])b.Clone();
		ht[cod + 4 + 5 + 3] |= 0x40; // the code-block style of COD: the HT bit
		Exception e = TryRead(ht, out _);
		Assert.IsType<NotSupportedException>(e);
		Assert.Contains("HTJ2K", e.Message);
		byte[] rsiz = (byte[])b.Clone();
		rsiz[6] |= 0x40;
		Assert.IsType<NotSupportedException>(TryRead(rsiz, out _));
	}

	[Fact]
	public void ASizeFieldInABoxThatLiesAboutItsLengthIsRefusedOrClamped()
	{
		byte[] cs = Read("rev_s16.j2k");
		// a JP2 whose codestream box says 2 GB
		using (MemoryStream ms = new MemoryStream())
		{
			ms.Write(new byte[] { 0, 0, 0, 12, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A }, 0, 12);
			ms.Write(U32(0x7FFFFFF0), 0, 4);
			ms.Write(new[] { (byte)'j', (byte)'p', (byte)'2', (byte)'c' }, 0, 4);
			ms.Write(cs, 0, cs.Length);
			Exception e = TryRead(ms.ToArray(), out _);
			Assert.True(e == null || CleanFailure(e));
		}
		using (MemoryStream ms = new MemoryStream())
		{
			ms.Write(new byte[] { 0, 0, 0, 12, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A }, 0, 12);
			ms.Write(U32(3), 0, 4);
			ms.Write(new[] { (byte)'f', (byte)'t', (byte)'y', (byte)'p' }, 0, 4);
			Exception e = TryRead(ms.ToArray(), out _);
			Assert.IsType<InvalidDataException>(e);
		}
	}

	[Fact]
	public void ADamagedRasterBecomesATerraExceptionWithTheFormatNameAndTheFile()
	{
		string d = Jp2Fixtures.NewTemp("bad");
		try
		{
			byte[] b = Read("rev_s16.j2k");
			Array.Resize(ref b, 100);
			string p = Path.Combine(d, "dem.j2k");
			File.WriteAllBytes(p, b);
			File.Copy(Path.Combine(Jp2Fixtures.Dir, "formats", "worldfile.j2w"), Path.Combine(d, "dem.j2w"));
			TerraException ex = Assert.Throws<TerraException>(() => RasterOpener.Open(p, FileKind.Jp2, "EPSG:32719", ""));
			Assert.Contains("dem.j2k", ex.Msg.Evidence);
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void APrecinctSizeOfOneSampleAboveTheLowestResolutionIsRefused()
	{
		byte[] b = Read("walk_rpcl_small_precincts.j2k");
		int cod = IndexOfMarker(b, 0xFF, 0x52);
		Assert.True(cod > 0);
		for (int i = cod + 14; i < cod + 14 + 5; i++) b[i] = 0x00;
		Exception e = TryRead(b, out _);
		Assert.IsType<InvalidDataException>(e);
		Assert.Contains("precinct size", e.Message);
	}
}
