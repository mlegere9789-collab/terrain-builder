using System;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainRedetail : TerraCommand
{
	public override string EnglishName => "TerrainRedetail";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Expected O, but got Unknown
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Expected O, but got Unknown
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Invalid comparison between Unknown and I4
		//IL_024d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0251: Invalid comparison between Unknown and I4
		//IL_02b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b9: Invalid comparison between Unknown and I4
		//IL_019c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Expected O, but got Unknown
		//IL_01be: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c5: Invalid comparison between Unknown and I4
		//IL_02da: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e1: Expected O, but got Unknown
		//IL_033c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0342: Invalid comparison between Unknown and I4
		//IL_0639: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03bb: Expected O, but got Unknown
		//IL_03df: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ea: Invalid comparison between Unknown and I4
		//IL_0415: Unknown result type (might be due to invalid IL or missing references)
		//IL_0418: Invalid comparison between Unknown and I4
		//IL_041a: Unknown result type (might be due to invalid IL or missing references)
		//IL_041e: Invalid comparison between Unknown and I4
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null || jobId == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainContours.2"));
			return (Result)3;
		}
		ModelTransform modelTransform = Quick.StoredTransform(doc, jobId);
		Job job2 = Job.FromJson(job.ToJson());
		job2.AcknowledgeAllWarnings = true;
		BuildRunner.PinOrigin(job2, modelTransform);
		Aoi aoi = null;
		bool flag = false;
		OptionToggle val = new OptionToggle(true, Terra.Core.Localization.T("cmd.val.Replace"), Terra.Core.Localization.T("cmd.val.KeepEdited"));
		GetObject val2 = new GetObject
		{
			GeometryFilter = (ObjectType)2097164,
			SubObjectSelect = false
		};
		((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainRedetail.1", job2.Tin.Redetails.Count));
		((GetBaseClass)val2).AcceptNothing(true);
		int num = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("List"));
		int num2 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Remove"));
		int num3 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Clear"));
		((GetBaseClass)val2).AddOptionToggle(CmdOpt.Pair("EditedObjects"), ref val);
		while (true)
		{
			GetResult val3 = val2.Get();
			if ((int)val3 == 3)
			{
				int index = ((GetBaseClass)val2).Option().Index;
				if (index == num)
				{
					if (job2.Tin.Redetails.Count == 0)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRedetail.5"));
					}
					foreach (RedetailRegion redetail in job2.Tin.Redetails)
					{
						RhinoApp.WriteLine("  " + redetail);
					}
				}
				else if (index == num2)
				{
					GetString gs = new GetString();
					gs.AcceptNothing(true);
					((GetBaseClass)gs).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRedetail.2"));
					if ((int)gs.GetLiteralString() != 13)
					{
						return (Result)1;
					}
					int num4 = job2.Tin.Redetails.RemoveAll((RedetailRegion x) => x.Name.Equals(((GetBaseClass)gs).StringResult().Trim(), StringComparison.OrdinalIgnoreCase));
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRedetail.6", num4));
					flag = flag || num4 > 0;
				}
				else if (index == num3)
				{
					flag |= job2.Tin.Redetails.Count > 0;
					job2.Tin.Redetails.Clear();
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRedetail.7"));
				}
				continue;
			}
			if ((int)val3 == 12)
			{
				RhinoObject val4 = val2.Object(0).Object();
				if (val4.Attributes.GetUserString("Terra.JobId") != null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRedetail.8"));
					doc.Objects.UnselectAll();
					val2.EnablePreSelect(false, true);
					continue;
				}
				if (RhinoAoi.TryFromObject(val4, modelTransform, doc.ModelAbsoluteTolerance, out aoi, out string error))
				{
					break;
				}
				RhinoApp.WriteLine(error);
				return (Result)3;
			}
			if ((int)val3 == 2)
			{
				if (flag || Ui.GetRect(out aoi))
				{
					break;
				}
				return (Result)1;
			}
			return (Result)1;
		}
		if (aoi != null)
		{
			GetNumber val5 = new GetNumber();
			val5.AcceptNothing(true);
			((GetBaseClass)val5).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRedetail.3"));
			((GetBaseClass)val5).SetDefaultNumber(Math.Max(0.001, job2.Surface.MaxError / 4.0));
			val5.SetLowerLimit(0.0, true);
			val5.SetUpperLimit(RedetailRules.FineErrorRange.Max, false);
			if ((int)val5.Get() != 4)
			{
				return (Result)1;
			}
			double num5 = ((GetBaseClass)val5).Number();
			string name;
			for (name = Terra.Core.Localization.F("name.redetail", job2.Tin.Redetails.Count + 1); job2.Tin.Redetails.Any((RedetailRegion x) => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); name += "+")
			{
			}
			GetString val6 = new GetString();
			((GetBaseClass)val6).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRedetail.4"));
			((GetBaseClass)val6).SetDefaultString(name);
			((GetBaseClass)val6).AcceptNothing(true);
			GetResult literalString = val6.GetLiteralString();
			if ((int)literalString == 13 && ((GetBaseClass)val6).StringResult().Trim().Length > 0)
			{
				name = ((GetBaseClass)val6).StringResult().Trim();
			}
			else if ((int)literalString != 2 && (int)literalString != 13)
			{
				return (Result)1;
			}
			if (job2.Tin.Redetails.Any((RedetailRegion x) => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRedetail.9", name));
				return (Result)3;
			}
			RedetailRegion item = RedetailRegion.From(aoi, name, num5);
			foreach (RedetailRegion redetail2 in job2.Tin.Redetails)
			{
				Aoi region = redetail2.Region;
				if (region != null && aoi.XMin < region.XMax && region.XMin < aoi.XMax && aoi.YMin < region.YMax && region.YMin < aoi.YMax)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRedetail.10", redetail2.Name));
				}
			}
			job2.Tin.Redetails.Add(item);
			if (job2.Surface.Mode != SurfaceMode.AdaptiveTin)
			{
				job2.Surface.Mode = SurfaceMode.AdaptiveTin;
				if (job2.Surface.MaxError <= 0.0)
				{
					job2.Surface.MaxError = Math.Max(num5 * 8.0, 0.05);
				}
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRedetail.11", job2.Surface.MaxError));
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRedetail.12", name, num5));
		}
		else if (!flag)
		{
			return (Result)1;
		}
		Msg msg = JobValidator.Find(job2);
		if ((object)msg != null)
		{
			RhinoApp.WriteLine(msg.ToString());
			return (Result)3;
		}
		return BuildRunner.Run(doc, job2, asBrep: false, jobId, val.CurrentValue, null, keepUnchangedParts: true);
	}
}
