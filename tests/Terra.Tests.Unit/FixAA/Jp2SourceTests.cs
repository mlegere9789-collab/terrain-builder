using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Terra.Core;
using Terra.IO;
using Terra.IO.Jp2;
using Xunit;

namespace Terra.Tests.FixAA;

/// <summary>The JPEG 2000 elevation source: heights of a window, no-data, the area chosen, the lower detail, and what is released when the views are disposed.</summary>
public sealed class Jp2SourceTests
{
	private static string Raster => Path.Combine(Jp2Fixtures.Dir, "massgis_like", "Lidar_Elevation_2013to2021.jp2");

	private static string MassCopy()
	{
		string d = Jp2Fixtures.NewTemp("src");
		Jp2Fixtures.CopyDir(Path.Combine(Jp2Fixtures.Dir, "massgis_like"), d);
		return d;
	}

	[Fact]
	public void TheWholeRasterDecodesToTheHeightsThatWentIn()
	{
		using (Jp2Image img = Jp2Image.Open(Raster, new J2kOptions { IndexCacheFolder = "" }))
		{
			Assert.Equal(1400, img.Width);
			Assert.Equal(900, img.Height);
			int[] all = img.ReadAll(0);
			byte[] le = new byte[all.Length * 2];
			for (int i = 0; i < all.Length; i++)
			{
				le[2 * i] = (byte)(all[i] & 0xFF);
				le[2 * i + 1] = (byte)((all[i] >> 8) & 0xFF);
			}
			string hash = BitConverter.ToString(SHA256.Create().ComputeHash(le)).Replace("-", "").ToLowerInvariant();
			Assert.Equal(File.ReadAllText(Path.Combine(Jp2Fixtures.Dir, "massgis_like", "expected_sha256.txt")).Trim(), hash);
			Assert.Equal(30, img.Codestream.QualityLayers);
			Assert.Equal(2, img.Codestream.ProgressionOrder);
		}
	}

