using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Style;

namespace Terra.Plugin;

public sealed class TerrainStylePreset : TerraCommand
{
	public override string EnglishName => "TerrainStylePreset";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Invalid comparison between Unknown and I4
		//IL_0240: Unknown result type (might be due to invalid IL or missing references)
		//IL_0246: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b7: Expected O, but got Unknown
		//IL_01d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Invalid comparison between Unknown and I4
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Expected O, but got Unknown
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Invalid comparison between Unknown and I4
		//IL_01db: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		GetOption val = new GetOption();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainStylePreset.1"));
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Bundled"));
		int num2 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Import"));
		((GetBaseClass)val).AddOption(CmdOpt.Pair("Export"));
		if ((int)val.Get() == 3)
		{
			int index = ((GetBaseClass)val).Option().Index;
			Job job = TerraPlugin.Instance.LoadDefaults();
			try
			{
				if (index == num)
				{
					List<string> values = StylePresetLibrary.Bundled.Select((StylePreset p) => StylePresetLibrary.DisplayName(p, Terra.Core.Localization.French)).ToList();
					GetString val2 = new GetString();
					val2.AcceptNothing(true);
					((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainSettings.3", string.Join(", ", values)));
					if ((int)val2.GetLiteralString() != 13)
					{
						return (Result)1;
					}
					StylePreset stylePreset = StylePresetLibrary.Find(((GetBaseClass)val2).StringResult().Trim());
					if (stylePreset == null)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainStylePreset.2"));
						return (Result)3;
					}
					stylePreset.ApplyTo(job);
					TerraPlugin.Instance.SaveDefaults(job);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainStylePreset.3", stylePreset.Name));
				}
				else if (index == num2)
				{
					string text = Ui.OpenPath(Terra.Core.Localization.T("cmd.dlg.stylePreset.title"), Terra.Core.Localization.T("cmd.dlg.stylePreset.filter"));
					if (text == null)
					{
						return (Result)1;
					}
					StylePreset.ImportResult importResult = StylePreset.Load(text);
					importResult.Preset.ApplyTo(job);
					TerraPlugin.Instance.SaveDefaults(job);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainStylePreset.4", importResult.Preset.Name));
					if (importResult.UnknownMembers.Count > 0)
					{
						RhinoApp.WriteLine(Messages_W701(importResult));
					}
				}
				else
				{
					GetString val3 = new GetString();
					val3.AcceptNothing(true);
					((GetBaseClass)val3).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.2"));
					((GetBaseClass)val3).SetDefaultString(Terra.Core.Localization.T("cmd.style.default"));
					if ((int)val3.GetLiteralString() != 13)
					{
						return (Result)1;
					}
					string text2 = Ui.SavePath(Terra.Core.Localization.T("cmd.dlg.stylePreset.title"), "terrastyle", Terra.Core.Localization.T("cmd.dlg.stylePreset.filter"));
					if (text2 == null)
					{
						return (Result)1;
					}
					StylePreset.FromJob(job, ((GetBaseClass)val3).StringResult()).Save(text2);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.8", text2));
				}
			}
			catch (TerraException ex)
			{
				RhinoApp.WriteLine(ex.Msg.ToString());
				return (Result)3;
			}
			return (Result)0;
		}
		return (Result)1;
	}

	private static string Messages_W701(StylePreset.ImportResult r)
	{
		return r.Warning?.ToString() ?? "";
	}
}
