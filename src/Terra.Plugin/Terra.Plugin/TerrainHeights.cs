using Terra.UI;
using System.Collections.Generic;
using System.Globalization;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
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
		((GetBaseClass)val).SetCommandPrompt(Loc.T("cmd.terrainheights.01"));
		string[] array = Compat.EnumGetNames<HeightMode>();
		((GetBaseClass)val).AddOptionList(Ui.Opt("Mode"), Ui.OptList((IEnumerable<string>)array), (int)job.Height.Mode);
		int num = ((GetBaseClass)val).AddOption(Ui.Opt("Offset"), Ui.Val(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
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
				((GetBaseClass)val3).SetCommandPrompt(Loc.T("cmd.terrainheights.02"));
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
			((GetBaseClass)val).AddOptionList(Ui.Opt("Mode"), Ui.OptList((IEnumerable<string>)array), (int)job.Height.Mode);
			num = ((GetBaseClass)val).AddOption(Ui.Opt("Offset"), Ui.Val(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
		}
		TerraPlugin.Instance.SaveDefaults(job);
		RhinoApp.WriteLine(Loc.F("cmd.terrainheights.03", job.Height.Mode, job.Height.Offset, DatumNotes.Text(Help.French ? "fr" : "en", null, "short")));
		return (Result)0;
	}
}
