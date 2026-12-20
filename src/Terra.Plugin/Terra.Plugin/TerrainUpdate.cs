using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainUpdate : TerraCommand
{
	public override string EnglishName => "TerrainUpdate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Expected O, but got Unknown
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Expected O, but got Unknown
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Invalid comparison between Unknown and I4
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Invalid comparison between Unknown and I4
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null || jobId == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		bool flag = true;
		OptionToggle val = new OptionToggle(true, Terra.Core.Localization.T("cmd.val.Replace"), Terra.Core.Localization.T("cmd.val.KeepEdited"));
		GetOption val2 = new GetOption();
		((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainUpdate.1"));
		((GetBaseClass)val2).AddOptionToggle(CmdOpt.Pair("EditedObjects"), ref val);
		((GetBaseClass)val2).AcceptNothing(true);
		while (true)
		{
			GetResult val3 = val2.Get();
			if ((int)val3 == 2)
			{
				break;
			}
			if ((int)val3 != 3)
			{
				return (Result)1;
			}
		}
		flag = val.CurrentValue;
		return BuildRunner.Run(doc, job, asBrep: false, jobId, flag);
	}
}
