using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class ScalingBench
{
	public const double MinSeconds = 0.05;

	public const double MaxExponent = 1.25;

	public static double Exponent(IReadOnlyList<ScalePoint> pts)
	{
		List<ScalePoint> list = pts.Where((ScalePoint x) => x.Seconds >= 0.05 && x.Nodes > 0).ToList();
		if (list.Count >= 2)
		{
			if (list[list.Count - 1].Nodes >= 2 * list[0].Nodes)
			{
				double mx = list.Average((ScalePoint x) => Math.Log(x.Nodes));
				double my = list.Average((ScalePoint x) => Math.Log(x.Seconds));
				double num = list.Sum((ScalePoint x) => (Math.Log(x.Nodes) - mx) * (Math.Log(x.Nodes) - mx));
				if (num != 0.0)
				{
					return list.Sum((ScalePoint x) => (Math.Log(x.Nodes) - mx) * (Math.Log(x.Seconds) - my)) / num;
				}
				return double.NaN;
			}
		}
		return double.NaN;
	}

	public static double Surface(double x, double y)
	{
		return 20.0 + 6.0 * Math.Sin(x * 0.03) + 4.0 * Math.Cos(y * 0.02) + 0.05 * Math.Sin(x * 3.1 + y * 2.3);
	}

	private static double Best(int repeats, Action a)
	{
		double num = double.MaxValue;
		for (int i = 0; i < repeats; i++)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			a();
			num = Math.Min(num, stopwatch.Elapsed.TotalSeconds);
		}
		return num;
	}

	public static List<ScaleStage> RunStages(int[] sizes, int adaptiveMaxSide = 1000, Action<string>? log = null)
	{
		string[] array = new string[9] { "exact grid", "solid", "topology", "resample/verify", "contours", "adaptive TIN", "volume/area/centroid", "obj write+read+compare", "export mesh weld+closure" };
		List<ScalePoint>[] pts = array.Select((string _) => new List<ScalePoint>()).ToArray();
		foreach (int i in sizes)
		{
			GridInfo g = new GridInfo(1059000.0, 6306000.0, 0.5, -0.5, i, i, -9999f, "EPSG:2154", "EPSG:5720");
			float[] v = new float[(long)i * (long)i];
			Par.ForBlocks(i, 32, delegate(long r0, long r1)
			{
				for (long num2 = r0; num2 < r1; num2++)
				{
					for (int n = 0; n < i; n++)
					{
						v[num2 * i + n] = (float)Surface(g.X(n), g.Y((int)num2));
					}
				}
			});
			ArraySource src = new ArraySource(g, v);
			Aoi aoi = Aoi.Rect(g.X0, g.Y(i - 1), g.X(i - 1), g.Y0);
			int repeats = (((long)i * (long)i > 1000000) ? 1 : 2);
			long num = (long)i * (long)i;
			SurfaceResult top = null;
			SolidResult solid = null;
			double[] t = new double[array.Length];
			t[0] = Best(repeats, delegate
			{
				top = ExactGrid.Build(src, aoi, new SurfaceOptions
				{
					FaceBudget = long.MaxValue
				});
			});
			t[1] = Best(repeats, delegate
			{
				solid = SolidBuilder.Build(top, new SolidOptions
				{
					BaseElevation = -5.0
				});
			});
			t[2] = Best(repeats, delegate
			{
				Topology.Check(solid.Vertices, solid.Triangles);
			});
			t[3] = Best(repeats, delegate
			{
				Verifier.ResampleNodes(src, aoi, solid.Vertices, solid.Triangles, new ModelTransform());
			});
			t[4] = Best(repeats, delegate
			{
				ContourBuilder.Extract(top.Vertices, top.Triangles, 2.0);
			});
			t[5] = ((i <= adaptiveMaxSide) ? Best(1, delegate
			{
				AdaptiveTin.Build(src, aoi, new SurfaceOptions
				{
					Mode = SurfaceMode.AdaptiveTin,
					MaxError = 0.02,
					FaceBudget = long.MaxValue
				});
			}) : double.NaN);
			t[6] = Best(repeats, delegate
			{
				SolidIndependent.Compare(solid.Vertices, solid.Triangles, solid.TopTriangleCount, new SolidSpec("FLAT", -5.0), Topology.SignedVolume(solid.Vertices, solid.Triangles));
			});
			string tmp = Path.Combine(Path.GetTempPath(), "terra-scale-" + Guid.NewGuid().ToString("N") + ".obj");
			try
			{
				MeshData mesh = new MeshData(solid.Vertices, solid.Triangles);
				t[7] = Best(1, delegate
				{
					MeshFormats.WriteObj(tmp, mesh, "scale test");
					MeshData m2 = MeshFormats.ReadObj(tmp);
					MeshCompare.VertexDeviation(MeshCompare.UsedVertices(mesh), MeshCompare.UsedVertices(m2));
				});
			}
			finally
			{
				try
				{
					File.Delete(tmp);
				}
				catch
				{
				}
			}
			t[8] = Best(repeats, delegate
			{
				MeshData m = new MeshData(solid.Vertices, solid.Triangles);
				MeshWeld.VolumeAndClosure(m);
				MeshWeld.VolumeAndClosure(MeshWeld.Weld(m));
			});
			for (int l = 0; l < array.Length; l++)
			{
				if (!double.IsNaN(t[l]))
				{
					pts[l].Add(new ScalePoint(num, t[l], top.TriangleCount));
				}
			}
			log?.Invoke(System.FormattableString.Invariant($"n={i,5} nodes={num,11:N0} faces={top.TriangleCount,11:N0} | ") + string.Join(" ", array.Select((string nm, int k) => nm + " " + (double.IsNaN(t[k]) ? "-" : (t[k].ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "s")))));
		}
		return array.Select((string nm, int k) => new ScaleStage(nm, pts[k])).ToList();
	}

	private static double MosaicSurface(double x, double y)
	{
		return 200.0 + 150.0 * Math.Sin(x * 0.00029) * Math.Cos(y * 0.00021) + 20.0 * Math.Sin((x + y) * 0.011) + 0.3 * Math.Sin(x * 1.7 + y * 2.3);
	}

	public static List<(IElevationSource src, string name)> SyntheticTiles(int across, int down, int tileNodes = 2000)
	{
		List<(IElevationSource, string)> list = new List<(IElevationSource, string)>();
		for (int i = 0; i < down; i++)
		{
			for (int j = 0; j < across; j++)
			{
				GridInfo info = new GridInfo(1000000.0 + (double)j * 1000.0, 6300000.0 + (double)(down - i) * 1000.0, 0.5, -0.5, tileNodes, tileNodes, -9999f, "EPSG:2154", "EPSG:5720");
				bool flag = j == across / 2 && i == down / 2;
				list.Add((new AnalyticSource(info, MosaicSurface, flag ? ((Func<int, int, bool>)((int c, int r) => c >= 700 && c < 1000 && r >= 500 && r < 800)) : null, $"synthetic_{j}_{i}"), System.FormattableString.Invariant($"LHD_FXX_{1000 + j:D4}_{6300 + (down - i):D4}_MNT_O_0M50_LAMB93_IGN69")));
			}
		}
		return list;
	}

	public static MosaicScaleResult RunMosaic(int across, int down, bool sensitivity = true, Action<string>? log = null)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();
		long baseline = GC.GetTotalMemory(forceFullCollection: true);
		long peakManaged = baseline;
		long liveAfter = 0L;
		bool run = true;
		Thread thread = new Thread((ThreadStart)delegate
		{
			while (run)
			{
				peakManaged = Math.Max(peakManaged, GC.GetTotalMemory(forceFullCollection: false));
				Thread.Sleep(25);
			}
		})
		{
			IsBackground = true
		};
		thread.Start();
		try
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			MosaicSource mosaicSource = new MosaicSource(SyntheticTiles(across, down));
			double totalSeconds = stopwatch.Elapsed.TotalSeconds;
			GridInfo info = mosaicSource.Info;
			long num = (long)info.Cols * (long)info.Rows;
			log?.Invoke(System.FormattableString.Invariant($"mosaic {info.Cols} x {info.Rows} = {num:N0} nodes opened in {totalSeconds:F2} s"));
			stopwatch.Restart();
			long num2 = 0L;
			long num3 = 0L;
			double num4 = 0.0;
			double num5 = double.MaxValue;
			double num6 = double.MinValue;
			ulong num7 = 0uL;
			for (int j = 0; j < info.Rows; j += 128)
			{
				int num8 = Math.Min(128, info.Rows - j);
				float[] array = new float[(long)info.Cols * (long)num8];
				mosaicSource.Read(new GridWindow(0, j, info.Cols, num8), array);
				float[] array2 = array;
				foreach (float num9 in array2)
				{
					if (num9 == info.NoData)
					{
						num3++;
						continue;
					}
					num2++;
					num4 += (double)num9;
					if ((double)num9 < num5)
					{
						num5 = num9;
					}
					if ((double)num9 > num6)
					{
						num6 = num9;
					}
					num7 += (uint)Compat.SingleToInt32Bits(num9);
				}
			}
			double totalSeconds2 = stopwatch.Elapsed.TotalSeconds;
			Live();
			log?.Invoke(System.FormattableString.Invariant($"census {totalSeconds2:F1} s: {num2:N0} valid, {num3:N0} nodata"));
			stopwatch.Restart();
			IReadOnlyList<SeamStat> readOnlyList = mosaicSource.SeamStats();
			double totalSeconds3 = stopwatch.Elapsed.TotalSeconds;
			double num10 = readOnlyList.Where((SeamStat s) => !s.Vertical).Sum((SeamStat s) => s.SeamMeanAbs * (double)s.Pairs) / (double)Math.Max(1L, readOnlyList.Where((SeamStat s) => !s.Vertical).Sum((SeamStat s) => s.Pairs));
			double val = readOnlyList.Where((SeamStat s) => !s.Vertical).Sum((SeamStat s) => s.InteriorMeanAbs * (double)s.Pairs) / (double)Math.Max(1L, readOnlyList.Where((SeamStat s) => !s.Vertical).Sum((SeamStat s) => s.Pairs));
			double num11 = readOnlyList.Where((SeamStat s) => s.Vertical).Sum((SeamStat s) => s.SeamMeanAbs * (double)s.Pairs) / (double)Math.Max(1L, readOnlyList.Where((SeamStat s) => s.Vertical).Sum((SeamStat s) => s.Pairs));
			double val2 = readOnlyList.Where((SeamStat s) => s.Vertical).Sum((SeamStat s) => s.InteriorMeanAbs * (double)s.Pairs) / (double)Math.Max(1L, readOnlyList.Where((SeamStat s) => s.Vertical).Sum((SeamStat s) => s.Pairs));
			Live();
			log?.Invoke(System.FormattableString.Invariant($"seams {totalSeconds3:F1} s: {readOnlyList.Count} seams"));
			SensitivityReport sensitivityReport = null;
			double num12 = 0.0;
			if (sensitivity)
			{
				stopwatch.Restart();
				sensitivityReport = SensitivityMath.Compute(mosaicSource, Aoi.Rect(info.X0, info.Y(info.Rows - 1), info.X(info.Cols - 1), info.Y0), 128);
				num12 = stopwatch.Elapsed.TotalSeconds;
				Live();
				log?.Invoke(System.FormattableString.Invariant($"sensitivity {num12:F1} s: {sensitivityReport}"));
			}
			stopwatch.Restart();
			BuildEstimate value = Estimates.Quick(mosaicSource, Aoi.Rect(info.X0, info.Y(info.Rows - 1), info.X(info.Cols - 1), info.Y0), new SurfaceOptions
			{
				Mode = SurfaceMode.AdaptiveTin,
				MaxError = 0.05,
				FaceBudget = long.MaxValue
			}, null, solid: false);
			double totalSeconds4 = stopwatch.Elapsed.TotalSeconds;
			Live();
			log?.Invoke(System.FormattableString.Invariant($"estimate {totalSeconds4:F2} s: {value}"));
			(double, long, bool) tuple = Window(mosaicSource, info.Cols / 2 + 1000, info.Rows / 2 + 1000);
			Live();
			(double, long, bool) tuple2 = Window(new MosaicSource(SyntheticTiles(1, 1)), 700, 700);
			log?.Invoke(System.FormattableString.Invariant($"window build+verify: {tuple.Item1:F2} s in the big mosaic, {tuple2.Item1:F2} s in a 1-tile mosaic"));
			run = false;
			thread.Join();
			long peakWorkingSet = Process.GetCurrentProcess().PeakWorkingSet64;
			return new MosaicScaleResult(across, down, num, num2, num3, num5, num6, (num2 == 0L) ? 0.0 : (num4 / (double)num2), num7, totalSeconds, totalSeconds2, totalSeconds3, num12, totalSeconds4, tuple.Item1, tuple2.Item1, tuple.Item2, tuple.Item3, peakWorkingSet, peakManaged - baseline, liveAfter, num10 / Math.Max(1E-12, val), num11 / Math.Max(1E-12, val2), sensitivityReport);
		}
		finally
		{
			run = false;
		}
		void Live()
		{
			GC.Collect();
			liveAfter = Math.Max(liveAfter, GC.GetTotalMemory(forceFullCollection: true) - baseline);
		}
		static (double secs, long faces, bool ok) Window(IElevationSource s, int c0, int r0)
		{
			Stopwatch stopwatch2 = Stopwatch.StartNew();
			GridInfo info2 = s.Info;
			Aoi aoi = Aoi.Rect(info2.X(c0), info2.Y(r0 + 599), info2.X(c0 + 599), info2.Y(r0));
			SurfaceResult surfaceResult = ExactGrid.Build(s, aoi, new SurfaceOptions
			{
				FaceBudget = long.MaxValue
			});
			SolidResult solidResult = SolidBuilder.Build(surfaceResult, new SolidOptions
			{
				BaseElevation = Math.Floor(surfaceResult.Vertices.Where((double _, int i) => i % 3 == 2).Min() - 5.0)
			});
			return new ValueTuple<double, long, bool>(item3: Verifier.Verify(s, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform(), new VerifyContext
			{
				Mode = "EXACT",
				Tolerance = 0.0,
				TerrainTriangleCount = solidResult.TopTriangleCount
			}, expectSolid: true).Verified, item1: stopwatch2.Elapsed.TotalSeconds, item2: solidResult.Triangles.Length / 3);
		}
	}

	public static (long valid, long nodata, double min, double max, double mean, ulong bits) DirectCensus(int across, int down, int tileNodes = 2000)
	{
		int cols = across * tileNodes;
		int num = down * tileNodes;
		long valid = 0L;
		long nd = 0L;
		double sum = 0.0;
		double min = double.MaxValue;
		double max = double.MinValue;
		ulong bits = 0uL;
		object lk = new object();
		Par.ForBlocks(num, 64, delegate(long r0, long r1)
		{
			long num2 = 0L;
			long num3 = 0L;
			double num4 = 0.0;
			double num5 = double.MaxValue;
			double num6 = double.MinValue;
			ulong num7 = 0uL;
			for (long num8 = r0; num8 < r1; num8++)
			{
				int num9 = (int)(num8 / tileNodes);
				int num10 = (int)(num8 % tileNodes);
				double y = 6300000.0 + (double)(down - num9) * 1000.0 - (double)num10 * 0.5;
				for (int i = 0; i < cols; i++)
				{
					int num11 = i / tileNodes;
					int num12 = i % tileNodes;
					if (num11 == across / 2 && num9 == down / 2 && num12 >= 700 && num12 < 1000 && num10 >= 500 && num10 < 800)
					{
						num3++;
					}
					else
					{
						float num13 = (float)MosaicSurface(1000000.0 + (double)num11 * 1000.0 + (double)num12 * 0.5, y);
						num2++;
						num4 += (double)num13;
						if ((double)num13 < num5)
						{
							num5 = num13;
						}
						if ((double)num13 > num6)
						{
							num6 = num13;
						}
						num7 += (uint)Compat.SingleToInt32Bits(num13);
					}
				}
			}
			lock (lk)
			{
				valid += num2;
				nd += num3;
				sum += num4;
				min = Math.Min(min, num5);
				max = Math.Max(max, num6);
				bits += num7;
			}
		});
		return (valid: valid, nodata: nd, min: min, max: max, mean: (valid == 0L) ? 0.0 : (sum / (double)valid), bits: bits);
	}
}
