using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.IO.Jp2;
using Terra.Tests.FixAA;
using Xunit;

namespace Terra.Tests.FixAC;

/// <summary>
/// The case that fix round AC exists for, written against the public reader only (default options): a file made WITHOUT precinct sizes has one precinct per resolution, and the top resolution of a large raster
/// has millions of code-blocks in each band of it. The reader of fix round AA refused such a band above 6 million code-blocks and, below that, asked for 160 bytes and an object per code-block; the first run of
/// this test on that code (docs/FIXAC.md gives its log) ended in the refusal of the memory limit.
/// </summary>
[Collection("WorkingFolder")]
public sealed class Jp2HugePrecinctTests
{
	[Fact]
	public void AFileWithoutPrecinctSizesAndFourMillionCodeBlocksInEachBandOfItsTopResolutionOpensAndGivesAWindow()
	{
		string dir = Jp2Fixtures.NewTemp("huge");
		try
		{
			// 16,384 x 16,384 samples in 4 x 4 code-blocks, one precinct per resolution: 4.2 million code-blocks in each of the three bands of the top resolution, 17 million in all
			SynthSpec s = new SynthSpec { Width = 16384, Height = 16384, Levels = 5, Xcb = 2, Ycb = 2, Layers = 3, Density = 0.02 };
			string f = Path.Combine(dir, "huge.j2k");
			SynthJ2k.Write(s, f);
			Assert.True(s.CodeBlocksInGeometry > 16_000_000);
			Stopwatch sw = Stopwatch.StartNew();
			using (Jp2Image img = Jp2Image.Open(f, new J2kOptions { IndexCacheFolder = "" }))
			{
				int[] w = img.ReadWindow(0, 8100, 8000, 400, 300);
				Assert.Equal(400 * 300, w.Length);
				Assert.True(w.Any(v => v != 0), "the window holds decoded data");
				// the same window cut out of a window around it
				int[] big = img.ReadWindow(0, 8000, 7900, 600, 500);
				for (int y = 0; y < 300; y += 7) for (int x = 0; x < 400; x += 11) Assert.Equal(w[y * 400 + x], big[(y + 100) * 600 + x + 100]);
			}
			Assert.True(sw.Elapsed.TotalSeconds < 240.0, "took " + sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
		}
		finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
	}
}
