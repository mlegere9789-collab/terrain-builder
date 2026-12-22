using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.IO.Jp2;
using Terra.Tests.FixAA;
using Xunit;

namespace Terra.Tests.FixAC;

/// <summary>
/// Fix round AC-3: the time and memory of the first reading of the file shapes the owner's raster may have, measured on synthetic files of the owner's geometry (592,010 x 369,697 cells, 17 levels, 30 layers,
/// RPCL, reversible 5/3, 16 bits signed; tile size, precinct sizes and code-block size are not known, so each likely shape is made). The measurement is long (minutes, gigabytes), so it runs only when the
/// environment variable TERRA_AC3_SHAPE names a shape (R1 to R4); the numbers of docs/FIXAC.md are what it wrote to TERRA_AC3_OUT.
/// </summary>
[Collection("WorkingFolder")]
public sealed class Jp2BudgetTableTests
{
	private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

	/// <summary>The shapes: R1 one tile, no precincts, 64 x 64 blocks; R2 the same with 32 x 32 blocks; R3 one tile with 256 x 256 precincts; R4 1,024 tiles of 16,384 x 16,384 (no precincts).</summary>
	internal static (SynthSpec spec, int tiles, string name) ShapeOf(string shape)
	{
		SynthSpec s = new SynthSpec { Width = 592010, Height = 369697, Levels = 17, Xcb = 6, Ycb = 6, Layers = 30, Density = 0.05, Prec = 16, Signed = true };
		switch (shape)
		{
			case "R0":
				return (new SynthSpec { Width = 8192, Height = 8192, Levels = 5, Xcb = 2, Ycb = 2, Layers = 30, Density = 0.0 }, 1, "walk rate: one precinct per resolution, 4 x 4 code-blocks, no data, 30 layers");
			case "R5":
				return (new SynthSpec { Width = 32768, Height = 32768, Levels = 5, Xcb = 2, Ycb = 2, Layers = 3, Density = 0.02 }, 1, "the largest precinct the standard allows (32,768 x 32,768 samples) with 4 x 4 code-blocks: 16.7 million code-blocks in each band of the top resolution");
			case "R1":
				return (s, 1, "one tile, no precincts, 64 x 64 code-blocks");
			case "R2":
				s.Xcb = 5;
				s.Ycb = 5;
				return (s, 1, "one tile, no precincts, 32 x 32 code-blocks");
			case "R3":
				s.PrecinctExp = Enumerable.Repeat(8, 18).ToArray();
				return (s, 1, "one tile, precincts of 256 x 256, 64 x 64 code-blocks");
			case "R4":
				return (new SynthSpec { Width = 16384, Height = 16384, Levels = 14, Xcb = 6, Ycb = 6, Layers = 30, Density = 0.05 }, 32, "1,024 tiles of 16,384 x 16,384 (524,288 x 524,288), no precincts, 64 x 64 code-blocks");
			default:
				throw new ArgumentException(shape);
		}
	}

