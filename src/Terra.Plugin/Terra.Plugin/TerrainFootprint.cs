using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainFootprint : TerraCommand
{
	public override string EnglishName => "TerrainFootprint";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_03cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_03db: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		bool cancelled;
		List<(string, double[], bool)> list = Pick.Curves(doc, Terra.Core.Localization.T("cmd.pick.curves.footprints"), Pick.Transform(doc), out cancelled);
		if (cancelled)
		{
			return (Result)1;
		}
		Terra.Geodesy.ModelCrs.RequireNamed(Ui.SourceCrsCode(doc));
		// RFC 7946 like the other writers: longitude and latitude, the model's system named as a foreign member, no legacy crs member (the helper is Rhino-independent and tested)
		int num;
		string geoJson = Terra.IO.FootprintGeoJson.Build(Ui.SourceCrsCode(doc), list.Where(((string, double[], bool) c) => c.Item3 && c.Item2.Length >= 6).Select(((string, double[], bool) c) => (c.Item1, c.Item2)), out num);
		if (num == 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainFootprint.1"));
			return (Result)3;
		}
		string text2 = Path.Combine(BuildRunner.OutputFolder(doc), "footprints-" + jobId + ".geojson");
		File.WriteAllText(text2, geoJson, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		if (!job.Derived.Footprints.Contains(text2))
		{
			job.Derived.Footprints.Add(text2);
		}
		using PipelineResult pipelineResult = Quick.Surface(doc, job);
		foreach (FootprintResult footprint in pipelineResult.Derived.Footprints)
		{
			RhinoApp.WriteLine(footprint.Report.ToText());
		}
		string jid = jobId ?? "footprint";
		RhinoBuilders.UseStyle(job.Style);
		uint num2 = UndoRecord.Begin(doc, "cmd.undo.footprints");
		try
		{
			foreach (RhinoObject item2 in (from o in RhinoBuilders.AllObjects(doc)
				where o.Attributes.GetUserString("Terra.JobId") == jid && o.Attributes.GetUserString("Terra.Kind") == "footprint"
				select o).ToList())
			{
				RhinoBuilders.DeleteObject(doc, ((ModelComponent)item2).Id);
			}
			RhinoDerived.AddFootprints(doc, pipelineResult, jid);
			if (jobId != null)
			{
				DocStateUndo.Remember(doc, "Terrain Builder stored job", "Terra.Job." + jobId);
				doc.Strings.SetString("Terra.Job." + jobId, job.ToJson());
			}
		}
		finally
		{
			if (num2 != 0)
			{
				doc.EndUndoRecord(num2);
			}
		}
		doc.Views.Redraw();
		return (Result)0;
	}
}
