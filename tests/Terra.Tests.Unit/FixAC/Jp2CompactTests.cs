using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.IO.Jp2;
using Terra.Tests.FixAA;
using Xunit;

namespace Terra.Tests.FixAC;

/// <summary>
/// Fix round AC-1: a JPEG 2000 file whose precinct (a file written without precinct sizes has one per resolution) holds millions of code-blocks must open and give a window in bounded memory.
/// The compact packet-header state must give the same samples as the ordinary state on every fixture, and the memory and the time must grow linearly with the number of code-blocks.
/// </summary>
[Collection("WorkingFolder")]
public sealed class Jp2CompactTests
{
	private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

	private static J2kOptions Ordinary(bool walk = false) => new J2kOptions { IndexCacheFolder = "", CompactPrecinctBlocks = int.MaxValue, RetainAllBlockLimit = walk ? 1 : 400000 };

	private static J2kOptions Compact(bool walk = false) => new J2kOptions { IndexCacheFolder = "", CompactPrecinctBlocks = 1, RetainAllBlockLimit = walk ? 1 : 400000 };

	[Fact]
	public void EveryFixtureGivesTheSameSamplesThroughTheCompactStateAsThroughTheOrdinaryState()
	{
		int checkedFiles = 0;
		foreach (string name in Jp2Fixtures.Names)
		{
			JsonElement e = Jp2Fixtures.Manifest.GetProperty(name);
			string file = Jp2Fixtures.Codec(Path.GetFileName(e.GetProperty("file").GetString()));
			using (Jp2Image a = Jp2Image.Open(file, Ordinary()))
			using (Jp2Image b = Jp2Image.Open(file, Compact()))
			{
				Random rnd = new Random(name.GetHashCode() & 0xFFFF);
				foreach (JsonElement red in e.GetProperty("reductions").EnumerateArray())
				{
					int reduce = red.GetProperty("reduce").GetInt32();
					int c = 0;
					foreach (JsonElement comp in red.GetProperty("components").EnumerateArray())
					{
						int w = comp.GetProperty("w").GetInt32(), h = comp.GetProperty("h").GetInt32();
						Assert.True(a.ReadWindow(c, 0, 0, w, h, reduce).SequenceEqual(b.ReadWindow(c, 0, 0, w, h, reduce)), name + " component " + c + " reduce " + reduce + " whole");
						for (int k = 0; k < 2 && w > 2 && h > 2; k++)
						{
							int ww = rnd.Next(1, w + 1), hh = rnd.Next(1, h + 1), xx = rnd.Next(0, w - ww + 1), yy = rnd.Next(0, h - hh + 1);
							Assert.True(a.ReadWindow(c, xx, yy, ww, hh, reduce).SequenceEqual(b.ReadWindow(c, xx, yy, ww, hh, reduce)), name + " window " + xx + "," + yy + " " + ww + "x" + hh);
						}
						c++;
					}
				}
			}
			checkedFiles++;
		}
		Assert.True(checkedFiles >= 38, "every fixture of the manifest was compared (" + checkedFiles + ")");
	}

	[Fact]
	public void TheFixturesThatAreWalkedInsteadOfKeptGiveTheSameSamplesWithTheCompactState()
	{
		foreach (string name in new[] { "walk_rpcl_small_precincts", "prog2_tiled_layers", "prog3_tiled_layers", "prog4_tiled_layers" })
		{
			JsonElement e = Jp2Fixtures.Manifest.GetProperty(name);
			string file = Jp2Fixtures.Codec(Path.GetFileName(e.GetProperty("file").GetString()));
			using (Jp2Image a = Jp2Image.Open(file, Ordinary(true)))
			using (Jp2Image b = Jp2Image.Open(file, Compact(true)))
			{
				JsonElement red0 = e.GetProperty("reductions")[0];
				int c = 0;
				foreach (JsonElement comp in red0.GetProperty("components").EnumerateArray())
				{
					int w = comp.GetProperty("w").GetInt32(), h = comp.GetProperty("h").GetInt32();
					Assert.True(a.ReadWindow(c, 3, 2, w - 6, h - 4).SequenceEqual(b.ReadWindow(c, 3, 2, w - 6, h - 4)), name + " walked, compact");
					int w1 = a.Codestream.ComponentWidth(c, 1), h1 = a.Codestream.ComponentHeight(c, 1);
					Assert.True(a.ReadWindow(c, 0, 0, w1, h1, 1).SequenceEqual(b.ReadWindow(c, 0, 0, w1, h1, 1)), name + " walked, compact, reduced");
					c++;
				}
			}
		}
	}

	private static string Temp(string tag) => Jp2Fixtures.NewTemp(tag);

	private static int[] Window(string file, J2kOptions o, int x, int y, int w, int h, int reduce = 0)
	{
		using (Jp2Image img = Jp2Image.Open(file, o)) return img.ReadWindow(0, x, y, w, h, reduce);
	}

