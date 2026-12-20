using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Verify;

internal static class TinCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string? Opt(string[] a, string name)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return null;
		}
		return a[num + 1];
	}

	private static IEnumerable<string> All(string[] a, string name)
	{
		for (int i = 0; i + 1 < a.Length; i++)
		{
			if (a[i] == name)
			{
				yield return a[i + 1];
			}
		}
	}

	private static bool Has(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static double D(string s)
	{
		return double.Parse(s, NumberStyles.Float, Inv);
	}

	private static double[] Nums(string s)
	{
		return s.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(D).ToArray();
	}

	public static void Apply(Job job, string[] a)
	{
		string text = Opt(a, "--threads");
		if (text != null)
		{
			job.Limits.MaxDegreeOfParallelism = int.Parse(text, Inv);
		}
		string text2 = Opt(a, "--memory-mb");
		if (text2 != null)
		{
			job.Limits.MemoryBudgetMB = long.Parse(text2, Inv);
		}
		string text3 = Opt(a, "--time-s");
		if (text3 != null)
		{
			job.Limits.TimeBudgetSeconds = D(text3);
		}
		string text4 = Opt(a, "--face-budget");
		if (text4 != null)
		{
			job.Surface.FaceBudget = long.Parse(text4, Inv);
		}
		if (Has(a, "--adapt-e"))
		{
			job.Limits.AdaptEOnFaceBudget = true;
		}
		string text5 = Opt(a, "--chunk");
		switch (text5)
		{
		case "off":
			job.Limits.Chunk.Mode = ChunkMode.Off;
			break;
		case "auto":
			job.Limits.Chunk.Mode = ChunkMode.Auto;
			break;
		default:
			job.Limits.Chunk.Mode = ChunkMode.Fixed;
			job.Limits.Chunk.BlockNodes = int.Parse(text5, Inv);
			break;
		case null:
			break;
		}
		string text6 = Opt(a, "--e");
		if (text6 != null)
		{
			job.Surface.MaxError = D(text6);
			job.Tin.ErrorMode = TinErrorMode.Absolute;
			if (job.Surface.MaxError > 0.0)
			{
				job.Surface.Mode = SurfaceMode.AdaptiveTin;
			}
		}
		string text7 = Opt(a, "--e-percent");
		if (text7 != null)
		{
			job.Tin.PercentOfRelief = D(text7);
			job.Tin.ErrorMode = TinErrorMode.PercentOfRelief;
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
		}
		string text8 = Opt(a, "--faces");
		if (text8 != null)
		{
			job.Tin.TargetFaces = long.Parse(text8, Inv);
			job.Tin.ErrorMode = TinErrorMode.TargetFaces;
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
		}
		string text9 = Opt(a, "--face-tol");
		if (text9 != null)
		{
			job.Tin.TargetFaceTolerance = D(text9);
		}
		foreach (string item in All(a, "--zone"))
		{
			string[] array = item.Split(':');
			double[] array2 = Nums(array[1]);
			if (array.Length != 3 || array2.Length != 4)
			{
				throw new TerraException(TinMessages.E180(array[0], "use name:xmin,ymin,xmax,ymax:e"));
			}
			job.Tin.Zones.Add(DetailZone.Rect(array[0], array2[0], array2[1], array2[2], array2[3], D(array[2])));
		}
		foreach (string item2 in All(a, "--zone-poly"))
		{
			string[] array3 = item2.Split(':');
			double[] array4 = ((array3.Length == 3) ? Nums(array3[1]) : Array.Empty<double>());
			if (array3.Length != 3 || array4.Length < 6 || array4.Length % 2 != 0)
			{
				throw new TerraException(TinMessages.E180(array3[0], "use name:x0,y0,x1,y1,x2,y2,...:e"));
			}
			job.Tin.Zones.Add(DetailZone.Polygon(array3[0], array4, D(array3[2])));
		}
		string text10 = Opt(a, "--zones");
		if (text10 != null)
		{
			job.Tin.Zones.AddRange(JsonSerializer.Deserialize<List<DetailZone>>(File.ReadAllText(text10), new JsonSerializerOptions
			{
				Converters = { (JsonConverter)new JsonStringEnumConverter() }
			}) ?? new List<DetailZone>());
		}
		foreach (string item3 in All(a, "--breakline"))
		{
			string[] array5 = item3.Split(':');
			double[] array6 = ((array5.Length == 2) ? Nums(array5[1]) : Array.Empty<double>());
			if (array6.Length < 4 || array6.Length % 2 != 0)
			{
				throw new TerraException(TinMessages.E181(array5[0], "use name:x0,y0,x1,y1,..."));
			}
			job.Tin.BreakLines.Add(new BreakLine
			{
				Name = array5[0],
				XY = array6
			});
		}
		foreach (string item4 in All(a, "--breaklines"))
		{
			job.Tin.BreakLines.AddRange(BreakLineIO.Read(item4));
		}
		if (Has(a, "--clear-redetails"))
		{
			job.Tin.Redetails.Clear();
		}
		int num = 0;
		foreach (string item5 in All(a, "--redetail"))
		{
			string[] array7 = item5.Split(':');
			double[] array8 = ((array7.Length == 3) ? Nums(array7[1]) : Array.Empty<double>());
			if (array7.Length != 3 || array8.Length != 4)
			{
				throw new TerraException(TinMessages.E186("use --redetail name:xmin,ymin,xmax,ymax:e"));
			}
			job.Tin.Redetails.Add(RedetailRegion.Rect(array7[0], array8[0], array8[1], array8[2], array8[3], D(array7[2])));
			num++;
		}
		foreach (string item6 in All(a, "--redetail-circle"))
		{
			string[] array9 = item6.Split(':');
			double[] array10 = ((array9.Length == 3) ? Nums(array9[1]) : Array.Empty<double>());
			if (array9.Length != 3 || array10.Length != 3)
			{
				throw new TerraException(TinMessages.E186("use --redetail-circle name:cx,cy,r:e"));
			}
			job.Tin.Redetails.Add(RedetailRegion.Circle(array9[0], array10[0], array10[1], array10[2], D(array9[2])));
			num++;
		}
		foreach (string item7 in All(a, "--redetail-poly"))
		{
			string[] array11 = item7.Split(':');
			double[] array12 = ((array11.Length == 3) ? Nums(array11[1]) : Array.Empty<double>());
			if (array11.Length != 3 || array12.Length < 6 || array12.Length % 2 != 0)
			{
				throw new TerraException(TinMessages.E186("use --redetail-poly name:x0,y0,x1,y1,x2,y2,...:e"));
			}
			job.Tin.Redetails.Add(RedetailRegion.Polygon(array11[0], array12, D(array11[2])));
			num++;
		}
		string text11 = Opt(a, "--redetails");
		if (text11 != null)
		{
			List<RedetailRegion> list = JsonSerializer.Deserialize<List<RedetailRegion>>(File.ReadAllText(text11), new JsonSerializerOptions
			{
				Converters = { (JsonConverter)new JsonStringEnumConverter() }
			}) ?? new List<RedetailRegion>();
			job.Tin.Redetails.AddRange(list);
			num += list.Count;
		}
		if (num > 0 && job.Surface.MaxError > 0.0)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
		}
		if (job.Tin.Zones.Count > 0 || job.Tin.BreakLines.Count > 0)
		{
			job.Surface.Mode = SurfaceMode.AdaptiveTin;
		}
		int num2 = Array.IndexOf(a, "--lod");
		if (num2 < 0)
		{
			return;
		}
		job.Tin.Lod.Enabled = true;
		job.Surface.Mode = SurfaceMode.AdaptiveTin;
		if (num2 + 1 >= a.Length || a[num2 + 1].StartsWith("--"))
		{
			return;
		}
		job.Tin.Lod.Levels = new List<LodLevel>();
		string[] array13 = a[num2 + 1].Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text12 in array13)
		{
			string[] array14 = text12.Split('=');
			LodLevel lodLevel = new LodLevel
			{
				Name = array14[0]
			};
			if (array14.Length != 2)
			{
				throw new TerraException(TinMessages.E187("'" + text12 + "' should read Name=e or Name=fFACES"));
			}
			if (array14[1].StartsWith("f"))
			{
				string text13 = array14[1];
				lodLevel.TargetFaces = long.Parse(text13.Substring(1, text13.Length - 1), Inv);
			}
			else
			{
				lodLevel.MaxError = D(array14[1]);
			}
			job.Tin.Lod.Levels.Add(lodLevel);
		}
	}

	public static void PrintExtras(PipelineResult res)
	{
		if (res.Estimate != null)
		{
			Console.WriteLine(Bi.T("estimate: ", "estimation : ") + res.Estimate);
		}
		if (res.Sensitivity != null)
		{
			Console.WriteLine(Bi.T("diagonal sensitivity: ", "sensibilité à la diagonale : ") + res.Sensitivity);
		}
		foreach (Msg message in res.Messages)
		{
			Console.WriteLine($"   {message}");
		}
		foreach (ModelPart part in res.Parts)
		{
			ZoneStat[] array = part.Verification?.Nodes.Zones;
			if (array != null && array.Length > 1)
			{
				foreach (ZoneStat item in array.Where((ZoneStat z) => z.Nodes > 0))
				{
					Console.WriteLine(System.FormattableString.Invariant($"   zone {item.Name}: {item.Nodes:N0} nodes, max |dz| {item.MaxAbs:G6} m, limit {item.Limit:G6} m {(item.Passed ? "PASS" : "FAIL")}"));
				}
			}
			TinBuildInfo tin = part.Surface.Tin;
			if ((object)tin != null)
			{
				Console.WriteLine(System.FormattableString.Invariant($"   {part.Name}: e = {part.EffectiveError:G6} m ({tin.Mode}){((tin.Mode == TinErrorMode.TargetFaces) ? $", target {tin.TargetFaces:N0} faces, achieved {tin.AchievedFaces:N0} in {tin.SolveRuns} run(s)" : "")}"));
			}
		}
		foreach (LodResult lod in res.Lods)
		{
			Console.WriteLine(System.FormattableString.Invariant($"   LOD {lod.Name}: layer {lod.LayerName}, e {lod.EffectiveError:G6} m, {lod.Faces:N0} faces, {(lod.Verified ? "VERIFIED" : "FAILED")}"));
		}
	}

	private static Job LoadJob(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		if (TerraApi.LastLoadNotice != null)
		{
			Console.Error.WriteLine(TerraApi.LastLoadNotice.ToString());
		}
		Apply(job, a);
		return job;
	}

	public static int Estimate(string[] a)
	{
		Job job = LoadJob(a);
		RequireArea(job);
		using (Par.Scope(job.Limits.MaxDegreeOfParallelism))
		{
			var (src, _, list) = PipelineRunner.Prepare(job);
			try
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				BuildEstimate buildEstimate = Estimates.Quick(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
				Console.WriteLine($"quick ({stopwatch.ElapsedMilliseconds} ms): {buildEstimate}");
				if (Has(a, "--pilot"))
				{
					stopwatch.Restart();
					BuildEstimate value = Estimates.Pilot(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, 250000, null, job.Solid);
					Console.WriteLine($"pilot ({stopwatch.ElapsedMilliseconds} ms): {value}");
				}
				if (Has(a, "--calibrated"))
				{
					stopwatch.Restart();
					BuildEstimate value2 = Estimates.Calibrated(src, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, 120000, null, job.Solid);
					Console.WriteLine($"calibrated ({stopwatch.ElapsedMilliseconds} ms): {value2}");
				}
				foreach (Msg item in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin))
				{
					Console.WriteLine($"   {item}");
				}
				return 0;
			}
			finally
			{
				foreach (IDisposable item2 in list)
				{
					item2.Dispose();
				}
			}
		}
	}

	/// <summary>A job with no area cannot be estimated or measured: E130 (exit 2), the message the build gives, never a crash.</summary>
	private static void RequireArea(Job job)
	{
		if (job.Aoi == null)
		{
			throw new TerraException(Messages.E130(Messages.NoAreaEvidence));
		}
	}

	public static int Sensitivity(string[] a)
	{
		Job job = LoadJob(a);
		RequireArea(job);
		var (src, _, list) = PipelineRunner.Prepare(job);
		try
		{
			Console.WriteLine(SensitivityMath.Compute(src, job.Aoi));
			Console.WriteLine("At a cell centre the two possible triangulations of a grid cell differ by |z00 + z11 - z10 - z01| / 2. A source model built from selected points (a TIN) rather than from the grid nodes cannot be recovered by any diagonal rule; the rule only decides which of the two grid surfaces is built.");
			return 0;
		}
		finally
		{
			foreach (IDisposable item in list)
			{
				item.Dispose();
			}
		}
	}

	public static int Redetail(string[] a)
	{
		double num = D(Opt(a, "--e") ?? throw new TerraException(TinMessages.E186("give --e, the finer error bound")));
		int ei = Array.IndexOf(a, "--e");
		Job job = LoadJob(a.Where((string _, int i) => i != ei && i != ei + 1).ToArray());
		string name = Opt(a, "--name") ?? ("Redetail " + (job.Tin.Redetails.Count + 1));
		string text = Opt(a, "--region");
		RedetailRegion region;
		if (text != null)
		{
			double[] array = Nums(text);
			if (array.Length != 4)
			{
				throw new TerraException(TinMessages.E186("the region needs four numbers xmin,ymin,xmax,ymax"));
			}
			region = RedetailRegion.Rect(name, array[0], array[1], array[2], array[3], num);
		}
		else
		{
			string text2 = Opt(a, "--circle");
			if (text2 != null)
			{
				double[] array2 = Nums(text2);
				if (array2.Length != 3)
				{
					throw new TerraException(TinMessages.E186("the circle needs three numbers cx,cy,r"));
				}
				region = RedetailRegion.Circle(name, array2[0], array2[1], array2[2], num);
			}
			else
			{
				string text3 = Opt(a, "--polygon");
				if (text3 == null)
				{
					throw new TerraException(TinMessages.E186("give --region xmin,ymin,xmax,ymax, --circle cx,cy,r or --polygon x,y,x,y,..."));
				}
				double[] array3 = Nums(text3);
				if (array3.Length < 6 || array3.Length % 2 != 0)
				{
					throw new TerraException(TinMessages.E186("the polygon needs at least three x,y points"));
				}
				region = RedetailRegion.Polygon(name, array3, num);
			}
		}
		string text4 = Opt(a, "--out") ?? "out";
		Directory.CreateDirectory(text4);
		job.Surface.Mode = SurfaceMode.AdaptiveTin;
		if (job.Surface.MaxError <= 0.0 || num >= job.Surface.MaxError)
		{
			double num2 = Math.Max(job.Surface.MaxError, num * 10.0);
			job.Surface.MaxError = ((num2 > 0.0) ? num2 : 0.1);
		}
		Dictionary<string, (string, int, string)> dictionary = new Dictionary<string, (string, int, string)>();
		using (PipelineResult pipelineResult = PipelineRunner.Run(job))
		{
			foreach (ModelPart part in pipelineResult.Parts)
			{
				dictionary[part.Name] = (part.Verification?.GeometryHash ?? Hashing.GeometryHash(part.Vertices, part.Triangles), part.TopTriangleCount, part.Verification?.StatusBadge ?? "UNVERIFIED");
				Console.WriteLine(System.FormattableString.Invariant($"before: {part.Name}: {part.TopTriangleCount:N0} top faces, e {part.EffectiveError:G6} m, {dictionary[part.Name].Item3}"));
			}
		}
		job.Tin.Redetails.RemoveAll((RedetailRegion r) => r.Name.Equals(region.Name, StringComparison.OrdinalIgnoreCase));
		job.Tin.Redetails.Add(region);
		string text5 = Opt(a, "--save-job");
		if (text5 != null)
		{
			File.WriteAllText(text5, job.ToJson());
			Console.WriteLine("job with the region written to " + text5);
		}
		using PipelineResult pipelineResult2 = PipelineRunner.Run(job);
		foreach (string item in pipelineResult2.Log.Lines.Where((string l) => l.StartsWith("redetail:")))
		{
			Console.WriteLine("   " + item);
		}
		foreach (Msg item2 in pipelineResult2.Messages.Where((Msg m) => m.Code == "I520"))
		{
			Console.WriteLine($"   {item2}");
		}
		int num3 = 0;
		foreach (ModelPart part2 in pipelineResult2.Parts)
		{
			List<ZoneStat> source = part2.Verification?.Nodes.Zones?.Where((ZoneStat z) => z.Nodes > 0 && z.Name.StartsWith("redetail", StringComparison.Ordinal)).ToList() ?? new List<ZoneStat>();
			(string, int, string) value;
			string value2 = ((dictionary.TryGetValue(part2.Name, out value) && value.Item1 == (part2.Verification?.GeometryHash ?? "")) ? " (identical to before: the region does not touch this part)" : "");
			Console.WriteLine(System.FormattableString.Invariant($"after:  {part2.Name}: {part2.TopTriangleCount:N0} top faces, {part2.Verification?.StatusBadge}{value2}; zones: {string.Join("; ", source.Select((ZoneStat z) => $"{z.Name} {z.Nodes:N0} nodes max {z.MaxAbs:G4} limit {z.Limit:G4}"))}"));
			if (part2.Verification != null)
			{
				foreach (Guarantee guarantee in part2.Verification.Guarantees)
				{
					Console.WriteLine($"   {guarantee.Id} {guarantee.Status}  {guarantee.Detail}");
				}
			}
			VerificationReport? verification = part2.Verification;
			if ((object)verification == null || !verification.Verified)
			{
				num3++;
			}
			string[] array4 = (Opt(a, "--export") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string text6 in array4)
			{
				ExportResult exportResult = ExportService.Export(pipelineResult2, part2, Path.Combine(text4, part2.Name + "_redetail." + ((text6 == "stla") ? "stl" : text6)), text6);
				Console.WriteLine(System.FormattableString.Invariant($"   export {exportResult.Format}: re-import max diff {exportResult.ReimportMaxDiff:G6} m (tol {exportResult.Tolerance:G6}) {(exportResult.Passed ? "PASS" : "FAIL")}"));
			}
		}
		return (num3 != 0) ? 4 : 0;
	}

	public static int Fit(string[] a)
	{
		// the folder of elevation tiles is always named by the caller (no default folder, no tile-name convention of one provider)
		if (a.Length < 2 || a[1].StartsWith("--", StringComparison.Ordinal))
		{
			Console.Error.WriteLine("terra fit-estimator <folder with GeoTIFF elevation tiles> [--pattern *.tif] [--table] [--pilot]");
			return 2;
		}
		string tilePattern = Opt(a, "--pattern") ?? "*.tif";
		List<string> list = (from f in Directory.GetFiles(a[1], tilePattern, SearchOption.AllDirectories)
			where !f.EndsWith(".json")
			select f).OrderBy<string, string>((string f) => f, StringComparer.Ordinal).ToList();
		List<Estimates.FitSample> list2 = new List<Estimates.FitSample>();
		Random random = new Random(2026);
		double[] array = new double[5] { 0.02, 0.05, 0.1, 0.25, 0.5 };
		List<string> list3 = new List<string>();
		List<double> list4 = new List<double>();
		foreach (string item in list)
		{
			GeoTiffSource src = new GeoTiffSource(item);
			try
			{
				int[] array2 = new int[1] { 301 };
				foreach (int num in array2)
				{
					int num2 = random.Next(0, src.Info.Cols - num);
					int num3 = random.Next(0, src.Info.Rows - num);
					GridWindow gridWindow = new GridWindow(num2, num3, num, num);
					Aoi aoi = Aoi.Rect(src.Info.X(num2), src.Info.Y(num3 + num - 1), src.Info.X(num2 + num - 1), src.Info.Y(num3));
					float[] array3 = new float[gridWindow.Count];
					src.Read(gridWindow, array3);
					if (array3.Any((float v) => v == src.Info.NoData))
					{
						continue;
					}
					Estimates.CurvSample sample = Estimates.SampleCurvature(src, gridWindow);
					double[] array4 = array;
					foreach (double num4 in array4)
					{
						Stopwatch stopwatch = Stopwatch.StartNew();
						SurfaceResult surfaceResult = AdaptiveTin.Build(src, aoi, new SurfaceOptions
						{
							Mode = SurfaceMode.AdaptiveTin,
							MaxError = num4,
							FaceBudget = long.MaxValue
						});
						Console.Error.WriteLine(System.FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(item)} {num} e={num4}: {surfaceResult.VertexCount} vertices in {stopwatch.Elapsed.TotalSeconds:F1} s"));
						long num5 = 2L * (long)(num + num) - 4;
						list2.Add(new Estimates.FitSample(sample, num4, ((double)num - 2.0) * ((double)num - 2.0), surfaceResult.VertexCount - num5, num5));
						if (Has(a, "--pilot"))
						{
							BuildEstimate buildEstimate = Estimates.Pilot(src, aoi, new SurfaceOptions
							{
								Mode = SurfaceMode.AdaptiveTin,
								MaxError = num4
							}, null, solid: false, 12000);
							list4.Add(((double)(buildEstimate.Vertices - num5) + 100.0) / ((double)(surfaceResult.VertexCount - num5) + 100.0));
						}
						list3.Add($"{Path.GetFileNameWithoutExtension(item)} {num} e={num4}: actual inserted {surfaceResult.VertexCount - num5}");
					}
				}
			}
			finally
			{
				if (src != null)
				{
					((IDisposable)src).Dispose();
				}
			}
		}
		var (num6, num7, num8, num9) = Estimates.Fit(list2);
		Console.WriteLine(System.FormattableString.Invariant($"{list2.Count} cases from {list.Count} tiles; fitted ModelA={num6:G4}, ModelP={num7:G3}, ModelS={num8:G3}; rms log error {num9:F3} (factor {Math.Exp(num9):F2})"));
		double num10 = 0.0;
		Estimates.ModelA = num6;
		Estimates.ModelP = num7;
		Estimates.ModelS = num8;
		foreach (Estimates.FitSample item2 in list2)
		{
			double num11 = Estimates.PredictInserted(item2.Sample, item2.E, item2.InteriorCells);
			num10 = Math.Max(num10, Math.Abs(Math.Log((num11 + item2.Hull) / (item2.ActualInserted + item2.Hull))));
		}
		Console.WriteLine(System.FormattableString.Invariant($"worst case factor {Math.Exp(num10):F2}"));
		if (Has(a, "--table"))
		{
			for (int l = 0; l < list2.Count; l++)
			{
				Console.WriteLine(System.FormattableString.Invariant($"{list3[l]}  predicted {Estimates.PredictInserted(list2[l].Sample, list2[l].E, list2[l].InteriorCells):F0}  ratio {(Estimates.PredictInserted(list2[l].Sample, list2[l].E, list2[l].InteriorCells) + 1.0) / (list2[l].ActualInserted + 1.0):F2}  H1 median {(from v in list2[l].Sample.H.Where((float v, int j) => j % 5 == 0)
					orderby v
					select v).ElementAt(list2[l].Sample.Cells / 2):F4}"));
			}
		}
		if (list4.Count > 0)
		{
			list4.Sort();
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(88, 4);
			defaultInterpolatedStringHandler.AppendLiteral("pilot (12,000 nodes) over/under-count: median ratio ");
			defaultInterpolatedStringHandler.AppendFormatted(list4[list4.Count / 2], "F3");
			defaultInterpolatedStringHandler.AppendLiteral(" (use ModelPilotBias = ");
			defaultInterpolatedStringHandler.AppendFormatted(1.0 / list4[list4.Count / 2], "F3");
			defaultInterpolatedStringHandler.AppendLiteral("); range ");
			defaultInterpolatedStringHandler.AppendFormatted(list4[0], "F2");
			defaultInterpolatedStringHandler.AppendLiteral(" .. ");
			defaultInterpolatedStringHandler.AppendFormatted(list4[list4.Count - 1], "F2");
			Console.WriteLine(defaultInterpolatedStringHandler.ToStringAndClear());
		}
		if (Has(a, "--memory"))
		{
			FitMemory(list);
		}
		return 0;
	}

	private static void FitMemory(List<string> tiles)
	{
		List<(string, long, long, double, double)> list = new List<(string, long, long, double, double)>();
		string[] array = new string[2] { "exact", "adaptive" };
		foreach (string text in array)
		{
			int[] array2 = new int[5] { 301, 451, 601, 801, 1001 };
			foreach (int num in array2)
			{
				Job job = new Job
				{
					Aoi = Aoi.Rect(1059200.0, 6305700.0, 1059200.0 + (double)(num - 1) * 0.5, 6305700.0 + (double)(num - 1) * 0.5),
					AcknowledgeAllWarnings = true
				};
				job.Sources.Add(new JobSource
				{
					Path = tiles.First((string t) => t.Contains("1059_6306"))
				});
				job.Surface.FaceBudget = 50000000L;
				job.Style.ContourInterval = 0.0;
				job.Verify.RebuildCheck = RebuildCheck.Off;
				if (text == "adaptive")
				{
					job.Surface.Mode = SurfaceMode.AdaptiveTin;
					job.Surface.MaxError = 0.02;
				}
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
				long peak;
				long num2 = (peak = GC.GetTotalMemory(forceFullCollection: true));
				bool run = true;
				Thread thread = new Thread((ThreadStart)delegate
				{
					while (run)
					{
						GC.Collect();
						peak = Math.Max(peak, GC.GetTotalMemory(forceFullCollection: false));
						Thread.Sleep(15);
					}
				});
				thread.Start();
				Stopwatch stopwatch = Stopwatch.StartNew();
				long num3;
				using (PipelineResult pipelineResult = PipelineRunner.Run(job))
				{
					num3 = pipelineResult.Parts[0].Triangles.Length / 3;
				}
				double totalSeconds = stopwatch.Elapsed.TotalSeconds;
				run = false;
				thread.Join();
				list.Add((text, (long)num * (long)num, num3, peak - num2, totalSeconds));
				Console.WriteLine(System.FormattableString.Invariant($"{text} {num}x{num}: faces {num3:N0}, live peak {(double)(peak - num2) / 1048576.0:F0} MB, {totalSeconds:F1} s (with forced collections)"));
			}
		}
		array = new string[2] { "exact", "adaptive" };
		foreach (string kind in array)
		{
			List<(string, long, long, double, double)> list2 = list.Where<(string, long, long, double, double)>(((string kind, long nodes, long faces, double peak, double secs) x) => x.kind == kind).ToList();
			double[,] array3 = new double[3, 4];
			foreach (var item in list2)
			{
				double[] array4 = new double[3]
				{
					1.0,
					(double)item.Item2 / 1000000.0,
					(double)item.Item3 / 1000000.0
				};
				for (int k = 0; k < 3; k++)
				{
					for (int l = 0; l < 3; l++)
					{
						array3[k, l] += array4[k] * array4[l];
					}
					array3[k, 3] += array4[k] * item.Item4;
				}
			}
			for (int m = 0; m < 3; m++)
			{
				int num4 = m;
				for (int n = m + 1; n < 3; n++)
				{
					if (Math.Abs(array3[n, m]) > Math.Abs(array3[num4, m]))
					{
						num4 = n;
					}
				}
				for (int num5 = 0; num5 < 4; num5++)
				{
					ref double reference = ref array3[m, num5];
					ref double reference2 = ref array3[num4, num5];
					double num6 = array3[num4, num5];
					double num7 = array3[m, num5];
					reference = num6;
					reference2 = num7;
				}
				for (int num8 = 0; num8 < 3; num8++)
				{
					if (num8 != m)
					{
						double num9 = array3[num8, m] / array3[m, m];
						for (int num10 = 0; num10 < 4; num10++)
						{
							array3[num8, num10] -= num9 * array3[m, num10];
						}
					}
				}
			}
			Console.WriteLine(System.FormattableString.Invariant($"{kind}: fixed {array3[0, 3] / array3[0, 0] / 1048576.0:F1} MB, bytes per node {array3[1, 3] / array3[1, 1]:F1}, bytes per face {array3[2, 3] / array3[2, 2]:F1}"));
		}
	}
}
