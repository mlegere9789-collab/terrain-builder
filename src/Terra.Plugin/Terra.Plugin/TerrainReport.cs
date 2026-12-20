using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Env;
using Terra.RhinoSite;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// The site report: place, time zone, sun, weather, climate, soil and hazards of the site of the model, for any place on Earth. Nothing goes on the network
/// without the person's consent and offline mode works from saved copies. The verification report of the last terrain build (the former behaviour of this
/// command) is one click away in the window and the option BuildReport on the command line.
/// </summary>
public sealed class TerrainReport : TerraCommand
{
	public override string EnglishName => "TerrainReport";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		EnvOptions o = job.Env;
		EnvAction action = EnvAction.Report;
		bool haveBuild = EnvActions.HasBuildReport(doc);
		if (Ui.Scripted)
		{
			GetOption get = new GetOption();
			get.SetCommandPrompt(Loc.T("env.cmd.pickAction"));
			get.AcceptNothing(true);
			string[] names = Enum.GetNames(typeof(EnvAction));
			List<Rhino.UI.LocalizeStringPair> items = new List<Rhino.UI.LocalizeStringPair>();
			foreach (string n in names)
			{
				items.Add(new Rhino.UI.LocalizeStringPair(n, Loc.T("env.enum.EnvAction." + n)));
			}
			int listIndex = get.AddOptionList(new Rhino.UI.LocalizeStringPair("Action", Loc.T("env.opt.Action")), items, Array.IndexOf(names, action.ToString()));
			while (true)
			{
				GetResult r = get.Get();
				if (r == GetResult.Option)
				{
					if (get.OptionIndex() == listIndex)
					{
						action = (EnvAction)Enum.Parse(typeof(EnvAction), names[get.Option().CurrentListOptionIndex]);
					}
					continue;
				}
				if (r == GetResult.Nothing)
				{
					break;
				}
				return Result.Cancel;
			}
			if (action == EnvAction.BuildReport)
			{
				return EnvActions.OpenBuildReport(doc);
			}
			List<string> fields = new List<string>(EnvDialogModel.PlaceFields(o.PlaceMode));
			fields.AddRange(EnvDialogModel.DataFields);
			fields.AddRange(EnvDialogModel.ReportFields);
			if (!EnvOptionMenu.Run("env.cmd.menu", o, fields))
			{
				return Result.Cancel;
			}
		}
		else
		{
			EnvDialog dialog = new EnvDialog(job, opts => RhinoEnvSite.Read(doc, opts), haveBuild);
			bool run = dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);
			if (!run)
			{
				return Result.Cancel;
			}
			if (dialog.Action == EnvAction.BuildReport)
			{
				TerraPlugin.Instance.SaveDefaults(job);
				return EnvActions.OpenBuildReport(doc);
			}
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return EnvActions.RunReport(doc, o);
	}
}