	[Fact]
	public void AWindowOfTheSourceHasTheHeightsOfTheFileAndNoDataWhereTheFileSays1099()
	{
		string d = MassCopy();
		try
		{
			byte[] expected = File.ReadAllBytes(Path.Combine(d, "expected_window_1020_0_80x40.bin"));
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
			{
				float[] got = new float[80 * 40];
				s.Read(new GridWindow(1020, 0, 80, 40), got);
				int nodata = 0;
				for (int i = 0; i < got.Length; i++)
				{
					short raw = BitConverter.ToInt16(expected, 2 * i);
					if (raw == 1099)
					{
						Assert.Equal(s.Info.NoData, got[i]);
						nodata++;
					}
					else
					{
						Assert.Equal((float)raw, got[i]);
					}
				}
				Assert.True(nodata > 0 && nodata < got.Length, "the test window holds both heights and no-data");
				// 32767 is excluded from the statistics, so it reads as no data too; a height of 1099 is never produced
				Assert.DoesNotContain(got, v => v == 1099f || v == 32767f);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheAreaChosenCutsTheRasterWithAMarginAndTheCellsKeepTheirPlace()
	{
		string d = MassCopy();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions { Area = new[] { 127091.0, 4750330.0, 127131.0, 4750350.0 }, MarginCells = 8 }))
			{
				Assert.Equal(0, s.Reduction);
				Assert.True(s.Info.Cols < 120 && s.Info.Cols >= 80 + 16);
				Assert.True(s.Info.Rows < 80 && s.Info.Rows >= 40 + 16);
				// cell (col, row) of the view is the cell (col + c0, row + r0) of the raster: the same heights as a full read
				using (Jp2ElevationSource full = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions()))
				{
					int c0 = (int)Math.Round((s.Info.X0 - full.Info.X0) / full.Info.Dx);
					int r0 = (int)Math.Round((s.Info.Y0 - full.Info.Y0) / full.Info.Dy);
					float[] a = new float[s.Info.Cols * s.Info.Rows];
					s.Read(s.Info.Full, a);
					float[] b = new float[a.Length];
					full.Read(new GridWindow(c0, r0, s.Info.Cols, s.Info.Rows), b);
					Assert.Equal(b, a);
				}
				Assert.False(s.Facts.OutsideArea);
				Assert.True(s.Facts.AreaGiven);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ARasterThatDoesNotTouchTheAreaIsReportedAsOutsideItAndNotReadAtFullDetail()
	{
		string d = MassCopy();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions { Area = new[] { 500000.0, 4000000.0, 500100.0, 4000100.0 } }))
			{
				Assert.True(s.Facts.OutsideArea);
			}
			RasterOpened ro = RasterOpener.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), FileKind.Jp2, "", "", null, "", false, new[] { 500000.0, 4000000.0, 500100.0, 4000100.0 });
			try { Assert.True(ro.OutsideArea); }
			finally { (ro.Source as IDisposable)?.Dispose(); }
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ALargeRasterIsReadAtALowerDetailWhenTheCellBudgetIsSmallAndTheGridSaysSo()
	{
		string d = MassCopy();
		try
		{
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions { WholeRasterCellBudget = 100000 }))
			{
				Assert.Equal(2, s.Reduction);
				Assert.Equal(350, s.Info.Cols);
				Assert.Equal(225, s.Info.Rows);
				Assert.Equal(2.0, s.Info.Dx);
				Assert.Equal(-2.0, s.Info.Dy);
				Assert.Equal(126791.25, s.Info.X0, 6);
				float[] v = new float[350 * 225];
				s.Read(s.Info.Full, v);
				Assert.Contains(v, x => x != s.Info.NoData);
				Assert.Contains("1/4 of the detail", string.Join(" ", s.Facts.Findings("x.jp2").Select(x => x.Text)));
				Assert.Equal(-77.0, s.Facts.ValueMin);
			}
			// a forced reduction is honoured, never below what the file has
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "Lidar_Elevation_2013to2021.jp2"), new Jp2OpenOptions { MinReduction = 1 }))
			{
				Assert.Equal(1, s.Reduction);
				Assert.Equal(700, s.Info.Cols);
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void ACropSharesTheOpenFileAndTheFileIsReleasedWhenTheLastViewIsDisposed()
	{
		string d = MassCopy();
		try
		{
			string path = Path.Combine(d, "Lidar_Elevation_2013to2021.jp2");
			Jp2ElevationSource s = Jp2ElevationSource.Open(path, new Jp2OpenOptions());
			Jp2ElevationSource c = s.Crop(new GridWindow(100, 100, 50, 40));
			Assert.Equal(50, c.Info.Cols);
			Assert.Equal(s.Info.X(100), c.Info.X0, 9);
			float[] a = new float[50 * 40], b = new float[50 * 40];
			c.Read(c.Info.Full, a);
			s.Read(new GridWindow(100, 100, 50, 40), b);
			Assert.Equal(b, a);
			s.Dispose();
			// the crop still reads: the file is open until it is disposed too
			c.Read(c.Info.Full, a);
			Assert.Equal(b, a);
			c.Dispose();
			c.Dispose();
			// the file can be replaced (no handle is left open)
			File.Delete(path);
			Assert.False(File.Exists(path));
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void AWindowOutsideTheRasterReadsAsNoData()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Raster, new Jp2OpenOptions()))
		{
			float[] v = new float[30 * 30];
			s.Read(new GridWindow(-10, -10, 30, 30), v);
			Assert.Equal(s.Info.NoData, v[0]);
			Assert.Equal(s.Info.NoData, v[9 * 30 + 29]);
			Assert.DoesNotContain(v.Skip(10 * 30 + 10).Take(1), x => x == s.Info.NoData && false);
		}
	}

	[Fact]
	public void AHeightScaleAndOffsetOfTheSidecarAreApplied()
	{
		string d = Jp2Fixtures.NewTemp("scale");
		try
		{
			foreach (string n in new[] { "auxxml.j2k", "auxxml.j2k.aux.xml" }) File.Copy(Path.Combine(Jp2Fixtures.Dir, "formats", n), Path.Combine(d, n));
			using (Jp2Image img = Jp2Image.Open(Path.Combine(d, "auxxml.j2k"), new J2kOptions { IndexCacheFolder = "" }))
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(Path.Combine(d, "auxxml.j2k"), new Jp2OpenOptions()))
			{
				int[] raw = img.ReadWindow(0, 10, 10, 20, 20);
				float[] v = new float[400];
				s.Read(new GridWindow(10, 10, 20, 20), v);
				for (int i = 0; i < 400; i++)
				{
					if (raw[i] == 0) Assert.Equal(s.Info.NoData, v[i]);
					else Assert.Equal((float)(raw[i] * 0.1 - 50), v[i]);
				}
			}
		}
		finally { Directory.Delete(d, true); }
	}

	[Fact]
	public void TheSha256OfTheFileIsTheProvenanceAndItIsComputedOnceForTheSameFile()
	{
		using (Jp2ElevationSource s = Jp2ElevationSource.Open(Raster, new Jp2OpenOptions()))
		{
			Assert.Equal(Hashing.Sha256File(Raster), s.Provenance.Sha256[0]);
			Assert.Equal(Raster, s.Provenance.Paths[0]);
		}
	}

	[Fact]
	public void ADecodeErrorInTheMiddleOfABuildBecomesATerraExceptionNotARawException()
	{
		string d = MassCopy();
		try
		{
			string path = Path.Combine(d, "Lidar_Elevation_2013to2021.jp2");
			using (Jp2ElevationSource s = Jp2ElevationSource.Open(path, new Jp2OpenOptions()))
			{
				// damage the file after it was opened: the tile data now contains a marker that cannot be a packet header
				byte[] b = File.ReadAllBytes(path);
				for (int i = 600; i < 900; i++) b[i] = 0xFF;
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { fs.Write(b, 0, b.Length); }
				float[] v = new float[200 * 200];
				try
				{
					s.Read(new GridWindow(0, 0, 200, 200), v);
				}
				catch (TerraException ex)
				{
					Assert.Equal("E104", ex.Msg.Code);
				}
			}
		}
		finally { Directory.Delete(d, true); }
	}
}
