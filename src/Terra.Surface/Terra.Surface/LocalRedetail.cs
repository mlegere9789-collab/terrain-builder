using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public static class LocalRedetail
{
	public static Aoi RegionOf(GridInfo g, GridWindow w, string name = "region")
	{
		return Aoi.Rect(g.X(w.Col0), g.Y(w.Row0 + w.Rows - 1), g.X(w.Col0 + w.Cols - 1), g.Y(w.Row0), name);
	}

	private static DetailZone ToZone(Aoi a)
	{
		return a.Shape switch
		{
			AoiShape.Rectangle => DetailZone.Rect("region", a.XMin, a.YMin, a.XMax, a.YMax, 0.0), 
			AoiShape.Circle => DetailZone.Circle("region", a.CenterX, a.CenterY, a.Radius, 0.0), 
			_ => DetailZone.Polygon("region", a.PolygonXY, 0.0), 
		};
	}

	public static List<int> SelectTriangles(SurfaceResult existing, Aoi region)
	{
		DetailZone detailZone = ToZone(region);
		detailZone.Validate_Region();
		double[] vertices = existing.Vertices;
		int[] triangles = existing.Triangles;
		List<int> list = new List<int>();
		for (int i = 0; i < triangles.Length / 3; i++)
		{
			int num = triangles[3 * i];
			int num2 = triangles[3 * i + 1];
			int num3 = triangles[3 * i + 2];
			double x = (vertices[3 * num] + vertices[3 * num2] + vertices[3 * num3]) / 3.0;
			double y = (vertices[3 * num + 1] + vertices[3 * num2 + 1] + vertices[3 * num3 + 1]) / 3.0;
			if (detailZone.Classify(x, y) != 0)
			{
				list.Add(i);
			}
		}
		return list;
	}

	public static RedetailResult Apply(IElevationSource src, SurfaceResult existing, Aoi region, double fineE, SurfaceOptions? opt = null, Progress? progress = null, string zoneName = "redetail")
	{
		if (opt == null)
		{
			opt = new SurfaceOptions
			{
				FaceBudget = long.MaxValue
			};
		}
		GridInfo g = src.Info;
		GridWindow win = existing.Window;
		if (!(fineE >= 0.0) || double.IsInfinity(fineE))
		{
			throw new TerraException(TinMessages.E186("the finer e must be a finite number from 0 upward"));
		}
		double num = existing.Tin?.EffectiveE ?? existing.AchievedMaxError;
		if (existing.ModeLabel != "ADAPTIVE")
		{
			return new RedetailResult(existing, 0, 0, 0, 0, new GridWindow(0, 0, 0, 0), 0.0, Changed: false, (existing.ModeLabel == "EXACT") ? "the model is an exact grid: every node is already a vertex" : ("the model is a " + existing.ModeLabel + " surface, which has no error bound e to refine"));
		}
		if (fineE >= num && existing.Tin != null)
		{
			return new RedetailResult(existing, 0, 0, 0, 0, new GridWindow(0, 0, 0, 0), 0.0, Changed: false, System.FormattableString.Invariant($"the requested e ({fineE:G6} m) is not finer than the model's e ({num:G6} m); nothing to do"));
		}
		double[] v = existing.Vertices;
		int[] triangles = existing.Triangles;
		List<int> list = SelectTriangles(existing, region);
		if (list.Count == 0)
		{
			throw new TerraException(TinMessages.E186("no triangle of the model has its centre in that region"));
		}
		int num2 = int.MaxValue;
		int num3 = int.MaxValue;
		int num4 = int.MinValue;
		int num5 = int.MinValue;
		foreach (int item4 in list)
		{
			for (int i = 0; i < 3; i++)
			{
				(int col, int row) tuple = NodeOf(triangles[3 * item4 + i]);
				int item = tuple.col;
				int item2 = tuple.row;
				num2 = Math.Min(num2, item);
				num4 = Math.Max(num4, item);
				num3 = Math.Min(num3, item2);
				num5 = Math.Max(num5, item2);
			}
		}
		GridWindow sw = new GridWindow(num2, num3, num4 - num2 + 1, num5 - num3 + 1);
		int W = sw.Cols;
		int H = sw.Rows;
		float[] array = new float[sw.Count];
		src.Read(sw, array);
		int[] array2 = new int[list.Count * 3];
		for (int j = 0; j < list.Count; j++)
		{
			for (int k = 0; k < 3; k++)
			{
				array2[3 * j + k] = Local(triangles[3 * list[j] + k]);
			}
		}
		bool[] elig = new bool[array.Length];
		bool[] array3 = new bool[array.Length];
		for (int l = 0; l < array2.Length; l += 3)
		{
			int num6 = array2[l];
			int num7 = array2[l + 1];
			int num8 = array2[l + 2];
			TinEngine.TriGeom triGeom = new TinEngine.TriGeom(num6 % W, H - 1 - num6 / W, num7 % W, H - 1 - num7 / W, num8 % W, H - 1 - num8 / W, 0.0, 0.0, 0.0);
			if (triGeom.det == 0L)
			{
				continue;
			}
			for (int m = triGeom.vmin; m <= triGeom.vmax; m++)
			{
				if (triGeom.Span(m, out var lo, out var hi))
				{
					for (long num9 = lo; num9 <= hi; num9++)
					{
						elig[(H - 1 - m) * W + (int)num9] = true;
					}
				}
			}
		}
		Dictionary<long, int> dictionary = new Dictionary<long, int>(MixedLongComparer.Instance);
		for (int n = 0; n < array2.Length; n += 3)
		{
			for (int num10 = 0; num10 < 3; num10++)
			{
				int num11 = array2[n + num10];
				int num12 = array2[n + (num10 + 1) % 3];
				long key = ((num11 < num12) ? (((long)num11 << 32) | (uint)num12) : (((long)num12 << 32) | (uint)num11));
				dictionary[key] = dictionary.GetValueOrDefault(key) + 1;
			}
		}
		int num13 = 0;
		foreach (KeyValuePair<long, int> item5 in dictionary)
		{
			if (item5.Value == 1)
			{
				num13++;
				int num14 = (int)(item5.Key >> 32);
				int num15 = (int)(item5.Key & 0xFFFFFFFFu);
				int num16 = num14 % W;
				int num17 = num14 / W;
				int num18 = num15 % W;
				int num19 = num15 / W;
				int num20 = num18 - num16;
				int num21 = num19 - num17;
				int num22 = Gcd(Math.Abs(num20), Math.Abs(num21));
				for (int num23 = 0; num23 <= num22; num23++)
				{
					array3[(num17 + num21 / num22 * num23) * W + num16 + num20 / num22 * num23] = true;
				}
			}
		}
		for (int num24 = 0; num24 < elig.Length; num24++)
		{
			if (array3[num24])
			{
				elig[num24] = false;
			}
		}
		long num25 = triangles.Length / 3 - list.Count;
		TinInput tinInput = new TinInput
		{
			Z = array,
			W = W,
			H = H,
			E = fineE,
			SeedTris = array2,
			Eligible = elig,
			FaceLimit = Math.Max(0L, opt.FaceBudget - num25),
			FaceBudgetForMessage = opt.FaceBudget,
			Progress = progress
		};
		TinOutput o = new TinEngine(tinInput).Run();
		double item3 = TinEngine.Residuals(tinInput, o, 1).maxErr;
		if (item3 > fineE * 1.000000000001 + 1E-12)
		{
			throw new InvalidOperationException("internal error: patch bound not reached");
		}
		NodeMap nodeToVertex = existing.NodeToVertex;
		int num26 = win.Cols * win.Rows;
		int[] array4 = new int[num26];
		Compat.Fill(array4, -1);
		for (int num27 = 0; num27 < num26; num27++)
		{
			if (nodeToVertex.Index[num27] >= 0)
			{
				array4[num27] = 0;
			}
		}
		int num28 = 0;
		for (int num29 = 0; num29 < o.State.Length; num29++)
		{
			if (((uint)o.State[num29] & (true ? 1u : 0u)) != 0)
			{
				int num30 = (sw.Row0 + num29 / W - win.Row0) * win.Cols + (sw.Col0 + num29 % W - win.Col0);
				if (array4[num30] < 0)
				{
					array4[num30] = 0;
					num28++;
				}
			}
		}
		int num31 = 0;
		for (int num32 = 0; num32 < num26; num32++)
		{
			if (array4[num32] == 0)
			{
				array4[num32] = num31++;
			}
		}
		double[] array5 = new double[(long)num31 * 3L];
		for (int num33 = 0; num33 < num26; num33++)
		{
			int num34 = array4[num33];
			if (num34 >= 0)
			{
				int num35 = nodeToVertex.Index[num33];
				if (num35 >= 0)
				{
					array5[3 * num34] = v[3 * num35];
					array5[3 * num34 + 1] = v[3 * num35 + 1];
					array5[3 * num34 + 2] = v[3 * num35 + 2];
					continue;
				}
				int num36 = win.Col0 + num33 % win.Cols;
				int num37 = win.Row0 + num33 / win.Cols;
				int num38 = (num37 - sw.Row0) * W + (num36 - sw.Col0);
				array5[3 * num34] = g.X(num36);
				array5[3 * num34 + 1] = g.Y(num37);
				array5[3 * num34 + 2] = array[num38];
			}
		}
		bool[] array6 = new bool[triangles.Length / 3];
		foreach (int item6 in list)
		{
			array6[item6] = true;
		}
		List<int> list2 = new List<int>(triangles.Length + o.Triangles.Length);
		int[] array7 = new int[v.Length / 3];
		for (int num39 = 0; num39 < num26; num39++)
		{
			int num40 = nodeToVertex.Index[num39];
			if (num40 >= 0)
			{
				array7[num40] = array4[num39];
			}
		}
		for (int num41 = 0; num41 < array6.Length; num41++)
		{
			if (!array6[num41])
			{
				list2.Add(array7[triangles[3 * num41]]);
				list2.Add(array7[triangles[3 * num41 + 1]]);
				list2.Add(array7[triangles[3 * num41 + 2]]);
			}
		}
		int[] triangles2 = o.Triangles;
		foreach (int num43 in triangles2)
		{
			int num44 = sw.Col0 + num43 % W;
			int num45 = sw.Row0 + num43 / W;
			list2.Add(array4[(num45 - win.Row0) * win.Cols + (num44 - win.Col0)]);
		}
		ToleranceMap tolerance = (existing.Tin?.Tolerance ?? ToleranceMap.Uniform(win, num)).WithExtraZone(zoneName, fineE, delegate(long idx)
		{
			int num49 = (int)(idx % win.Cols) + win.Col0;
			int num50 = (int)(idx / win.Cols) + win.Row0;
			int num51 = num49 - sw.Col0;
			int num52 = num50 - sw.Row0;
			return num51 >= 0 && num52 >= 0 && num51 < W && num52 < H && elig[num52 * W + num51] && (o.State[num52 * W + num51] & 1) == 0;
		});
		long num46 = 0L;
		for (int num47 = 0; num47 < elig.Length; num47++)
		{
			if (elig[num47] && (o.State[num47] & 1) == 0)
			{
				num46++;
			}
		}
		List<ZoneResult> list3 = new List<ZoneResult>();
		if (existing.Tin != null)
		{
			list3.AddRange(existing.Tin.Zones);
		}
		list3.Add(new ZoneResult(zoneName, fineE, num46, item3));
		BuildLog buildLog = new BuildLog();
		foreach (string line in existing.Log.Lines)
		{
			buildLog.Add("prev", line);
		}
		buildLog.Add("redetail", System.FormattableString.Invariant($"region snapped to {list.Count} triangles ({num13} seam edges kept); e {num:G6} -> {fineE:G6} m inside; +{num28} vertices, {list.Count} -> {o.Triangles.Length / 3} triangles; patch residual {item3:G6} m"));
		TinBuildInfo tin = existing.Tin;
		TinBuildInfo tin2 = new TinBuildInfo(tin?.Mode ?? TinErrorMode.Absolute, tin?.RequestedValue ?? num, num, tin?.Relief ?? 0.0, tin?.TargetFaces ?? 0, list2.Count / 3, tin?.SolveRuns ?? 1, tolerance, list3, tin?.BreakLines ?? Array.Empty<BreakLineResult>(), tin?.Messages ?? Array.Empty<Msg>(), tin?.Paths ?? Array.Empty<BreakPath>());
		return new RedetailResult(new SurfaceResult(array5, list2.ToArray(), new NodeMap(win, array4), buildLog, win, existing.FilledMask, existing.Sensitivity, Math.Max(existing.AchievedMaxError, item3), "ADAPTIVE", tin2), list.Count, o.Triangles.Length / 3, num28, num13, sw, item3, Changed: true, "patched");
		int Local(int vi)
		{
			(int col, int row) tuple2 = NodeOf(vi);
			var (num48, _) = tuple2;
			return (tuple2.row - sw.Row0) * W + (num48 - sw.Col0);
		}
		(int col, int row) NodeOf(int vi)
		{
			return (col: (int)Math.Round((v[3 * vi] - g.X0) / g.Dx), row: (int)Math.Round((v[3 * vi + 1] - g.Y0) / g.Dy));
		}
	}

	private static int Gcd(int a, int b)
	{
		while (b != 0)
		{
			int num = b;
			b = a % b;
			a = num;
		}
		if (a != 0)
		{
			return a;
		}
		return 1;
	}

	private static void Validate_Region(this DetailZone z)
	{
		try
		{
			z.Validate();
		}
		catch (TerraException ex)
		{
			throw new TerraException(TinMessages.E186(ex.Msg.Text));
		}
	}
}
