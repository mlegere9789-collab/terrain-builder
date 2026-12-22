using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;
using Terra.Pipeline;
using Terra.Pipeline.Guards;

namespace Terra.Cli;

public static class DataOpsCommands
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	public static readonly string[] Commands = new string[4] { "batch", "serve", "aoi", "recent" };

	private static readonly HashSet<string> ValueOptions = new HashSet<string>
	{
		"--out", "--export", "--summary", "--jobs", "--port", "--host", "--token", "--root", "--rect", "--circle",
		"--regular", "--file", "--crs", "--kind", "--store", "--note", "--feature", "--smooth", "--fill", "--fill-source",
		"--max-gap", "--fill-constant", "--water", "--water-min-area", "--mesh", "--resample", "--overlap", "--seam", "--seam-blend", "--buffer",
		"--tiles", "--aoi-file", "--aoi-crs", "--aoi", "--work"
	};

	private static string Opt(string[] a, string name, string dflt = "")
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	private static bool Has(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static double[] Nums(string s)
	{
		return (from x in s.Split(',', StringSplitOptions.RemoveEmptyEntries)
			select double.Parse(x, Inv)).ToArray();
	}

	public static List<string> Positional(string[] a, int skip)
	{
		List<string> list = new List<string>();
		for (int i = skip; i < a.Length; i++)
		{
			if (a[i].StartsWith("--"))
			{
				if (ValueOptions.Contains(a[i]))
				{
					i++;
				}
			}
			else
			{
				list.Add(a[i]);
			}
		}
		return list;
	}

	public static List<string> ApplyOverrides(Job job, string[] a)
	{
		List<string> list = new List<string>();
		DataOpsOptions dataOps = job.DataOps;
		string text;
		if ((text = Opt(a, "--smooth")).Length > 0)
		{
			if (text.Equals("off", StringComparison.OrdinalIgnoreCase))
			{
				dataOps.Smoothing = new SmoothingOptions();
			}
			else
			{
				string[] array = text.Split(':');
				SmoothingMethod smoothingMethod = Compat.EnumParse<SmoothingMethod>(array[0], ignoreCase: true);
				SmoothingOptions smoothingOptions = new SmoothingOptions
				{
					Method = smoothingMethod,
					Strength = ((array.Length > 1) ? double.Parse(array[1].Split('x')[0], Inv) : 1.0)
				};
				if (array.Length > 1 && array[1].Contains('x'))
				{
					smoothingOptions.Iterations = int.Parse(array[1].Split('x')[1], Inv);
				}
				dataOps.Smoothing = smoothingOptions;
				list.Add($"smoothing {smoothingMethod} strength {smoothingOptions.Strength} (model will be labelled SMOOTHED)");
			}
		}
		if ((text = Opt(a, "--fill")).Length > 0)
		{
			SurfaceOptions surface = job.Surface;
			NodataPolicy nodata;
			switch (text.ToLowerInvariant())
			{
			case "void":
				nodata = NodataPolicy.Void;
				break;
			case "constant":
				nodata = NodataPolicy.Constant;
				break;
			case "average":
			case "interpolate":
				nodata = NodataPolicy.Interpolate;
				break;
			case "tin":
				nodata = NodataPolicy.Tin;
				break;
			case "idw":
				nodata = NodataPolicy.Idw;
				break;
			case "mincurv":
			case "min-curvature":
			case "minimumcurvature":
				nodata = NodataPolicy.MinCurvature;
				break;
			case "other":
			case "source":
				nodata = NodataPolicy.OtherSource;
				break;
			default:
				throw new ArgumentException("unknown fill method " + text);
			}
			surface.Nodata = nodata;
			list.Add("fill " + job.Surface.Nodata);
		}
		if ((text = Opt(a, "--fill-source")).Length > 0)
		{
			dataOps.Fill.OtherSourcePath = Path.GetFullPath(text);
			dataOps.Fill.OtherSourceSha256 = "";
			if (job.Surface.Nodata == NodataPolicy.Void)
			{
				job.Surface.Nodata = NodataPolicy.OtherSource;
			}
		}
		if ((text = Opt(a, "--max-gap")).Length > 0)
		{
			job.Surface.MaxFillDistance = double.Parse(text, Inv);
		}
		if ((text = Opt(a, "--fill-constant")).Length > 0)
		{
			job.Surface.FillConstant = double.Parse(text, Inv);
		}
		if ((text = Opt(a, "--water")).Length > 0)
		{
			dataOps.SeaLevel.Detect = true;
			dataOps.SeaLevel.Flatten = text.Equals("flatten", StringComparison.OrdinalIgnoreCase);
			list.Add(dataOps.SeaLevel.Flatten ? "water flattened to 0 m (model will be labelled FLATTENED)" : "water detection (mask only)");
		}
		if ((text = Opt(a, "--water-min-area")).Length > 0)
		{
			dataOps.SeaLevel.MinAreaM2 = double.Parse(text, Inv);
		}
		if ((text = Opt(a, "--mesh")).Length > 0)
		{
			string[] array2 = text.Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string text2 in array2)
			{
				switch (text2.Trim().ToLowerInvariant())
				{
				case "weld":
					dataOps.Mesh.WeldExact = true;
					break;
				case "degenerate":
					dataOps.Mesh.RemoveDegenerate = true;
					break;
				case "normals":
					dataOps.Mesh.UnifyNormals = true;
					break;
				case "all":
				{
					MeshQualityOptions mesh = dataOps.Mesh;
					MeshQualityOptions mesh2 = dataOps.Mesh;
					bool flag2 = (dataOps.Mesh.UnifyNormals = true);
					bool weldExact = (mesh2.RemoveDegenerate = flag2);
					mesh.WeldExact = weldExact;
					break;
				}
				default:
					throw new ArgumentException("unknown mesh tool " + text2);
				}
			}
		}
		if ((text = Opt(a, "--resample")).Length > 0)
		{
			dataOps.Resample.Policy = Compat.EnumParse<ResamplePolicy>(text, ignoreCase: true);
			list.Add("resampling policy " + dataOps.Resample.Policy);
		}
		if ((text = Opt(a, "--overlap")).Length > 0)
		{
			job.OverlapRule = (OverlapRules.Parse(text) ?? throw new ArgumentException("unknown overlap rule " + text)).ToString();
		}
		for (int j = 0; j < a.Length - 1; j++)
		{
			if (a[j] == "--seam")
			{
				string[] array3 = a[j + 1].Split('=', 2);
				if (array3.Length != 2)
				{
					throw new ArgumentException("--seam expects \"tileA|tileB=rule\"");
				}
				dataOps.Seams.PerSeam[array3[0]] = (OverlapRules.Parse(array3[1]) ?? throw new ArgumentException("unknown overlap rule " + array3[1])).ToString();
			}
		}
		if ((text = Opt(a, "--seam-blend")).Length > 0)
		{
			dataOps.Seams.BlendWidth = int.Parse(text, Inv);
		}
		if ((text = Opt(a, "--buffer")).Length > 0)
		{
			dataOps.BufferMeters = double.Parse(text, Inv);
		}
		if (Has(a, "--whole-mosaic"))
		{
			dataOps.AoiFrom.WholeMosaic = true;
			job.Aoi = null;
			list.Add("area = whole mosaic");
		}
		if ((text = Opt(a, "--tiles")).Length > 0)
		{
			dataOps.AoiFrom.Tiles = text.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
			job.Aoi = null;
			list.Add("area = tiles " + text);
		}
		if ((text = Opt(a, "--aoi-file")).Length > 0)
		{
			dataOps.AoiFrom.FilePath = Path.GetFullPath(text);
			dataOps.AoiFrom.FileCrs = Opt(a, "--aoi-crs");
			job.Aoi = null;
			list.Add("area from file " + text);
		}
		if ((text = Opt(a, "--rect")).Length > 0)
		{
			double[] array4 = Nums(text);
			job.Aoi = Aoi.Rect(array4[0], array4[1], array4[2], array4[3]);
		}
		if ((text = Opt(a, "--aoi")).Length > 0)
		{
			AoiLibrary.Recall(job, text);
			list.Add("area recalled: " + text);
		}
		if (Has(a, "--ack-all"))
		{
			job.AcknowledgeAllWarnings = true;
		}
		return list;
	}

	public static int Execute(string[] a, TextWriter o, TextWriter e)
	{
		try
		{
			return a[0] switch
			{
				"batch" => Batch(a, o, e), 
				"serve" => Serve(a, o, e), 
				"aoi" => AoiCmd(a, o, e), 
				"recent" => Recent(a, o, e), 
				_ => 1, 
			};
		}
		catch (TerraException ex)
		{
			e.WriteLine(ex.Msg);
			return 2;
		}
		catch (Exception ex2) when (((ex2 is ArgumentException || ex2 is FormatException || ex2 is KeyNotFoundException || ex2 is InvalidOperationException || ex2 is IOException || ex2 is JsonException || ex2 is IndexOutOfRangeException) ? 1 : 0) != 0)
		{
			e.WriteLine("terra " + a[0] + ": " + ex2.Message);
			return 2;
		}
	}

	private static int Batch(string[] a, TextWriter o, TextWriter e)
	{
		TextWriter o2 = o;
		List<string> list = Positional(a, 1);
		if (list.Count == 0)
		{
			e.WriteLine(CliHelp.UsagePrefix + "terra batch <folder|list.txt|job.terrajob...> [--out dir] [--export obj,stl] [--summary file] [--recursive] [--stop-on-error] [--jobs N]");
			return 2;
		}
		BatchOptions opt = new BatchOptions
		{
			OutDir = Opt(a, "--out", "batch-out"),
			Exports = Opt(a, "--export").Split(',', StringSplitOptions.RemoveEmptyEntries),
			StopOnError = Has(a, "--stop-on-error"),
			Recursive = Has(a, "--recursive"),
			Jobs = int.Parse(Opt(a, "--jobs", "1"), Inv),
			SummaryPath = ((Opt(a, "--summary").Length > 0) ? Opt(a, "--summary") : null)
		};
		BatchSummary batchSummary = BatchRunner.Run(list, opt, delegate(string msg)
		{
			o2.WriteLine(msg);
		});
		o2.WriteLine($"{batchSummary.Total} job(s): {batchSummary.Succeeded} verified, {batchSummary.Failed} failed. Summary: {batchSummary.SummaryPath}");
		foreach (BatchJobEntry item in batchSummary.Jobs.Where((BatchJobEntry j) => j.ExitCode != 0))
		{
			o2.WriteLine($"  FAILED {Path.GetFileName(item.Job)} exit {item.ExitCode} {item.ErrorCode}: {item.Error ?? item.Status}  (log {item.LogFile})");
		}
		if (batchSummary.Total == 0)
		{
			e.WriteLine("no .terrajob files found");
		}
		return batchSummary.ExitCode;
	}

	private static int Serve(string[] a, TextWriter o, TextWriter e)
	{
		using TerraServer terraServer = new TerraServer(int.Parse(Opt(a, "--port", "8787"), Inv), Opt(a, "--host", "127.0.0.1"), (Opt(a, "--token").Length > 0) ? Opt(a, "--token") : null, Has(a, "--allow-remote"), (Opt(a, "--work").Length > 0) ? Opt(a, "--work") : null, (Opt(a, "--root").Length > 0) ? Opt(a, "--root") : null).Start();
		o.WriteLine("terra service listening on " + terraServer.BaseUrl + "  (GET /health, POST /audit, /build, /verify). Ctrl+C to stop.");
		o.WriteLine(terraServer.TokenGenerated ? ("Every request needs the header  X-Terra-Token: " + terraServer.Token + "  (generated for this run; pass --token to choose your own) and a JSON body sent as Content-Type: application/json.") : "Every request needs the X-Terra-Token header you passed with --token, and a JSON body sent as Content-Type: application/json.");
		o.Flush();
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			Console.CancelKeyPress += delegate(object? _, ConsoleCancelEventArgs ev)
			{
				ev.Cancel = true;
				cts.Cancel();
			};
			terraServer.Wait(cts.Token);
			return 0;
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
	}

	private static int AoiCmd(string[] a, TextWriter o, TextWriter e)
	{
		string text = ((a.Length > 1) ? a[1] : "");
		List<string> list = Positional(a, 2);
		switch (text)
		{
		case "area":
			return AreaCli.Run(a, o, e);
		case "import":
		{
			if (list.Count < 1)
			{
				e.WriteLine(CliHelp.UsagePrefix + "terra aoi import <file.shp|file.geojson> [--crs EPSG:4326] [--job job.terrajob [--name N]]");
				return 2;
			}
			string importJobPath = Opt(a, "--job");
			string modelCrs = AoiModelCrs.Of(Opt(a, "--model-crs"), (importJobPath.Length > 0) ? TerraApi.LoadJob(importJobPath) : null);
			AoiImportResult aoiImportResult2 = AoiImport.Load(list[0], (Opt(a, "--crs").Length > 0) ? Opt(a, "--crs") : null, modelCrs);
			o.WriteLine($"{aoiImportResult2.Format}: {aoiImportResult2.Aois.Count} area(s); CRS {aoiImportResult2.Crs}");
			foreach (Msg message in aoiImportResult2.Messages)
			{
				o.WriteLine("  " + message);
			}
			foreach (Aoi aoi3 in aoiImportResult2.Aois)
			{
				o.WriteLine("  " + aoi3.Name + ": " + Describe(aoi3));
			}
			string text2 = Opt(a, "--job");
			if (text2.Length > 0)
			{
				Job job2 = TerraApi.LoadJob(text2);
				int num = 0;
				foreach (Aoi aoi4 in aoiImportResult2.Aois)
				{
					AoiLibrary.Add(job2, Opt(a, "--name", Path.GetFileNameWithoutExtension(list[0])) + ((aoiImportResult2.Aois.Count > 1) ? $"_{++num}" : ""), aoi4, "imported from " + Path.GetFileName(list[0]), replace: true);
				}
				File.WriteAllText(text2, job2.ToJson());
				o.WriteLine("saved in " + text2);
			}
			return 0;
		}
		case "list":
		case "remove":
		case "add":
		case "use":
		case "stats":
		{
			if (list.Count < 1)
			{
				e.WriteLine(CliHelp.UsagePrefix + "terra aoi " + text + " <job.terrajob> ...");
				return 2;
			}
			string path = list[0];
			Job job = TerraApi.LoadJob(path);
			switch (text)
			{
			case "list":
				foreach (NamedAoi item in AoiLibrary.List(job))
				{
					o.WriteLine(item.Name + "\t" + Describe(item.Aoi) + ((item.Note.Length > 0) ? ("\t" + item.Note) : ""));
				}
				if (job.DataOps.SavedAois.Count == 0)
				{
					o.WriteLine("(no saved AOIs)");
				}
				return 0;
			case "add":
			{
				if (list.Count < 2)
				{
					e.WriteLine(CliHelp.UsagePrefix + "terra aoi add <job> <name> [--rect x0,y0,x1,y1 | --circle cx,cy,r | --file shape.shp [--crs C] [--feature N] | (current)] [--note text] [--replace]");
					return 2;
				}
				Aoi aoi2;
				if (Opt(a, "--rect").Length > 0)
				{
					double[] array = Nums(Opt(a, "--rect"));
					aoi2 = Aoi.Rect(array[0], array[1], array[2], array[3], list[1]);
				}
				else if (Opt(a, "--circle").Length > 0)
				{
					double[] array2 = Nums(Opt(a, "--circle"));
					aoi2 = Aoi.Circle(array2[0], array2[1], array2[2], list[1]);
				}
				else if (Opt(a, "--regular").Length > 0)
				{
					double[] array3 = Nums(Opt(a, "--regular"));
					aoi2 = AoiFactory.Regular(array3[0], array3[1], array3[2], (int)array3[3], (array3.Length > 4) ? array3[4] : 0.0, list[1]);
				}
				else if (Opt(a, "--file").Length > 0)
				{
					AoiImportResult aoiImportResult = AoiImport.Load(Opt(a, "--file"), (Opt(a, "--crs").Length > 0) ? Opt(a, "--crs") : null, AoiModelCrs.Of(Opt(a, "--model-crs"), job));
					aoi2 = aoiImportResult.Aois[Compat.Clamp(int.Parse(Opt(a, "--feature", "0"), Inv), 0, aoiImportResult.Aois.Count - 1)];
				}
				else
				{
					aoi2 = job.Aoi ?? throw new InvalidOperationException("The job has no current area; give --rect, --circle or --file.");
				}
				AoiLibrary.Add(job, list[1], aoi2, Opt(a, "--note"), Has(a, "--replace"));
				File.WriteAllText(path, job.ToJson());
				o.WriteLine("saved '" + list[1] + "': " + Describe(aoi2));
				return 0;
			}
			case "remove":
				if (list.Count < 2)
				{
					e.WriteLine(CliHelp.UsagePrefix + "terra aoi remove <job> <name>");
					return 2;
				}
				if (!AoiLibrary.Remove(job, list[1]))
				{
					e.WriteLine("no saved AOI named '" + list[1] + "'");
					return 2;
				}
				File.WriteAllText(path, job.ToJson());
				o.WriteLine("removed '" + list[1] + "'");
				return 0;
			case "use":
			{
				if (list.Count < 2)
				{
					e.WriteLine(CliHelp.UsagePrefix + "terra aoi use <job> <name>");
					return 2;
				}
				Aoi x2 = AoiLibrary.Recall(job, list[1]);
				File.WriteAllText(path, job.ToJson());
				o.WriteLine("the job's area is now '" + list[1] + "': " + Describe(x2));
				return 0;
			}
			default:
			{
				var (elevationSource, auditReport, list2) = PipelineRunner.Prepare(job);
				int result;
				try
				{
					if (elevationSource == null)
					{
						foreach (AuditItem item2 in auditReport.Items.Where((AuditItem i) => i.Status == "BLOCK"))
						{
							e.WriteLine($"{item2.Id} {item2.Name}: {item2.Evidence}");
						}
						result = 2;
					}
					else
					{
						object obj;
						if (list.Count > 1)
						{
							obj = AoiLibrary.Find(job, list[1])?.Aoi ?? throw new KeyNotFoundException("no saved AOI named '" + list[1] + "'");
						}
						else
						{
							obj = job.Aoi;
							if (obj == null)
							{
								if (!job.DataOps.AoiFrom.IsSet)
								{
									throw new InvalidOperationException("The job has no area.");
								}
								obj = AoiTools.Resolve(job, elevationSource, new List<Msg>());
							}
						}
						Aoi aoi = (Aoi)obj;
						AoiStats aoiStats = AoiStatistics.Compute(elevationSource, aoi, job.Surface);
						o.WriteLine(aoiStats.Describe());
						foreach (Msg item3 in AoiGuard.Evaluate(elevationSource.Info, aoi, job.Surface, SimpleBudget.FromJob(job), job.DataOps.BufferMeters))
						{
							o.WriteLine(item3.ToString());
						}
						result = 0;
					}
				}
				finally
				{
					foreach (IDisposable item4 in list2)
					{
						item4.Dispose();
					}
				}
				return result;
			}
			}
		}
		default:
			e.WriteLine(CliHelp.UsagePrefix + "terra aoi list|add|remove|use|stats <job> ...   |   terra aoi import <file>");
			return 2;
		}
		static string Describe(Aoi x)
		{
			switch (x.Shape)
			{
			case AoiShape.Rectangle:
				return System.FormattableString.Invariant($"rectangle {x.XMin:F2},{x.YMin:F2} to {x.XMax:F2},{x.YMax:F2}");
			case AoiShape.Circle:
				return System.FormattableString.Invariant($"circle centre {x.CenterX:F2},{x.CenterY:F2} radius {x.Radius:F2}");
			default:
			{
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(37, 5);
				defaultInterpolatedStringHandler.AppendLiteral("polygon with ");
				double[]? polygonXY = x.PolygonXY;
				defaultInterpolatedStringHandler.AppendFormatted(((polygonXY != null) ? polygonXY.Length : 0) / 2);
				defaultInterpolatedStringHandler.AppendLiteral(" vertices, bounds ");
				defaultInterpolatedStringHandler.AppendFormatted(x.XMin, "F2");
				defaultInterpolatedStringHandler.AppendLiteral(",");
				defaultInterpolatedStringHandler.AppendFormatted(x.YMin, "F2");
				defaultInterpolatedStringHandler.AppendLiteral(" to ");
				defaultInterpolatedStringHandler.AppendFormatted(x.XMax, "F2");
				defaultInterpolatedStringHandler.AppendLiteral(",");
				defaultInterpolatedStringHandler.AppendFormatted(x.YMax, "F2");
				return defaultInterpolatedStringHandler.ToStringAndClear();
			}
			}
		}
	}

	private static int Recent(string[] a, TextWriter o, TextWriter e)
	{
		string[] a2 = a;
		string text = ((a2.Length > 1) ? a2[1] : "list");
		RecentStore recentStore = new RecentStore((Opt(a2, "--store").Length > 0) ? Opt(a2, "--store") : null);
		List<string> list = Positional(a2, 2);
		switch (text)
		{
		case "list":
			foreach (RecentEntry item in recentStore.List())
			{
				o.WriteLine(System.FormattableString.Invariant($"{(item.Pinned ? "*" : " ")} {item.Kind,-6} {item.LastUsedUtc:yyyy-MM-dd HH:mm}  {item.Path}{(RecentStore.Exists(item) ? "" : "  (missing)")}"));
			}
			if (recentStore.List().Count == 0)
			{
				o.WriteLine("(nothing yet)");
			}
			return 0;
		case "add":
			if (list.Count < 1)
			{
				return Usage(e);
			}
			recentStore.Touch(list[0], Kind(list[0]));
			o.WriteLine("recorded " + Path.GetFullPath(list[0]));
			return 0;
		case "pin":
			if (list.Count < 1)
			{
				return Usage(e);
			}
			recentStore.Pin(list[0], Kind(list[0]));
			o.WriteLine("favourite: " + Path.GetFullPath(list[0]));
			return 0;
		case "unpin":
			if (list.Count < 1)
			{
				return Usage(e);
			}
			o.WriteLine(recentStore.SetPinned(list[0], Kind(list[0]), pinned: false) ? "unpinned" : "not in the list");
			return 0;
		case "remove":
			if (list.Count < 1)
			{
				return Usage(e);
			}
			o.WriteLine(recentStore.Remove(list[0]) ? "removed" : "not in the list");
			return 0;
		case "clear":
			recentStore.Clear(!Has(a2, "--all"));
			o.WriteLine("cleared");
			return 0;
		default:
			return Usage(e);
		}
		RecentKind Kind(string path)
		{
			if (Opt(a2, "--kind").Length <= 0)
			{
				if (!path.EndsWith(".terrajob", StringComparison.OrdinalIgnoreCase))
				{
					if (!Directory.Exists(path))
					{
						return RecentKind.File;
					}
					return RecentKind.Folder;
				}
				return RecentKind.Job;
			}
			return Compat.EnumParse<RecentKind>(Opt(a2, "--kind"), ignoreCase: true);
		}
		static int Usage(TextWriter e)
		{
			e.WriteLine(CliHelp.UsagePrefix + "terra recent list|add|pin|unpin|remove <path> [--kind folder|job] [--store file]   |   terra recent clear [--all]");
			return 2;
		}
	}

	public static int BuildAreas(Job job, string outDir, IEnumerable<string> exports, TextWriter o)
	{
		JobRunSummary jobRunSummary = JobRunner.Build(job, "areas", outDir, exports, null, new Progress
		{
			Report = delegate(string st, double f)
			{
				Console.Error.Write($"\r{CliStage.Word(st)} {(int)(f * 100.0)}%    ");
			}
		});
		Console.Error.WriteLine();
		foreach (PartSummary part in jobRunSummary.Parts)
		{
			o.WriteLine(System.FormattableString.Invariant($"{part.Layer}: {part.Status}  vertices {part.Vertices:N0}  faces {part.Faces:N0}  max |dz| {part.MaxAbsDz:G6} m  hash {part.Hash.Substring(0, Math.Min(16, part.Hash.Length))}"));
			foreach (GuaranteeSummary guarantee in part.Guarantees)
			{
				o.WriteLine($"   {guarantee.Id} {guarantee.Status}  {guarantee.Detail}");
			}
		}
		foreach (string item in jobRunSummary.Messages.Where((string m) => m.Contains("I560") || m.Contains("independent solids")))
		{
			o.WriteLine(item);
		}
		foreach (ExportSummary export in jobRunSummary.Exports)
		{
			o.WriteLine(System.FormattableString.Invariant($"   export {export.Format}: re-import max diff {export.ReimportMaxDiff:G6} m (tol {export.Tolerance:G6}) {(export.Passed ? "PASS" : "FAIL")}"));
		}
		if (jobRunSummary.Error != null)
		{
			o.WriteLine(jobRunSummary.ErrorCode + ": " + jobRunSummary.Error);
		}
		return jobRunSummary.ExitCode;
	}
}
