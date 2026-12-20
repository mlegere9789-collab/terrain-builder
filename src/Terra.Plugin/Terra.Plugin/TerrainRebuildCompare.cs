using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainRebuildCompare : TerraCommand
{
	public override string EnglishName => "TerrainRebuildCompare";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		string id;
		Job job = Ui.CurrentJob(doc, out id);
		if (job == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		BuildRunner.PinOrigin(job, Quick.StoredTransform(doc, id));
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		foreach (RhinoObject item in from o in RhinoBuilders.AllObjects(doc)
			where o.Attributes.GetUserString("Terra.JobId") == id && o.Attributes.GetUserString("Terra.Kind") == "terrain"
			select o)
		{
			dictionary[item.Attributes.GetUserString("Terra.Part")] = item.Attributes.GetUserString("Terra.GeometryHash");
		}
		RebuildCompareReport rebuildCompareReport = Reproducibility.RebuildAndCompare(job, (dictionary.Count > 0) ? dictionary : null);
		RhinoApp.WriteLine(rebuildCompareReport.ToText());
		if (rebuildCompareReport.Same)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
