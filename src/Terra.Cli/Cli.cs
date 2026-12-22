using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Terra.Audit;
using Terra.Cli;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Verify;

internal static class Cli
{
	private static ExportUnits UnitsOpt(string[] a)
	{
		return ExportUnits.FromName(Opt(a, "--units", "m"));
	}

	private static void BuildExtras(string[] a, Job job, PipelineResult res, ModelPart p, string outDir)
	{
		Reproducibility.WriteHashFile(Path.Combine(outDir, p.Name), res, p);
		string[] formats = Opt(a, "--report-format", job.Verify.ReportFormat).Split(',', StringSplitOptions.RemoveEmptyEntries).ToArray();
		foreach (string item in ContractReports.Write(res, p, Path.Combine(outDir, p.Name), formats))
		{
			Console.WriteLine(Bi.T("   report ", "   rapport ") + Path.GetFileName(item));
		}
		if (a.Contains("--store-hashes"))
		{
			Reproducibility.StoreHashes(job, res);
			File.WriteAllText(a[1], job.ToJson());
			Console.WriteLine(Bi.T("   hashes stored in ", "   empreintes enregistrées dans ") + a[1]);
		}
	}

	/// <summary>
	/// Fails at once when the output folder cannot be written (a read-only folder, a full disk): the build used to compute everything and fail only when it wrote the report. The folder is
	/// created by the caller; a probe file is written and removed.
	/// </summary>
	internal static void RequireWritable(string folder)
	{
		string probe = Path.Combine(folder, ".terra-write-test-" + Guid.NewGuid().ToString("N"));
		File.WriteAllBytes(probe, Array.Empty<byte>());
		File.Delete(probe);
	}

