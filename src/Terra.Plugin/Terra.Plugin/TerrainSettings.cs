using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.PlugIns;
using Rhino.UI;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainSettings : TerraCommand
{
	public override string EnglishName => "TerrainSettings";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		// QC-4 M-1: typed in the command line, the command opens the searchable list of every setting (the one of the wizard); with a leading dash (a script, a macro) it shows the option menu
		if (SettingsCommandModel.Decide(mode == RunMode.Scripted) == SettingsCommandModel.Entry.SearchableList)
		{
			Job defaults = TerraPlugin.Instance.LoadDefaults();
			string pressed;
			while (true)
			{
				SettingsDialog dlg = new SettingsDialog(defaults, RhinoEtoApp.MainWindow, withMore: true);
				pressed = dlg.ShowModal(RhinoEtoApp.MainWindow) ?? DialogNav.BackName;
				if (dlg.Panel.Apply(out bool changed))
				{
					if (changed)
					{
						TerraPlugin.Instance.SaveDefaults(defaults);
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainSettings.saved"));
					}
					break;
				}
				RhinoApp.WriteLine(dlg.Panel.Error);
			}
			if (pressed != "more")
			{
				return Result.Success;
			}
		}
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.1"));
		int numAll = ((GetBaseClass)val).AddOption(CmdOpt.Pair("AllSettings"));
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("SavePreset"));
		int num2 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("LoadPreset"));
		int num3 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("ResetDefaults"));
		int num4 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Log"));
		int num5 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("LogLevel"), CmdOpt.Value(TerraPlugin.CurrentLogLevel.ToString()));
		int num6 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("LogRedact"), CmdOpt.Value(TerraPlugin.LogRedact ? "Yes" : "No"));
		int num7 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("ExportPreset"));
		int num8 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("ImportPreset"));
		int num9 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("TextSize"), CmdOpt.Value($"{(int)Math.Round(Accessibility.FontScale * 100.0)}%"));
		int numLang = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Language"), CmdOpt.Value(LanguageLabel()));
		((GetBaseClass)val).AcceptNothing(true);
		if ((int)val.Get() == 3)
		{
			int index = ((GetBaseClass)val).Option().Index;
			if (index == numAll)
			{
				return Execute(doc, RunMode.Interactive);
			}
			else if (index == numLang)
			{
				ChooseLanguage();
			}
			else if (index == num)
			{
				GetString val2 = new GetString();
				val2.AcceptNothing(true);
				((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.2"));
				if ((int)val2.GetLiteralString() == 13)
				{
					TerraPlugin.Instance.SavePreset(((GetBaseClass)val2).StringResult(), TerraPlugin.Instance.LoadDefaults());
				}
			}
			else if (index == num2)
			{
				List<string> list = TerraPlugin.Instance.PresetNames.ToList();
				if (list.Count == 0)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainSettings.6"));
					return (Result)2;
				}
				GetString val3 = new GetString();
				val3.AcceptNothing(true);
				((GetBaseClass)val3).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainSettings.3", string.Join(", ", list)));
				if ((int)val3.GetLiteralString() == 13)
				{
					Job job = TerraPlugin.Instance.LoadPreset(((GetBaseClass)val3).StringResult());
					if (job != null)
					{
						TerraPlugin.Instance.SaveDefaults(job);
					}
				}
			}
			else if (index == num3)
			{
				TerraPlugin.Instance.SaveDefaults(new Job());
			}
			else if (index == num5)
			{
				GetOption val4 = new GetOption();
				val4.AcceptNothing(true);
				((GetBaseClass)val4).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.4"));
				((GetBaseClass)val4).AddOptionList(CmdOpt.Pair("Level"), CmdOpt.List((IEnumerable<string>)Compat.EnumGetNames<LogLevel>()), Math.Max(0, Array.IndexOf(Compat.EnumGetNames<LogLevel>(), TerraPlugin.CurrentLogLevel.ToString())));
				if ((int)val4.Get() == 3)
				{
					TerraPlugin.CurrentLogLevel = Compat.EnumParse<LogLevel>(Compat.EnumGetNames<LogLevel>()[((GetBaseClass)val4).Option().CurrentListOptionIndex]);
					((PlugIn)TerraPlugin.Instance).Settings.SetInteger("logLevel", (int)TerraPlugin.CurrentLogLevel);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.7", TerraPlugin.CurrentLogLevel));
				}
			}
			else if (index == num6)
			{
				TerraPlugin.LogRedact = !TerraPlugin.LogRedact;
				((PlugIn)TerraPlugin.Instance).Settings.SetBool("logRedact", TerraPlugin.LogRedact);
				RhinoApp.WriteLine(TerraPlugin.LogRedact ? Terra.Core.Localization.T("cmd.TerrainSettings.redacted") : Terra.Core.Localization.T("cmd.TerrainSettings.fullPaths"));
			}
			else if (index == num7)
			{
				string text = Ui.SavePath(Terra.Core.Localization.T("cmd.dlg.preset.title"), "terrapreset", Terra.Core.Localization.T("cmd.dlg.preset.filter"));
				if (text == null)
				{
					return (Result)1;
				}
				Job job2 = TerraPlugin.Instance.LoadDefaults();
				File.WriteAllText(text, job2.ToJson());
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.8", text));
			}
			else if (index == num8)
			{
				string text2 = Ui.OpenPath(Terra.Core.Localization.T("cmd.dlg.preset.title"), Terra.Core.Localization.T("cmd.dlg.presetOrJob.filter"));
				if (text2 == null)
				{
					return (Result)1;
				}
				Job j = Terra.Pipeline.TerraApi.LoadJob(text2);
				if (Terra.Pipeline.TerraApi.LastLoadNotice != null) { RhinoApp.WriteLine(Terra.Pipeline.TerraApi.LastLoadNotice.ToString()); }
				TerraPlugin.Instance.SaveDefaults(j);
				string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text2);
				TerraPlugin.Instance.SavePreset(fileNameWithoutExtension, j);
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.9", fileNameWithoutExtension));
			}
			else if (index == num9)
			{
				GetNumber val5 = new GetNumber();
				val5.AcceptNothing(true);
				((GetBaseClass)val5).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.5"));
				((GetBaseClass)val5).SetDefaultNumber(Accessibility.FontScale * 100.0);
				val5.SetLowerLimit(75.0, false);
				val5.SetUpperLimit(200.0, false);
				if ((int)val5.Get() == 4)
				{
					Accessibility.FontScale = ((GetBaseClass)val5).Number() / 100.0;
					((PlugIn)TerraPlugin.Instance).Settings.SetDouble("uiScale", Accessibility.FontScale);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.10", ((GetBaseClass)val5).Number()));
				}
			}
			else if (index == num4)
			{
				Ui.Open(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TerrainBuilder", "logs"));
			}
			return (Result)0;
		}
		return (Result)1;
	}
	private static string LanguageLabel()
	{
		return Terra.Core.Localization.T(LanguagePreference.LabelKey(((PlugIn)TerraPlugin.Instance).Settings.GetString(TerraPlugin.LanguageSetting, "")));
	}

	/// <summary>The Language option: English, French or the language of Rhino. It applies at once to the texts of the next command and window; the panel title changes at the next start.</summary>
	private static void ChooseLanguage()
	{
		string stored = LanguagePreference.Normalize(((PlugIn)TerraPlugin.Instance).Settings.GetString(TerraPlugin.LanguageSetting, ""));
		GetOption pick = new GetOption();
		pick.AcceptNothing(true);
		pick.SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSettings.lang.prompt"));
		pick.AddOptionList(CmdOpt.Pair("Language"), CmdOpt.List(new[] { "Auto", "English", "French" }), Math.Max(0, LanguagePreference.Choices.ToList().IndexOf(stored)));
		if (pick.Get() != GetResult.Option)
		{
			return;
		}
		string chosen = LanguagePreference.Choices[pick.Option().CurrentListOptionIndex];
		((PlugIn)TerraPlugin.Instance).Settings.SetString(TerraPlugin.LanguageSetting, chosen);
		TerraPlugin.ApplyLanguage();
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSettings.lang.set", LanguageLabel()));
	}
}
