using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Terra.Core;
using Terra.IO.Jp2;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>
/// The JPEG 2000 Part 1 decoder (Terra.IO.Jp2) against what OpenJPEG decoded from the same files: bit-exact for the reversible 5/3 transform, within one level for the irreversible 9/7, at full and at reduced
/// resolution, whole and in windows. Each test names the marker or the coding feature that its file exercises.
/// </summary>
public sealed class Jp2DecoderTests
{
	private static void Check(string name, int windows = 4)
	{
		JsonElement e = Jp2Fixtures.Manifest.GetProperty(name);
		int tol = e.GetProperty("tolerance").GetInt32();
		int[] expected = Jp2Fixtures.Expected();
		using (Jp2Image img = Jp2Image.Open(Jp2Fixtures.Codec(Path.GetFileName(e.GetProperty("file").GetString())), new J2kOptions { IndexCacheFolder = "" }))
		{
			Random rnd = new Random(name.GetHashCode() & 0xFFFF);
			foreach (JsonElement red in e.GetProperty("reductions").EnumerateArray())
			{
				int reduce = red.GetProperty("reduce").GetInt32();
				int c = 0;
				foreach (JsonElement comp in red.GetProperty("components").EnumerateArray())
				{
					int w = comp.GetProperty("w").GetInt32(), h = comp.GetProperty("h").GetInt32(), off = comp.GetProperty("offset").GetInt32();
					Assert.Equal(w, img.Codestream.ComponentWidth(c, reduce));
					Assert.Equal(h, img.Codestream.ComponentHeight(c, reduce));
					int[] got = img.ReadWindow(c, 0, 0, w, h, reduce);
					AssertClose(name + " component " + c + " reduce " + reduce, expected, off, w, 0, 0, w, h, got, tol);
					for (int k = 0; k < windows && w > 2 && h > 2; k++)
					{
						int ww = rnd.Next(1, w + 1), hh = rnd.Next(1, h + 1), xx = rnd.Next(0, w - ww + 1), yy = rnd.Next(0, h - hh + 1);
						int[] part = img.ReadWindow(c, xx, yy, ww, hh, reduce);
						AssertClose(name + " window " + xx + "," + yy + " " + ww + "x" + hh + " of component " + c + " reduce " + reduce, expected, off, w, xx, yy, ww, hh, part, tol);
					}
					c++;
				}
			}
		}
	}

	private static void AssertClose(string what, int[] expected, int off, int stride, int x0, int y0, int w, int h, int[] got, int tol)
	{
		Assert.Equal(w * h, got.Length);
		for (int y = 0; y < h; y++)
		{
			for (int x = 0; x < w; x++)
			{
				int a = expected[off + (y0 + y) * stride + x0 + x];
				int b = got[y * w + x];
				if (Math.Abs(a - b) > tol)
				{
					Assert.Fail(what + ": sample (" + (x0 + x) + "," + (y0 + y) + ") is " + b + ", OpenJPEG says " + a + " (tolerance " + tol + ")");
				}
			}
		}
	}

	[Fact] public void SingleLevelReversible16BitUnsigned() => Check("rev_1level_u16");
	[Fact] public void FiveLevelReversible16BitUnsigned() => Check("rev_5level_u16");
	[Fact] public void SignedSamples16Bit() => Check("rev_s16");
	[Fact] public void EightBitUnsignedAndSigned() { Check("rev_u8"); Check("rev_s8"); }
	[Fact] public void TwelveBitAndOneBitSamples() { Check("rev_u12"); Check("rev_u1"); }
	[Fact] public void TwentyFourBitSignedSamples() => Check("rev_s24");
	[Fact] public void ProgressionLrcp() => Check("prog0_tiled_layers");
	[Fact] public void ProgressionRlcp() => Check("prog1_tiled_layers");
	[Fact] public void ProgressionRpcl() => Check("prog2_tiled_layers");
	[Fact] public void ProgressionPcrl() => Check("prog3_tiled_layers");
	[Fact] public void ProgressionCprl() => Check("prog4_tiled_layers");
	[Fact] public void CodeBlockStyleBypass() => Check("style_bypass");
	[Fact] public void CodeBlockStyleReset() => Check("style_reset");
	[Fact] public void CodeBlockStyleTermAll() => Check("style_termall");
	[Fact] public void CodeBlockStyleVerticallyCausal() => Check("style_vertcausal");
	[Fact] public void CodeBlockStylePredictableTermination() => Check("style_predterm");
	[Fact] public void CodeBlockStyleSegmentationSymbols() => Check("style_segsym");
	[Fact] public void CodeBlockStyleAllFlagsAndBypassWithTermAll() { Check("style_all"); Check("style_bypass_termall"); }
	[Fact] public void CodeBlockSizesFrom4x4To32x128() { Check("cb_4x4"); Check("cb_32x128"); }
	[Fact] public void SopEphPltAndTlmMarkers() => Check("sop_eph_plt_tlm");
	[Fact] public void TilePartsSplitByResolutionAndByLayer() { Check("tileparts_resolution"); Check("tileparts_layer"); }
	[Fact] public void ReversibleComponentTransformAndThreeComponents() { Check("mct_rct"); Check("three_components"); }
	[Fact] public void FourComponentsOf16Bit() => Check("four_components_16");
	[Fact] public void RegionOfInterestMaxShift() => Check("roi_maxshift");
	[Fact] public void ProgressionOrderChangeVolumes() => Check("poc_two_volumes");
	[Fact] public void SubsampledComponents() => Check("subsampled_chroma");
	[Fact] public void ImageAndTileOriginsThatAreNotZero() => Check("image_and_tile_offset");
	[Fact] public void IrreversibleNineSevenWithinOneLevel() { Check("irreversible_u16"); Check("irreversible_s16_tiled"); }
	[Fact] public void IrreversibleComponentTransformWithinTwoLevels() => Check("irreversible_mct");
	[Fact] public void CodestreamInsideAJp2FileWithBoxes() => Check("raw_codestream_in_jp2");