	private static byte[] U32(long v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

	/// <summary>A codestream of grid x grid tiles that all hold the tile of <paramref name="tileFile"/> (a tile whose side is a multiple of 2^levels x 2^code-block exponent is coded the same wherever it sits).</summary>
	private static void Replicate(string tileFile, string path, int grid, int tileSide)
	{
		byte[] src = File.ReadAllBytes(tileFile);
		int sot = -1;
		for (int i = 2; i + 1 < src.Length; i++) if (src[i] == 0xFF && src[i + 1] == 0x90) { sot = i; break; }
		byte[] header = new byte[sot];
		Array.Copy(src, header, sot);
		long full = (long)grid * tileSide;
		Array.Copy(U32(full), 0, header, 8, 4);
		Array.Copy(U32(full), 0, header, 12, 4);
		int end = src.Length - 2;
		int bodyLen = end - sot - 12;
		using (FileStream fs = File.Create(path))
		{
			fs.Write(header, 0, header.Length);
			byte[] sotBytes = new byte[12];
			sotBytes[0] = 0xFF; sotBytes[1] = 0x90; sotBytes[3] = 10;
			Array.Copy(U32(bodyLen + 12), 0, sotBytes, 6, 4);
			sotBytes[11] = 1;
			for (int i = 0; i < grid * grid; i++)
			{
				sotBytes[4] = (byte)(i >> 8);
				sotBytes[5] = (byte)i;
				fs.Write(sotBytes, 0, 12);
				fs.Write(src, sot + 12, bodyLen);
			}
			fs.WriteByte(0xFF);
			fs.WriteByte(0xD9);
		}
	}

	private static string Load() => File.Exists("/proc/loadavg") ? File.ReadAllText("/proc/loadavg").Split(' ')[0] : "n/a";

	private static long PeakResidentBytes()
	{
		try
		{
			foreach (string line in File.ReadAllLines("/proc/self/status"))
			{
				if (line.StartsWith("VmHWM:", StringComparison.Ordinal)) return long.Parse(line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[1], CultureInfo.InvariantCulture) * 1024;
			}
		}
		catch (IOException) { }
		return Process.GetCurrentProcess().PeakWorkingSet64;
	}

	[Fact]
	public void MeasureTheBudgetTableForTheShapeNamedByTheEnvironment()
	{
		string shape = Environment.GetEnvironmentVariable("TERRA_AC3_SHAPE");
		if (string.IsNullOrEmpty(shape)) return; // the measurement is made on request (see the summary of this class)
		string dir = Environment.GetEnvironmentVariable("TERRA_AC3_DIR") ?? Path.GetTempPath();
		string phase = Environment.GetEnvironmentVariable("TERRA_AC3_PHASE") ?? "both";
		string outFile = Environment.GetEnvironmentVariable("TERRA_AC3_OUT") ?? Path.Combine(dir, "ac3_" + shape + ".txt");
		(SynthSpec spec, int grid, string name) = ShapeOf(shape);
		Directory.CreateDirectory(dir);
		string file = Path.Combine(dir, "ac3_" + shape + ".j2k");
		List<string> lines = new List<string>();
		void Say(string s) { lines.Add(s); Console.WriteLine("AC-3 " + shape + ": " + s); File.AppendAllText(outFile, shape + " | " + s + Environment.NewLine); }
		if (phase == "make" || phase == "both")
		{
			Stopwatch sw = Stopwatch.StartNew();
			string tile = grid > 1 ? Path.Combine(dir, "ac3_" + shape + "_tile.j2k") : file;
			SynthJ2k.Write(spec, tile);
			double made = sw.Elapsed.TotalSeconds;
			long blocks = spec.CodeBlocksInGeometry;
			if (grid > 1)
			{
				Replicate(tile, file, grid, spec.Width);
				blocks *= (long)grid * grid;
				File.Delete(tile);
			}
			Say("made: " + name + "; geometry " + (spec.Width * (long)grid) + " x " + (spec.Height * (long)grid) + ", " + spec.Levels + " levels, " + spec.Layers + " layers; " + blocks.ToString("N0", CultureInfo.InvariantCulture) + " code-blocks, " + spec.CodeBlocksWithData.ToString("N0", CultureInfo.InvariantCulture) + (grid > 1 ? " with data per tile" : " with data") + "; file " + (new FileInfo(file).Length >> 20) + " MB; made in " + F(made) + " s; load " + Load());
		}
		if (phase == "read" || phase == "both")
		{
			string cache = Path.Combine(dir, "ac3_cache_" + shape);
			if (Directory.Exists(cache)) Directory.Delete(cache, true);
			J2kOptions Opt() => new J2kOptions { IndexCacheFolder = cache, IndexCacheMinBytes = 0 };
			string loadStart = Load();
			long peak0 = PeakResidentBytes();
			Stopwatch sw = Stopwatch.StartNew();
			using (Jp2Image img = Jp2Image.Open(file, Opt()))
			{
				double open = sw.Elapsed.TotalSeconds;
				int w = img.Width, h = img.Height;
				int red = 0;
				while ((long)img.Codestream.ComponentWidth(0, red) * img.Codestream.ComponentHeight(0, red) > 4_000_000L && red < img.Codestream.MaxReduction) red++;
				sw.Restart();
				int ow = img.Codestream.ComponentWidth(0, red), oh = img.Codestream.ComponentHeight(0, red);
				int[] ov = img.ReadWindow(0, 0, 0, ow, oh, red);
				double overview = sw.Elapsed.TotalSeconds;
				Say("open " + F(open) + " s (tile-part index: " + img.Codestream.IndexSource + ", " + img.Codestream.TilePartCount + " tile-parts); overview of the whole raster at 1/" + (1 << red) + " (" + ow + " x " + oh + ", the cell budget of the audit) " + F(overview) + " s");
				long a0 = GC.GetTotalAllocatedBytes(true);
				sw.Restart();
				int cx = w / 2 - 300, cy = h / 2 - 300;
				int[] first = img.ReadWindow(0, cx, cy, 600, 600);
				double firstS = sw.Elapsed.TotalSeconds;
				long alloc = GC.GetTotalAllocatedBytes(true) - a0;
				Say("first window of 600 x 600 cells (300 m at 0.5 m) at full detail " + F(firstS) + " s (packet headers of " + img.Codestream.PacketsParsed + " packets in the index pass, " + img.Codestream.CodeBlocksDecoded + " code-blocks decoded); compact header state peak " + (img.Codestream.IndexStatePeakBytes >> 20) + " MB; allocated " + (alloc >> 20) + " MB; resident peak of the process " + (PeakResidentBytes() >> 20) + " MB (before: " + (peak0 >> 20) + " MB); load " + loadStart + " to " + Load());
				sw.Restart();
				int[] inner = img.ReadWindow(0, cx + 100, cy + 100, 300, 300);
				double secondS = sw.Elapsed.TotalSeconds;
				Say("a window of 300 x 300 inside the first one " + F(secondS) + " s (served from the kept code-blocks: " + img.Codestream.LargeTileCacheHits + " hit)");
				for (int y = 0; y < 300; y += 29) for (int x = 0; x < 300; x += 31) Assert.Equal(first[(100 + y) * 600 + 100 + x], inner[y * 300 + x]);
				sw.Restart();
				int[] other = img.ReadWindow(0, Math.Min(w - 600, w / 2 + 5000), Math.Max(0, h / 2 - 3000), 600, 600);
				Say("a window of 600 x 600 elsewhere " + F(sw.Elapsed.TotalSeconds) + " s (needs its own walk of the headers)");
				sw.Restart();
				int[] far = img.ReadWindow(0, w - 700, h - 700, 600, 600);
				Say("a window of 600 x 600 at the far end of the file (the last precincts: the walk of what the first window had not reached) " + F(sw.Elapsed.TotalSeconds) + " s");
				GC.KeepAlive(far);
				sw.Restart();
				int[] again1 = img.ReadWindow(0, w / 2 - 300, h / 2 - 300, 600, 600);
				Say("the first window again, after the far one " + F(sw.Elapsed.TotalSeconds) + " s (the checkpoints jump to its precincts)");
				GC.KeepAlive(again1);
				GC.KeepAlive(ov);
				GC.KeepAlive(other);
			}
			sw.Restart();
			using (Jp2Image again = Jp2Image.Open(file, Opt()))
			{
				double open2 = sw.Elapsed.TotalSeconds;
				sw.Restart();
				again.ReadWindow(0, again.Width / 2 - 300, again.Height / 2 - 300, 600, 600);
				Say("second open of the same file in a new reader: open " + F(open2) + " s, the same first window " + F(sw.Elapsed.TotalSeconds) + " s (index: " + again.Codestream.IndexSource + ", packets parsed in the index pass " + again.Codestream.PacketsParsed + "); resident peak of the process " + (PeakResidentBytes() >> 20) + " MB; load " + Load());
			}
		}
	}

	/// <summary>Writes two synthetic files (the same blocks without and with precincts) and what this decoder reads from them, for tools/fixac/xcheck_openjpeg.py to compare with OpenJPEG; runs only when TERRA_AC_XCHECK_DIR is set.</summary>
	[Fact]
	public void WriteTheSyntheticFilesAndOurWindowsForTheOpenJpegCrossCheck()
	{
		string dir = Environment.GetEnvironmentVariable("TERRA_AC_XCHECK_DIR");
		if (string.IsNullOrEmpty(dir)) return;
		Directory.CreateDirectory(dir);
		List<string> list = new List<string>();
		foreach ((string name, int[] pe) in new[] { ("plain", (int[])null), ("prec", new[] { 6, 7, 7, 8, 8, 9 }) })
		{
			SynthSpec sp = new SynthSpec { Width = 3000, Height = 2200, Levels = 5, Xcb = 3, Ycb = 3, Layers = 4, Density = 0.7, PrecinctExp = pe };
			string f = Path.Combine(dir, name + ".j2k");
			SynthJ2k.Write(sp, f);
			using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				int k = 0;
				foreach ((int x, int y, int w, int h, int red) in new[] { (0, 0, 3000, 2200, 0), (900, 700, 300, 260, 0), (1100, 800, 40, 30, 0), (0, 0, 750, 550, 2), (1400, 1000, 200, 150, 0) })
				{
					int[] v = img.ReadWindow(0, x, y, w, h, red);
					byte[] b = new byte[v.Length * 4];
					Buffer.BlockCopy(v, 0, b, 0, b.Length);
					string o = name + "_" + k + ".bin";
					File.WriteAllBytes(Path.Combine(dir, o), b);
					list.Add(name + ".j2k " + red + " " + x + " " + y + " " + w + " " + h + " " + o);
					k++;
				}
			}
		}
		File.WriteAllLines(Path.Combine(dir, "windows.txt"), list);
	}
}