	[Fact]
	public void ASyntheticFileCodedWithAndWithoutPrecinctsGivesTheSameWindowsAndTheCompactStateEqualsTheOrdinaryOne()
	{
		string dir = Temp("synth1");
		try
		{
			SynthSpec plain = new SynthSpec { Width = 3000, Height = 2200, Levels = 5, Xcb = 3, Ycb = 3, Layers = 4, Density = 0.7 };
			SynthSpec prec = new SynthSpec { Width = 3000, Height = 2200, Levels = 5, Xcb = 3, Ycb = 3, Layers = 4, Density = 0.7, PrecinctExp = new[] { 6, 7, 7, 8, 8, 9 } };
			string f0 = Path.Combine(dir, "plain.j2k"), f1 = Path.Combine(dir, "prec.j2k");
			SynthJ2k.Write(plain, f0);
			SynthJ2k.Write(prec, f1);
			Assert.True(plain.CodeBlocksWithData > 5000, "the file carries data in " + plain.CodeBlocksWithData + " code-blocks");
			Assert.Equal(plain.CodeBlocksWithData, prec.CodeBlocksWithData);
			foreach ((int x, int y, int w, int h, int red) in new[] { (900, 700, 300, 260, 0), (0, 0, 375, 275, 3), (1100, 800, 40, 30, 0), (200, 150, 900, 700, 1) })
			{
				int[] a = Window(f0, Ordinary(), x, y, w, h, red);
				int[] b = Window(f0, Compact(), x, y, w, h, red);
				int[] c = Window(f1, Compact(), x, y, w, h, red);
				int[] d = Window(f1, Ordinary(), x, y, w, h, red);
				Assert.True(a.SequenceEqual(b), "no precincts: compact equals ordinary, window " + x + "," + y + " reduce " + red);
				Assert.True(a.SequenceEqual(c), "the same blocks coded in precincts decode to the same samples, window " + x + "," + y + " reduce " + red);
				Assert.True(a.SequenceEqual(d));
				Assert.True(a.Any(v => v != 0) || red > 0 || x < 800, "the window holds decoded data");
			}
			// the walk (a tile too large to keep) with checkpoints and the compact state
			int[] walked = Window(f1, Compact(true), 900, 700, 300, 260);
			Assert.True(walked.SequenceEqual(Window(f0, Ordinary(), 900, 700, 300, 260)));
			int[] walkedPlain = Window(f0, Compact(true), 900, 700, 300, 260);
			Assert.True(walkedPlain.SequenceEqual(walked), "a single precinct per resolution, walked in position order");
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void ABandOfFourMillionCodeBlocksOpensAndGivesAWindowWithItsStateUnderTheLimit()
	{
		string dir = Temp("synth2");
		try
		{
			// 16,384 x 16,384 samples in 4 x 4 code-blocks, no precinct sizes: 4.2 million code-blocks in each of the three bands of the top resolution, 17 million in all
			SynthSpec s = new SynthSpec { Width = 16384, Height = 16384, Levels = 5, Xcb = 2, Ycb = 2, Layers = 3, Density = 0.02 };
			string f = Path.Combine(dir, "huge.j2k");
			Stopwatch sw = Stopwatch.StartNew();
			SynthJ2k.Write(s, f);
			double made = sw.Elapsed.TotalSeconds;
			Assert.True(s.CodeBlocksInGeometry > 16_000_000, "the geometry has " + s.CodeBlocksInGeometry + " code-blocks");
			sw.Restart();
			using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				double open = sw.Elapsed.TotalSeconds;
				sw.Restart();
				long alloc0 = GC.GetTotalAllocatedBytes(true);
				int[] w = img.ReadWindow(0, 8100, 8000, 400, 300);
				double read = sw.Elapsed.TotalSeconds;
				long alloc = GC.GetTotalAllocatedBytes(true) - alloc0;
				Assert.Equal(400 * 300, w.Length);
				Assert.True(w.Any(v => v != 0), "the window holds decoded data");
				long peak = img.Codestream.IndexStatePeakBytes;
				long topBlocks = 3L * 4194304;
				Assert.True(peak > 0, "the compact state was used");
				Assert.True(peak < 6L * topBlocks, "the state peaked at " + (peak >> 20) + " MB for " + topBlocks + " code-blocks of the top resolution");
				Assert.True(peak < 100L << 20);
				Assert.True(alloc < 3 * peak + (200L << 20), "the read allocated " + (alloc >> 20) + " MB");
				Assert.True(read < 240.0, "the window took " + F(read) + " s");
				Assert.True(open < 5.0, "the open took " + F(open) + " s");
				Console.WriteLine("AC-1 huge band: made in " + F(made) + " s, " + s.FileBytes + " bytes, open " + F(open) + " s, window " + F(read) + " s, state peak " + (peak >> 20) + " MB, allocated " + (alloc >> 20) + " MB");
			}
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void TimeAndMemoryOfTheHeaderWalkGrowLinearlyWithTheNumberOfCodeBlocks()
	{
		string dir = Temp("synth3");
		try
		{
			List<(long blocks, long top, double seconds, long state, long alloc, long bytes)> rows = new List<(long, long, double, long, long, long)>();
			foreach (int side in new[] { 4096, 8192, 16384 })
			{
				SynthSpec s = new SynthSpec { Width = side, Height = side, Levels = 5, Xcb = 2, Ycb = 2, Layers = 3, Density = 0.02 };
				string f = Path.Combine(dir, "s" + side + ".j2k");
				SynthJ2k.Write(s, f);
				using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
				{
					if (side == 4096) img.ReadWindow(0, 1800, 1900, 200, 150); // warms the compiler up
				}
				using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
				{
					long a0 = GC.GetTotalAllocatedBytes(true);
					Stopwatch sw = Stopwatch.StartNew();
					int[] w = img.ReadWindow(0, side / 2 - 200, side / 2 - 150, 400, 300);
					double sec = sw.Elapsed.TotalSeconds;
					Assert.Equal(400 * 300, w.Length);
					rows.Add((s.CodeBlocksInGeometry, 3L * (side / 8) * (side / 8), sec, img.Codestream.IndexStatePeakBytes, GC.GetTotalAllocatedBytes(true) - a0, s.FileBytes));
				}
			}
			foreach (var r in rows) Console.WriteLine("AC-1 scaling: " + r.blocks + " code-blocks in all, " + r.top + " in the top resolution, window in " + F(r.seconds) + " s, state " + (r.state >> 10) + " KB (" + F((double)r.state / r.top) + " bytes per top block), allocated " + (r.alloc >> 20) + " MB, file " + (r.bytes >> 10) + " KB");
			for (int i = 1; i < rows.Count; i++)
			{
				double blockRatio = (double)rows[i].blocks / rows[i - 1].blocks;
				Assert.InRange(blockRatio, 3.9, 4.1);
				double stateRatio = (double)rows[i].state / rows[i - 1].state;
				Assert.InRange(stateRatio, 3.6, 4.4);
				Assert.True(rows[i].alloc < (30L << 20) + 3 * rows[i].state, "allocated " + (rows[i].alloc >> 20) + " MB for a state of " + (rows[i].state >> 20) + " MB");
			}
			foreach (var r in rows) Assert.InRange((double)r.state / r.top, 2.0, 6.0);
			// the time: four times the blocks must not cost more than about eight times the time (a quadratic walk would cost sixteen)
			Assert.True(rows[2].seconds < 10.0 * Math.Max(rows[1].seconds, 0.02), "8192 -> 16384: " + F(rows[1].seconds) + " s -> " + F(rows[2].seconds) + " s");
			Assert.True(rows[2].seconds < 40.0 * Math.Max(rows[0].seconds, 0.02));
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}

	[Fact]
	public void DamagedAndCutFilesGiveOnlyCleanFailuresThroughTheCompactStateAndTheWalk()
	{
		Random rnd = new Random(20231);
		int reads = 0, refusals = 0;
		foreach (string name in new[] { "prog2_tiled_layers.j2k", "style_all.j2k", "tileparts_resolution.j2k", "sop_eph_plt_tlm.j2k", "walk_rpcl_small_precincts.j2k" })
		{
			byte[] whole = File.ReadAllBytes(Jp2Fixtures.Codec(name));
			for (int k = 0; k < 140; k++)
			{
				byte[] b = (byte[])whole.Clone();
				if (k <= 40) Array.Resize(ref b, whole.Length * k / 40);
				else
				{
					int n = 1 + rnd.Next(4);
					for (int d = 0; d < n; d++) b[rnd.Next(b.Length)] = (byte)rnd.Next(256);
				}
				foreach (bool walk in new[] { false, true })
				{
					Stopwatch sw = Stopwatch.StartNew();
					try
					{
						using (MemoryStream ms = new MemoryStream(b))
						using (Jp2Image img = Jp2Image.Open(ms, "damaged", new J2kOptions { IndexCacheFolder = "", Threads = 1, CompactPrecinctBlocks = 1, RetainAllBlockLimit = walk ? 1 : 400000 }))
						{
							int w = Math.Min(img.Codestream.ComponentWidth(0, 0), 64), h = Math.Min(img.Codestream.ComponentHeight(0, 0), 64);
							img.ReadWindow(0, 0, 0, w, h, 0);
							reads++;
						}
					}
					catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException || e is NotSupportedException || e is InflateLimitException || e is ArgumentOutOfRangeException || e is TerraException)
					{
						refusals++;
					}
					Assert.True(sw.Elapsed.TotalSeconds < 10.0, name + " damage " + k + " took " + F(sw.Elapsed.TotalSeconds) + " s");
				}
			}
		}
		Assert.True(reads > 100 && refusals > 100, "reads " + reads + ", refusals " + refusals);
	}
}
