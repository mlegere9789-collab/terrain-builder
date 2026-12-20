using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainExport : TerraCommand
{
	public override string EnglishName => "TerrainExport";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Invalid comparison between Unknown and I4
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Expected O, but got Unknown
		//IL_0111: Unknown result type (might be due to invalid IL or missing references)
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		//IL_011b: Invalid comparison between Unknown and I4
		//IL_014d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0150: Invalid comparison between Unknown and I4
		//IL_04d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0513: Unknown result type (might be due to invalid IL or missing references)
		//IL_0192: Unknown result type (might be due to invalid IL or missing references)
		//IL_0199: Expected O, but got Unknown
		//IL_01d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01da: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Invalid comparison between Unknown and I4
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e4: Invalid comparison between Unknown and I4
		//IL_0503: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c9: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainContours.2"));
			return (Result)3;
		}
		GetString val = new GetString();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainExport.1", string.Join(", ", ExportFormats.AllPure.Concat(new string[8] { "shp", "contour-dxf", "objq", "mask", "watermask", "dwg", "3dm", "dxf-rhino" }))));
		((GetBaseClass)val).SetDefaultString("obj");
		if ((int)val.Get() != 13)
		{
			return (Result)1;
		}
		string text = ((GetBaseClass)val).StringResult().Trim().ToLowerInvariant();
		bool flag = false;
		GetOption val2 = new GetOption();
		((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainExport.2"));
		((GetBaseClass)val2).AddOptionList(CmdOpt.Pair("Units"), CmdOpt.List((IEnumerable<string>)new string[5] { "m", "mm", "cm", "in", "ft" }), 0);
		((GetBaseClass)val2).AcceptNothing(true);
		GetResult val3 = val2.Get();
		if ((int)val3 == 1)
		{
			return (Result)1;
		}
		ExportUnits units = ExportUnits.FromName((new string[5] { "m", "mm", "cm", "in", "ft" })[((int)val3 == 3) ? ((GetBaseClass)val2).Option().CurrentListOptionIndex : 0]);
		if (text == "dxf-rhino")
		{
			text = "dxf";
		}
		else if (text == "dxf" && !Ui.Scripted)
		{
			GetOption val4 = new GetOption();
			((GetBaseClass)val4).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainExport.3"));
			((GetBaseClass)val4).AddOptionList(CmdOpt.Pair("Writer"), CmdOpt.List((IEnumerable<string>)new string[2] { "Rhino", "PlugIn" }), 0);
			((GetBaseClass)val4).AcceptNothing(true);
			GetResult val5 = val4.Get();
			if ((int)val5 == 1)
			{
				return (Result)1;
			}
			if ((int)val5 != 3 || ((GetBaseClass)val4).Option().CurrentListOptionIndex == 0)
			{
				flag = true;
			}
		}
		bool flag2 = ExportFormats.IsRhinoRouted(text) || flag;
		string text2;
		if (flag2)
		{
			text2 = text;
		}
		else
		{
			string text3;
			switch (text)
			{
			case "stla":
				text3 = "stl";
				break;
			case "contour-dxf":
				text3 = "dxf";
				break;
			case "objq":
				text3 = "obj";
				break;
			case "mask":
			case "watermask":
				text3 = "tif";
				break;
			default:
			{
				text3 = (ExportFormats.Names.TryGetValue(text, out var value) ? ExportFormats.Extension(value) : text);
				break;
			}
			}
			text2 = text3;
		}
		string text4 = text2;
		string text5 = Ui.SavePath(Terra.Core.Localization.T("cmd.dlg.export.title"), text4, "*." + text4 + "|*." + text4);
		if (text5 == null)
		{
			return (Result)1;
		}
		if (flag2)
		{
			return RhinoWrite(doc, job, jobId, text5, text);
		}
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.4"));
		Job job2 = Job.FromJson(job.ToJson());
		job2.AcknowledgeAllWarnings = true;
		job2.Origin = BuildRunner.TransformFor(doc, job2);
		using PipelineResult pipelineResult = Quick.RunCancellable(job2, BuildRunner.AuditOptionsFor(doc));
		List<ExportResult> list = new List<ExportResult>();
		int num = 0;
		foreach (ModelPart part in pipelineResult.Parts)
		{
			try
			{
				ExportResult exportResult = ExportService.Export(pipelineResult, part, (pipelineResult.Parts.Count == 1) ? text5 : (Path.ChangeExtension(text5, null) + "_" + part.Name + Path.GetExtension(text5)), text, units);
				list.Add(exportResult);
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainExport.5", exportResult.Path, exportResult.ReimportMaxDiff, exportResult.Tolerance, (exportResult.Passed ? Terra.Core.Localization.T("cmd.pass") : Terra.Core.Localization.T("cmd.fail"))));
				if (exportResult.Message != null)
				{
					RhinoApp.WriteLine(exportResult.Message.ToString());
				}
			}
			catch (TerraException ex)
			{
				num++;
				RhinoApp.WriteLine(ex.Msg.ToString());
			}
		}
		if (list.Count > 0)
		{
			RhinoApp.WriteLine(RoundTripTable.ToText(list));
		}
		if (list.Count == 0 || num > 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainExport.6", num, pipelineResult.Parts.Count));
			return (Result)3;
		}
		return (Result)((!list.All((ExportResult r) => r.Passed)) ? 3 : 0);
	}

	private static IElevationSource? OpenSourceOrSnapshot(RhinoDoc doc, Job job, string id, List<IDisposable> handles)
	{
		try
		{
			(IElevationSource, AuditReport, List<IDisposable>) tuple = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
			handles.AddRange(tuple.Item3);
			if (tuple.Item1 != null)
			{
				return tuple.Item1;
			}
		}
		catch (TerraException ex)
		{
			RhinoApp.WriteLine(ex.Msg.ToString());
		}
		string text = "Terra.Snapshot." + id + ".";
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		for (int i = 0; i < doc.Strings.Count; i++)
		{
			string key = doc.Strings.GetKey(i);
			if (key != null && key.StartsWith(text, StringComparison.Ordinal))
			{
				dictionary[key.Substring(text.Length)] = doc.Strings.GetValue(key);
			}
		}
		if (dictionary.Count == 0)
		{
			return null;
		}
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.7"));
		return SourceSnapshot.Decode(SourceSnapshot.FromUserText(dictionary));
	}

	private static Result RhinoWrite(RhinoDoc doc, Job job, string jobId, string path, string fmt)
	{
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_085c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a04: Unknown result type (might be due to invalid IL or missing references)
		//IL_0139: Unknown result type (might be due to invalid IL or missing references)
		//IL_013e: Unknown result type (might be due to invalid IL or missing references)
		//IL_015d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0182: Unknown result type (might be due to invalid IL or missing references)
		//IL_0187: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0203: Unknown result type (might be due to invalid IL or missing references)
		//IL_0208: Unknown result type (might be due to invalid IL or missing references)
		//IL_020d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0212: Unknown result type (might be due to invalid IL or missing references)
		//IL_0223: Unknown result type (might be due to invalid IL or missing references)
		//IL_0228: Unknown result type (might be due to invalid IL or missing references)
		//IL_0230: Unknown result type (might be due to invalid IL or missing references)
		//IL_0251: Expected O, but got Unknown
		//IL_0457: Unknown result type (might be due to invalid IL or missing references)
		//IL_0481: Unknown result type (might be due to invalid IL or missing references)
		//IL_05e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0677: Unknown result type (might be due to invalid IL or missing references)
		//IL_067c: Unknown result type (might be due to invalid IL or missing references)
		//IL_06fb: Unknown result type (might be due to invalid IL or missing references)
		string jobId2 = jobId;
		Job job2 = job;
		string fmt2 = fmt;
		string path2 = path;
		ObjectEnumeratorSettings val = new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = false,
			DeletedObjects = false,
			ActiveObjects = true
		};
		List<RhinoObject> list = (from o in doc.Objects.GetObjectList(val)
			where o.Attributes.GetUserString("Terra.JobId") == jobId2 && o.Attributes.GetUserString("Terra.Kind") == "terrain"
			select o).ToList();
		if (list.Count == 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.8"));
			return (Result)3;
		}
		bool flag = doc.Strings.GetValue("Terra.Locked." + jobId2) == "1";
		if (flag)
		{
			ResultGrouping.Unlock(doc, jobId2);
		}
		DateTime dateTime = (File.Exists(path2) ? File.GetLastWriteTimeUtc(path2) : DateTime.MinValue);
		string text = Credit.Line(job2.Verify.EffectiveAttribution());
		Guid guid = Guid.Empty;
		string text2 = doc.Notes ?? "";
		bool flag2 = doc.Strings.GetValue("Terra.Credit") != null;
		string text3 = doc.Strings.GetValue("Terra.Credit") ?? "";
		bool flag3;
		List<Guid> selectedBefore = doc.Objects.GetSelectedObjects(false, false).Select((RhinoObject o) => ((ModelComponent)o).Id).ToList();
		DocStateUndo.Remember(doc, "Terrain Builder credit", "Terra.Credit");
		try
		{
			BoundingBox empty = BoundingBox.Empty;
			foreach (RhinoObject item in list)
			{
				empty.Union(item.Geometry.GetBoundingBox(true));
			}
			Vector3d diagonal = empty.Diagonal;
			double num = Math.Max(diagonal.Length * 0.01, doc.ModelAbsoluteTolerance * 10.0);
			int layerIndex = RhinoBuilders.EnsureLayer(doc, "Terrain::Credit", Color.Gray);
			Point3d min = empty.Min;
			double x = min.X;
			min = empty.Min;
			double num2 = min.Y - 2.0 * num;
			min = empty.Min;
			guid = RhinoStamp.AddText(doc, text, new Plane(new Point3d(x, num2, min.Z), Vector3d.XAxis, Vector3d.YAxis), num, "Arial", (TextJustification)65537, new ObjectAttributes
			{
				LayerIndex = layerIndex,
				Name = "Source credit"
			}, RhinoStamp.FromObject(list[0]), "credit");
			doc.Notes = (text2.Contains(text) ? text2 : (((text2.Length > 0) ? (text2 + "\n") : "") + text));
			doc.Strings.SetString("Terra.Credit", text);
			doc.Objects.UnselectAll();
			foreach (RhinoObject item2 in list)
			{
				doc.Objects.Select(((ModelComponent)item2).Id, true);
			}
			if (guid != Guid.Empty)
			{
				doc.Objects.Select(guid, true);
			}
			flag3 = doc.ExportSelected(path2);
			doc.Objects.UnselectAll();
		}
		finally
		{
			if (guid != Guid.Empty)
			{
				doc.Objects.Delete(guid, true);
			}
			doc.Notes = text2;
			if (flag2)
			{
				doc.Strings.SetString("Terra.Credit", text3);
			}
			else
			{
				doc.Strings.Delete("Terra.Credit");
			}
			int num3 = doc.Layers.FindByFullPath("Terrain::Credit", -1);
			if (num3 >= 0)
			{
				RhinoObject[] array = doc.Objects.FindByLayer(doc.Layers[num3]);
				if (array == null || array.Length == 0)
				{
					doc.Layers.Delete(num3, true);
				}
			}
			if (flag)
			{
				ResultGrouping.GroupAndLock(doc, jobId2, group: false, lockThem: true);
			}
			// the export selects the result; the person's own selection comes back (AUD-2 m-10)
			doc.Objects.UnselectAll();
			foreach (Guid keep in selectedBefore)
			{
				doc.Objects.Select(keep, true);
			}
		}
		if (!flag3 || !File.Exists(path2) || File.GetLastWriteTimeUtc(path2) <= dateTime)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.9"));
			return (Result)3;
		}
		RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.10"));
		bool flag4 = ExportService.ShouldReverify(job2.Verify, fmt2);
		string text4 = Terra.Core.Localization.T("cmd.export.notreverified");
		bool flag5 = true;
		string text5 = "";
		if (flag4)
		{
			RhinoDoc val2 = RhinoDoc.CreateHeadless((string)null);
			try
			{
				val2.ModelUnitSystem = doc.ModelUnitSystem;
				if (!val2.Import(path2))
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.11"));
					return (Result)3;
				}
				List<GeometryBase> list2 = (from o in (IEnumerable<RhinoObject>)val2.Objects
					select o.Geometry into g
					where g is Mesh || g is Brep
					select g).ToList();
				ModelTransform xf = Ui.TransformOf(doc, jobId2);
				List<IDisposable> handles = new List<IDisposable>();
				IElevationSource elevationSource = null;
				List<Aoi> list3 = new List<Aoi>();
				bool flag6 = false;
				try
				{
					elevationSource = OpenSourceOrSnapshot(doc, job2, jobId2, handles);
					if (elevationSource != null && job2.Aoi != null)
					{
						list3 = PipelineRunner.SplitAois(job2.Aoi, elevationSource.Info, job2.Solid.SplitCols, job2.Solid.SplitRows);
					}
					if (elevationSource == null || list3.Count == 0)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainExport.12"));
						return (Result)3;
					}
					List<RhinoExportObject> source2 = list.Select(delegate(RhinoObject o)
					{
						double result;
						double num4 = (double.TryParse(o.Attributes.GetUserString("Terra.MaxError"), NumberStyles.Float, CultureInfo.InvariantCulture, out result) ? result : job2.Surface.MaxError);
						if (job2.Tin.Zones.Count > 0)
						{
							num4 = Math.Max(num4, job2.Tin.Zones.Max((DetailZone z) => z.MaxError));
						}
						int result2;
						int topTriangles = ((int.TryParse(o.Attributes.GetUserString("Terra.TopTriangles"), NumberStyles.Integer, CultureInfo.InvariantCulture, out result2) && result2 > 0) ? result2 : 0);
						return new RhinoExportObject(o.Attributes.GetUserString("Terra.Part") ?? o.Attributes.Name ?? "", o.Geometry, topTriangles, (job2.Surface.Mode == SurfaceMode.AdaptiveTin || job2.Surface.Mode == SurfaceMode.PointCloudTin) ? num4 : 0.0);
					}).ToList();
					List<RhinoExportObject> origCopies = source2.Select((RhinoExportObject o) => o with
					{
						Geometry = o.Geometry.Duplicate()
					}).ToList();
					List<GeometryBase> outCopies = list2.Select((GeometryBase g) => g.Duplicate()).ToList();
					UnitSystem modelUnitSystem = doc.ModelUnitSystem;
					string unitName = ((object)modelUnitSystem).ToString();
					IElevationSource source = elevationSource;
					List<Aoi> aoiList = list3;
					string detail;
					WorkOutcome<(List<ExportResult>, string)> workOutcome = NativeStage.RunOutcome(Terra.Core.Localization.T("cmd.export.rechecking"), (WorkContext ctx) => (rr: RhinoExportVerify.Compare(origCopies, outCopies, source, aoiList, xf, fmt2, path2, unitName, out detail, ctx.Step), mm: detail));
					if (workOutcome.Status == WorkStatus.Cancelled)
					{
						if (workOutcome.Abandoned)
						{
							flag6 = true;
							workOutcome.WhenWorkerFinished(delegate
							{
								foreach (IDisposable item3 in handles)
								{
									item3.Dispose();
								}
							});
						}
						RhinoApp.WriteLine(Localization.T("export.recheck.stopped"));
						return (Result)1;
					}
					var (list4, value) = workOutcome.Unwrap();
					RhinoApp.WriteLine(RoundTripTable.ToText(list4));
					flag5 = list4.Count > 0 && list4.All((ExportResult r) => r.Passed);
					double d = (from r in list4
						where r.RoundTrip != null && Compat.IsFinite(r.RoundTrip.MaxNodeDeviation)
						select r.RoundTrip.MaxNodeDeviation).DefaultIfEmpty(double.NaN).Max();
					text5 = Terra.Core.Localization.F("cmd.export.reimported", list2.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), value, double.IsNaN(d) ? Terra.Core.Localization.T("cmd.export.na") : (d.ToString("G4", CultureInfo.InvariantCulture) + " m"));
					text4 = (flag5 ? Terra.Core.Localization.T("cmd.pass") : Terra.Core.Localization.T("cmd.fail"));
				}
				catch (TerraException ex)
				{
					RhinoApp.WriteLine(ex.Msg.ToString());
					return (Result)3;
				}
				finally
				{
					if (!flag6)
					{
						foreach (IDisposable item4 in handles)
						{
							item4.Dispose();
						}
					}
				}
			}
			finally
			{
				((IDisposable)val2)?.Dispose();
			}
		}
		RhinoApp.WriteLine($"{path2}: {text5} {text4}".Replace("  ", " "));
		try
		{
			List<RhinoExportPart> parts = list.Select((RhinoObject o) => new RhinoExportPart(o.Attributes.GetUserString("Terra.Part") ?? "", o.Attributes.GetUserString("Terra.GeometryHash") ?? "", (o.Attributes.GetUserString("Terra.Verification") ?? "UNVERIFIED").Split(' ')[0])).ToList();
			RhinoExportReportFiles rhinoExportReportFiles = RhinoExportReport.Write(path2, job2.ToJson(), Ui.TransformOf(doc, jobId2), parts, fmt2, "Rhino " + RhinoApp.ExeVersion + " exporter", flag4, text4, text5.Trim());
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainExport.13", Path.GetFileName(rhinoExportReportFiles.ReportPath), Path.GetFileName(rhinoExportReportFiles.ProvenancePath)));
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainExport.14", ex2.Message));
		}
		if (flag5)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
