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
			RhinoApp.WriteLine("No terrain job found in this document.");
			return (Result)3;
		}
		bool cancelled;
		List<(string, double[], bool)> list = Pick.Curves(doc, "Select closed curves that outline the footprints", Pick.Transform(doc), out cancelled);
		if (cancelled)
		{
			return (Result)1;
		}
		Terra.Geodesy.ModelCrs.RequireNamed(Ui.SourceCrsCode(doc));
		StringBuilder stringBuilder = new StringBuilder("{\"type\":\"FeatureCollection\",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"urn:ogc:def:crs:EPSG::" + Ui.SourceCrsCode(doc).Replace("EPSG:", "") + "\"}},\"features\":[");
		int num = 0;
		foreach (var item in list)
		{
			var (text, array, _) = item;
			if (!item.Item3 || array.Length < 6)
			{
				continue;
			}
			List<string> list2 = new List<string>();
			for (int i = 0; i < array.Length; i += 2)
			{
				list2.Add($"[{array[i].ToString("R", CultureInfo.InvariantCulture)},{array[i + 1].ToString("R", CultureInfo.InvariantCulture)}]");
			}
			if (list2.Count > 0)
			{
				if (list2[0] != list2[list2.Count - 1])
				{
					list2.Add(list2[0]);
				}
			}
			if (num++ > 0)
			{
				stringBuilder.Append(',');
			}
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(92, 2, stringBuilder2);
			handler.AppendLiteral("{\"type\":\"Feature\",\"properties\":{\"name\":\"");
			handler.AppendFormatted(text.Replace("\"", "'"));
			handler.AppendLiteral("\"},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[");
			handler.AppendFormatted(string.Join(",", list2));
			handler.AppendLiteral("]]}}");
			stringBuilder2.Append(ref handler);
		}
		stringBuilder.Append("]}");
		if (num == 0)
		{
			RhinoApp.WriteLine("No closed curve selected.");
			return (Result)3;
		}
		string text2 = Path.Combine(BuildRunner.OutputFolder(doc), "footprints-" + jobId + ".geojson");
		File.WriteAllText(text2, stringBuilder.ToString());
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
		uint num2 = doc.BeginUndoRecord("Terrain footprints");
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
