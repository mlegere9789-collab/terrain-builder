using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.IO.Imaging;
using Xunit;
using Xunit.Abstractions;

namespace Terra.Tests.FixT;

/// <summary>
/// QC10-05: a small hostile file must not make a big allocation. Each reader that inflates data of a file it did not write is fed a file of 0.5 MB or less that declares far more data than it
/// may hold (zeros compress 1,000 to 1; the declared size is a field of the file); the answer must be a refusal that names the cause, with less than 200 MB allocated on the reading thread.
/// The first run of these tests against the readers of master measured 2,072 MB for the FBX and 1.3 GB for the PNG.
/// </summary>
public sealed class FixTInflateTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "terra-fixt-inflate-" + Guid.NewGuid().ToString("N").Substring(0, 8));
	private const long Mb = 1024 * 1024;

	private readonly ITestOutputHelper _o;

	public FixTInflateTests(ITestOutputHelper o)
	{
		_o = o;
		Directory.CreateDirectory(_dir);
	}

	/// <summary>The reading thread allocated less than <paramref name="limitMb"/> MB; the number is printed (it is the figure of docs/FIXT.md).</summary>
	private void Check(long allocated, long limitMb, string what = "")
	{
		_o.WriteLine("ALLOCATED " + (allocated / Mb) + " MB (limit " + limitMb + " MB) " + what);
		Assert.True(allocated < limitMb * Mb, "allocated " + allocated / Mb + " MB");
	}

	public void Dispose()
	{
		try { Directory.Delete(_dir, true); } catch (IOException) { }
	}

	/// <summary>A raw deflate stream of <paramref name="n"/> zero bytes (about n / 1,000 bytes long).</summary>
	private static byte[] DeflateZeros(long n)
	{
		var ms = new MemoryStream();
		using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
		{
			byte[] chunk = new byte[1 << 20];
			for (long done = 0; done < n; done += chunk.Length)
			{
				ds.Write(chunk, 0, (int)Math.Min(chunk.Length, n - done));
			}
		}
		return ms.ToArray();
	}

	private static byte[] ZlibZeros(long n)
	{
		byte[] raw = DeflateZeros(n);
		var o = new byte[raw.Length + 6];
		o[0] = 0x78; o[1] = 0xDA;
		Buffer.BlockCopy(raw, 0, o, 2, raw.Length);
		return o; // the adler checksum is not checked by the readers of Terra (they stop at the declared size)
	}

	private string Write(string name, byte[] bytes)
	{
		string p = Path.Combine(_dir, name);
		File.WriteAllBytes(p, bytes);
		return p;
	}

	// ---- FBX ------------------------------------------------------------------------------------------------------------------------------------------------------------------

	/// <summary>A binary FBX 7.4 with one node "Vertices" per array: each array 'd' of <c>count</c> elements, compressed, zeros.</summary>
	private static byte[] Fbx(long[] counts, byte[][] streams)
	{
		var ms = new MemoryStream();
		var w = new BinaryWriter(ms);
		w.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0"));
		w.Write(new byte[] { 0x1A, 0 });
		w.Write(7400);
		for (int i = 0; i < counts.Length; i++)
		{
			byte[] z = streams[i];
			byte[] name = Encoding.ASCII.GetBytes("Vertices");
			int propBytes = 1 + 12 + z.Length;
			long start = ms.Position;
			long end = start + 13 + name.Length + propBytes;
			w.Write((uint)end);
			w.Write(1u);
			w.Write((uint)propBytes);
			w.Write((byte)name.Length);
			w.Write(name);
			w.Write((byte)'d');
			w.Write((uint)counts[i]);
			w.Write(1u);
			w.Write((uint)z.Length);
			w.Write(z);
		}
		w.Write(new byte[13]);
		return ms.ToArray();
	}

	[Fact]
	public void Fbx_AHalfMegabyteFileThatDeclaresAHalfGigabyteArray_IsRefusedAndAllocatesLessThan200Mb()
	{
		long count = 64L * 1024 * 1024; // 536,870,912 bytes of doubles
		byte[] z = ZlibZeros(count * 8);
		byte[] file = Fbx(new[] { count }, new[] { z });
		Assert.InRange(file.Length, 100 * 1024, 700 * 1024);
		string p = Write("bomb.fbx", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		FbxModel m = FbxFormat.Read(p);
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.False(m.Report.Valid);
		Assert.Contains(m.Report.Errors, e => e.Contains("decompression bomb"));
		Check(allocated, 200);
	}

	[Fact]
	public void Fbx_ManyArraysThatEachFitButTogetherPassWhatTheFileMayInflateTo_AreStoppedByTheBudgetOfTheFile()
	{
		long count = 2L * 1024 * 1024; // 16 MB per array
		byte[] z = ZlibZeros(count * 8);
		int n = 12; // 192 MB in all from about 200 KB
		byte[] file = Fbx(Enumerable.Repeat(count, n).ToArray(), Enumerable.Repeat(z, n).ToArray());
		long limit = new InflateBudget(file.Length).LimitBytes;
		Assert.True(n * count * 8 > limit && count * 8 < limit, "the fixture must sit between the two limits: " + limit);
		long before = GC.GetAllocatedBytesForCurrentThread();
		FbxModel m = FbxFormat.Read(Write("many.fbx", file));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Contains(m.Report.Errors, e => e.Contains("decompression bomb"));
		Assert.True(allocated < 3 * limit + 50 * Mb, "allocated " + allocated / Mb + " MB for a limit of " + limit / Mb + " MB");
	}

	[Fact]
	public void Fbx_AnHonestCompressedArrayIsStillRead()
	{
		var rnd = new Random(5);
		double[] data = Enumerable.Range(0, 200000).Select(i => Math.Sin(i * 0.001) * 100 + rnd.NextDouble()).ToArray();
		byte[] raw = new byte[data.Length * 8];
		Buffer.BlockCopy(data, 0, raw, 0, raw.Length);
		var ms = new MemoryStream();
		ms.WriteByte(0x78); ms.WriteByte(0x9C);
		using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) { ds.Write(raw, 0, raw.Length); }
		ms.Write(new byte[4], 0, 4);
		FbxModel m = FbxFormat.Read(Write("honest.fbx", Fbx(new long[] { data.Length }, new[] { ms.ToArray() })));
		Assert.DoesNotContain(m.Report.Errors, e => e.Contains("bomb") || e.Contains("inflates"));
	}

	// ---- TIFF (GeoTIFF elevation reader, grid reader, image reader) -------------------------------------------------------------------------------------------------------------------

	/// <summary>A classic little-endian TIFF with one deflate strip that holds all rows (zeros of the declared size), and the GeoTIFF tags of a north-up raster.</summary>
	private static byte[] Tiff(int width, int height, int bits, int samples, int sampleFormat, byte[] strip, int compression = 8)
	{
		var ms = new MemoryStream();
		var w = new BinaryWriter(ms);
		w.Write(new byte[] { 0x49, 0x49, 42, 0 });
		w.Write(8u);
		var tags = new List<(ushort Tag, ushort Type, uint Count, uint Value)>();
		int entries = 13;
		long ifdSize = 2 + entries * 12 + 4;
		long dataStart = 8 + ifdSize;
		long scaleOff = dataStart;
		long tieOff = scaleOff + 24;
		long keysOff = tieOff + 48;
		long stripOff = keysOff + 32;
		var bitsOff = 0u;
		tags.Add((256, 4, 1, (uint)width));
		tags.Add((257, 4, 1, (uint)height));
		tags.Add((258, 3, 1, (uint)bits));
		tags.Add((259, 3, 1, (uint)compression));
		tags.Add((262, 3, 1, (uint)(samples == 3 ? 2 : 1)));
		tags.Add((273, 4, 1, (uint)stripOff));
		tags.Add((277, 3, 1, (uint)samples));
		tags.Add((278, 4, 1, (uint)height));
		tags.Add((279, 4, 1, (uint)strip.Length));
		tags.Add((339, 3, 1, (uint)sampleFormat));
		tags.Add((33550, 12, 3, (uint)scaleOff));
		tags.Add((33922, 12, 6, (uint)tieOff));
		tags.Add((34735, 3, 16, (uint)keysOff));
		Assert.Equal(entries, tags.Count);
		w.Write((ushort)entries);
		foreach (var t in tags.OrderBy(t => t.Tag))
		{
			w.Write(t.Tag); w.Write(t.Type); w.Write(t.Count); w.Write(t.Value);
		}
		w.Write(0u);
		foreach (double d in new[] { 1.0, 1.0, 0.0 }) { w.Write(d); }
		foreach (double d in new[] { 0.0, 0.0, 0.0, 500000.0, 5000000.0, 0.0 }) { w.Write(d); }
		foreach (ushort k in new ushort[] { 1, 1, 0, 3, 1024, 0, 1, 2, 1025, 0, 1, 1, 2048, 0, 1, 4326 }) { w.Write(k); }
		w.Write(strip);
		_ = bitsOff;
		return ms.ToArray();
	}

	private static byte[] TiffStrip(long bytes)
	{
		return ZlibZeros(bytes);
	}

	[Fact]
	public void GeoTiff_AHalfMegabyteStripThatClaimsHalfAGigabyte_IsRefusedWithoutTheAllocation()
	{
		int w = 8192, h = 16384; // 134,217,728 float samples = 512 MiB in one strip
		byte[] file = Tiff(w, h, 32, 1, 3, TiffStrip((long)w * h * 4));
		Assert.True(file.Length < 700 * 1024, file.Length + " bytes");
		string p = Write("bomb.tif", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		Exception caught = null;
		try
		{
			using var src = new GeoTiffSource(p);
			src.Read(new GridWindow(0, 0, 16, 16), new float[256]);
		}
		catch (TerraException ex) { caught = ex; }
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.NotNull(caught);
		Assert.Contains("decompression bomb", caught.Message);
		Check(allocated, 200);
	}

	[Theory]
	[InlineData(5)]       // LZW
	[InlineData(32773)]   // PackBits
	[InlineData(50000)]   // zstd
	[InlineData(34887)]   // LERC
	[InlineData(7)]       // JPEG
	public void GeoTiff_EveryCompressedKindOfChunkIsBoundedByItsOwnSizeBeforeAnythingIsAllocated(int compression)
	{
		int w = 8192, h = 16384;
		byte[] file = Tiff(w, h, 32, 1, 3, TiffStrip(4L * 1024 * 1024), compression);
		string p = Write("bomb" + compression + ".tif", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		Exception caught = null;
		try
		{
			using var src = new GeoTiffSource(p);
			src.Read(new GridWindow(0, 0, 16, 16), new float[256]);
		}
		catch (TerraException ex) { caught = ex; }
		Check(GC.GetAllocatedBytesForCurrentThread() - before, 200, "compression " + compression);
		// refused, whatever the reason: either the compression is not read for this layout, or the chunk claims more than its bytes can hold
		Assert.NotNull(caught);
	}

	[Fact]
	public void GridTiff_ADeflateGridWhoseHeaderDeclaresMoreThanTheFileCanHold_IsRefusedAsAGridError()
	{
		int w = 20000, h = 20000; // 1.6 GB of floats
		byte[] file = Tiff(w, h, 32, 1, 3, TiffStrip(4L * 1024 * 1024));
		string p = Write("bombgrid.tif", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		var ex = Assert.Throws<CrsException>(() => HeightGrid.FromGeoTiff(p, "EPSG:5773", "bomb"));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Contains("decompression bomb", ex.Message);
		Check(allocated, 200);
	}

	[Fact]
	public void ImageTiff_AHalfMegabyteStripThatClaimsHalfAGigabyte_IsRefusedWhenAWindowIsRead()
	{
		int w = 8192, h = 16384; // RGB 8-bit: 402 MB in one strip
		byte[] file = Tiff(w, h, 8, 3, 1, TiffStrip((long)w * h * 3));
		string p = Write("bombimg.tif", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		Exception caught = null;
		try
		{
			using IRasterSource s = Raster.Open(p);
			s.ReadRgba(0, 0, 64, 64, new byte[64 * 64 * 4]);
		}
		catch (TerraException ex) { caught = ex; }
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.NotNull(caught);
		Assert.Contains("decompression bomb", caught.Message);
		Check(allocated, 200);
	}

	[Fact]
	public void ImageTiff_AWholeImageOfMoreThanAFileMayUse_IsNotAllocatedFromAHeader()
	{
		int w = 16384, h = 11000; // RGBA in memory: 720 MB
		byte[] file = Tiff(w, h, 8, 3, 1, TiffStrip(4L * 1024 * 1024));
		string p = Write("bigimg.tif", file);
		long before = GC.GetAllocatedBytesForCurrentThread();
		using IRasterSource s = Raster.Open(p);
		var ex = Assert.Throws<TerraException>(() => Raster.ReadAll(s));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Contains("whole image", ex.Message);
		Check(allocated, 200);
	}

	// ---- PNG ------------------------------------------------------------------------------------------------------------------------------------------------------------------

	private static byte[] Png(int w, int h)
	{
		var ms = new MemoryStream();
		ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
		void Chunk(string type, byte[] data)
		{
			byte[] len = BitConverter.GetBytes(data.Length); Array.Reverse(len);
			ms.Write(len, 0, 4);
			ms.Write(Encoding.ASCII.GetBytes(type), 0, 4);
			ms.Write(data, 0, data.Length);
			ms.Write(new byte[4], 0, 4); // the checksum is not read
		}
		byte[] ihdr = new byte[13];
		byte[] bw = BitConverter.GetBytes(w); Array.Reverse(bw);
		byte[] bh = BitConverter.GetBytes(h); Array.Reverse(bh);
		bw.CopyTo(ihdr, 0); bh.CopyTo(ihdr, 4);
		ihdr[8] = 8; ihdr[9] = 2;
		Chunk("IHDR", ihdr);
		Chunk("IDAT", ZlibZeros(((long)w * 3 + 1) * h));
		Chunk("IEND", new byte[0]);
		return ms.ToArray();
	}

	[Fact]
	public void Png_ASmallFileThatDeclaresTwelveThousandSquarePixels_IsRefusedByTheDecoderOfTheDocuments()
	{
		byte[] png = Png(12000, 12000);
		Assert.True(png.Length < 700 * 1024, png.Length + " bytes");
		long before = GC.GetAllocatedBytesForCurrentThread();
		var ex = Assert.Throws<InflateLimitException>(() => PngDecoder.Decode(png));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Contains("decompression bomb", ex.Message);
		Check(allocated, 200);
	}

	[Fact]
	public void Png_AnOrdinaryImageIsStillDecoded()
	{
		byte[] png = Png(300, 200);
		var (rgb, w, h) = PngDecoder.Decode(png);
		Assert.Equal(300, w);
		Assert.Equal(200, h);
		Assert.Equal(300 * 200 * 3, rgb.Length);
	}

	[Fact]
	public void Png_TheStreamingReaderOfImagesNeverHoldsTheWholeImage()
	{
		byte[] png = Png(12000, 12000);
		string p = Write("bomb.png", png);
		long before = GC.GetAllocatedBytesForCurrentThread();
		try
		{
			using IRasterSource s = Raster.Open(p);
			byte[] dst = new byte[64 * 64 * 4];
			s.ReadRgba(0, 0, 64, 64, dst);
		}
		catch (Exception ex) when (ex is TerraException || ex is InvalidDataException || ex is IOException) { }
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Check(allocated, 200);
	}

	// ---- 3MF ------------------------------------------------------------------------------------------------------------------------------------------------------------------

	private string ThreeMf(int vertices)
	{
		string p = Path.Combine(_dir, "bomb.3mf");
		using (var fs = File.Create(p))
		using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
		{
			void Put(string name, string text)
			{
				using var st = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
				byte[] b = Encoding.UTF8.GetBytes(text);
				st.Write(b, 0, b.Length);
			}
			Put("[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/></Types>");
			Put("_rels/.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>");
			using var model = zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal).Open();
			void W(string t) { byte[] b = Encoding.UTF8.GetBytes(t); model.Write(b, 0, b.Length); }
			W("<?xml version=\"1.0\"?><model unit=\"millimeter\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\"><resources><object id=\"1\" type=\"model\"><mesh><vertices>");
			string v = "<vertex x=\"0\" y=\"0\" z=\"0\"/>";
			var sb = new StringBuilder();
			for (int i = 0; i < 100000; i++) { sb.Append(v); }
			string block = sb.ToString();
			for (int i = 0; i < vertices / 100000; i++) { W(block); }
			W("</vertices><triangles></triangles></mesh></object></resources><build><item objectid=\"1\"/></build></model>");
		}
		return p;
	}

	[Fact]
	public void ThreeMf_ASmallArchiveWhoseModelPartExpandsAHundredAndTwentyThousandTimes_IsRefusedAndAllocatesLittle()
	{
		string p = ThreeMf(5_000_000); // about 135 MB of XML
		long length = new FileInfo(p).Length;
		Assert.True(length < 700 * 1024, length + " bytes");
		long before = GC.GetAllocatedBytesForCurrentThread();
		var ex = Assert.Throws<TerraException>(() => ThreeMfFormat.Read(p));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Check(allocated, 200);
		Assert.Contains("3dmodel", ex.Message);
	}

	// ---- the limits themselves, and the other readers (LAZ block, PCD, package, texture, city) ----------------------------------------------------------------------------------

	[Fact]
	public void TheLimitsAreAFixedMultipleOfTheSizeOfTheFileWithAFlatAllowanceAndAnAbsoluteCap()
	{
		Assert.Equal(32 * Mb, InflateBudget.PartLimit(0));
		Assert.Equal(64L * 524288 + 32 * Mb, InflateBudget.PartLimit(524288));
		Assert.Equal(512 * Mb, InflateBudget.PartLimit(100 * Mb));
		Assert.Equal(512 * Mb, InflateBudget.PartLimit(long.MaxValue));
		var b = new InflateBudget(524288);
		Assert.Equal(64L * 524288 + 8 * Mb, b.LimitBytes);
		Assert.True(b.TryTake(10 * Mb));
		Assert.True(b.TryTake(b.LimitBytes - 10 * Mb));
		Assert.False(b.TryTake(1));
		Assert.False(b.TryTake(-1));
		Assert.Equal(512 * Mb, new InflateBudget(long.MaxValue).LimitBytes);
		Assert.Throws<InflateLimitException>(() => new InflateBudget(10).Take(1000 * Mb, "x"));
	}

	[Fact]
	public void CopyLimited_StopsAtTheLimitAndWritesNothingBeyondIt()
	{
		var src = new MemoryStream(new byte[300000]);
		var dst = new MemoryStream();
		Assert.Throws<InflateLimitException>(() => InflateBudget.CopyLimited(src, dst, 100000, "t"));
		Assert.True(dst.Length <= 100000);
		src.Position = 0;
		dst = new MemoryStream();
		Assert.Equal(300000, InflateBudget.CopyLimited(src, dst, 300000, "t"));
	}

	[Fact]
	public void Laz_ABlockThatClaimsMorePointsThanItsBytesCanHold_IsRefusedBeforeItsOutputIsAllocated()
	{
		// 16 million points of 30 bytes from a block of 100 KB: the output would be 480 MB from 100 KB
		Assert.False(PointCloudFile.BlockClaimIsPossible(16_000_000, 100_000, 30));
		// a record of 60,000 bytes (a LAS record length is 16 bits) in a normal chunk claims 3 GB from 1 MB
		Assert.False(PointCloudFile.BlockClaimIsPossible(50_000, 1_000_000, 60_000));
		// the real thing: 50,000 points of 34 bytes in a chunk of 150 KB, and a flat chunk of 100 KB
		Assert.True(PointCloudFile.BlockClaimIsPossible(50_000, 150_000, 34));
		Assert.True(PointCloudFile.BlockClaimIsPossible(50_000, 3_000, 34));
		Assert.False(PointCloudFile.BlockClaimIsPossible(-1, 100, 30));
	}

	[Fact]
	public void SourceSnapshot_ASmallPayloadThatDeclaresATwentyThousandSquareGridOfHeightsIsRefusedAndAZeroSizeIsStillEmpty()
	{
		var unpack = typeof(SourceSnapshot).GetMethod("Unpack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		Assert.NotNull(unpack);
		byte[] payload = DeflateZeros(1L << 20);
		long before = GC.GetAllocatedBytesForCurrentThread();
		var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() => unpack.Invoke(null, new object[] { payload, 20000, 20000 }));
		Assert.IsType<TerraException>(ex.InnerException);
		Assert.Contains("decompression bomb", ex.InnerException.Message);
		Check(GC.GetAllocatedBytesForCurrentThread() - before, 50);
		// a snapshot with no cells is what it always was: empty, not a refusal
		float[] none = (float[])unpack.Invoke(null, new object[] { payload, 0, 5 });
		Assert.Empty(none);
	}

	[Fact]
	public void Laz_AChunkTableThatClaimsBillionsOfChunksIsRefusedBeforeItsListIsFilled()
	{
		byte[] table = new byte[64];
		BitConverter.GetBytes(0u).CopyTo(table, 0);
		BitConverter.GetBytes(4_000_000_000u).CopyTo(table, 4);
		long before = GC.GetAllocatedBytesForCurrentThread();
		var ex = Assert.Throws<InvalidDataException>(() => Terra.IO.Laz.LazChunkDecoder.ReadChunkTable(new Terra.IO.Laz.LazVlr(), table, 100, 1_000_000));
		Assert.Contains("claims 4000000000 chunks", ex.Message);
		Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10 * Mb);
		Assert.Equal(4194304u, Terra.IO.Laz.LazChunkDecoder.MaxChunks);
	}

	[Fact]
	public void Package_AnArchiveWhoseEntriesExpandBeyondWhatThePackageMayHold_IsAFindingNotAMemoryError()
	{
		string p = Path.Combine(_dir, "pkg-1.0.0-rh8_0-any.yak");
		using (var fs = File.Create(p))
		using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
		{
			byte[] chunk = new byte[1 << 20];
			for (int i = 0; i < 12; i++)
			{
				using var st = zip.CreateEntry("net48/part" + i + ".bin", CompressionLevel.Optimal).Open();
				for (int k = 0; k < 40; k++) { st.Write(chunk, 0, chunk.Length); } // 40 MB each, 480 MB in all, from about 500 KB
			}
		}
		long before = GC.GetAllocatedBytesForCurrentThread();
		Terra.Install.PackageReport report = Terra.Install.PackageChecker.Check(p);
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.Contains(report.Findings, f => f.Code == "P17");
		Check(allocated, 400);
	}

	[Fact]
	public void City_AStoredCityThatInflatesFarBeyondItsSize_IsRefused()
	{
		var ms = new MemoryStream();
		using (var gz = new GZipStream(ms, CompressionMode.Compress, leaveOpen: true))
		{
			byte[] chunk = new byte[1 << 20];
			for (int i = 0; i < 300; i++) { gz.Write(chunk, 0, chunk.Length); }
		}
		string text = "TC1:" + Convert.ToBase64String(ms.ToArray());
		long before = GC.GetAllocatedBytesForCurrentThread();
		Assert.Throws<TerraException>(() => Terra.City.CityStoreCodec.Unpack(text));
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Check(allocated, 250);
	}

	[Fact]
	public void Zip_AnEntryThatExpandsBeyondWhatTheDirectoryDeclares_IsStoppedWhenExtractingAnArchiveOfData()
	{
		// the extraction of an archive of tiles (HGT, ASCII grids) reads in 64 KB blocks and stops at the declared size (memory stays flat whatever the entry holds)
		string zipPath = Path.Combine(_dir, "tiles.zip");
		using (var fs = File.Create(zipPath))
		using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
		using (var st = zip.CreateEntry("N00E000.hgt", CompressionLevel.Optimal).Open())
		{
			byte[] chunk = new byte[1 << 20];
			for (int i = 0; i < 80; i++) { st.Write(chunk, 0, chunk.Length); } // 80 MB of zeros: below the 100 MB check of the ratio, so it is extracted
		}
		long before = GC.GetAllocatedBytesForCurrentThread();
		var res = new IngestResult();
		Ingest.ExtractZip(zipPath, Path.Combine(_dir, "cache"), res);
		long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Check(allocated, 50, "extracting 80 MB");
		Assert.Single(res.Zips);
		Assert.Equal(80L * Mb, res.Zips[0].UncompressedBytes);
	}
}
