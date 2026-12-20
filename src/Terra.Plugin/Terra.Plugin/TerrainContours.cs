using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainContours : TerraCommand
{
	public override string EnglishName => "TerrainContours";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Expected O, but got Unknown
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Invalid comparison between Unknown and I4
		//IL_0261: Unknown result type (might be due to invalid IL or missing references)
		//IL_0271: Unknown result type (might be due to invalid IL or missing references)
		string id;
		Job job = Ui.CurrentJob(doc, out id);
		if (job == null || id == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainContours.2"));
			return (Result)3;
		}
		GetNumber val = new GetNumber();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainContours.1"));
		// the default follows the relief of the terrain you built unless you have set an interval yourself (QC-4 m-9)
		((GetBaseClass)val).SetDefaultNumber(ContourDefaults.Suggest(job.Style.ContourInterval, TerrainReliefMetres(doc, id, job)));
		val.SetLowerLimit(0.01, false);
		if ((int)val.Get() != 4)
		{
			return (Result)1;
		}
		Job job2 = Job.FromJson(job.ToJson());
		job2.Solid.Enabled = false;
		job2.Verify.AfterBuild = false;
		job2.AcknowledgeAllWarnings = true;
		job2.Style.ContourInterval = ((GetBaseClass)val).Number();
		job2.Tin = new TinJobOptions();
		job2.Document = new DocumentOptions();
		bool flag = job2.Surface.Mode == SurfaceMode.PointCloudTin;
		if (!flag)
		{
			job2.Surface.Mode = SurfaceMode.ExactGrid;
			job2.Surface.MaxError = 0.0;
		}
		job2.Origin = BuildRunner.TransformFor(doc, job2);
		using PipelineResult pipelineResult = Quick.RunCancellable(job2, BuildRunner.AuditOptionsFor(doc));
		uint num = UndoRecord.Begin(doc, "cmd.undo.contours");
		try
		{
			foreach (RhinoObject item in (from o in RhinoBuilders.AllObjects(doc)
				where o.Attributes.GetUserString("Terra.JobId") == id && o.Attributes.GetUserString("Terra.Kind") == "contour"
				select o).ToList())
			{
				RhinoBuilders.DeleteObject(doc, ((ModelComponent)item).Id);
			}
			StampInfo stamp = RhinoStamp.From(pipelineResult, id)with
			{
				Status = RhinoStamp.FromDocument(doc, id).Status
			};
			List<Guid> list = RhinoBuilders.AddContours(doc, pipelineResult.Contours, pipelineResult.Transform, id, stamp);
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainContours.3", list.Count, (flag ? Terra.Core.Localization.T("cmd.contours.tin") : Terra.Core.Localization.T("cmd.contours.grid"))));
		}
		finally
		{
			if (num != 0)
			{
				doc.EndUndoRecord(num);
			}
		}
		doc.Views.Redraw();
		return (Result)0;
	}
	/// <summary>The height range of the terrain objects of the job in metres (vertical exaggeration taken out); 0 when it cannot be told.</summary>
	private static double TerrainReliefMetres(RhinoDoc doc, string jobId, Job job)
	{
		try
		{
			double min = double.MaxValue;
			double max = double.MinValue;
			foreach (RhinoObject o in RhinoBuilders.AllObjects(doc))
			{
				if (o.Attributes.GetUserString("Terra.JobId") != jobId || o.Attributes.GetUserString("Terra.Kind") != "terrain" || o.Geometry == null)
				{
					continue;
				}
				Rhino.Geometry.BoundingBox box = o.Geometry.GetBoundingBox(true);
				if (box.IsValid)
				{
					min = Math.Min(min, box.Min.Z);
					max = Math.Max(max, box.Max.Z);
				}
			}
			if (max <= min)
			{
				return 0.0;
			}
			double exaggeration = job.Origin.Exaggeration > 0.0 ? job.Origin.Exaggeration : 1.0;
			return (max - min) / RhinoUnits.UnitsPerMetre(doc, out bool _) / exaggeration;
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
		{
			return 0.0;
		}
	}
}
