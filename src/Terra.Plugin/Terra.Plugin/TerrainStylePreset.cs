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
		((GetBaseClass)val).SetCommandPrompt("Style preset");
		int num = ((GetBaseClass)val).AddOption("Bundled");
		int num2 = ((GetBaseClass)val).AddOption("Import");
		((GetBaseClass)val).AddOption("Export");
		if ((int)val.Get() == 3)
		{
			int index = ((GetBaseClass)val).Option().Index;
			Job job = TerraPlugin.Instance.LoadDefaults();
			try
			{
				if (index == num)
				{
					List<string> values = StylePresetLibrary.Bundled.Select((StylePreset p) => p.Name).ToList();
					GetString val2 = new GetString();
					((GetBaseClass)val2).SetCommandPrompt("Preset (" + string.Join(", ", values) + ")");
					if ((int)val2.GetLiteralString() != 13)
					{
						return (Result)1;
					}
					StylePreset stylePreset = StylePresetLibrary.Find(((GetBaseClass)val2).StringResult().Trim());
					if (stylePreset == null)
					{
						RhinoApp.WriteLine("No such preset.");
						return (Result)3;
					}
					stylePreset.ApplyTo(job);
					TerraPlugin.Instance.SaveDefaults(job);
					RhinoApp.WriteLine("Preset '" + stylePreset.Name + "' applied to the defaults.");
				}
				else if (index == num2)
				{
					string text = Ui.OpenPath("Style preset file", "Style preset (*.terrastyle)|*.terrastyle");
					if (text == null)
					{
						return (Result)1;
					}
					StylePreset.ImportResult importResult = StylePreset.Load(text);
					importResult.Preset.ApplyTo(job);
					TerraPlugin.Instance.SaveDefaults(job);
					RhinoApp.WriteLine("Preset '" + importResult.Preset.Name + "' imported.");
					if (importResult.UnknownMembers.Count > 0)
					{
						RhinoApp.WriteLine(Messages_W701(importResult));
					}
				}
				else
				{
					GetString val3 = new GetString();
					((GetBaseClass)val3).SetCommandPrompt("Preset name");
					((GetBaseClass)val3).SetDefaultString("My style");
					if ((int)val3.GetLiteralString() != 13)
					{
						return (Result)1;
					}
					string text2 = Ui.SavePath("Style preset file", "terrastyle", "Style preset (*.terrastyle)|*.terrastyle");
					if (text2 == null)
					{
						return (Result)1;
					}
					StylePreset.FromJob(job, ((GetBaseClass)val3).StringResult()).Save(text2);
					RhinoApp.WriteLine("Preset saved: " + text2);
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
