using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Runtime;
using Rhino.UI;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.UI;
using Terra.Verify;

namespace Terra.Plugin;

public static class BuildRunner
{
	private sealed record StagedNurbs(ModelPart Part, List<Brep> Breps, NurbsPatches.PatchReport? Report, string? Failure = null);

	public static string? LastReport { get; private set; }

	public static BuildOutcome? LastOutcome { get; private set; }

	public static AuditOptions AuditOptionsFor(RhinoDoc doc)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		AuditOptions auditOptions = new AuditOptions();
		string version = RhinoApp.Version.ToString();
		string runtimeDescription = TerraPlugin.RuntimeDescription;
		string platform = System.Environment.OSVersion.Platform.ToString();
		UnitSystem modelUnitSystem = doc.ModelUnitSystem;
		auditOptions.Rhino = new RhinoEnv(version, runtimeDescription, platform, ((object)modelUnitSystem).ToString(), doc.ModelAbsoluteTolerance);
		return auditOptions;
	}

	public static AuditOptions AuditOptionsFor(RhinoDoc doc, Job? job)
	{
		AuditOptions auditOptions = AuditOptionsFor(doc);
		Aoi aoi = job?.Aoi;
		if (aoi != null && auditOptions.Rhino != null)
		{
			try
			{
				ModelTransform transform = (job.OriginChoice ?? OriginChoice.SouthWest()).Build(aoi, job.Origin).Transform;
				double num = 0.0;
				(double, double)[] array = new(double, double)[4]
				{
					(aoi.XMin, aoi.YMin),
					(aoi.XMin, aoi.YMax),
					(aoi.XMax, aoi.YMin),
					(aoi.XMax, aoi.YMax)
				};
				for (int i = 0; i < array.Length; i++)
				{
					(double, double) tuple = array[i];
					double item = tuple.Item1;
					double item2 = tuple.Item2;
					num = Math.Max(num, Math.Sqrt((item - transform.OriginX) * (item - transform.OriginX) + (item2 - transform.OriginY) * (item2 - transform.OriginY)));
				}
				auditOptions.Rhino = auditOptions.Rhino with
				{
					OriginDistanceKm = num / 1000.0
				};
			}
			catch (TerraException)
			{
			}
		}
		return auditOptions;
	}

	public static ModelTransform TransformFor(RhinoDoc doc, Job job, double printScale = 0.0)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		double num = RhinoUnits.UnitsPerMetre(doc, out bool _);
		double num2 = ((printScale > 0.0) ? printScale : ((job.PrintScale >= 1.0 && Compat.IsFinite(job.PrintScale)) ? job.PrintScale : 1.0));
		return job.Origin with
		{
			Scale = num / num2
		};
	}

	private static PipelineResult RunAreas(Job job, Progress prog, AuditOptions ao)
	{
		MultiAreaResult multiAreaResult = MultiArea.Run(job, prog, ao);
		try
		{
			AreaResult areaResult = multiAreaResult.Areas[0];
			PipelineResult result = areaResult.Result;
			foreach (AreaResult item in multiAreaResult.Areas.Skip(1))
			{
				result.Parts.AddRange(item.Result.Parts);
				result.Messages.AddRange(item.Result.Messages);
				result.Contours.AddRange(item.Result.Contours);
				foreach (string line in item.Result.Log.Lines)
				{
					result.Log.Add("area", line);
				}
				result.Handles.AddRange(item.Result.Handles);
				item.Result.Handles.Clear();
			}
			result.Messages.AddRange(multiAreaResult.Messages);
			multiAreaResult.Areas.Remove(areaResult);
			return result;
		}
		finally
		{
			multiAreaResult.Dispose();
		}
	}

	public static void PinOrigin(Job job, ModelTransform stored)
	{
		job.Origin = job.Origin with
		{
			OriginX = 0.0,
			OriginY = 0.0,
			ZOffset = 0.0,
			Scale = stored.Scale
		};
		OriginChoice? originChoice = job.OriginChoice;
		OriginChoice? originChoice3;
		if (originChoice == null || originChoice.Mode != OriginMode.Lambert93Raw)
		{
			double originX = stored.OriginX;
			double originY = stored.OriginY;
			OriginChoice? originChoice2 = job.OriginChoice;
			originChoice3 = OriginChoice.CustomXyz(originX, originY, (originChoice2 != null && originChoice2.Mode == OriginMode.Custom) ? job.OriginChoice.Z : 0.0);
		}
		else
		{
			originChoice3 = job.OriginChoice;
		}
		job.OriginChoice = originChoice3;
	}

	public static void ClearOutcome()
	{
		LastOutcome = null;
	}

	private static BuildOutcome MakeOutcome(PipelineResult res, Job job, double seconds, RhinoDoc doc)
	{
		//IL_01d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d7: Unknown result type (might be due to invalid IL or missing references)
		List<CheckLine> list = new List<CheckLine>();
		VerificationReport verificationReport = res.Parts.Select((ModelPart p) => p.Verification).FirstOrDefault((VerificationReport x) => x != null);
		if (verificationReport != null)
		{
			foreach (Guarantee guarantee in verificationReport.Guarantees)
			{
				list.Add(new CheckLine(guarantee.Id, guarantee.Name, guarantee.Status, guarantee.Detail));
			}
		}
		long faces = ((IEnumerable<ModelPart>)res.Parts).Sum((Func<ModelPart, long>)((ModelPart p) => p.Triangles.Length / 3));
		double areaM = ((res.Parts.Count > 0 && job.Aoi != null) ? PanelModel.AoiAreaM2(job.Aoi) : 0.0);
		bool num = res.Parts.Any((ModelPart p) => p.Verification != null);
		bool verified = num && res.Verified;
		string? lastReport = LastReport;
		bool exact = job.Surface.Mode == SurfaceMode.ExactGrid;
		double maxError = ((job.Surface.Mode == SurfaceMode.ExactGrid) ? 0.0 : job.Surface.MaxError);
		double widthM = ((job.Aoi == null) ? 0.0 : (job.Aoi.XMax - job.Aoi.XMin));
		double heightM = ((job.Aoi == null) ? 0.0 : (job.Aoi.YMax - job.Aoi.YMin));
		UnitSystem modelUnitSystem = doc.ModelUnitSystem;
		return new BuildOutcome(num, verified, list, faces, areaM, seconds, lastReport, exact, maxError, 0, widthM, heightM, ((object)modelUnitSystem).ToString(), job.Origin.Scale, FilledFractionOf(res, job));
	}

	private static (bool RunAgain, Job Job)? OfferFix(RhinoDoc doc, Job job, Msg msg, int fixAttempt)
	{
		bool french2 = (Loc.French = Help.French);
		BlockContext ctx = new BlockContext(0, 0.0, 0L);
		VoidReport report = null;
		double step = 0.5;
		if (BlockFixes.TryGet(msg.Code, out BlockHelp help))
		{
			if (msg.Code == "E150")
			{
				try
				{
					(IElevationSource, AuditReport, List<IDisposable>) tuple = PipelineRunner.Prepare(job, AuditOptionsFor(doc, job));
					try
					{
						if (tuple.Item1 != null)
						{
							step = tuple.Item1.Info.Step;
							ctx = BlockDiagnosis.Context(msg, job, tuple.Item1, out report);
						}
					}
					finally
					{
						foreach (IDisposable item in tuple.Item3)
						{
							item.Dispose();
						}
					}
				}
				catch (Exception ex) when (((ex is TerraException || ex is IOException) ? 1 : 0) != 0)
				{
					TerraPlugin.Log("could not read the data to explain E150: " + ex.Message);
				}
			}
			RhinoApp.WriteLine(BlockFixes.CommandLine(msg, ctx, french2));
			if (Ui.Scripted || fixAttempt > 0 || help == null)
			{
				return null;
			}
			string pressed = ((Dialog<string>)(object)new BlockDialog(BlockFixes.Plain(msg, ctx, french2), help.Fixes)).ShowModal((Control)(object)RhinoEtoApp.MainWindow) ?? "cancel";
			BlockFix blockFix = help.Fixes.FirstOrDefault((BlockFix f) => f.Id == pressed);
			if (blockFix == null || blockFix.Action == BlockFixAction.Cancel)
			{
				return null;
			}
			Job job2 = Job.FromJson(job.ToJson());
			switch (blockFix.Action)
			{
			case BlockFixAction.ApplySettings:
			{
				if (!BlockDiagnosis.ApplyFix(job2, blockFix, report, step, out string error))
				{
					RhinoApp.WriteLine(error);
					return null;
				}
				return (true, job2);
			}
			case BlockFixAction.LowerDetail:
				BlockDiagnosis.LowerDetail(job2);
				return (true, job2);
			default:
				TerraPlugin.Instance.SaveDefaults(job2);
				ScriptLauncher.Defer("_Terrain");
				return (false, job2);
			}
		}
		RhinoApp.WriteLine(BlockFixes.Plain(msg, null, french2));
		return null;
	}

	private static double FilledFractionOf(PipelineResult res, Job job)
	{
		long num = res.Parts.Sum((ModelPart p) => p.DataOps?.FilledNodeCount ?? 0);
		if (num == 0L || job.Aoi == null)
		{
			return 0.0;
		}
		double num2 = Math.Max(1E-09, res.Source.Info.Step);
		long num3 = Math.Max(1L, (long)((Math.Floor((job.Aoi.XMax - job.Aoi.XMin) / num2) + 1.0) * (Math.Floor((job.Aoi.YMax - job.Aoi.YMin) / num2) + 1.0)));
		return Math.Min(1.0, (double)num / (double)num3);
	}

	public static string OutputFolder(RhinoDoc doc)
	{
		try
		{
			if (!string.IsNullOrEmpty(doc.Path))
			{
				string text = Path.Combine(Path.GetDirectoryName(doc.Path), Path.GetFileNameWithoutExtension(doc.Path) + "_terrain");
				Directory.CreateDirectory(text);
				return text;
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
		return Path.GetTempPath();
	}

	private static void Autosave(RhinoDoc doc, Job job)
	{
		try
		{
			File.WriteAllText(Path.Combine(OutputFolder(doc), "last-build.terrajob"), job.ToJson());
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is TerraException) ? 1 : 0) != 0)
		{
			TerraPlugin.Log("autosave of the job failed: " + ex.Message);
		}
	}

	public static Result Run(RhinoDoc doc, Job job, bool asBrep, string? replaceJobId = null, bool keepEdited = true, Action<PipelineResult>? post = null, bool keepUnchangedParts = false, int fixAttempt = 0)
	{
		//IL_0585: Unknown result type (might be due to invalid IL or missing references)
		//IL_087c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0095: Unknown result type (might be due to invalid IL or missing references)
		//IL_14c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_05e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0d56: Unknown result type (might be due to invalid IL or missing references)
		//IL_046e: Unknown result type (might be due to invalid IL or missing references)
		//IL_051f: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_04f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_04e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_055d: Unknown result type (might be due to invalid IL or missing references)
		//IL_14a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0964: Unknown result type (might be due to invalid IL or missing references)
		//IL_096e: Expected O, but got Unknown
		//IL_0b34: Unknown result type (might be due to invalid IL or missing references)
		string replaceJobId2 = replaceJobId;
		Job job2 = job;
		string jobId = replaceJobId2 ?? Guid.NewGuid().ToString("N").Substring(0, 12);
		job2.Rhino = RhinoApp.Version.ToString();
		job2.Plugin = Terra.Core.ProductVersion.Short;
		job2.Origin = TransformFor(doc, job2);
		job2.Extras.Printer.UnitsToMm = RhinoUnits.MillimetresPerUnit(doc);
		RhinoUnits.UnitsPerMetre(doc, out bool unitsAssumed);
		if (unitsAssumed)
		{
			RhinoApp.WriteLine(Loc.F("units.assumed", doc.ModelUnitSystem.ToString()));
		}
		bool flag = false;
		if (keepUnchangedParts && replaceJobId2 != null)
		{
			string text;
			try
			{
				string value = doc.Strings.GetValue("Terra.Job." + replaceJobId2);
				text = (string.IsNullOrEmpty(value) ? Terra.Core.Localization.T("cmd.BuildRunner.nostoredjob") : RedetailDelta.FirstDifference(Job.FromJson(value), job2));
			}
			catch (Exception ex) when (((ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
			{
				text = Terra.Core.Localization.T("cmd.BuildRunner.badstoredjob");
			}
			flag = text == null;
			if (!flag)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.1", text));
			}
		}
		AuditOptions ao = AuditOptionsFor(doc, job2);
		Autosave(doc, job2);
		TerraPlugin.Log($"build {jobId} start: {job2.Sources.Count} source(s), mode {job2.Surface.Mode}, solid {job2.Solid.Enabled}/{job2.Solid.Base}, output {job2.Solid.Output}", redact: false, LogLevel.Information);
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			PipelineResult pipelineResult = null;
			Exception ex2 = null;
			string lastProgress = "";
			string lastStage = "";
			Stopwatch progressClock = Stopwatch.StartNew();
			RhinoApp.EscapeKeyPressed += OnEsc;
			try
			{
				Progress prog = new Progress
				{
					Token = cts.Token,
					Report = delegate(string st, double f)
					{
						lastProgress = StageText.Line(st, f, progressClock.Elapsed.TotalSeconds);
						if (st != lastStage)
						{
							lastStage = st;
							TerraPlugin.Log("build " + jobId + " stage: " + st, redact: false, LogLevel.Information);
						}
					}
				};
				string previous = null;
				if (replaceJobId2 != null && !keepUnchangedParts)
				{
					previous = string.Join(";", from o in RhinoBuilders.AllObjects(doc)
						where o.Attributes.GetUserString("Terra.JobId") == replaceJobId2 && o.Attributes.GetUserString("Terra.Kind") == "terrain"
						select o.Attributes.GetUserString("Terra.Part") + "=" + o.Attributes.GetUserString("Terra.GeometryHash"));
				}
				Job buildJob = Job.FromJson(job2.ToJson());
				buildJob.PrintScale = 1.0;
				Task<PipelineResult> task = Task.Run(() => (buildJob.DataOps.Areas.Count <= 0) ? PipelineRunner.Run(buildJob, prog, ao, previous) : RunAreas(buildJob, prog, ao));
				string text2 = "";
				Stopwatch stopwatch = Stopwatch.StartNew();
				long num = 0L;
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(25);
					if (stopwatch.ElapsedMilliseconds - num > 250 && lastProgress != text2)
					{
						text2 = lastProgress;
						num = stopwatch.ElapsedMilliseconds;
						RhinoApp.SetCommandPrompt(text2); // the live prompt line, not a carriage return in the history (QC-4 m-7)
					}
				}
				if (task.IsFaulted)
				{
					ex2 = task.Exception.GetBaseException();
				}
				else if (task.IsCanceled)
				{
					ex2 = new OperationCanceledException();
				}
				else
				{
					pipelineResult = task.Result;
				}
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= OnEsc;
				RhinoApp.SetCommandPrompt("");
			}
			RhinoApp.WriteLine();
			if (ex2 is OperationCanceledException)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.BuildRunner.2"));
				return (Result)1;
			}
			if (ex2 is TerraException ex3)
			{
				TerraPlugin.Log(ex3.Msg.ToString());
				(bool, Job)? tuple = OfferFix(doc, job2, ex3.Msg, fixAttempt);
				if (!tuple.HasValue)
				{
					return (Result)3;
				}
				if (tuple.Value.Item1)
				{
					return Run(doc, tuple.Value.Item2, asBrep, replaceJobId2, keepEdited, post, keepUnchangedParts, fixAttempt + 1);
				}
				return (Result)1;
			}
			if (ex2 is NotSupportedException ex4)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.3", ex4.Message));
				return (Result)3;
			}
			if (ex2 != null)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.4", ex2.Message));
				TerraPlugin.Log("unexpected: " + ex2);
				return (Result)3;
			}
			using (pipelineResult)
			{
				try
				{
					post?.Invoke(pipelineResult);
				}
				catch (TerraException ex5)
				{
					RhinoApp.WriteLine(ex5.Msg.ToString());
					return (Result)3;
				}
				catch (Exception ex6) when (!(ex6 is OperationCanceledException))
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.4", ex6.Message));
					TerraPlugin.Log("unexpected: " + ex6);
					return (Result)3;
				}
				int value2 = 0;
				int keptEdited = 0;
				int num2 = 0;
				List<string> keptPartNames = new List<string>();
				HashSet<Guid> hashSet = new HashSet<Guid>();
				HashSet<string> keepParts = null;
				IReadOnlyDictionary<string, RhinoBuilders.NativePart> readOnlyDictionary = null;
				List<StagedNurbs> list = null;
				RhinoBuilders.EditCache = new Dictionary<Guid, bool>();
				try
				{
					if (flag)
					{
						Dictionary<string, List<Guid>> dictionary = RhinoBuilders.UnchangedParts(doc, pipelineResult, replaceJobId2);
						keepParts = new HashSet<string>(dictionary.Keys, StringComparer.Ordinal);
						keptPartNames.AddRange(dictionary.Keys);
						foreach (List<Guid> value5 in dictionary.Values)
						{
							foreach (Guid item3 in value5)
							{
								hashSet.Add(item3);
							}
						}
						num2 = hashSet.Count;
					}
					OutputType outType = (asBrep ? OutputType.Brep : job2.Solid.Output);
					long faces = pipelineResult.Parts.Where((ModelPart p) => keepParts == null || !keepParts.Contains(p.Name)).Sum((ModelPart p) => (long)p.Triangles.Length / 3L);
					OutputType outputType = outType;
					bool flag2 = (uint)(outputType - 2) <= 1u;
					bool brep = flag2 || (outType == OutputType.Auto && pipelineResult.Parts.Any((ModelPart p) => p.Triangles.Length / 3 <= Math.Max(1, job2.Solid.AutoBrepMaxFaces)));
					Msg msg = WorkMessages.W399(faces, brep, job2.Solid.AutoBrepMaxFaces);
					if ((object)msg != null)
					{
						RhinoApp.WriteLine(msg.ToString());
					}
					string texDir = (string.IsNullOrEmpty(doc.Path) ? Path.GetTempPath() : (Path.GetDirectoryName(doc.Path) ?? Path.GetTempPath()));
					bool docSaved = !string.IsNullOrEmpty(doc.Path);
					double modelTol = doc.ModelAbsoluteTolerance;
					PipelineResult built = pipelineResult;
					(readOnlyDictionary, list) = NativeStage.Run(Terra.Core.Localization.T("cmd.stage.convert"), delegate(WorkContext ctx)
					{
						Dictionary<string, RhinoBuilders.NativePart> item = RhinoBuilders.ConvertAll(built, jobId, outType, texDir, docSaved, keepParts, ctx.Step);
						List<StagedNurbs> item2 = ((job2.Surface.Mode == SurfaceMode.NurbsPatches) ? StageNurbs(built, job2, modelTol, ctx) : null);
						return ((IReadOnlyDictionary<string, RhinoBuilders.NativePart>, List<StagedNurbs> nu))(item, nu: item2);
					}, delegate((IReadOnlyDictionary<string, RhinoBuilders.NativePart>, List<StagedNurbs> nu) discarded)
					{
						if (discarded.Item1 != null)
						{
							foreach (RhinoBuilders.NativePart value6 in discarded.Item1.Values)
							{
								value6.DisposeGeometry();
							}
						}
						if (discarded.nu != null)
						{
							foreach (StagedNurbs item4 in discarded.nu)
							{
								foreach (Brep brep2 in item4.Breps)
								{
									((CommonObject)brep2).Dispose();
								}
							}
						}
					});
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.BuildRunner.5"));
				}
				catch (OperationCanceledException)
				{
					RhinoBuilders.EditCache = null;
					return (Result)1;
				}
				catch (Exception ex8)
				{
					RhinoBuilders.EditCache = null;
					RhinoApp.WriteLine(WorkMessages.For(ex8, Terra.Core.Localization.T("cmd.stage.convert")).ToString());
					TerraPlugin.Log("conversion failed: " + ex8);
					return (Result)3;
				}
				uint num3 = UndoRecord.Begin(doc, keepUnchangedParts ? "cmd.undo.redetail" : "cmd.undo.build");
				try
				{
					List<Guid> list2;
					try
					{
						list2 = ((replaceJobId2 != null) ? RhinoBuilders.CollectJobObjects(doc, replaceJobId2, keepEdited, out keptEdited, hashSet) : new List<Guid>());
					}
					finally
					{
						RhinoBuilders.EditCache = null;
					}
					Func<ModelPart, HistoryRecord> history = null;
					if (job2.Document.UseHistory && Guid.TryParse(job2.Document.AoiCurveId, out var result) && !asBrep && job2.Solid.Output == OutputType.Mesh)
					{
						ObjRef curveRef = new ObjRef(doc, result);
						if (curveRef.Curve() != null)
						{
							history = (ModelPart part) => TerrainHistory.Create((Rhino.Commands.Command)(object)TerrainBuild.Instance, jobId, job2.ToJson(), curveRef, part.Name);
						}
						else
						{
							RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.BuildRunner.6"));
						}
					}
					if (replaceJobId2 != null)
					{
						// the snapshot and the embedded texture of the previous build go BEFORE the new result writes its own under the same keys (AUD-2 M-4)
						RhinoBuilders.ClearJobDocumentText(doc, jobId);
					}
					RhinoBuilders.AddToDocument(doc, pipelineResult, jobId, asBrep ? OutputType.Brep : job2.Solid.Output, job2.Style.ContourInterval > 0.0, delegate(string s)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.7", s));
					}, history, keepParts, readOnlyDictionary);
					if (list != null)
					{
						AddNurbs(doc, pipelineResult, jobId, list);
					}
					if (list2.Count > 0 || num2 > 0)
					{
						value2 = RhinoBuilders.DeleteJobObjects(doc, jobId, list2);
						RhinoBuilders.PruneEmptyLayers(doc);
					}
					RhinoBuilders.SetEarthAnchor(doc, pipelineResult.Transform, 0.0, out var _, out var _, pipelineResult.Source.Info.Horizontal);
					Aoi aoi = job2.Aoi;
					if (aoi != null && Math.Max(Math.Max(Math.Abs(aoi.XMin - pipelineResult.Transform.OriginX), Math.Abs(aoi.XMax - pipelineResult.Transform.OriginX)), Math.Max(Math.Abs(aoi.YMin - pipelineResult.Transform.OriginY), Math.Abs(aoi.YMax - pipelineResult.Transform.OriginY))) > 1000.0)
					{
						RhinoApp.WriteLine(Messages.W306().ToString());
					}
					DocumentOptions document = job2.Document;
					if (document.AddLegend || document.AddScaleBar || document.AddNorthArrow || document.AddTitleBlock)
					{
						RhinoAnnotations.Add(doc, pipelineResult, Point3d.Origin, new RhinoAnnotations.Options
						{
							Legend = document.AddLegend,
							ScaleBar = document.AddScaleBar,
							NorthArrow = document.AddNorthArrow,
							TitleBlock = document.AddTitleBlock,
							Title = document.Title
						}, jobId);
					}
					try
					{
						DocStateUndo.Remember(doc, "Terrain Builder stored job", "Terra.Job." + jobId, "Terra.SourceCrs");
						Reproducibility.StoreHashes(job2, pipelineResult);
						Job job3 = Job.FromJson(job2.ToJson());
						job3.Origin = job3.Origin with
						{
							Scale = 1.0
						};
						doc.Strings.SetString("Terra.Job." + jobId, job3.ToJson());
						doc.Strings.SetString("Terra.SourceCrs", pipelineResult.Source.Info.Horizontal);
					}
					catch (TerraException)
					{
					}
					DocumentActions documentActions = pipelineResult.DocumentActions;
					if (documentActions.Group)
					{
						int value3 = ResultGrouping.GroupAndLock(doc, jobId, group: true, documentActions.Lock);
						RhinoApp.WriteLine(documentActions.Lock ? Terra.Core.Localization.F("cmd.BuildRunner.groupedLocked", value3) : Terra.Core.Localization.F("cmd.BuildRunner.grouped", value3));
					}
					else if (document.GroupResult || document.LockResult)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.8", documentActions.Reason));
					}
				}
				catch (Exception ex10) when (!(ex10 is OperationCanceledException))
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.9", ex10.Message));
					TerraPlugin.Log("document update failed: " + ex10);
					return (Result)3;
				}
				finally
				{
					if (num3 != 0)
					{
						doc.EndUndoRecord(num3);
					}
				}
				if (ViewZoom.ShouldZoom(job2.Document.ZoomAfterBuild, Ui.Scripted))
				{
					ZoomToResult(doc, jobId);
				}
				foreach (Msg message in pipelineResult.Messages)
				{
					RhinoApp.WriteLine(message.ToString());
				}
				foreach (ModelPart part in pipelineResult.Parts)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.10", part.LayerName, part.Verification?.StatusBadge ?? Terra.Core.Localization.T("cmd.unverified"), part.Surface.VertexCount, part.Triangles.Length / 3));
				}
				if (replaceJobId2 != null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.11", value2, keptEdited, (flag ? Terra.Core.Localization.F("cmd.BuildRunner.kept", num2, keptPartNames.Count, string.Join(", ", keptPartNames), string.Join(", ", from p in pipelineResult.Parts
						select p.Name into n
						where !keptPartNames.Contains(n)
						select n)) : "")));
				}
				if (pipelineResult.Parts.Any((ModelPart p) => p.Verification != null))
				{
					string path = OutputFolder(doc);
					bool flag3 = pipelineResult.Parts.Count > 1;
					foreach (ModelPart item5 in pipelineResult.Parts.Where((ModelPart p) => p.Verification != null))
					{
						string text3 = (flag3 ? ("-" + item5.Name.Replace(' ', '_')) : "");
						string text4 = Path.Combine(path, "terrain-report-" + jobId + text3 + ".html");
						if (item5 == pipelineResult.Parts.First((ModelPart p) => p.Verification != null))
						{
							LastReport = text4;
						}
						try
						{
							File.WriteAllText(text4, ReportWriter.ToHtml(item5.Verification, job2.Verify.EffectiveAttribution(), pipelineResult.Log.Lines, null, pipelineResult.Datum, pipelineResult.Capture));
							RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.12", text4));
							if (job2.Verify.OpenReport && !Ui.Scripted && !flag3)
							{
								OpenInBrowser(text4);
							}
						}
						catch (Exception ex11) when (((ex11 is IOException || ex11 is UnauthorizedAccessException) ? 1 : 0) != 0)
						{
							RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.13", ex11.Message));
						}
						try
						{
							foreach (string item6 in ContractReports.Write(pipelineResult, item5, Path.Combine(path, "terrain-contract-" + jobId + text3), Compat.SplitTrimmed(job2.Verify.ReportFormat, ',', removeEmpty: true)))
							{
								RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.14", item6));
							}
						}
						catch (Exception ex12) when (((ex12 is TerraException || ex12 is IOException || ex12 is UnauthorizedAccessException) ? 1 : 0) != 0)
						{
							RhinoApp.WriteLine((ex12 is TerraException ex13) ? ex13.Msg.ToString() : Terra.Core.Localization.F("cmd.BuildRunner.contractfail", ex12.Message));
						}
					}
					if (flag3 && job2.Verify.OpenReport && !Ui.Scripted && LastReport != null)
					{
						OpenInBrowser(LastReport);
					}
				}
				else
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.BuildRunner.15"));
				}
				// site data after the build (off until the person agrees once): the site report is written without running TerrainReport
				EnvAutoRun.AfterBuild(doc, job2, pipelineResult.Parts.Any());
				foreach (string item7 in pipelineResult.Log.Lines.Where((string l) => l.StartsWith("tin:") || l.StartsWith("estimate") || l.StartsWith("lod")))
				{
					RhinoApp.WriteLine(item7);
				}
				foreach (var (text6, readinessReport2) in pipelineResult.Extras.Printer)
				{
					RhinoApp.WriteLine(text6 + ": " + readinessReport2.ToText());
				}
				if (pipelineResult.Extras.CutFillTotal != null)
				{
					RhinoApp.WriteLine(pipelineResult.Extras.CutFillTotal.ToString());
				}
				if (pipelineResult.Extras.TerrainOnly != null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.16", pipelineResult.Extras.TerrainOnly.Detail));
				}
				foreach (ModelPart part2 in pipelineResult.Parts)
				{
					PartDataOps dataOps = part2.DataOps;
					if (dataOps != null)
					{
						List<string> stamps = dataOps.Stamps;
						if (stamps != null && stamps.Count > 0)
						{
							RhinoApp.WriteLine(part2.Name + ": " + string.Join(", ", dataOps.Stamps));
						}
					}
				}
				doc.Views.Redraw();
				LastOutcome = MakeOutcome(pipelineResult, job2, progressClock.Elapsed.TotalSeconds, doc);
				return (Result)((!pipelineResult.Verified && job2.Verify.AfterBuild) ? 3 : 0);
			}
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
		void OnEsc(object? s, EventArgs e)
		{
			cts.Cancel();
		}
	}

	private static void ZoomToResult(RhinoDoc doc, string jobId)
	{
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_0153: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0115: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0123: Unknown result type (might be due to invalid IL or missing references)
		//IL_0200: Unknown result type (might be due to invalid IL or missing references)
		string jobId2 = jobId;
		try
		{
			List<Box3> list = new List<Box3>();
			foreach (RhinoObject item in from o in RhinoBuilders.AllObjects(doc)
				where o.Attributes.GetUserString("Terra.JobId") == jobId2
				select o)
			{
				GeometryBase geometry = item.Geometry;
				BoundingBox? val = ((geometry != null) ? new BoundingBox?(geometry.GetBoundingBox(true)) : null);
				if (val.HasValue)
				{
					BoundingBox value = val.Value;
					if (value.IsValid)
					{
						value = val.Value;
						Point3d val2 = value.Min;
						double x = val2.X;
						value = val.Value;
						val2 = value.Min;
						double y = val2.Y;
						value = val.Value;
						val2 = value.Min;
						double z = val2.Z;
						value = val.Value;
						val2 = value.Max;
						double x2 = val2.X;
						value = val.Value;
						val2 = value.Max;
						double y2 = val2.Y;
						value = val.Value;
						val2 = value.Max;
						list.Add(new Box3(x, y, z, x2, y2, val2.Z));
					}
				}
			}
			Box3? box = ViewZoom.ZoomBox(list, RhinoUnits.UnitsPerMetre(doc, out bool _));
			if (!box.HasValue)
			{
				return;
			}
			BoundingBox val3 = default(BoundingBox);
			val3 = new BoundingBox(box.Value.X0, box.Value.Y0, box.Value.Z0, box.Value.X1, box.Value.Y1, box.Value.Z1);
			foreach (RhinoView view in doc.Views)
			{
				if (!(view is RhinoPageView))
				{
					view.ActiveViewport.ZoomBoundingBox(val3);
					view.Redraw();
				}
			}
		}
		catch (Exception ex) when (!(ex is OperationCanceledException))
		{
			TerraPlugin.Log("zoom to the result failed: " + ex.Message);
		}
	}

	private static void OpenInBrowser(string file)
	{
		try
		{
			Process.Start(new ProcessStartInfo(file)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException || ex is IOException) ? 1 : 0) != 0)
		{
			TerraPlugin.Log("the report could not be opened: " + ex.Message);
		}
	}

	private static List<StagedNurbs> StageNurbs(PipelineResult res, Job job, double tolerance, WorkContext ctx)
	{
		WorkContext ctx2 = ctx;
		List<StagedNurbs> list = new List<StagedNurbs>();
		int num = 0;
		foreach (ModelPart part in res.Parts)
		{
			ctx2.Step(part.Name + ": " + Terra.Core.Localization.T("stage.nurbs"), ++num, res.Parts.Count);
			try
			{
				var (breps, report) = NurbsPatches.Build(part.Surface, res.Transform, Math.Max(job.Surface.NurbsBlock, job.Surface.NurbsDegree + 1), job.Surface.NurbsDegree, job.Surface.NurbsOverlap, tolerance, delegate(string what)
				{
					ctx2.Check(part.Name + ": NURBS " + what);
				});
				list.Add(new StagedNurbs(part, breps, report));
			}
			catch (TerraException ex)
			{
				list.Add(new StagedNurbs(part, new List<Brep>(), null, ex.Msg.ToString()));
			}
		}
		return list;
	}

	private static void AddNurbs(RhinoDoc doc, PipelineResult res, string jobId, List<StagedNurbs> staged)
	{
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Expected O, but got Unknown
		foreach (var (modelPart2, list2, patchReport2, text2) in staged)
		{
			if (patchReport2 == null)
			{
				RhinoApp.WriteLine(text2 ?? Terra.Core.Localization.F("cmd.BuildRunner.nurbsfail", modelPart2.Name));
				continue;
			}
			int layerIndex = RhinoBuilders.EnsureLayer(doc, modelPart2.LayerName + "::NURBS patches", Color.SteelBlue);
			foreach (Brep item in list2)
			{
				ObjectAttributes val = new ObjectAttributes
				{
					Name = modelPart2.Name + " NURBS patch (" + patchReport2.Label + ")",
					LayerIndex = layerIndex
				};
				val.SetUserString("Terra.Part", modelPart2.Name);
				RhinoStamp.AddBrep(doc, item, val, RhinoStamp.ForPart(res, modelPart2, jobId), "nurbs");
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.BuildRunner.17", modelPart2.Name, patchReport2.Patches, patchReport2.Joined, patchReport2.NakedEdges, patchReport2.MaxNodeResidual, patchReport2.MaxBetweenNodeDeviation));
		}
	}
}
