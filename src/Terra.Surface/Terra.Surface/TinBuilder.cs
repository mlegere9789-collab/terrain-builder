using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class TinBuilder
{
	private sealed class RunResult
	{
		public TinOutput Out;

		public double E;
	}

	public static TinWorkspace Open(IElevationSource src, Aoi aoi, TinJobOptions? tin, BuildLog? log = null, Progress? progress = null, bool requireRect = true)
	{
		TinWorkspace tinWorkspace = new TinWorkspace
		{
			Log = (log ?? new BuildLog())
		};
		GridInfo g = (tinWorkspace.Grid = src.Info);
		if (requireRect && aoi.Shape != 0)
		{
			throw new TerraException(new Msg("E170", Severity.Block, "Adaptive reconstruction needs a rectangular area.", aoi.Shape.ToString(), "Use the exact grid for polygon or circle areas."));
		}
		Cancel.Stage("tin-read");
		(GridWindow win, float[] z, bool[]? aoiMask) tuple = ExactGrid.ReadAoi(src, aoi, tinWorkspace.Log);
		GridWindow item = tuple.win;
		float[] item2 = tuple.z;
		tinWorkspace.Window = item;
		tinWorkspace.Z = item2;
		int cols = item.Cols;
		int rows = item.Rows;
		if (cols < 2 || rows < 2)
		{
			throw new TerraException(Messages.E130("area smaller than one cell"));
		}
		float noData = g.NoData;
		for (int i = 0; i < item2.Length; i++)
		{
			if ((i & 0xFFFF) == 0)
			{
				Cancel.Poll();
			}
			if (float.IsInfinity(item2[i]))
			{
				throw new TerraException(Messages.E150($"infinite elevation at col {item.Col0 + i % cols}, row {item.Row0 + i / cols}"));
			}
			if (item2[i] == noData || float.IsNaN(item2[i]))
			{
				throw new TerraException(Messages.E150($"first nodata node at col {item.Col0 + i % cols}, row {item.Row0 + i / cols}"));
			}
		}
		TinWorkspace tinWorkspace2 = tinWorkspace;
		(float min, float max) tuple2 = Simd.MinMax(item2);
		double zMin = tuple2.min;
		double zMax = tuple2.max;
		tinWorkspace.ZMin = zMin;
		tinWorkspace2.ZMax = zMax;
		tinWorkspace.Zones = tin?.Zones ?? new List<DetailZone>();
		foreach (DetailZone zone in tinWorkspace.Zones)
		{
			zone.Validate();
		}
		if (tin != null && tin.BreakLines.Count > 0)
		{
			tinWorkspace.Paths = BreakLineRaster.Rasterize(tin.BreakLines, g, item);
			SortedSet<int> sortedSet = new SortedSet<int>();
			List<(int, int)> list = new List<(int, int)>();
			HashSet<long> hashSet = new HashSet<long>(MixedLongComparer.Instance);
			foreach (BreakPath path in tinWorkspace.Paths)
			{
				foreach (var item9 in path.Segments())
				{
					(int, int) item3 = item9.a;
					(int col, int row) item4 = item9.b;
					int item5 = item3.Item1;
					int item6 = item3.Item2;
					int item7 = item4.col;
					int item8 = item4.row;
					int num = item6 * cols + item5;
					int num2 = item8 * cols + item7;
					sortedSet.Add(num);
					sortedSet.Add(num2);
					if (num != num2 && hashSet.Add((num < num2) ? (((long)num << 32) | (uint)num2) : (((long)num2 << 32) | (uint)num)))
					{
						list.Add((num, num2));
					}
				}
			}
			tinWorkspace.Forced = sortedSet.ToArray();
			tinWorkspace.Constraints = list.ToArray();
			tinWorkspace.Log.Add("breaklines", System.FormattableString.Invariant($"{tin.BreakLines.Count} break line(s) snapped to {tinWorkspace.Forced.Length:N0} nodes and {list.Count:N0} edges (position matched to within half a node step; vertices carry the exact node heights)"));
		}
		return tinWorkspace;
	}

	public static double ResolveE(TinWorkspace ws, TinLevelSpec spec, SurfaceOptions opt)
	{
		if (spec.Mode == TinErrorMode.PercentOfRelief)
		{
			if (!(spec.Value >= 0.0) || !Compat.IsFinite(spec.Value))
			{
				throw new TerraException(new Msg("E171", Severity.Block, "The percentage of relief must be a number from 0 upward.", spec.Value.ToString(CultureInfo.InvariantCulture), "Enter a finite percentage."));
			}
			return spec.Value / 100.0 * ws.Relief;
		}
		double num = ((spec.Mode == TinErrorMode.Absolute) ? spec.Value : opt.MaxError);
		if (double.IsNaN(num) || num < 0.0 || double.IsInfinity(num))
		{
			throw new TerraException(new Msg("E171", Severity.Block, "The maximum vertical error must be a number from 0 upward.", num.ToString(CultureInfo.InvariantCulture), "Enter a finite error bound in metres."));
		}
		return num;
	}

	public static SurfaceResult Build(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions? tin = null, Progress? progress = null, long? targetFaces = null)
	{
		if (tin == null)
		{
			tin = new TinJobOptions();
		}
		TinWorkspace ws = Open(src, aoi, tin, null, progress);
		TinLevelSpec tinLevelSpec = ((!targetFaces.HasValue) ? (tin.ErrorMode switch
		{
			TinErrorMode.PercentOfRelief => TinLevelSpec.Percent(tin.PercentOfRelief), 
			TinErrorMode.TargetFaces => TinLevelSpec.Faces(tin.TargetFaces, tin.TargetFaceTolerance), 
			_ => TinLevelSpec.Absolute(opt.MaxError), 
		}) : TinLevelSpec.Faces(targetFaces.Value, tin.TargetFaceTolerance));
		TinLevelSpec spec = tinLevelSpec;
		return BuildLevel(ws, spec, opt, progress);
	}

	private static TinInput MakeInput(TinWorkspace ws, double e, ToleranceMap? baseMap, long faceLimit, bool stop, SurfaceOptions opt, Progress? progress)
	{
		TinInput tinInput = new TinInput
		{
			Z = ws.Z,
			W = ws.W,
			H = ws.H,
			E = e,
			ForcedNodes = ws.Forced,
			Constraints = ws.Constraints,
			FaceLimit = faceLimit,
			StopAtFaceLimit = stop,
			FaceBudgetForMessage = opt.FaceBudget,
			Progress = progress
		};
		if (baseMap != null)
		{
			ToleranceMap toleranceMap = baseMap.WithBase(e);
			tinInput.ClassOf = toleranceMap.ClassOf;
			tinInput.ClassLimit = toleranceMap.ClassLimits();
		}
		return tinInput;
	}

	private static RunResult Run(TinWorkspace ws, double e, ToleranceMap? baseMap, long faceLimit, bool stop, SurfaceOptions opt, Progress? progress)
	{
		TinOutput @out = new TinEngine(MakeInput(ws, e, baseMap, faceLimit, stop, opt, progress)).Run();
		return new RunResult
		{
			Out = @out,
			E = e
		};
	}

	public static SurfaceResult BuildLevel(TinWorkspace ws, TinLevelSpec spec, SurfaceOptions opt, Progress? progress = null)
	{
		BuildLog log = ws.Log;
		GridInfo grid = ws.Grid;
		GridWindow window = ws.Window;
		int w = ws.W;
		int h = ws.H;
		List<Msg> list = new List<Msg>();
		ToleranceMap toleranceMap = ((ws.Zones.Count > 0) ? ToleranceMap.Build(grid, window, 0.0, ws.Zones) : null);
		long faceBudget = opt.FaceBudget;
		double requestedValue = ((spec.Mode == TinErrorMode.TargetFaces) ? ((double)spec.TargetFaces) : ((spec.Mode == TinErrorMode.PercentOfRelief) ? spec.Value : ((spec.Mode == TinErrorMode.Absolute) ? spec.Value : opt.MaxError)));
		int runs = 0;
		long num = 0L;
		RunResult runResult;
		double num2;
		if (spec.Mode == TinErrorMode.TargetFaces)
		{
			num = spec.TargetFaces;
			if (num < 2)
			{
				throw new TerraException(TinMessages.E182(num, 2L));
			}
			long target = Math.Min(num, faceBudget);
			runResult = SolveForFaces(ws, toleranceMap, target, spec.FaceTolerance, opt, progress, list, ref runs);
			num2 = runResult.E;
		}
		else
		{
			num2 = ResolveE(ws, spec, opt);
			runResult = Run(ws, num2, toleranceMap, faceBudget, stop: false, opt, progress);
			runs = 1;
		}
		TinOutput @out = runResult.Out;
		TinInput inp = MakeInput(ws, num2, toleranceMap, long.MaxValue, stop: false, opt, null);
		int classCount = ((toleranceMap == null) ? 1 : toleranceMap.Classes.Length);
		(double maxErr, double[] perClass) tuple = TinEngine.Residuals(inp, @out, classCount);
		double item = tuple.maxErr;
		double[] item2 = tuple.perClass;
		double num3 = num2;
		double[] array = null;
		if (spec.Mode == TinErrorMode.TargetFaces)
		{
			if (toleranceMap == null)
			{
				num3 = RoundUp(item);
			}
			else
			{
				array = (double[])toleranceMap.ZoneErrors.Clone();
				double num4 = 0.0;
				double[] array2 = new double[array.Length];
				for (int i = 0; i < toleranceMap.Classes.Length; i++)
				{
					ToleranceClass toleranceClass = toleranceMap.Classes[i];
					if (toleranceClass.Zones.Length == 0 || toleranceClass.OnBoundary)
					{
						num4 = Math.Max(num4, item2[i]);
					}
					int[] zones = toleranceClass.Zones;
					foreach (int num5 in zones)
					{
						array2[num5] = Math.Max(array2[num5], item2[i]);
					}
				}
				array[0] = RoundUp(num4);
				for (int k = 1; k < array.Length; k++)
				{
					if (array2[k] > array[k])
					{
						array[k] = RoundUp(array2[k]);
						list.Add(TinMessages.I520(System.FormattableString.Invariant($"Zone '{toleranceMap.ZoneNames[k]}': the face target is too small for its e; the achieved e is {array[k]:G6} m.")));
					}
				}
				num3 = array[0];
			}
		}
		else if (spec.Mode == TinErrorMode.Absolute && toleranceMap == null && item > num2 * 1.000000000001 + 1E-12)
		{
			throw new InvalidOperationException("internal error: error bound not reached");
		}
		if (spec.Mode == TinErrorMode.TargetFaces && @out.Faces != num)
		{
			list.Add(TinMessages.W324(num, @out.Faces));
		}
		int[] array3 = new int[ws.Z.Length];
		Compat.Fill(array3, -1);
		int num6 = 0;
		for (int l = 0; l < array3.Length; l++)
		{
			if (((uint)@out.State[l] & (true ? 1u : 0u)) != 0)
			{
				array3[l] = num6++;
			}
		}
		double[] array4 = new double[(long)num6 * 3L];
		float[] z = ws.Z;
		for (int m = 0; m < array3.Length; m++)
		{
			int num7 = array3[m];
			if (num7 >= 0)
			{
				array4[3 * num7] = grid.X(window.Col0 + m % w);
				array4[3 * num7 + 1] = grid.Y(window.Row0 + m / w);
				array4[3 * num7 + 2] = z[m];
			}
		}
		int[] array5 = new int[@out.Triangles.Length];
		for (int n = 0; n < array5.Length; n++)
		{
			array5[n] = array3[@out.Triangles[n]];
		}
		List<ZoneResult> list2 = new List<ZoneResult>();
		ToleranceMap toleranceMap2 = null;
		if (toleranceMap != null)
		{
			toleranceMap2 = ((array != null) ? toleranceMap.WithErrors(array) : toleranceMap.WithBase(num3));
			int[] array6 = toleranceMap2.ClassOwners();
			double[] array7 = toleranceMap2.ClassLimits();
			long[] array8 = new long[toleranceMap2.ZoneNames.Length];
			double[] array9 = new double[toleranceMap2.ZoneNames.Length];
			long[] array10 = new long[toleranceMap2.Classes.Length];
			ushort[] classOf = toleranceMap2.ClassOf;
			foreach (ushort num8 in classOf)
			{
				array10[num8]++;
			}
			for (int num9 = 0; num9 < array10.Length; num9++)
			{
				array8[array6[num9]] += array10[num9];
				array9[array6[num9]] = Math.Max(array9[array6[num9]], item2[num9]);
			}
			for (int num10 = 0; num10 < array8.Length; num10++)
			{
				double num11 = double.PositiveInfinity;
				for (int num12 = 0; num12 < array6.Length; num12++)
				{
					if (array6[num12] == num10)
					{
						num11 = Math.Min(num11, array7[num12]);
					}
				}
				if (double.IsPositiveInfinity(num11))
				{
					num11 = toleranceMap2.ZoneErrors[num10];
				}
				list2.Add(new ZoneResult(toleranceMap2.ZoneNames[num10], num11, array8[num10], array9[num10]));
			}
		}
		List<BreakLineResult> list3 = new List<BreakLineResult>();
		List<BreakPath> paths = ws.Paths;
		if (@out.SkippedConstraints.Count > 0)
		{
			HashSet<long> hashSet = new HashSet<long>(@out.SkippedConstraints.Select(((int a, int b) x) => (x.a >= x.b) ? (((long)x.b << 32) | (uint)x.a) : (((long)x.a << 32) | (uint)x.b)), MixedLongComparer.Instance);
			paths = new List<BreakPath>();
			foreach (BreakPath path in ws.Paths)
			{
				BreakPath p = path;
				List<(int col, int row)> cur = new List<(int, int)>();
				int part = 0;
				foreach (var item9 in p.Segments())
				{
					int num13 = item9.a.row * w + item9.a.col;
					int num14 = item9.b.row * w + item9.b.col;
					if (hashSet.Contains((num13 < num14) ? (((long)num13 << 32) | (uint)num14) : (((long)num14 << 32) | (uint)num13)))
					{
						Flush();
						continue;
					}
					if (cur.Count == 0)
					{
						cur.Add(item9.a);
					}
					cur.Add(item9.b);
				}
				Flush();
				void Flush()
				{
					if (cur.Count >= 2)
					{
						paths.Add(new BreakPath((part++ == 0) ? p.Name : (p.Name + "~" + part), cur.ToList(), Closed: false));
					}
					cur.Clear();
				}
			}
		}
		if (paths.Count > 0)
		{
			HashSet<long> hashSet2 = new HashSet<long>(MixedLongComparer.Instance);
			for (int num15 = 0; num15 < @out.Triangles.Length; num15 += 3)
			{
				for (int num16 = 0; num16 < 3; num16++)
				{
					int num17 = @out.Triangles[num15 + num16];
					int num18 = @out.Triangles[num15 + (num16 + 1) % 3];
					hashSet2.Add((num17 < num18) ? (((long)num17 << 32) | (uint)num18) : (((long)num18 << 32) | (uint)num17));
				}
			}
			foreach (BreakPath item10 in paths)
			{
				int num19 = 0;
				int num20 = 0;
				foreach (var item11 in item10.Segments())
				{
					(int, int) item3 = item11.a;
					(int col, int row) item4 = item11.b;
					int item5 = item3.Item1;
					int item6 = item3.Item2;
					int item7 = item4.col;
					int item8 = item4.row;
					int num21 = item6 * w + item5;
					int num22 = item8 * w + item7;
					if (num21 != num22)
					{
						num19++;
						if (hashSet2.Contains((num21 < num22) ? (((long)num21 << 32) | (uint)num22) : (((long)num22 << 32) | (uint)num21)))
						{
							num20++;
						}
					}
				}
				list3.Add(new BreakLineResult(item10.Name, item10.Nodes.Count, num19, num20));
			}
			int count = @out.SkippedConstraints.Count;
			if (count > 0)
			{
				list.Add(TinMessages.W320(ws.Paths[0].Name, count));
			}
		}
		string value = spec.Mode switch
		{
			TinErrorMode.PercentOfRelief => System.FormattableString.Invariant($"e={num2:G6} ({spec.Value:G4}% of relief {ws.Relief:F3} m)"), 
			TinErrorMode.TargetFaces => System.FormattableString.Invariant($"target {num:N0} faces -> achieved {@out.Faces:N0} faces, e={num3:G6} (residual {item:G6}; {runs} run(s))"), 
			_ => System.FormattableString.Invariant($"e={num2:G6}"), 
		};
		log.Add("surface", System.FormattableString.Invariant($"adaptiveTin {value} vertices={num6} triangles={array5.Length / 3} residualMaxError={item:F6} faceReduction={2.0 * (double)(w - 1) * (double)(h - 1) / (double)Math.Max(1, array5.Length / 3):F1}x") + ((toleranceMap != null) ? $" zones={ws.Zones.Count}" : "") + ((ws.Paths.Count > 0) ? $" breakLines={ws.Paths.Count}" : ""));
		foreach (ZoneResult item12 in list2)
		{
			log.Add("zone", System.FormattableString.Invariant($"{item12.Name}: limit {item12.Limit:G6} m, {item12.Nodes:N0} nodes, max error {item12.MaxError:G6} m {(item12.Passed ? "ok" : "EXCEEDED")}"));
		}
		progress?.Step("done", 1.0);
		TinBuildInfo tin = new TinBuildInfo(spec.Mode, requestedValue, num3, ws.Relief, num, @out.Faces, runs, toleranceMap2, list2, list3, list, paths);
		return new SurfaceResult(array4, array5, new NodeMap(window, array3), log, window, null, null, item, "ADAPTIVE", tin);
	}

	private static double RoundUp(double v)
	{
		if (!(v <= 0.0))
		{
			return Compat.BitIncrement(v * 1.000000001 + 1E-12);
		}
		return 0.0;
	}

	private static RunResult SolveForFaces(TinWorkspace ws, ToleranceMap? baseMap, long target, double tol, SurfaceOptions opt, Progress? progress, List<Msg> msgs, ref int runs)
	{
		if (baseMap == null)
		{
			RunResult runResult = Run(ws, 0.0, null, target, stop: true, opt, progress);
			runs++;
			if (runResult.Out.InitialFaces > target)
			{
				throw new TerraException(TinMessages.E182(target, runResult.Out.InitialFaces));
			}
			return runResult;
		}
		long num = (long)Math.Floor((double)target * (1.0 - tol));
		long num2 = (long)Math.Ceiling((double)target * (1.0 + tol));
		long num3 = num2 + 2;
		double num4 = Math.Max(ws.Relief, 1E-06);
		RunResult runResult2 = Run(ws, num4 * 2.0, baseMap, num3, stop: true, opt, null);
		runs++;
		if (runResult2.Out.InitialFaces > target)
		{
			throw new TerraException(TinMessages.E182(target, runResult2.Out.InitialFaces));
		}
		if (runResult2.Out.Faces > num3 || (runResult2.Out.Faces > num2 && !runResult2.Out.Converged))
		{
			throw new TerraException(TinMessages.E182(target, runResult2.Out.Faces));
		}
		if (runResult2.Out.Faces >= num)
		{
			return runResult2;
		}
		RunResult runResult3 = runResult2;
		double num5 = 0.0;
		double num6 = num4 * 2.0;
		double num7 = Math.Max(1E-07, num4 * 1E-07);
		RunResult runResult4 = Run(ws, num7, baseMap, num3, stop: true, opt, null);
		runs++;
		if (runResult4.Out.Faces < num)
		{
			msgs.Add(TinMessages.W324(target, runResult4.Out.Faces));
			return runResult4;
		}
		if (runResult4.Out.Faces <= num2)
		{
			return runResult4;
		}
		num5 = num7;
		for (int i = 0; i < 60; i++)
		{
			double num8 = Math.Sqrt(num5 * num6);
			RunResult runResult5 = Run(ws, num8, baseMap, num3, stop: true, opt, null);
			runs++;
			long faces = runResult5.Out.Faces;
			if (faces >= num && faces <= num2)
			{
				return runResult5;
			}
			if (Math.Abs(faces - target) < Math.Abs(runResult3.Out.Faces - target) && faces <= num2)
			{
				runResult3 = runResult5;
			}
			if (faces > num2)
			{
				num5 = num8;
			}
			else
			{
				num6 = num8;
			}
			if (num6 / num5 < 1.000000000001)
			{
				break;
			}
		}
		return runResult3;
	}
}
