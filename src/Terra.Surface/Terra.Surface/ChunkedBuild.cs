using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class ChunkedBuild
{
	public static List<ChunkPlanItem> Plan(GridWindow win, int blockNodes)
	{
		if (blockNodes < 8)
		{
			throw new TerraException(TinMessages.E188("the block size must be at least 8 nodes"));
		}
		int num = blockNodes - 1;
		int num2 = Math.Max(1, (win.Cols - 1 + num - 1) / num);
		int num3 = Math.Max(1, (win.Rows - 1 + num - 1) / num);
		List<ChunkPlanItem> list = new List<ChunkPlanItem>();
		for (int i = 0; i < num3; i++)
		{
			for (int j = 0; j < num2; j++)
			{
				int num4 = win.Col0 + j * num;
				int num5 = win.Row0 + i * num;
				int num6 = Math.Min(win.Col0 + win.Cols - 1, num4 + num);
				int num7 = Math.Min(win.Row0 + win.Rows - 1, num5 + num);
				list.Add(new ChunkPlanItem(list.Count, j, i, new GridWindow(num4, num5, num6 - num4 + 1, num7 - num5 + 1)));
			}
		}
		return list;
	}

	public static int BlockNodesForBudget(long budgetBytes, bool adaptive, int minBlock = 129, int maxBlock = 4097)
	{
		double num = (adaptive ? 60.0 : 130.0);
		return Compat.Clamp((int)Math.Sqrt(Math.Max(1.0, (double)budgetBytes / num)), minBlock, maxBlock);
	}

	private static Aoi BlockAoi(GridInfo g, GridWindow w, string name)
	{
		return Aoi.Rect(g.X(w.Col0), g.Y(w.Row0 + w.Rows - 1), g.X(w.Col0 + w.Cols - 1), g.Y(w.Row0), name);
	}

	public static SurfaceResult BuildExactBlock(IElevationSource src, Aoi aoi, SurfaceOptions opt, GridWindow aoiWin, GridWindow block)
	{
		GridInfo info = src.Info;
		BuildLog log = new BuildLog();
		GridWindow gridWindow = new GridWindow(block.Col0 - 1, block.Row0 - 1, block.Cols + 2, block.Rows + 2).Intersect(aoiWin);
		float[] z = new float[gridWindow.Count];
		src.Read(gridWindow, z);
		bool[] mask = aoi.NodeMask(info, gridWindow);
		int W = gridWindow.Cols;
		int rows = gridWindow.Rows;
		float nd = info.NoData;
		int num = block.Col0 - gridWindow.Col0;
		int num2 = block.Row0 - gridWindow.Row0;
		bool[] array = new bool[block.Count];
		long num3 = 0L;
		new List<(int, int)>();
		for (int i = 0; i < block.Rows - 1; i++)
		{
			if ((i & 0x3F) == 0)
			{
				Cancel.Poll();
			}
			for (int j = 0; j < block.Cols - 1; j++)
			{
				int num4 = num + j;
				int num5 = num2 + i;
				if (Valid(num4, num5) && Valid(num4 + 1, num5) && Valid(num4, num5 + 1) && Valid(num4 + 1, num5 + 1))
				{
					num3++;
					int num6 = i * block.Cols + j;
					int num7 = i * block.Cols + j + 1;
					bool flag;
					array[(i + 1) * block.Cols + j] = (flag = (array[(i + 1) * block.Cols + j + 1] = true));
					array[num7] = (flag = flag);
					array[num6] = flag;
				}
			}
		}
		int[] array2 = new int[block.Count];
		Compat.Fill(array2, -1);
		int num8 = 0;
		for (int k = 0; k < array.Length; k++)
		{
			if (array[k])
			{
				array2[k] = num8++;
			}
		}
		double[] array3 = new double[(long)num8 * 3L];
		for (int l = 0; l < block.Rows; l++)
		{
			for (int m = 0; m < block.Cols; m++)
			{
				int num9 = array2[l * block.Cols + m];
				if (num9 >= 0)
				{
					array3[3 * num9] = info.X(block.Col0 + m);
					array3[3 * num9 + 1] = info.Y(block.Row0 + l);
					array3[3 * num9 + 2] = z[(num2 + l) * W + num + m];
				}
			}
		}
		int[] array4 = new int[num3 * 6];
		int num10 = 0;
		for (int n = 0; n < block.Rows - 1; n++)
		{
			if ((n & 0x3F) == 0)
			{
				Cancel.Poll();
			}
			for (int num11 = 0; num11 < block.Cols - 1; num11++)
			{
				int num12 = num + num11;
				int num13 = num2 + n;
				if (Valid(num12, num13) && Valid(num12 + 1, num13) && Valid(num12, num13 + 1) && Valid(num12 + 1, num13 + 1))
				{
					int num14 = array2[n * block.Cols + num11];
					int num15 = array2[n * block.Cols + num11 + 1];
					int num16 = array2[(n + 1) * block.Cols + num11];
					int num17 = array2[(n + 1) * block.Cols + num11 + 1];
					if (ExactGrid.UseBackslash(opt.Diagonal, num12, num13, gridWindow, z, W, rows, info, nd, Valid))
					{
						array4[num10++] = num14;
						array4[num10++] = num16;
						array4[num10++] = num17;
						array4[num10++] = num14;
						array4[num10++] = num17;
						array4[num10++] = num15;
					}
					else
					{
						array4[num10++] = num14;
						array4[num10++] = num16;
						array4[num10++] = num15;
						array4[num10++] = num16;
						array4[num10++] = num17;
						array4[num10++] = num15;
					}
				}
			}
		}
		return new SurfaceResult(array3, array4, new NodeMap(block, array2), log, block, null, null, 0.0, "EXACT");
		bool Valid(int c, int r)
		{
			int num18 = r * W + c;
			if ((mask == null || mask[num18]) && z[num18] != nd && !float.IsNaN(z[num18]))
			{
				return !float.IsInfinity(z[num18]);
			}
			return false;
		}
	}

	private static TinLevelSpec ResolveSpec(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions tin, GridWindow win, List<ChunkPlanItem> plan, Progress? progress, out double relief, out int runs)
	{
		List<ChunkPlanItem> plan2 = plan;
		IElevationSource src2 = src;
		TinJobOptions tin2 = tin;
		relief = 0.0;
		runs = 0;
		if (tin2.ErrorMode == TinErrorMode.Absolute)
		{
			return TinLevelSpec.Absolute(opt.MaxError);
		}
		double num = double.MaxValue;
		double num2 = double.MinValue;
		foreach (ChunkPlanItem item3 in plan2)
		{
			Cancel.Poll();
			float[] array = new float[item3.Window.Count];
			src2.Read(item3.Window, array);
			(float min, float max) tuple = Simd.MinMax(array);
			float item = tuple.min;
			float item2 = tuple.max;
			num = Math.Min(num, item);
			num2 = Math.Max(num2, item2);
		}
		relief = num2 - num;
		if (tin2.ErrorMode == TinErrorMode.PercentOfRelief)
		{
			return TinLevelSpec.Absolute(tin2.PercentOfRelief / 100.0 * relief);
		}
		long num3 = Math.Min(tin2.TargetFaces, opt.FaceBudget);
		long num4 = (long)Math.Floor((double)num3 * (1.0 - tin2.TargetFaceTolerance));
		long highF = (long)Math.Ceiling((double)num3 * (1.0 + tin2.TargetFaceTolerance));
		int nRuns = 0;
		double num5 = Math.Max(1E-07, relief * 1E-07);
		double num6 = Math.Max(relief, 1E-06) * 2.0;
		double e2 = num6;
		long num7 = long.MaxValue;
		for (int i = 0; i < 50; i++)
		{
			double num8 = Math.Sqrt(num5 * num6);
			long num9 = Faces(num8);
			if (Math.Abs(num9 - num3) < Math.Abs(num7 - num3) && num9 <= highF)
			{
				e2 = num8;
				num7 = num9;
			}
			if (num9 >= num4 && num9 <= highF)
			{
				runs = nRuns;
				return TinLevelSpec.Absolute(num8);
			}
			if (num9 > highF)
			{
				num5 = num8;
			}
			else
			{
				num6 = num8;
			}
			if (num6 / num5 < 1.000000001)
			{
				break;
			}
		}
		runs = nRuns;
		return TinLevelSpec.Absolute(e2);
		long Faces(double e)
		{
			nRuns++;
			long num10 = 0L;
			foreach (ChunkPlanItem item4 in plan2)
			{
				SurfaceResult surfaceResult = TinBuilder.BuildLevel(TinBuilder.Open(src2, BlockAoi(src2.Info, item4.Window, "b"), tin2), TinLevelSpec.Absolute(e), new SurfaceOptions
				{
					FaceBudget = long.MaxValue,
					MaxError = e
				});
				num10 += surfaceResult.TriangleCount;
				if (num10 > highF * 2)
				{
					return num10;
				}
			}
			return num10;
		}
	}

	public static (double effectiveE, double relief, int solveRuns) Stream(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin, ChunkOptions ch, Action<ChunkPlanItem, SurfaceResult> sink, Progress? progress = null)
	{
		if (tin == null)
		{
			tin = new TinJobOptions();
		}
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		if (gridWindow.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		bool flag = opt.Mode == SurfaceMode.AdaptiveTin && (opt.MaxError > 0.0 || tin.ErrorMode != TinErrorMode.Absolute);
		if (!flag && opt.Nodata != 0)
		{
			throw new TerraException(TinMessages.E188("nodata filling needs the whole area at once; use Void, or turn chunking off"));
		}
		if (flag && aoi.Shape != 0)
		{
			throw new TerraException(new Msg("E170", Severity.Block, "Adaptive reconstruction needs a rectangular area.", aoi.Shape.ToString(), "Use the exact grid for polygon or circle areas."));
		}
		List<ChunkPlanItem> list = Plan(gridWindow, ch.BlockNodes);
		double num = 0.0;
		double relief = 0.0;
		int runs = 0;
		TinLevelSpec spec = default(TinLevelSpec);
		if (flag)
		{
			spec = ResolveSpec(src, aoi, opt, tin, gridWindow, list, progress, out relief, out runs);
			num = spec.Value;
		}
		long num2 = 0L;
		foreach (ChunkPlanItem item in list)
		{
			Cancel.Stage($"chunk {item.Index + 1}/{list.Count}");
			SurfaceResult surfaceResult = ((!flag) ? BuildExactBlock(src, aoi, opt, gridWindow, item.Window) : TinBuilder.BuildLevel(TinBuilder.Open(src, BlockAoi(info, item.Window, $"{aoi.Name}_b{item.Index}"), tin), spec, new SurfaceOptions
			{
				Mode = opt.Mode,
				MaxError = num,
				FaceBudget = Math.Max(1000L, opt.FaceBudget - num2),
				Diagonal = opt.Diagonal
			}));
			num2 += surfaceResult.TriangleCount;
			if (num2 > opt.FaceBudget)
			{
				throw new TerraException(Messages.E140(num2, opt.FaceBudget));
			}
			sink(item, surfaceResult);
			progress?.Step($"chunk {item.Index + 1}/{list.Count}", ((double)item.Index + 1.0) / (double)list.Count);
		}
		return (effectiveE: num, relief: relief, solveRuns: runs);
	}

	public static SurfaceResult Build(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin, ChunkOptions ch, Progress? progress = null)
	{
		GridInfo info = src.Info;
		if (tin == null)
		{
			tin = new TinJobOptions();
		}
		GridWindow win = aoi.NodeWindow(info).Intersect(info.Full);
		List<(ChunkPlanItem it, SurfaceResult r)> blocks = new List<(ChunkPlanItem, SurfaceResult)>();
		(double effectiveE, double relief, int solveRuns) tuple = Stream(src, aoi, opt, tin, ch, delegate(ChunkPlanItem it, SurfaceResult r)
		{
			blocks.Add((it, r));
		}, progress);
		double item = tuple.effectiveE;
		double item2 = tuple.relief;
		int item3 = tuple.solveRuns;
		bool flag = blocks.Count > 0 && blocks[0].r.ModeLabel == "ADAPTIVE";
		long count = win.Count;
		int[] array = new int[count];
		Compat.Fill(array, -1);
		foreach (var item7 in blocks)
		{
			SurfaceResult item4 = item7.r;
			GridWindow window = item4.Window;
			for (int i = 0; i < window.Rows; i++)
			{
				for (int j = 0; j < window.Cols; j++)
				{
					if (item4.NodeToVertex.Index[i * window.Cols + j] >= 0)
					{
						array[(long)(window.Row0 - win.Row0 + i) * (long)win.Cols + (window.Col0 - win.Col0 + j)] = 0;
					}
				}
			}
		}
		int num = 0;
		for (long num2 = 0L; num2 < count; num2++)
		{
			if (array[num2] == 0)
			{
				array[num2] = num++;
			}
		}
		double[] array2 = new double[(long)num * 3L];
		long num3 = 0L;
		foreach (var item8 in blocks)
		{
			SurfaceResult item5 = item8.r;
			num3 += item5.TriangleCount;
		}
		int[] array3 = new int[num3 * 3];
		long num4 = 0L;
		double num5 = 0.0;
		foreach (var item9 in blocks)
		{
			SurfaceResult item6 = item9.r;
			GridWindow window2 = item6.Window;
			int[] array4 = new int[item6.VertexCount];
			for (int k = 0; k < window2.Rows; k++)
			{
				for (int l = 0; l < window2.Cols; l++)
				{
					int num6 = item6.NodeToVertex.Index[k * window2.Cols + l];
					if (num6 >= 0)
					{
						int num7 = (array4[num6] = array[(long)(window2.Row0 - win.Row0 + k) * (long)win.Cols + (window2.Col0 - win.Col0 + l)]);
						array2[3L * (long)num7] = item6.Vertices[3 * num6];
						array2[3L * (long)num7 + 1] = item6.Vertices[3 * num6 + 1];
						array2[3L * (long)num7 + 2] = item6.Vertices[3 * num6 + 2];
					}
				}
			}
			for (int m = 0; m < item6.Triangles.Length; m++)
			{
				array3[num4++] = array4[item6.Triangles[m]];
			}
			num5 = Math.Max(num5, item6.AchievedMaxError);
		}
		array3 = CanonicalMesh.Triangles(array3);
		BuildLog buildLog = new BuildLog();
		buildLog.Add("chunk", System.FormattableString.Invariant($"{blocks.Count} blocks of up to {ch.BlockNodes} x {ch.BlockNodes} nodes sharing their edge nodes; {num:N0} vertices, {num3:N0} triangles; canonical triangle order"));
		int[] index = array;
		TinBuildInfo tin2 = null;
		if (flag)
		{
			ToleranceMap tol = ((tin.Zones.Count > 0) ? ToleranceMap.Build(info, win, item, tin.Zones) : null);
			List<BreakPath> list = new List<BreakPath>();
			List<BreakLineResult> list2 = new List<BreakLineResult>();
			List<Msg> list3 = new List<Msg>();
			List<ZoneResult> list4 = new List<ZoneResult>();
			foreach (var item10 in blocks)
			{
				SurfaceResult r2 = item10.r;
				if (r2.Tin == null)
				{
					continue;
				}
				foreach (BreakPath path in r2.Tin.Paths)
				{
					list.Add(new BreakPath(path.Name, path.Nodes.Select(((int col, int row) n) => (n.col + (r2.Window.Col0 - win.Col0), n.row + (r2.Window.Row0 - win.Row0))).ToList(), Closed: false));
				}
				list2.AddRange(r2.Tin.BreakLines);
				list3.AddRange(r2.Tin.Messages);
			}
			if (tol != null)
			{
				int zi;
				for (zi = 0; zi < tol.ZoneNames.Length; zi++)
				{
					double num8 = 0.0;
					long num9 = 0L;
					double num10 = tol.ZoneErrors[zi];
					foreach (var item11 in blocks)
					{
						ZoneResult zoneResult = item11.r.Tin?.Zones.FirstOrDefault((ZoneResult q) => q.Name == tol.ZoneNames[zi]);
						if (zoneResult != null)
						{
							num8 = Math.Max(num8, zoneResult.MaxError);
							num9 += zoneResult.Nodes;
							num10 = Math.Min(num10, zoneResult.Limit);
						}
					}
					list4.Add(new ZoneResult(tol.ZoneNames[zi], num10, num9, num8));
				}
			}
			tin2 = new TinBuildInfo(tin.ErrorMode, (tin.ErrorMode == TinErrorMode.TargetFaces) ? ((double)tin.TargetFaces) : item, item, item2, (tin.ErrorMode == TinErrorMode.TargetFaces) ? tin.TargetFaces : 0, num3, item3, tol, list4, list2, list3, list);
		}
		return new SurfaceResult(array2, array3, new NodeMap(win, index), buildLog, win, null, null, flag ? num5 : 0.0, flag ? "ADAPTIVE" : "EXACT", tin2);
	}
}