	private static int ExportCmd(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		OptionsCli.Apply(job, a);
		string text = Opt(a, "--out", "out");
		Directory.CreateDirectory(text);
		RequireWritable(text);
		string[] array = (from f in Opt(a, "--format", "obj").Split(',', StringSplitOptions.RemoveEmptyEntries)
			select f.Trim()).ToArray();
		foreach (string item in DataOpsCommands.ApplyOverrides(job, a))
		{
			Console.Error.WriteLine(Bi.T("option: ", "option : ") + item);
		}
		ExportFormat value3;
		bool flag = array.Length != 0 && array.All((string f) => ExportFormats.Names.TryGetValue(f, out value3) && value3 == ExportFormat.GeoTiff);
		if (array.Any((string f) => ExportFormats.Names.TryGetValue(f, out var value2) && value2 == ExportFormat.GeoTiff))
		{
			if (job.Aoi == null && job.DataOps.AoiFrom.IsSet)
			{
				var (elevationSource, _, list) = PipelineRunner.Prepare(job);
				try
				{
					if (elevationSource != null)
					{
						List<Msg> messages = new List<Msg>();
						AoiTools.Resolve(job, elevationSource, messages);
					}
				}
				finally
				{
					foreach (IDisposable item2 in list)
					{
						item2.Dispose();
					}
				}
			}
			GridWindow? window = null;
			if (Opt(a, "--window", "").Length > 0)
			{
				int[] array2 = (from s in Opt(a, "--window", "").Split(',')
					select int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
				window = new GridWindow(array2[0], array2[1], array2[2], array2[3]);
			}
			MosaicSelection selection = new MosaicSelection
			{
				Window = window,
				WholeMosaic = a.Contains("--whole-mosaic"),
				Aoi = job.Aoi,
				MaskOutsideAoi = a.Contains("--mask-aoi"),
				Tiles = (from t in Opt(a, "--tiles", "").Split(',', StringSplitOptions.RemoveEmptyEntries)
					select t.Trim()).ToList()
			};
			string path = Opt(a, "--tif", Path.Combine(text, job.DataOps.PartName + ".tif"));
			MosaicExportResult mosaicExportResult = MosaicExport.Write(job, path, selection);
			Console.WriteLine($"{mosaicExportResult.Path}: {mosaicExportResult.Selection}, {mosaicExportResult.Window.Cols} x {mosaicExportResult.Window.Rows} nodes, read back {(mosaicExportResult.Passed ? "identical to the mosaic" : ("DIFFERENT (max " + mosaicExportResult.MaxDifference.ToString("G6", CultureInfo.InvariantCulture) + " m)"))}; provenance and report written beside it");
			if (!mosaicExportResult.Passed)
			{
				return 6;
			}
			array = array.Where((string f) => !ExportFormats.Names.TryGetValue(f, out var value) || value != ExportFormat.GeoTiff).ToArray();
			if (flag || array.Length == 0)
			{
				return 0;
			}
		}
		string[] array3 = array;
		foreach (string text2 in array3)
		{
			if (ExportFormats.IsRhinoRouted(text2))
			{
				Console.Error.WriteLine(Bi.T("'" + text2 + "' is written by Rhino's own exporter (use the Rhino command); skipping.", "« " + text2 + " » est écrit par l'exporteur propre de Rhino (utilisez la commande Rhino) ; ignoré."));
			}
		}
		array = array.Where((string f) => !ExportFormats.IsRhinoRouted(f)).ToArray();
		using PipelineResult res = PipelineRunner.Run(job, new Progress
		{
			Report = delegate(string s, double f)
			{
				Console.Error.Write($"\r{CliStage.Word(s)} {(int)(f * 100.0)}%    ");
			}
		});
		Console.Error.WriteLine();
		List<ExportResult> list2 = ExportService.ExportMany(res, text, array, UnitsOpt(a));
		Console.WriteLine(RoundTripTable.ToText(list2));
		File.WriteAllText(Path.Combine(text, "roundtrip.html"), RoundTripTable.ToHtml(list2));
		File.WriteAllText(Path.Combine(text, "roundtrip.json"), RoundTripTable.ToJson(list2));
		RoundTripTable.ToPdf(list2).Save(Path.Combine(text, "roundtrip.pdf"));
		foreach (ExportResult item3 in list2.Where((ExportResult r) => !r.Passed))
		{
			Console.Error.WriteLine($"{item3.Format}: {item3.Message}");
		}
		Console.WriteLine(Bi.T("round-trip table written to ", "tableau d'aller-retour écrit dans ") + Path.Combine(text, "roundtrip.html") + " (.json, .pdf)");
		return (!list2.All((ExportResult r) => r.Passed)) ? 6 : 0;
	}

	private static int RebuildCompareCmd(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		string text = Opt(a, "--hash", "");
		if (text.Length == 0)
		{
			text = null;
		}
		RebuildCompareReport rebuildCompareReport = Reproducibility.RebuildAndCompare(job, null, text, null, new Progress
		{
			Report = delegate(string s, double f)
			{
				Console.Error.Write($"\r{CliStage.Word(s)} {(int)(f * 100.0)}%    ");
			}
		});
		Console.Error.WriteLine();
		Console.Write(rebuildCompareReport.ToText());
		string text2 = Opt(a, "--out", "");
		if (text2.Length > 0)
		{
			Directory.CreateDirectory(text2);
			File.WriteAllText(Path.Combine(text2, "rebuild-compare.html"), rebuildCompareReport.ToHtml());
			File.WriteAllText(Path.Combine(text2, "rebuild-compare.json"), rebuildCompareReport.ToJson());
			rebuildCompareReport.ToPdf().Save(Path.Combine(text2, "rebuild-compare.pdf"));
			Console.WriteLine(Bi.T("report written to ", "rapport écrit dans ") + text2);
		}
		if (!rebuildCompareReport.Same)
		{
			return 5;
		}
		return 0;
	}

	private static int ReportCmd(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		string text = Opt(a, "--out", "out");
		Directory.CreateDirectory(text);
		RequireWritable(text);
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		string[] array = Opt(a, "--report-format", "html,pdf,json").Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (ModelPart part in pipelineResult.Parts)
		{
			foreach (string item in ContractReports.Write(pipelineResult, part, Path.Combine(text, part.Name), array))
			{
				Console.WriteLine(item);
			}
		}
		AuditSheetInfo info = new AuditSheetInfo
		{
			Project = Opt(a, "--project", Path.GetFileNameWithoutExtension(a[1])),
			JobId = GeometryFingerprint.JobHash(job).Substring(0, 12),
			Operator = Opt(a, "--operator", ""),
			PluginVersion = job.Plugin,
			RhinoVersion = ((job.Rhino.Length > 0) ? job.Rhino : "n/a (headless)"),
			Attribution = job.Verify.EffectiveAttribution(),
			Acknowledged = job.Acknowledged,
			Language = Opt(a, "--lang", "en"),
			CreatedUtc = DateTime.UtcNow
		};
		if (array.Contains("html"))
		{
			File.WriteAllText(Path.Combine(text, "audit-sheet.html"), AuditSheet.ToHtml(pipelineResult.Audit, info));
			Console.WriteLine(Path.Combine(text, "audit-sheet.html"));
		}
		if (array.Contains("pdf"))
		{
			AuditSheet.ToPdf(pipelineResult.Audit, info).Save(Path.Combine(text, "audit-sheet.pdf"));
			Console.WriteLine(Path.Combine(text, "audit-sheet.pdf"));
		}
		return (!pipelineResult.Verified) ? 4 : 0;
	}

	/// <summary>True when the standard error shows technical details (a stack trace) instead of a clean message: terra --debug or the variable TERRA_DEBUG.</summary>
	private static bool DebugMode(string[] a)
	{
		return Array.IndexOf(a, "--debug") >= 0 || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TERRA_DEBUG"));
	}

	public static int Run(string[] args)
	{
		bool debug = DebugMode(args);
		string[] a = args.Where((string x) => x != "--debug").ToArray();
		string verb = (a.Length > 0) ? a[0] : "help";
		try
		{
			string[] normalised = CliHelp.NormaliseLanguage(a, out bool? _, out string langError);
			if (normalised == null)
			{
				Console.Error.WriteLine(langError);
				return 2;
			}
			a = normalised;
			verb = (a.Length > 0) ? a[0] : "help";
			if (CliHelp.WantsVersion(a))
			{
				return CliHelp.Version(Console.Out);
			}
			if (CliHelp.WantsHelp(a))
			{
				return CliHelp.Show(a, Console.Out);
			}
			if (!CliHelp.IsKnown(verb))
			{
				Console.Error.WriteLine(Localization.F("cli.help.unknown", verb));
				Console.Error.WriteLine(Localization.T("cli.help.seeall"));
				return 2;
			}
			string unknownOption = CliOptionCheck.FirstUnknown(a);
			if (unknownOption != null)
			{
				Console.Error.WriteLine(CliUsageMessages.E1280(unknownOption, verb));
				Console.Error.WriteLine(CliHelp.UsageText(verb));
				return 2;
			}
			return RunVerb(a);
		}
		catch (TerraException ex)
		{
			Console.Error.WriteLine(ex.Msg);
			return 2;
		}
		catch (OperationCanceledException)
		{
			Console.Error.WriteLine(Localization.T("cli.cancelled"));
			return 130;
		}
		catch (NotSupportedException ex3)
		{
			Console.Error.WriteLine(Localization.F("cli.notimplemented", ex3.Message));
			return 3;
		}
		catch (Exception ex4) when (!debug)
		{
			string clean = CliHelp.Describe(verb, ex4);
			if (clean != null)
			{
				Console.Error.WriteLine(clean);
				return 2;
			}
			Console.Error.WriteLine(Localization.F("cli.err.unexpected", verb, ex4.GetType().Name + ": " + ex4.Message.Replace("\r", "").Split('\n')[0]));
			return 1;
		}
	}

	private static int RunVerb(string[] a)
	{
		{
			if (a.Length != 0 && DerivedCommands.Commands.Contains(a[0]))
			{
				return DerivedCommands.Run(a, Console.Out);
			}
			int result;
			switch ((a.Length != 0) ? a[0] : "help")
			{
			case "estimate":
				result = TinCli.Estimate(a);
				break;
			case "sensitivity":
				result = TinCli.Sensitivity(a);
				break;
			case "imagery":
				result = ImageryCli.Run(a);
				break;
			case "redetail":
				result = TinCli.Redetail(a);
				break;
			case "fit-estimator":
				result = TinCli.Fit(a);
				break;
			case "options":
				result = OptionsCli.List(a);
				break;
			case "preset":
				result = PresetCli.Run(a);
				break;
			case "manual":
				result = OptionsCli.Manual(a);
				break;
			case "crs":
				result = CrsCli.Run(a);
				break;
			case "origin":
				result = GeoCli.Origin(a);
				break;
			case "lookup":
				result = GeoCli.Lookup(a);
				break;
			case "place":
			case "providers":
			case "tiles":
			case "package":
				result = AnyPlaceCli.Run(a);
				break;
			case "height":
				result = GeoCli.Height(a);
				break;
			case "grids":
				result = GridsCli.Run(a);
				break;
			case "datumnotes":
				result = GeoCli.DatumNotesCmd(a);
				break;
			case "recent":
			case "aoi":
			case "serve":
			case "batch":
				result = DataOpsCommands.Execute(a, Console.Out, Console.Error);
				break;
			case "download":
				result = PointsCli.Download(a);
				break;
			case "points":
				result = PointsCli.Points(a);
				break;
			case "crop":
				result = CropCommand.Run(a);
				break;
			case "golden":
				result = Golden(a);
				break;
			case "sample":
				result = Sample(a);
				break;
			case "ingest":
				result = IngestCmd(a);
				break;
			case "prof":
				result = Prof();
				break;
			case "refdump":
				result = RefDump(a);
				break;
			case "scale":
				result = Scale(a);
				break;
			case "fuzz":
				result = FuzzCli.Run(a);
				break;
			case "estimate-bench":
				result = EstimateBenchCli.Run(a);
				break;
			case "audit":
				result = Audit(a);
				break;
			case "build":
				result = Build(a);
				break;
			case "export":
				result = ExportCmd(a);
				break;
			case "rebuild-compare":
				result = RebuildCompareCmd(a);
				break;
			case "report":
				result = a.Skip(1).Any((string x) => x == "--site" || x == "site") ? EnvCli.Run(a) : ReportCmd(a);
				break;
			case "selftest":
				result = SelfTest();
				break;
			case "bench":
				result = Bench();
				break;
			case "known-answer":
				result = ExtrasCli.KnownAnswer(a);
				break;
			case "printer":
				result = ExtrasCli.Printer(a);
				break;
			case "cutfill":
				result = ExtrasCli.CutFillCmd(a);
				break;
			case "snapshot":
				result = ExtrasCli.Snapshot(a);
				break;
			case "stack":
				result = ExtrasCli.Stack(a);
				break;
			case "city":
				result = CityCli.Run(a);
				break;
			case "env":
				result = EnvCli.Run(a);
				break;
			case "materials":
				result = MaterialsCli.Run(a);
				break;
			case "do":
				result = IntentCli.Run(a);
				break;
			case "render":
				result = RenderCli.Run(a);
				break;
			default:
				result = Help();
				break;
			}
			return result;
		}
	}

	private static int RefDump(string[] a)
	{
		List<string> list = (from f in Directory.GetFiles(a[1], "LHD*", SearchOption.AllDirectories)
			where !f.EndsWith(".json")
			select f).OrderBy<string, string>((string f) => f, StringComparer.Ordinal).ToList();
		Job job = new Job();
		foreach (string item4 in list)
		{
			job.Sources.Add(new JobSource
			{
				Path = item4
			});
		}
		(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job);
		IElevationSource item = tuple.source;
		AuditReport item2 = tuple.audit;
		List<IDisposable> item3 = tuple.handles;
		var tiles = item2.Tiles.Select((TileInfo t) => new
		{
			name = t.Name,
			x0 = t.Grid.X0,
			y0 = t.Grid.Y0,
			cols = t.Grid.Cols,
			rows = t.Grid.Rows,
			min = (double)t.Stats.Min,
			max = (double)t.Stats.Max,
			mean = t.Stats.Mean,
			nodata = t.Stats.NodataCount,
			valid = t.Stats.Valid,
			sha256 = t.Sha256
		}).ToList();
		var seams = (from s in ((MosaicSource)item).SeamStats()
			select new
			{
				A = s.A,
				B = s.B,
				Vertical = s.Vertical,
				Pairs = s.Pairs,
				seam = s.SeamMeanAbs,
				interior = s.InteriorMeanAbs
			}).ToList();
		Stopwatch stopwatch = Stopwatch.StartNew();
		Aoi aoi = Aoi.Rect(item.Info.X0, item.Info.Y(item.Info.Rows - 1), item.Info.X(item.Info.Cols - 1), item.Info.Y0);
		SurfaceResult surfaceResult = ExactGrid.Build(item, aoi, new SurfaceOptions
		{
			Diagonal = DiagonalRule.FixedNW,
			FaceBudget = long.MaxValue
		});
		Console.Error.WriteLine(System.FormattableString.Invariant($"full mosaic exact grid: {surfaceResult.VertexCount:N0} vertices, {surfaceResult.TriangleCount:N0} triangles in {stopwatch.Elapsed.TotalSeconds:F1} s, peak {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576} MB"));
		File.WriteAllText(contents: JsonSerializer.Serialize(new
		{
			tiles = tiles,
			seams = seams,
			mosaic = new
			{
				cols = item.Info.Cols,
				rows = item.Info.Rows,
				vertices = surfaceResult.VertexCount,
				triangles = surfaceResult.TriangleCount,
				sens_cells = surfaceResult.Sensitivity.Cells,
				sens_median = surfaceResult.Sensitivity.Median,
				sens_p99 = surfaceResult.Sensitivity.P99,
				sens_max = surfaceResult.Sensitivity.Max
			}
		}, new JsonSerializerOptions
		{
			WriteIndented = true
		}), path: a[2]);
		foreach (IDisposable item5 in item3)
		{
			item5.Dispose();
		}
		return 0;
	}

	private static int Scale(string[] a)
	{
		return ScalingCli.Run(a);
	}

	private static int Prof()
	{
		int num = 201;
		GridInfo info = new GridInfo(500000.0, 5700000.0, 0.5, -0.5, num, num, -9999f, "EPSG:32631", "");
		float[] array = new float[(long)num * (long)num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				array[(long)i * (long)num + j] = (float)(20.0 + 6.0 * Math.Sin(info.X(j) * 0.03) + 4.0 * Math.Cos(info.Y(i) * 0.02));
			}
		}
		ArraySource src = new ArraySource(info, array);
		Aoi aoi = Aoi.Rect(info.X0, info.Y(num - 1), info.X(num - 1), info.Y0);
		SurfaceResult top = ExactGrid.Build(src, aoi, new SurfaceOptions());
		Stopwatch stopwatch = Stopwatch.StartNew();
		List<(int, double, double)> list = new List<(int, double, double)>();
		for (int k = 0; k < num - 1; k++)
		{
			list.Add((k, k, 0.0));
		}
		for (int l = 0; l < num - 1; l++)
		{
			list.Add((num + l, num - 1, l));
		}
		for (int m = 0; m < num - 1; m++)
		{
			list.Add((2 * num + m, num - 1 - m, num - 1));
		}
		for (int n = 0; n < num - 1; n++)
		{
			list.Add((3 * num + n, 0.0, num - 1 - n));
		}
		List<(int, int, int)> list2 = SolidBuilder.EarClip(list);
		Console.WriteLine(System.FormattableString.Invariant($"earclip {list.Count} verts -> {list2.Count} tris: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		stopwatch.Restart();
		SolidResult solidResult = SolidBuilder.Build(top, new SolidOptions
		{
			BaseElevation = -5.0
		});
		Console.WriteLine(System.FormattableString.Invariant($"solid total: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		stopwatch.Restart();
		Topology.Check(solidResult.Vertices, solidResult.Triangles);
		Console.WriteLine(System.FormattableString.Invariant($"topology: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		stopwatch.Restart();
		new TriangleIndex(solidResult.Vertices, solidResult.Triangles);
		Console.WriteLine(System.FormattableString.Invariant($"index: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		stopwatch.Restart();
		Verifier.ResampleNodes(src, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform());
		Console.WriteLine(System.FormattableString.Invariant($"resample: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		stopwatch.Restart();
		Verifier.IndependentVolume(solidResult.Vertices, solidResult.Triangles);
		Console.WriteLine(System.FormattableString.Invariant($"indvol: {stopwatch.Elapsed.TotalSeconds:F2}s"));
		return 0;
	}

	private static int IngestCmd(string[] a)
	{
		IngestResult ingestResult = Ingest.Expand(from x in a.Skip(1)
			where !x.StartsWith("--")
			select x);
		foreach (IGrouping<string, IngestItem> item in (from i in ingestResult.Items
			group i by Path.GetDirectoryName(i.Path)).OrderBy<IGrouping<string, IngestItem>, string>((IGrouping<string, IngestItem> g) => g.Key, StringComparer.Ordinal))
		{
			Console.WriteLine(item.Key);
			foreach (IngestItem item2 in item.OrderBy<IngestItem, string>((IngestItem i) => i.Path, StringComparer.Ordinal))
			{
				Console.WriteLine(System.FormattableString.Invariant($"   {Terra.IO.IngestNotes.KindName(item2.Kind, Localization.French),-10} {Path.GetFileName(item2.Path)}  (") + ((double)item2.Bytes / 1000000.0).ToString("F2", Terra.Core.FrFormat.RunCulture) + (Localization.French ? " Mo" : " MB") + System.FormattableString.Invariant($")  {Terra.IO.IngestNotes.ForDisplay(item2.Note, Localization.French)}"));
			}
		}
		Console.WriteLine();
		foreach (var item3 in Ingest.Inventory(ingestResult))
		{
			Console.WriteLine($"{item3.Status,-6} {(Localization.French ? AuditNamesFr.Of(item3.Name) : item3.Name)}: {item3.Evidence}");
		}
		if ((!ingestResult.Elevation.Any() && !ingestResult.PointClouds.Any()) || Ingest.Inventory(ingestResult).Any<(string, string, string)>(((string Status, string Name, string Evidence) x) => x.Status == "BLOCK"))
		{
			return 2;
		}
		return 0;
	}

	private static int Help()
	{
		return CliHelp.Show(new string[] { "help" }, Console.Out);
	}

	private static string Opt(string[] a, string name, string dflt)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	/// <summary>terra sample [folder] [--no-city]: writes the sample data (invented tiles for the special cases of the guide, a real COPC file, city LiDAR of invented cities, an old job file) and a README that says which step uses which file (QC12-07).</summary>
	private static int Sample(string[] a)
	{
		string folder = (a.Length > 1 && !a[1].StartsWith("--", StringComparison.Ordinal)) ? a[1] : "terra-samples";
		bool cities = !a.Contains("--no-city");
		if (File.Exists(folder))
		{
			Console.Error.WriteLine(Localization.F("cli.sample.isfile", folder));
			return 2;
		}
		Stopwatch sw = Stopwatch.StartNew();
		IReadOnlyList<string> files = Terra.City.SampleKit.Write(folder, Localization.French, cities, rel => Console.WriteLine("  " + rel));
		Console.WriteLine(Localization.F("cli.sample.done", files.Count, Path.GetFullPath(folder), sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)));
		return 0;
	}

	private static int Golden(string[] a)
	{
		string text = ((a.Length > 1 && !a[1].StartsWith("--", StringComparison.Ordinal)) ? a[1] : "golden");   // [folder] is optional: an option in its place is an option (it used to make a folder called "--tile-nodes")
		int num = int.Parse(Opt(a, "--tile-nodes", "2000"), CultureInfo.InvariantCulture);
		Directory.CreateDirectory(text);
		Stopwatch stopwatch = Stopwatch.StartNew();
		int num2 = 0;
		for (int num3 = 6308; num3 >= 6306; num3--)
		{
			for (int i = 1057; i <= 1061; i++)
			{
				if (i == 1061 && num3 == 6306)
				{
					continue;
				}
				GridInfo info = new GridInfo((double)i * 1000.0, (double)num3 * 1000.0, 0.5, -0.5, num, num, -9999f, "EPSG:32631", "");
				float[] array = new float[(long)num * (long)num];
				for (int j = 0; j < num; j++)
				{
					for (int k = 0; k < num; k++)
					{
						int num4 = num * 877 / 1000;
						int num5 = num * 44 / 100;
						bool flag = i == 1061 && num3 == 6307 && k >= num4 && j >= num5 && (double)(k - num4) / (double)(num - num4) + (double)(j - num5) / (double)(num - num5) >= 1.0;
						double num6 = info.X(k);
						double num7 = info.Y(j);
						array[(long)j * (long)num + k] = (flag ? (-9999f) : ((float)(150.0 + 120.0 * Math.Sin((num6 - 1057000.0) * 0.0011) * Math.Cos((num7 - 6306000.0) * 0.0013) + 25.0 * Math.Sin((num6 + num7) * 0.021) - (num6 - 1057000.0) * 0.03)));
					}
				}
				string text2 = Path.Combine(text, System.FormattableString.Invariant($"LHD_FXX_{i:D4}_{num3:D4}_MNT_O_0M50_LAMB93_IGN69"));
				GeoTiffWriter.Write(text2, new ArraySource(info, array), info.Full);
				File.WriteAllText(text2 + ".json", JsonSerializer.Serialize(new
				{
					mission = "SYNTHETIC",
					acquisition_start = "2021-05-13",
					acquisition_end = "2021-08-10",
					bbox = new double[4]
					{
						(double)i * 1000.0 - 0.25,
						(double)num3 * 1000.0 - (double)(num - 1) * 0.5 - 0.25,
						(double)i * 1000.0 + (double)(num - 1) * 0.5 + 0.25,
						(double)num3 * 1000.0 + 0.25
					}
				}));
				num2++;
			}
		}
		Console.WriteLine(System.FormattableString.Invariant($"{num2} synthetic tiles ({num} x {num} nodes) written to {text} in {stopwatch.Elapsed.TotalSeconds:F1} s. Synthetic: not IGN data."));
		return 0;
	}

	/// <summary>
	/// Where terra audit writes its HTML sheet (fix round U, QC-7 m-1): --out names a file (ends in .html or .htm) or a folder; with none the sheet goes to the current folder. The file name carries the name of the
	/// first data file or folder, so that the audits of two data sets do not overwrite each other (1.0.0 wrote one fixed name in the temporary folder).
	/// </summary>
	internal static string AuditHtmlPath(string outOption, string firstSource)
	{
		if (outOption.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || outOption.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
		{
			string dir = Path.GetDirectoryName(Path.GetFullPath(outOption));
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}
			return outOption;
		}
		string stem = firstSource.Length == 0 ? "" : Path.GetFileNameWithoutExtension(firstSource.TrimEnd('/', '\\'));
		stem = new string(stem.Select((char c) => (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.') ? c : '_').ToArray()).Trim('.', '_');
		string folder = (outOption.Length == 0) ? "." : outOption;
		Directory.CreateDirectory(folder);
		return Path.Combine(folder, (stem.Length == 0) ? "terra-audit.html" : ("terra-audit-" + stem + ".html"));
	}

	private static int Audit(string[] a)
	{
		Job job = new Job();
		string text = null;
		for (int i = 1; i < a.Length; i++)
		{
			if (a[i] == "--masks" && i + 1 < a.Length)
			{
				text = a[++i];
			}
			else if (a[i] == "--out" && i + 1 < a.Length)
			{
				i++;
			}
			else if (a[i] == "--set" && i + 1 < a.Length)
			{
				i++;
			}
			else if ((a[i] == "--crs" || a[i] == "--vertical" || a[i] == "--vertical-unit") && i + 1 < a.Length)
			{
				i++;
			}
			else if (!a[i].StartsWith("--"))
			{
				job.Sources.Add(new JobSource
				{
					Path = a[i]
				});
			}
		}
		OptionsCli.Apply(job, a);
		string firstAuditSource = job.Sources.Select((JobSource x) => x.Path).FirstOrDefault() ?? "";   // before Prepare, which lists the files of a folder
		string namedProblem = InputCrsCli.Apply(job, a);
		if (namedProblem != null)
		{
			Console.Error.WriteLine(namedProblem);
			return 2;
		}
		(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job);
		AuditReport item = tuple.audit;
		foreach (IDisposable item2 in tuple.handles)
		{
			item2.Dispose();
		}
		if (text != null)
		{
			foreach (string item3 in NodataMaskImage.Write(item, text))
			{
				Console.WriteLine(Bi.T("nodata mask ", "masque des sans-données ") + item3);
			}
		}
		foreach (AuditItem item4 in item.Items)
		{
			Console.WriteLine(item4.Line());
		}
		string text3 = AuditHtmlPath(Opt(a, "--out", ""), firstAuditSource);
		File.WriteAllText(text3, AuditReportWriter.ToHtml(item));
		Console.WriteLine(text3);
		if (!item.HasBlock)
		{
			return 0;
		}
		return 2;
	}

	private static int Build(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		ExtrasCli.ApplyOverrides(job, a);
		PhotoCli.Apply(job, a);
		TinCli.Apply(job, a);
		OptionsCli.Apply(job, a);
		string namedProblem = InputCrsCli.Apply(job, a);
		if (namedProblem != null)
		{
			Console.Error.WriteLine(namedProblem);
			return 2;
		}
		UnderBuildingCommand.Apply(job, a);
		StyleCli.Apply(job, a);
		string text = Opt(a, "--out", "out");
		Directory.CreateDirectory(text);
		RequireWritable(text);
		foreach (string item in DataOpsCommands.ApplyOverrides(job, a))
		{
			Console.Error.WriteLine(Bi.T("option: ", "option : ") + item);
		}
		if (job.DataOps.Areas.Count > 0)
		{
			return DataOpsCommands.BuildAreas(job, text, Opt(a, "--export", "").Split(',', StringSplitOptions.RemoveEmptyEntries), Console.Out);
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			Console.CancelKeyPress += delegate(object? _, ConsoleCancelEventArgs e)
			{
				e.Cancel = true;
				cts.Cancel();
			};
			using PipelineResult pipelineResult = PipelineRunner.Run(job, new Progress
			{
				Report = delegate(string s, double f)
				{
					Console.Error.Write($"\r{CliStage.Word(s)} {(int)(f * 100.0)}%    ");
				},
				Token = cts.Token
			});
			Console.Error.WriteLine();
			foreach (ModelPart part2 in pipelineResult.Parts)
			{
				Console.WriteLine(Localization.French ? Terra.Core.FrFormat.Invariant($"{part2.LayerName}: {part2.Verification?.StatusBadge}  sommets {part2.Surface.VertexCount:N0}  faces {part2.Triangles.Length / 3:N0}  |dz| max {part2.Verification?.Nodes.MaxAbs:G6} m  empreinte {part2.Verification?.GeometryHash.Substring(0, 16)}") : System.FormattableString.Invariant($"{part2.LayerName}: {part2.Verification?.StatusBadge}  vertices {part2.Surface.VertexCount:N0}  faces {part2.Triangles.Length / 3:N0}  max |dz| {part2.Verification?.Nodes.MaxAbs:G6} m  hash {part2.Verification?.GeometryHash.Substring(0, 16)}"));
				foreach (Guarantee guarantee in part2.Verification.Guarantees)
				{
					Console.WriteLine($"   {guarantee.Id} {guarantee.Status}  {guarantee.Detail}");
				}
				if (part2.PhotoReport != null)
				{
					foreach (string item2 in part2.PhotoReport.ToLines())
					{
						Console.WriteLine(Bi.T("   photo: ", "   photo : ") + item2);
					}
				}
				File.WriteAllText(Path.Combine(text, part2.Name + ".report.html"), ReportWriter.ToHtml(part2.Verification, job.Verify.EffectiveAttribution(), pipelineResult.Log.Lines, null, pipelineResult.Datum, pipelineResult.Capture));
				string[] array = Opt(a, "--export", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
				foreach (string text2 in array)
				{
					PipelineResult res = pipelineResult;
					ModelPart part = part2;
					string path = text;
					string name = part2.Name;
					string text5;
					string text4;
					string text3;
					bool flag;
					switch (text2)
					{
					case "objq":
						text5 = ".quads.obj";
						break;
					case "contour-dxf":
						text4 = ".contours.dxf";
						goto IL_045f;
					case "stla":
						text3 = "stl";
						goto IL_0451;
					case "mask":
					case "watermask":
						flag = true;
						goto IL_043b;
					default:
						{
							flag = false;
							goto IL_043b;
						}
						IL_043b:
						text3 = (flag ? (text2 + ".tif") : text2);
						goto IL_0451;
						IL_045f:
						text5 = text4;
						break;
						IL_0451:
						text4 = "." + text3;
						goto IL_045f;
					}
					ExportResult exportResult = ExportService.Export(res, part, Path.Combine(path, name + text5), text2, UnitsOpt(a));
					Console.WriteLine(Localization.French ? Terra.Core.FrFormat.Invariant($"   export {exportResult.Format} : écart max à la relecture {exportResult.ReimportMaxDiff:G6} m (tol. {exportResult.Tolerance:G6}) {(exportResult.Passed ? "PASS" : "FAIL")}") : System.FormattableString.Invariant($"   export {exportResult.Format}: re-import max diff {exportResult.ReimportMaxDiff:G6} m (tol {exportResult.Tolerance:G6}) {(exportResult.Passed ? "PASS" : "FAIL")}"));
				}
				BuildExtras(a, job, pipelineResult, part2, text);
			}
			ExtrasCli.Report(pipelineResult, text);
			TinCli.PrintExtras(pipelineResult);
			Console.WriteLine(stopwatch.Elapsed.TotalSeconds.ToString("F1", Terra.Core.FrFormat.RunCulture) + " s");
			return (!pipelineResult.Verified) ? 4 : 0;
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
	}

	private static int SelfTest()
	{
		bool ok = true;
		(string, Func<double, double, double>)[] array = new(string, Func<double, double, double>)[4]
		{
			("plane", (double x, double y) => 10.0 + 0.1 * (x - 500000.0)),
			("paraboloid", (double x, double y) => 5.0 + 0.002 * ((x - 500025.0) * (x - 500025.0) + (y - 5699975.0) * (y - 5699975.0))),
			("sinusoid", (double x, double y) => 20.0 + 4.0 * Math.Sin((x - 500000.0) * 0.2) * Math.Cos((y - 5700000.0) * 0.15)),
			("saddle", (double x, double y) => 10.0 + 0.003 * ((x - 500025.0) * (x - 500025.0) - (y - 5699975.0) * (y - 5699975.0)))
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, Func<double, double, double>) tuple = array[i];
			string item = tuple.Item1;
			Func<double, double, double> item2 = tuple.Item2;
			GridInfo info = new GridInfo(500000.0, 5700000.0, 0.5, -0.5, 101, 101, -9999f, "EPSG:32631", "");
			float[] array2 = new float[10201];
			for (int j = 0; j < 101; j++)
			{
				for (int k = 0; k < 101; k++)
				{
					array2[j * 101 + k] = (float)item2(info.X(k), info.Y(j));
				}
			}
			ArraySource src = new ArraySource(info, array2);
			Aoi aoi = Aoi.Rect(info.X0, info.Y(100), info.X(100), info.Y0);
			SurfaceMode[] array3 = new SurfaceMode[2]
			{
				SurfaceMode.ExactGrid,
				SurfaceMode.AdaptiveTin
			};
			foreach (SurfaceMode surfaceMode in array3)
			{
				SurfaceOptions surfaceOptions = new SurfaceOptions
				{
					Mode = surfaceMode,
					MaxError = ((surfaceMode == SurfaceMode.AdaptiveTin) ? 0.02 : 0.0)
				};
				SurfaceResult surfaceResult = ((surfaceMode == SurfaceMode.ExactGrid) ? ExactGrid.Build(src, aoi, surfaceOptions) : AdaptiveTin.Build(src, aoi, surfaceOptions));
				SolidResult solidResult = SolidBuilder.Build(surfaceResult, new SolidOptions
				{
					BaseElevation = -5.0
				});
				VerificationReport verificationReport = Verifier.Verify(src, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform(), new VerifyContext
				{
					Mode = surfaceResult.ModeLabel,
					Tolerance = 0.0,
					MaxError = surfaceOptions.MaxError
				}, expectSolid: true);
				Check(item + " " + surfaceResult.ModeLabel, verificationReport.Verified, System.FormattableString.Invariant($"{surfaceResult.TriangleCount:N0} top faces, max |dz| {verificationReport.Nodes.MaxAbs:G3}, Euler {verificationReport.Topology.EulerCharacteristic}, volume rel diff {verificationReport.VolumeRelDiff:E1}"));
				if (item == "plane" && surfaceMode == SurfaceMode.ExactGrid)
				{
					double num = 43750.0;
					Check("plane analytic volume", Math.Abs(verificationReport.VolumeMesh - num) / num < 1E-06, System.FormattableString.Invariant($"mesh {verificationReport.VolumeMesh:R} vs analytic {num} (float32 source rounding limits agreement to ~1e-7)"));
					SolidResult solidResult2 = SolidBuilder.Build(surfaceResult, new SolidOptions
					{
						BaseElevation = -5.0,
						CleanWalls = false
					});
					long num2 = 400L;
					Check("clean walls On = Off", ExactVolume.Of(solidResult.Vertices, solidResult.Triangles).SameAs(ExactVolume.Of(solidResult2.Vertices, solidResult2.Triangles)) && solidResult.Triangles.Length / 3 == surfaceResult.TriangleCount + num2 + 8 - 2 && solidResult2.Triangles.Length / 3 == surfaceResult.TriangleCount + 3 * num2 - 2, System.FormattableString.Invariant($"{solidResult.Triangles.Length / 3:N0} faces merged, {solidResult2.Triangles.Length / 3:N0} one wall quad per edge, identical exact volume"));
				}
			}
		}
		Console.WriteLine(ok ? "SELF-TEST PASSED" : "SELF-TEST FAILED");
		return (!ok) ? 1 : 0;
		void Check(string name, bool pass, string d)
		{
			Console.WriteLine($"{(pass ? "PASS" : "FAIL")}  {name}: {d}");
			ok &= pass;
		}
	}

	private static int Bench()
	{
		int[] array = new int[6] { 101, 201, 301, 501, 1001, 2001 };
		foreach (int num in array)
		{
			GridInfo info = new GridInfo(500000.0, 5700000.0, 0.5, -0.5, num, num, -9999f, "EPSG:32631", "");
			float[] array2 = new float[(long)num * (long)num];
			for (int j = 0; j < num; j++)
			{
				for (int k = 0; k < num; k++)
				{
					array2[(long)j * (long)num + k] = (float)(20.0 + 6.0 * Math.Sin(info.X(k) * 0.03) + 4.0 * Math.Cos(info.Y(j) * 0.02));
				}
			}
			ArraySource src = new ArraySource(info, array2);
			Aoi aoi = Aoi.Rect(info.X0, info.Y(num - 1), info.X(num - 1), info.Y0);
			Stopwatch stopwatch = Stopwatch.StartNew();
			SurfaceResult surfaceResult = ExactGrid.Build(src, aoi, new SurfaceOptions
			{
				FaceBudget = long.MaxValue
			});
			double totalSeconds = stopwatch.Elapsed.TotalSeconds;
			stopwatch.Restart();
			SolidResult solidResult = SolidBuilder.Build(surfaceResult, new SolidOptions
			{
				BaseElevation = -5.0
			});
			double totalSeconds2 = stopwatch.Elapsed.TotalSeconds;
			stopwatch.Restart();
			VerificationReport verificationReport = Verifier.Verify(src, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform(), new VerifyContext
			{
				Mode = "EXACT"
			}, expectSolid: true);
			double totalSeconds3 = stopwatch.Elapsed.TotalSeconds;
			Console.Out.Flush();
			Console.WriteLine(System.FormattableString.Invariant($"{num}x{num} nodes ({surfaceResult.TriangleCount:N0} faces): surface {totalSeconds:F2}s  solid {totalSeconds2:F2}s  verify {totalSeconds3:F2}s  verified={verificationReport.Verified}  peak working set {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576} MB"));
		}
		return 0;
	}
}
