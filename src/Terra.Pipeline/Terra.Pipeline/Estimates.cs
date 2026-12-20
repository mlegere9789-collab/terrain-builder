using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Terra.Core;
using Terra.Style;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class Estimates
{
	public sealed record CalibratedEstimate(BuildEstimate Estimate, double SpeedFactor, double PilotSeconds, double PilotModelSeconds, long PilotNodes);

	public sealed record FitSample(CurvSample Sample, double E, double InteriorCells, double ActualInserted, double Hull);

	public sealed record CurvSample(float[] H, double[] X, double[] Y, double ZMin, double ZMax, IReadOnlyList<SampleBlock>? Blocks = null, int[]? CellBlock = null)
	{
		public int Cells => X.Length;
	}

	public sealed record SampleBlock(int Col0, int Row0, int Cols, int Rows, int Margin);

	public static double TimeGrowthExact = 0.28;

	public static double TimeGrowthAdaptive = 0.12;

	public static double ModelA = 2.325;

	public static double ModelP = 0.5;

	public static double ModelS = 0.575;

	public static double ModelPilotBias = 0.823;

	public static double QuickTimeGrowth = 0.15;

	public const int Scales = 5;

	public static double ModelExactPerNode = 0.0;

	public static double ModelExactPerFace = 146.0;

	public static double ModelExactFaceGrowth = 52.0;

	public static double ModelAdaptivePerNode = 24.0;

	public static double ModelAdaptivePerFace = 138.0;

	public static double ModelAdaptiveFaceGrowth = 40.0;

	public static double FixedBytes = 730000.0;

	public static double AdaptiveFixedBytes = 520000.0;

	public static double ExactBytesPerNode = 19.0;

	public static double AdaptiveBytesPerNode = 16.0;

	public static long RebuildCheckMaxNodes = 1000000L;

	public static double ExactRebuildTimeFraction = 0.26;

	public static double AdaptiveRebuildTimeFraction = 0.48;

	public static BuildEstimate Calibrated(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, int pilotNodes = 120000, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		return CalibratedDetail(src, aoi, opt, tin, solid, pilotNodes, speed, solidOptions).Estimate;
	}

	public static CalibratedEstimate CalibratedDetail(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, int pilotNodes = 120000, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		IElevationSource src2 = src;
		SurfaceOptions opt2 = opt;
		TinJobOptions tin2 = tin;
		SolidOptions solidOptions2 = solidOptions;
		if ((object)speed == null)
		{
			speed = MachineSpeed.Current;
		}
		int num;
		if (opt2.Mode == SurfaceMode.AdaptiveTin)
		{
			if (!(opt2.MaxError > 0.0))
			{
				TinJobOptions tinJobOptions = tin2;
				num = ((tinJobOptions == null || tinJobOptions.ErrorMode != TinErrorMode.Absolute) ? 1 : 0);
			}
			else
			{
				num = 1;
			}
		}
		else
		{
			num = 0;
		}
		bool adaptive = (byte)num != 0;
		BuildEstimate buildEstimate = (adaptive ? PilotCore(src2, aoi, opt2, tin2, solid, 60000, speed, solidOptions2) : QuickCore(src2, aoi, opt2, tin2, solid, speed, solidOptions2));
		GridInfo info = src2.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		double num2 = Math.Sqrt(pilotNodes);
		double d = (double)gridWindow.Cols / (double)Math.Max(1, gridWindow.Rows);
		int num3 = (int)Compat.Clamp(Math.Round(num2 * Math.Sqrt(d)), 16.0, gridWindow.Cols);
		int num4 = (int)Compat.Clamp(Math.Round((double)pilotNodes / (double)Math.Max(16, num3)), 16.0, gridWindow.Rows);
		GridWindow gridWindow2 = new GridWindow(gridWindow.Col0 + (gridWindow.Cols - num3) / 2, gridWindow.Row0 + (gridWindow.Rows - num4) / 2, num3, num4);
		Aoi subAoi = Aoi.Rect(info.X(gridWindow2.Col0), info.Y(gridWindow2.Row0 + gridWindow2.Rows - 1), info.X(gridWindow2.Col0 + gridWindow2.Cols - 1), info.Y(gridWindow2.Row0), "pilot");
		double num5;
		try
		{
			RunOnce();
			num5 = Math.Min(RunOnce(), Math.Min(RunOnce(), RunOnce()));
		}
		catch (TerraException)
		{
			return new CalibratedEstimate(WithRebuildCheck(buildEstimate with
			{
				Basis = buildEstimate.Basis + "; timing pilot not possible"
			}, adaptive), 1.0, 0.0, 0.0, 0L);
		}
		BuildEstimate buildEstimate2 = QuickCore(src2, subAoi, opt2, tin2, solid, speed, solidOptions2);
		double num6 = ((buildEstimate2.Seconds > 0.0) ? Compat.Clamp(num5 / buildEstimate2.Seconds, 0.2, 8.0) : 1.0);
		double num7 = ((gridWindow.Count > gridWindow2.Count) ? Math.Pow((double)gridWindow.Count / (double)gridWindow2.Count, adaptive ? TimeGrowthAdaptive : TimeGrowthExact) : 1.0);
		return new CalibratedEstimate(WithRebuildCheck(buildEstimate with
		{
			Seconds = buildEstimate.Seconds * num6 * num7,
			Basis = buildEstimate.Basis + System.FormattableString.Invariant($"; time scaled x{num6:F2} from a measured pilot of {gridWindow2.Count:N0} nodes ({num5:F2} s, model {buildEstimate2.Seconds:F2} s) and x{num7:F2} for the larger area")
		}, adaptive), num6, num5, buildEstimate2.Seconds, gridWindow2.Count);
		double RunOnce()
		{
			using (Cancel.Scope(Cancel.Token))
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				SurfaceResult surfaceResult = (adaptive ? AdaptiveTin.Build(src2, subAoi, opt2, tin2 ?? new TinJobOptions()) : ExactGrid.Build(src2, subAoi, opt2));
				double[] vertices = surfaceResult.Vertices;
				int[] triangles = surfaceResult.Triangles;
				if (solid)
				{
					double num8 = double.MaxValue;
					for (int i = 2; i < vertices.Length; i += 3)
					{
						num8 = Math.Min(num8, vertices[i]);
					}
					SolidResult solidResult = SolidBuilder.Build(surfaceResult, new SolidOptions
					{
						BaseElevation = Math.Floor(num8 - 5.0),
						CleanWalls = (solidOptions2?.CleanWalls ?? true)
					});
					vertices = solidResult.Vertices;
					triangles = solidResult.Triangles;
				}
				Verifier.Verify(src2, subAoi, vertices, triangles, new ModelTransform(), new VerifyContext
				{
					Mode = (adaptive ? "TIN" : "EXACT"),
					Tolerance = 0.0,
					MaxError = opt2.MaxError,
					TerrainTriangleCount = (solid ? new int?(surfaceResult.TriangleCount) : null)
				}, solid);
				VertexColors.Compute(vertices, triangles, new StyleOptions(), ColorMode.HypsoHillshade, 0.0, 100.0);
				return stopwatch.Elapsed.TotalSeconds;
			}
		}
	}

	public static long CountNodes(Aoi aoi, GridInfo g, GridWindow win, out bool exact)
	{
		exact = true;
		if (aoi.Shape == AoiShape.Rectangle)
		{
			return win.Count;
		}
		if (win.Count <= 4000000)
		{
			bool[]? array = aoi.NodeMask(g, win);
			long num = 0L;
			bool[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				if (array2[i])
				{
					num++;
				}
			}
			return num;
		}
		exact = false;
		double num2 = ((aoi.Shape == AoiShape.Circle) ? (Math.PI * aoi.Radius * aoi.Radius) : PolygonArea(aoi.PolygonXY));
		double num3 = Math.Max(1E-09, (aoi.XMax - aoi.XMin) * (aoi.YMax - aoi.YMin));
		return (long)((double)win.Count * Math.Min(1.0, num2 / num3));
	}

	private static double PolygonArea(double[] p)
	{
		double num = 0.0;
		int num2 = p.Length / 2;
		int num3 = 0;
		int num4 = num2 - 1;
		while (num3 < num2)
		{
			num += p[2 * num4] * p[2 * num3 + 1] - p[2 * num3] * p[2 * num4 + 1];
			num4 = num3++;
		}
		return Math.Abs(num) / 2.0;
	}

	public static BuildEstimate ForWindow(GridWindow win, SurfaceOptions opt, bool solid = true, MachineSpeed? speed = null, double adaptiveReduction = 20.0, SolidOptions? solidOptions = null)
	{
		return WithRebuildCheck(ForWindowCore(win, opt, solid, speed, adaptiveReduction, solidOptions), opt.Mode == SurfaceMode.AdaptiveTin && opt.MaxError > 0.0);
	}

	internal static BuildEstimate ForWindowCore(GridWindow win, SurfaceOptions opt, bool solid = true, MachineSpeed? speed = null, double adaptiveReduction = 20.0, SolidOptions? solidOptions = null)
	{
		long count = win.Count;
		long num = Math.Max(0L, (long)(win.Cols - 1) * (long)(win.Rows - 1));
		bool flag = opt.Mode == SurfaceMode.AdaptiveTin && opt.MaxError > 0.0;
		long num2 = 2L * (long)(win.Cols + win.Rows) - 4;
		long num3 = (flag ? Math.Max(2 * num2 - num2 - 2 + 2, (long)((double)(num * 2) / adaptiveReduction)) : (num * 2));
		long verts = (flag ? ((num3 + num2 + 2) / 2) : count);
		return Assemble(count, verts, num3, num2, flag, solid, win.Count, speed, flag ? (num3 / 3) : 0, !flag, "area size only (adaptive reduction factor assumed)", 0.0, solidOptions, 4L);
	}

	public static long SolidFaceCount(long boundaryEdges, long corners, SolidOptions? so = null)
	{
		if (!(so ?? new SolidOptions()).CleanWalls || (so != null && so.Base != 0))
		{
			return 3 * boundaryEdges - 2;
		}
		return boundaryEdges + 2 * corners - 2;
	}

	internal static (long edges, long corners) CellLoop(int cols, int rows, Func<int, int, bool> cell)
	{
		Func<int, int, bool> cell2 = cell;
		long num = 0L;
		long num2 = 0L;
		for (int k = 0; k < rows; k++)
		{
			for (int l = 0; l < cols; l++)
			{
				if (cell2(l, k))
				{
					if (!C(l - 1, k))
					{
						num++;
					}
					if (!C(l + 1, k))
					{
						num++;
					}
					if (!C(l, k - 1))
					{
						num++;
					}
					if (!C(l, k + 1))
					{
						num++;
					}
				}
			}
		}
		for (int m = 0; m <= rows; m++)
		{
			for (int n = 0; n <= cols; n++)
			{
				bool flag = C(n - 1, m - 1);
				bool flag2 = C(n, m - 1);
				bool flag3 = C(n - 1, m);
				bool flag4 = C(n, m);
				switch ((flag ? 1 : 0) + (flag2 ? 1 : 0) + (flag3 ? 1 : 0) + (flag4 ? 1 : 0))
				{
				case 1:
				case 3:
					num2++;
					break;
				case 2:
					if (flag == flag4)
					{
						num2 += 2;
					}
					break;
				}
			}
		}
		return (edges: num, corners: num2);
		bool C(int i, int j)
		{
			if (i >= 0 && j >= 0 && i < cols && j < rows)
			{
				return cell2(i, j);
			}
			return false;
		}
	}

	private static BuildEstimate Assemble(long nodes, long verts, long topFaces, long hull, bool adaptive, bool solid, long windowNodes, MachineSpeed? speed, long inserted, bool exact, string basis, double spread = 0.0, SolidOptions? solidOptions = null, long corners = 4L)
	{
		if ((object)speed == null)
		{
			speed = MachineSpeed.Current;
		}
		long num = (solid ? SolidFaceCount(hull, corners, solidOptions) : 0);
		long num2 = topFaces + num;
		double num3 = (adaptive ? AdaptiveFixedBytes : FixedBytes) + (adaptive ? ModelAdaptivePerNode : ModelExactPerNode) * (double)windowNodes + ((adaptive ? ModelAdaptivePerFace : ModelExactPerFace) + (adaptive ? ModelAdaptiveFaceGrowth : ModelExactFaceGrowth) * (double)num2 / 1000000.0) * (double)num2;
		double seconds = (double)windowNodes * (adaptive ? speed.ScanPerNode : speed.ExactPerNode) + (double)inserted * speed.InsertPerVertex + (double)windowNodes * speed.VerifyPerNode + (double)num2 * speed.AfterPerFace + (double)windowNodes * speed.SensitivityPerNode * (double)(adaptive ? 1 : 2);
		long facesLow = (long)((double)num2 * (1.0 - spread));
		long facesHigh = (long)((double)num2 * (1.0 + spread));
		return new BuildEstimate(nodes, verts, topFaces, num2, (long)num3, seconds, exact, facesLow, facesHigh, basis);
	}

	public static BuildEstimate Quick(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		return WithRebuildCheck(QuickCore(src, aoi, opt, tin, solid, speed, solidOptions), IsAdaptive(opt, tin));
	}

	internal static bool IsAdaptive(SurfaceOptions opt, TinJobOptions? tin)
	{
		if (opt.Mode == SurfaceMode.AdaptiveTin)
		{
			if (!(opt.MaxError > 0.0))
			{
				if (tin == null)
				{
					return true;
				}
				return tin.ErrorMode != TinErrorMode.Absolute;
			}
			return true;
		}
		return false;
	}

	internal static BuildEstimate WithRebuildCheck(BuildEstimate e, bool adaptive)
	{
		if (e.Nodes > RebuildCheckMaxNodes)
		{
			return e;
		}
		return e with
		{
			Seconds = e.Seconds * (1.0 + (adaptive ? AdaptiveRebuildTimeFraction : ExactRebuildTimeFraction)),
			Basis = e.Basis + Bi.T(System.FormattableString.Invariant($"; includes the second geometry build of the AC-8 reproducibility check (areas up to {RebuildCheckMaxNodes:N0} nodes, Verify.RebuildCheck)"), Terra.Core.FrFormat.Invariant($" ; inclut la seconde construction de la géométrie du contrôle de reproductibilité AC-8 (zones jusqu'à {RebuildCheckMaxNodes:N0} nœuds, Verify.RebuildCheck)"))
		};
	}

	internal static BuildEstimate QuickCore(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		AoiGeometry.Require(aoi);
		if (src == null)
		{
			throw new TerraException(Messages.E101(Messages.NoGridEvidence));
		}
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		if (gridWindow.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		bool exact;
		long num = CountNodes(aoi, info, gridWindow, out exact);
		long num2 = 2L * (long)(gridWindow.Cols + gridWindow.Rows) - 4;
		bool num3 = opt.Mode == SurfaceMode.AdaptiveTin && (opt.MaxError > 0.0 || tin == null || tin.ErrorMode != TinErrorMode.Absolute);
		long num4 = Math.Max(0L, (long)(gridWindow.Cols - 1) * (long)(gridWindow.Rows - 1));
		float[] z;
		bool[] mask;
		int W;
		float nd;
		if (!num3)
		{
			long num5 = num4;
			bool flag = exact && aoi.Shape == AoiShape.Rectangle;
			long num6 = -1L;
			long hull = num2;
			long corners = 4L;
			if (gridWindow.Count <= 1000000)
			{
				z = new float[gridWindow.Count];
				src.Read(gridWindow, z);
				mask = aoi.NodeMask(info, gridWindow);
				W = gridWindow.Cols;
				num5 = 0L;
				nd = info.NoData;
				bool[] array = new bool[gridWindow.Count];
				for (int i = 0; i < gridWindow.Rows - 1; i++)
				{
					for (int j = 0; j < W - 1; j++)
					{
						if (V(j, i) && V(j + 1, i) && V(j, i + 1) && V(j + 1, i + 1))
						{
							num5++;
							int num7 = i * W + j;
							int num8 = i * W + j + 1;
							array[(i + 1) * W + j + 1] = true;
							array[(i + 1) * W + j] = true;
							array[num8] = true;
							array[num7] = true;
						}
					}
				}
				num6 = array.LongCount((bool u) => u);
				(long edges, long corners) tuple = CellLoop(W - 1, gridWindow.Rows - 1, (int c, int r) => V(c, r) && V(c + 1, r) && V(c, r + 1) && V(c + 1, r + 1));
				hull = tuple.edges;
				corners = tuple.corners;
				flag = true;
			}
			else if (aoi.Shape != 0)
			{
				num5 = (long)((double)num4 * (double)num / (double)Math.Max(1L, gridWindow.Count));
			}
			long verts = ((num6 >= 0) ? num6 : Math.Min(num, (num5 == 0L) ? 0 : (num5 + gridWindow.Cols + gridWindow.Rows)));
			return Assemble(num, verts, num5 * 2, hull, adaptive: false, solid, gridWindow.Count, speed, 0L, flag, flag ? Bi.T("exact count from the data", "décompte exact depuis les données") : Bi.T("complete cells assumed, sampled", "cellules complètes supposées, échantillonnage"), 0.0, solidOptions, corners);
		}
		CurvSample curvSample = SampleCurvature(src, gridWindow);
		double num9 = curvSample.ZMax - curvSample.ZMin;
		double num10 = opt.MaxError;
		if (tin != null && tin.ErrorMode == TinErrorMode.PercentOfRelief)
		{
			num10 = tin.PercentOfRelief / 100.0 * num9;
		}
		long num11 = ((tin != null && tin.ErrorMode == TinErrorMode.TargetFaces) ? tin.TargetFaces : 0);
		double num12 = 0.0;
		int num13 = Math.Max(1, curvSample.Cells / 40000);
		int num14 = 0;
		for (int k = 0; k < curvSample.Cells; k += num13)
		{
			double e = num10;
			if (tin != null && tin.HasZones)
			{
				e = ZoneE(tin.Zones, curvSample.X[k], curvSample.Y[k], num10);
			}
			num12 += CellVertices(curvSample.H.AsSpan(k * 5, 5), e);
			num14++;
		}
		double num15 = Math.Max(0.0, (double)(gridWindow.Cols - 2) * (double)(gridWindow.Rows - 2));
		double num16 = num12 / (double)Math.Max(1, num14) * num15;
		double num17 = 1.0;
		double speedFactor = 1.0;
		int used = 0;
		long pilotNodes = 0L;
		if ((object)speed == null)
		{
			speed = MachineSpeed.Current;
		}
		if (tin == null || (!tin.HasZones && !tin.HasBreakLines && tin.ErrorMode != TinErrorMode.TargetFaces))
		{
			num17 = BlockRatio(src, gridWindow, curvSample, num10, 5, speed, out used, out speedFactor, out pilotNodes);
		}
		num16 *= num17;
		if (used > 0)
		{
			double num18 = speedFactor * Math.Pow(Math.Max(1.0, (double)gridWindow.Count / (double)Math.Max(1L, pilotNodes)), QuickTimeGrowth);
			speed = speed with
			{
				ExactPerNode = speed.ExactPerNode * num18,
				ScanPerNode = speed.ScanPerNode * num18,
				InsertPerVertex = speed.InsertPerVertex * num18,
				VerifyPerNode = speed.VerifyPerNode * num18,
				AfterPerFace = speed.AfterPerFace * num18,
				SensitivityPerNode = speed.SensitivityPerNode * num18
			};
		}
		if (tin != null && tin.HasBreakLines)
		{
			num16 += (double)BreakLineNodes(tin.BreakLines, info, gridWindow);
		}
		long num19 = num2 + (long)num16;
		long num20 = Math.Max(2L, 2 * num19 - num2 - 2);
		if (num11 > 0)
		{
			num20 = num11;
			num19 = (num20 + num2 + 2) / 2;
			num16 = Math.Max(0L, num19 - num2);
		}
		double spread = ((used > 0) ? 0.15 : 0.25);
		return Assemble(num, num19, num20, num2, adaptive: true, solid, gridWindow.Count, speed, (long)num16, exact: false, System.FormattableString.Invariant($"sampled curvature of {curvSample.Cells:N0} cells") + ((used > 0) ? System.FormattableString.Invariant($", model corrected x{num17:F2} and time scaled x{speedFactor:F2} by real TINs on {used} sampled blocks ({pilotNodes:N0} nodes)") : "") + System.FormattableString.Invariant($", e={num10:G4} m"), spread, solidOptions, 4L);
		bool V(int c, int r)
		{
			int num21 = r * W + c;
			if ((mask == null || mask[num21]) && z[num21] != nd && !float.IsNaN(z[num21]))
			{
				return !float.IsInfinity(z[num21]);
			}
			return false;
		}
	}

	internal static double BlockRatio(IElevationSource src, GridWindow win, CurvSample sample, double e, int maxBlocks, MachineSpeed speed, out int used, out double speedFactor, out long pilotNodes)
	{
		CurvSample sample2 = sample;
		IElevationSource src2 = src;
		used = 0;
		speedFactor = 1.0;
		pilotNodes = 0L;
		double num = 0.0;
		double num2 = 0.0;
		double num3 = double.MaxValue;
		if (sample2.Blocks == null || sample2.CellBlock == null || sample2.Blocks.Count == 0 || !(e > 0.0))
		{
			return 1.0;
		}
		int count = sample2.Blocks.Count;
		double[] pred = new double[count];
		int[] cnt = new int[count];
		for (int i = 0; i < sample2.Cells; i++)
		{
			int num4 = sample2.CellBlock[i];
			pred[num4] += CellVertices(sample2.H.AsSpan(i * 5, 5), e);
			cnt[num4]++;
		}
		List<int> list = (from b in Enumerable.Range(0, count)
			where cnt[b] >= 100
			orderby pred[b] / (double)cnt[b], b
			select b).ToList();
		if (list.Count == 0)
		{
			return 1.0;
		}
		int num5 = Math.Min(maxBlocks, list.Count);
		GridInfo g = src2.Info;
		int[] chosen = new int[num5];
		for (int k = 0; k < num5; k++)
		{
			chosen[k] = list[(int)((num5 == 1) ? (list.Count / 2) : ((long)k * (long)(list.Count - 1) / (num5 - 1)))];
		}
		int[] centreCount = new int[num5];
		double[] seconds = new double[num5];
		long[] tinVerts = new long[num5];
		bool[] built = new bool[num5];
		Par.ForBlocks(num5, 1, delegate(long j0, long j1)
		{
			for (long num7 = j0; num7 < j1; num7++)
			{
				SampleBlock sampleBlock2 = sample2.Blocks[chosen[num7]];
				float[] array = new float[sampleBlock2.Cols * sampleBlock2.Rows];
				src2.Read(new GridWindow(sampleBlock2.Col0, sampleBlock2.Row0, sampleBlock2.Cols, sampleBlock2.Rows), array);
				GridInfo info = new GridInfo(g.X(sampleBlock2.Col0), g.Y(sampleBlock2.Row0), g.Dx, g.Dy, sampleBlock2.Cols, sampleBlock2.Rows, g.NoData, g.Horizontal, g.Vertical);
				Stopwatch stopwatch = Stopwatch.StartNew();
				SurfaceResult surfaceResult;
				try
				{
					surfaceResult = AdaptiveTin.Build(new ArraySource(info, array), Aoi.Rect(info.X0, info.Y(sampleBlock2.Rows - 1), info.X(sampleBlock2.Cols - 1), info.Y0), new SurfaceOptions
					{
						Mode = SurfaceMode.AdaptiveTin,
						MaxError = e,
						FaceBudget = long.MaxValue
					});
				}
				catch (TerraException)
				{
					continue;
				}
				seconds[num7] = stopwatch.Elapsed.TotalSeconds;
				int num8 = 0;
				double[] vertices = surfaceResult.Vertices;
				for (int m = 0; m < vertices.Length; m += 3)
				{
					int num9 = (int)Math.Round((vertices[m] - info.X0) / info.Dx);
					int num10 = (int)Math.Round((vertices[m + 1] - info.Y0) / info.Dy);
					if (num9 >= sampleBlock2.Margin && num9 < sampleBlock2.Cols - sampleBlock2.Margin && num10 >= sampleBlock2.Margin && num10 < sampleBlock2.Rows - sampleBlock2.Margin)
					{
						num8++;
					}
				}
				centreCount[num7] = num8;
				tinVerts[num7] = surfaceResult.VertexCount;
				built[num7] = true;
			}
		});
		for (int l = 0; l < num5; l++)
		{
			if (built[l])
			{
				SampleBlock sampleBlock = sample2.Blocks[chosen[l]];
				num += (double)centreCount[l];
				num2 += pred[chosen[l]];
				used++;
				pilotNodes += (long)sampleBlock.Cols * (long)sampleBlock.Rows;
				double num6 = (double)sampleBlock.Cols * (double)sampleBlock.Rows * speed.ScanPerNode + (double)Math.Max(0L, tinVerts[l] - (2L * (long)(sampleBlock.Cols + sampleBlock.Rows) - 4)) * speed.InsertPerVertex;
				if (num6 > 0.0)
				{
					num3 = Math.Min(num3, seconds[l] / num6);
				}
			}
		}
		if (used == 0 || num2 < 5.0)
		{
			used = 0;
			return 1.0;
		}
		if (num3 < double.MaxValue)
		{
			speedFactor = Compat.Clamp(num3, 0.25, 6.0);
		}
		return Compat.Clamp(num / num2, 0.4, 2.5);
	}

	private static double ZoneE(IReadOnlyList<DetailZone> zones, double x, double y, double baseE)
	{
		double num = double.PositiveInfinity;
		bool flag = false;
		bool flag2 = false;
		foreach (DetailZone zone in zones)
		{
			ZoneHit zoneHit = zone.Classify(x, y);
			if (zoneHit != 0)
			{
				flag = true;
				num = Math.Min(num, zone.MaxError);
				if (zoneHit == ZoneHit.Boundary)
				{
					flag2 = true;
				}
			}
		}
		if (!(!flag || flag2))
		{
			return num;
		}
		return Math.Min(num, baseE);
	}

	private static long BreakLineNodes(IReadOnlyList<BreakLine> lines, GridInfo g, GridWindow win)
	{
		long num = 0L;
		foreach (BreakLine line in lines)
		{
			for (int i = 0; i + 3 < line.XY.Length; i += 2)
			{
				num += (long)Math.Ceiling(Math.Max(Math.Abs(line.XY[i + 2] - line.XY[i]), Math.Abs(line.XY[i + 3] - line.XY[i + 1])) / g.Step);
			}
		}
		return num;
	}

	public static double CellVertices(ReadOnlySpan<float> h, double e)
	{
		if (e <= 0.0)
		{
			return 1.0;
		}
		double num = ModelA * e;
		if ((double)h[0] > num)
		{
			return ModelS;
		}
		double num2 = 16.0;
		for (int i = 0; i + 1 < 5; i++)
		{
			double num3 = Math.Max(h[i], 1E-06);
			double num4 = Math.Max(h[i + 1], 1E-06);
			if (num4 > num)
			{
				double value = ((num4 <= num3) ? 0.0 : (Math.Log(num / num3) / Math.Log(num4 / num3)));
				num2 = Math.Pow(2.0, (double)i + Compat.Clamp(value, 0.0, 1.0));
				break;
			}
		}
		return Math.Min(ModelS, ModelP / (num2 * num2));
	}

	public static (double a, double p, double s, double rmsLogError) Fit(IReadOnlyList<FitSample> data)
	{
		IReadOnlyList<FitSample> data2 = data;
		double modelA = ModelA;
		double modelP = ModelP;
		double modelS = ModelS;
		double num = Cost();
		for (int i = 0; i < 4; i++)
		{
			double modelA2 = ModelA;
			for (int j = 0; j <= 60; j++)
			{
				ModelA = 0.5 * Math.Pow(40.0, (double)j / 60.0);
				double num2 = Cost();
				if (num2 < num)
				{
					num = num2;
					modelA2 = ModelA;
				}
			}
			ModelA = modelA2;
			modelA2 = ModelP;
			for (int k = 0; k <= 40; k++)
			{
				ModelP = 0.3 + (double)k * 0.05;
				double num3 = Cost();
				if (num3 < num)
				{
					num = num3;
					modelA2 = ModelP;
				}
			}
			ModelP = modelA2;
			modelA2 = ModelS;
			for (int l = 0; l <= 28; l++)
			{
				ModelS = 0.3 + (double)l * 0.025;
				double num4 = Cost();
				if (num4 < num)
				{
					num = num4;
					modelA2 = ModelS;
				}
			}
			ModelS = modelA2;
		}
		(double, double, double, double) result = (ModelA, ModelP, ModelS, Math.Sqrt(num / (double)Math.Max(1, data2.Count)));
		ModelA = modelA;
		ModelP = modelP;
		ModelS = modelS;
		return result;
		double Cost()
		{
			double num5 = 0.0;
			foreach (FitSample item in data2)
			{
				double num6 = Math.Log((PredictInserted(item.Sample, item.E, item.InteriorCells, 8) + item.Hull) / (item.ActualInserted + item.Hull));
				num5 += num6 * num6;
			}
			return num5;
		}
	}

	public static double PredictInserted(CurvSample s, double e, double interiorCells, int step = 1)
	{
		double num = 0.0;
		int num2 = 0;
		for (int i = 0; i < s.Cells; i += step)
		{
			num += CellVertices(s.H.AsSpan(i * 5, 5), e);
			num2++;
		}
		return num / (double)Math.Max(1, num2) * interiorCells;
	}

	public static CurvSample SampleCurvature(IElevationSource src, GridWindow win)
	{
		GridInfo info = src.Info;
		int num = Compat.Clamp((win.Cols - 32 + 33 - 1) / 33, 1, 12);
		int num2 = Compat.Clamp((win.Rows - 32 + 33 - 1) / 33, 1, 12);
		List<float> list = new List<float>();
		List<double> list2 = new List<double>();
		List<double> list3 = new List<double>();
		List<SampleBlock> list4 = new List<SampleBlock>();
		List<int> list5 = new List<int>();
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		int num5 = Math.Min(65, win.Cols);
		int num6 = Math.Min(65, win.Rows);
		float[] array = new float[num5 * num6];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num7 = win.Col0 + (int)((num != 1) ? ((long)(win.Cols - num5) * (long)j / (num - 1)) : 0);
				int num8 = win.Row0 + (int)((num2 != 1) ? ((long)(win.Rows - num6) * (long)i / (num2 - 1)) : 0);
				src.Read(new GridWindow(num7, num8, num5, num6), array);
				int num9 = Math.Min(16, (Math.Min(num5, num6) - 3) / 2);
				if (num9 < 1)
				{
					continue;
				}
				int count = list4.Count;
				list4.Add(new SampleBlock(num7, num8, num5, num6, num9));
				for (int k = num9; k < num6 - num9; k++)
				{
					for (int l = num9; l < num5 - num9; l++)
					{
						float num10 = array[k * num5 + l];
						if (num10 == info.NoData || float.IsNaN(num10))
						{
							continue;
						}
						float[] array2 = new float[5];
						bool flag = true;
						for (int m = 0; m < 5 && flag; m++)
						{
							int num11 = 1 << m;
							if (num11 > num9)
							{
								array2[m] = ((m > 0) ? array2[m - 1] : 0f);
								continue;
							}
							float num12 = array[k * num5 + l - num11];
							float num13 = array[k * num5 + l + num11];
							float num14 = array[(k - num11) * num5 + l];
							float num15 = array[(k + num11) * num5 + l];
							float num16 = array[(k - num11) * num5 + l - num11];
							float num17 = array[(k - num11) * num5 + l + num11];
							float num18 = array[(k + num11) * num5 + l - num11];
							float num19 = array[(k + num11) * num5 + l + num11];
							if (num12 == info.NoData || num13 == info.NoData || num14 == info.NoData || num15 == info.NoData || num16 == info.NoData || num17 == info.NoData || num18 == info.NoData || num19 == info.NoData)
							{
								flag = false;
								break;
							}
							double num20 = (double)num12 - 2.0 * (double)num10 + (double)num13;
							double num21 = (double)num14 - 2.0 * (double)num10 + (double)num15;
							double num22 = (double)(num19 - num17 - num18 + num16) / 4.0;
							array2[m] = (float)Math.Sqrt(num20 * num20 + num21 * num21 + 2.0 * num22 * num22);
						}
						if (flag)
						{
							list.AddRange(array2);
							list2.Add(info.X(num7 + l));
							list3.Add(info.Y(num8 + k));
							list5.Add(count);
							num3 = Math.Min(num3, num10);
							num4 = Math.Max(num4, num10);
						}
					}
				}
			}
		}
		if (list2.Count == 0)
		{
			num3 = (num4 = 0.0);
		}
		return new CurvSample(list.ToArray(), list2.ToArray(), list3.ToArray(), num3, num4, list4, list5.ToArray());
	}

	public static BuildEstimate Pilot(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, int pilotNodes = 250000, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		return WithRebuildCheck(PilotCore(src, aoi, opt, tin, solid, pilotNodes, speed, solidOptions), adaptive: true);
	}

	internal static BuildEstimate PilotCore(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, bool solid = true, int pilotNodes = 250000, MachineSpeed? speed = null, SolidOptions? solidOptions = null)
	{
		TinJobOptions tin2 = tin;
		AoiGeometry.Require(aoi);
		if (src == null)
		{
			throw new TerraException(Messages.E101(Messages.NoGridEvidence));
		}
		GridInfo g = src.Info;
		GridWindow win = aoi.NodeWindow(g).Intersect(g.Full);
		if (win.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		long num = 2L * (long)(win.Cols + win.Rows) - 4;
		float[] z = new float[win.Count];
		src.Read(win, z);
		double e = opt.MaxError;
		var (num2, num3) = Simd.MinMax(z);
		if (tin2 != null && tin2.ErrorMode == TinErrorMode.PercentOfRelief)
		{
			e = tin2.PercentOfRelief / 100.0 * (double)(num3 - num2);
		}
		int W = win.Cols;
		int H = win.Rows;
		int i;
		for (i = 1; (long)((W - 1) / i + 1) * (long)((H - 1) / i + 1) > pilotNodes; i++)
		{
		}
		if (i == 1)
		{
			var (verts, inserted, topFaces) = Count(1);
			return Assemble(win.Count, verts, topFaces, num, adaptive: true, solid, win.Count, speed, inserted, exact: true, "pilot = the real TIN (area fits the pilot size)", 0.0, solidOptions, 4L);
		}
		(long, long, long) tuple3 = Count(i);
		(long, long, long) tuple4 = Count(Math.Max(1, (i / 2 == 0) ? 1 : (i / 2 + i % 2)));
		int num4 = Math.Max(1, i / 2 + i % 2);
		if (num4 == 1)
		{
			long hull = 2L * (long)(win.Cols + win.Rows) - 4;
			return Assemble(win.Count, tuple4.Item1, tuple4.Item3, hull, adaptive: true, solid, win.Count, speed, tuple4.Item2, exact: true, "pilot = the real TIN (second pilot stride is 1)", 0.0, solidOptions, 4L);
		}
		double num5 = Math.Max(1L, tuple3.Item2);
		double num6 = Math.Max(1L, tuple4.Item2);
		double value = ((num4 == i) ? 0.0 : (Math.Log(num6 / num5) / Math.Log((double)i / (double)num4)));
		value = Compat.Clamp(value, 0.0, 2.0);
		double num7 = num6 * Math.Pow(num4, value);
		num7 = Math.Min(num7 * ModelPilotBias, (double)win.Count - (double)num);
		long num8 = num + (long)num7;
		long topFaces2 = Math.Max(2L, 2 * num8 - num - 2);
		return Assemble(win.Count, num8, topFaces2, num, adaptive: true, solid, win.Count, speed, (long)num7, exact: false, System.FormattableString.Invariant($"pilot TIN at strides {i} and {num4}, extrapolated (exponent {value:F2})"), 0.15, solidOptions, 4L);
		(long verts, long inserted, long faces) Count(int stride)
		{
			int num9 = (W - 1) / stride + 1;
			int num10 = (H - 1) / stride + 1;
			GridInfo info = new GridInfo(g.X(win.Col0), g.Y(win.Row0), g.Dx * (double)stride, g.Dy * (double)stride, num9, num10, g.NoData, g.Horizontal, g.Vertical);
			float[] array = new float[(long)num9 * (long)num10];
			for (int j = 0; j < num10; j++)
			{
				for (int k = 0; k < num9; k++)
				{
					array[(long)j * (long)num9 + k] = z[(long)j * (long)stride * W + k * stride];
				}
			}
			SurfaceResult surfaceResult = AdaptiveTin.Build(new ArraySource(info, array), opt: new SurfaceOptions
			{
				Mode = SurfaceMode.AdaptiveTin,
				MaxError = e,
				FaceBudget = long.MaxValue
			}, aoi: Aoi.Rect(info.X0, info.Y(num10 - 1), info.X(num9 - 1), info.Y0), tin: new TinJobOptions
			{
				Zones = (tin2?.Zones ?? new List<DetailZone>()),
				BreakLines = (tin2?.BreakLines ?? new List<BreakLine>())
			});
			long num11 = 2L * (long)(num9 + num10) - 4;
			return (verts: surfaceResult.VertexCount, inserted: surfaceResult.VertexCount - num11, faces: surfaceResult.TriangleCount);
		}
	}
}