	[Fact]
	public void EveryFixtureOfTheManifestIsCoveredByAFactAboveAndDecodes()
	{
		foreach (string name in Jp2Fixtures.Names) Check(name, 2);
	}

	[Fact]
	public void OneThreadAndFourThreadsGiveTheSameSamples()
	{
		string f = Jp2Fixtures.Codec("irreversible_s16_tiled.j2k");
		using (Jp2Image a = Jp2Image.Open(f, new J2kOptions { Threads = 1, IndexCacheFolder = "" }))
		using (Jp2Image b = Jp2Image.Open(f, new J2kOptions { Threads = 4, IndexCacheFolder = "" }))
		{
			Assert.Equal(a.ReadAll(0), b.ReadAll(0));
		}
	}

	[Fact]
	public void TheMainHeaderIsDescribedWithoutAPassOverTheFile()
	{
		using (Jp2Image img = Jp2Image.OpenHeader(Jp2Fixtures.Codec("prog2_tiled_layers.j2k")))
		{
			Assert.Equal(100, img.Width);
			Assert.Equal(90, img.Height);
			Assert.Equal(1, img.Components);
			Assert.Equal(12, img.Codestream.BitDepth(0));
			Assert.False(img.Codestream.IsSigned(0));
			Assert.Equal(2, img.Codestream.ProgressionOrder);
			Assert.Equal(3, img.Codestream.QualityLayers);
			Assert.True(img.Codestream.Reversible);
			Assert.Equal(3, img.Codestream.DecompositionLevels);
			Assert.Equal(48, img.Codestream.TileWidth);
		}
	}

	[Fact]
	public void AReductionBeyondTheDecompositionLevelsIsRefusedWithAnExplanation()
	{
		using (Jp2Image img = Jp2Image.Open(Jp2Fixtures.Codec("rev_1level_u16.j2k"), new J2kOptions { IndexCacheFolder = "" }))
		{
			Assert.Equal(1, img.Codestream.MaxReduction);
			ArgumentOutOfRangeException ex = Assert.Throws<ArgumentOutOfRangeException>(() => img.ReadWindow(0, 0, 0, 1, 1, 2));
			Assert.Contains("decomposition levels", ex.Message);
		}
	}

	[Fact]
	public void AWindowOutsideTheImageIsRefused()
	{
		using (Jp2Image img = Jp2Image.Open(Jp2Fixtures.Codec("rev_s16.j2k"), new J2kOptions { IndexCacheFolder = "" }))
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => img.ReadWindow(0, 60, 0, 20, 5));
			Assert.Throws<ArgumentOutOfRangeException>(() => img.ReadWindow(0, -1, 0, 5, 5));
		}
	}

	// ---- the walk of a tile that is too large to keep: checkpoints and bounded memory ----

	[Fact]
	public void ATileWalkedInsteadOfKeptGivesTheSameSamplesInEveryPositionOrder()
	{
		int[] expected = Jp2Fixtures.Expected();
		foreach (string name in new[] { "walk_rpcl_small_precincts", "prog2_tiled_layers", "prog3_tiled_layers", "prog4_tiled_layers" })
		{
			JsonElement e = Jp2Fixtures.Manifest.GetProperty(name);
			using (Jp2Image img = Jp2Image.Open(Jp2Fixtures.Codec(Path.GetFileName(e.GetProperty("file").GetString())), new J2kOptions { IndexCacheFolder = "", RetainAllBlockLimit = 1 }))
			{
				JsonElement red0 = e.GetProperty("reductions")[0];
				int c = 0;
				foreach (JsonElement comp in red0.GetProperty("components").EnumerateArray())
				{
					int w = comp.GetProperty("w").GetInt32(), h = comp.GetProperty("h").GetInt32(), off = comp.GetProperty("offset").GetInt32();
					int[] got = img.ReadWindow(c, 3, 2, w - 6, h - 4);
					AssertClose(name + " walked", expected, off, w, 3, 2, w - 6, h - 4, got, 0);
					c++;
				}
			}
		}
	}

	[Fact]
	public void ATileThatCannotBeKeptAndHasLayersOrResolutionsOutermostIsRefusedWithAnExplanationNotDecodedWithUnboundedMemory()
	{
		using (Jp2Image img = Jp2Image.Open(Jp2Fixtures.Codec("sop_eph_plt_tlm.j2k"), new J2kOptions { IndexCacheFolder = "", RetainAllBlockLimit = 1 }))
		{
			InflateLimitException ex = Assert.Throws<InflateLimitException>(() => img.ReadWindow(0, 0, 0, 20, 20));
			Assert.Contains("cannot be walked with bounded memory", ex.Message);
		}
	}
}
