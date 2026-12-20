using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainAnnotate : TerraCommand
{
	public override string EnglishName => "TerrainAnnotate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Expected O, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Expected O, but got Unknown
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Expected O, but got Unknown
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected O, but got Unknown
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Expected O, but got Unknown
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ce: Invalid comparison between Unknown and I4
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Invalid comparison between Unknown and I4
		//IL_01af: Unknown result type (might be due to invalid IL or missing references)
		//IL_0203: Unknown result type (might be due to invalid IL or missing references)
		//IL_0213: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		RhinoAnnotations.Options options = new RhinoAnnotations.Options();
		OptionToggle val = new OptionToggle(true, Terra.Core.Localization.T("opt.no"), Terra.Core.Localization.T("opt.yes"));
		OptionToggle val2 = new OptionToggle(true, Terra.Core.Localization.T("opt.no"), Terra.Core.Localization.T("opt.yes"));
		OptionToggle val3 = new OptionToggle(true, Terra.Core.Localization.T("opt.no"), Terra.Core.Localization.T("opt.yes"));
		OptionToggle val4 = new OptionToggle(true, Terra.Core.Localization.T("opt.no"), Terra.Core.Localization.T("opt.yes"));
		GetOption val5 = new GetOption();
		((GetBaseClass)val5).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainAnnotate.1"));
		((GetBaseClass)val5).AcceptNothing(true);
		((GetBaseClass)val5).AddOptionToggle(CmdOpt.Pair("Legend"), ref val);
		((GetBaseClass)val5).AddOptionToggle(CmdOpt.Pair("ScaleBar"), ref val2);
		((GetBaseClass)val5).AddOptionToggle(CmdOpt.Pair("NorthArrow"), ref val3);
		((GetBaseClass)val5).AddOptionToggle(CmdOpt.Pair("TitleBlock"), ref val4);
		while (true)
		{
			GetResult val6 = val5.Get();
			if ((int)val6 == 2)
			{
				break;
			}
			if ((int)val6 != 3)
			{
				return (Result)1;
			}
		}
		options.Legend = val.CurrentValue;
		options.ScaleBar = val2.CurrentValue;
		options.NorthArrow = val3.CurrentValue;
		options.TitleBlock = val4.CurrentValue;
		using PipelineResult res = Quick.Surface(doc, job);
		Ui.CurrentJob(doc, out string jid);
		RhinoBuilders.UseStyle(job.Style);
		uint num = doc.BeginUndoRecord(Terra.Core.Localization.T("cmd.undo.annotations"));
		List<Guid> list;
		try
		{
			foreach (RhinoObject item in (from x in RhinoBuilders.AllObjects(doc)
				where x.Attributes.GetUserString("Terra.JobId") == jid && x.Attributes.GetUserString("Terra.Kind") == "annotation"
				select x).ToList())
			{
				RhinoBuilders.DeleteObject(doc, ((ModelComponent)item).Id);
			}
			list = RhinoAnnotations.Add(doc, res, Point3d.Origin, options, jid);
		}
		finally
		{
			if (num != 0)
			{
				doc.EndUndoRecord(num);
			}
		}
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainAnnotate.3", list.Count));
		return (Result)0;
	}
}
