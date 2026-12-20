using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainHeights : TerraCommand
{
	public override string EnglishName => "TerrainHeights";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Invalid comparison between Unknown and I4
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Invalid comparison between Unknown and I4
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Expected O, but got Unknown
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainHeights.1"));
		string[] array = Compat.EnumGetNames<HeightMode>();
		System.Collections.Generic.List<LocalizeStringPair> modeList = array.Select(n => OptionPair.Of(n, ChoiceLabels.Text("Height.Mode", n))).ToList();
		((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Mode"), modeList, (int)job.Height.Mode);
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Offset"), CmdOpt.Value(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
		((GetBaseClass)val).AcceptNothing(true);
		while (true)
		{
			GetResult val2 = val.Get();
			if ((int)val2 == 2)
			{
				break;
			}
			if ((int)val2 != 3)
			{
				return (Result)1;
			}
			if (((GetBaseClass)val).Option().Index == num)
			{
				GetNumber val3 = new GetNumber();
				val3.AcceptNothing(true);
				((GetBaseClass)val3).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainHeights.2"));
				((GetBaseClass)val3).SetDefaultNumber(job.Height.Offset);
				if ((int)val3.Get() == 4)
				{
					job.Height.Offset = ((GetBaseClass)val3).Number();
				}
			}
			else
			{
				job.Height.Mode = (HeightMode)((GetBaseClass)val).Option().CurrentListOptionIndex;
			}
			((GetBaseClass)val).ClearCommandOptions();
			((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Mode"), modeList, (int)job.Height.Mode);
			num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Offset"), CmdOpt.Value(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
		}
		TerraPlugin.Instance.SaveDefaults(job);
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainHeights.3", job.Height.Mode, job.Height.Offset, DatumNotes.Text(Help.French ? "fr" : "en", null, "short")));
		return (Result)0;
	}
}
