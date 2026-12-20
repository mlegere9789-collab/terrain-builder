using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoSun;
using Terra.Sun;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Shared flow of TerrainSun, TerrainSunStudy and TerrainSunSeries: the dialog when a person is at the keyboard, a command-line menu when scripted, the same actions either way.</summary>
public abstract class SunCommandBase : TerraCommand
{
	protected abstract SunAction DefaultAction { get; }

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		SunOptions o = job.Sun;
		SunAction action = DefaultAction;
		if (Ui.Scripted)
		{
			var get = new GetOption();
			get.SetCommandPrompt(Loc.T("sun.cmd.pickAction"));
			get.AcceptNothing(true);
			string[] names = Enum.GetNames(typeof(SunAction));
			var items = new List<Rhino.UI.LocalizeStringPair>();
			foreach (string n in names)
			{
				items.Add(OptionPair.Of(n, Loc.T("sun.enum.SunAction." + n)));
			}
			int listIndex = OptionPair.Added(get.AddOptionList(OptionPair.Of("Action", Loc.T("sun.opt.Action")), items, Array.IndexOf(names, action.ToString())), "Action");
			while (true)
			{
				GetResult r = get.Get();
				if (r == GetResult.Option)
				{
					if (get.OptionIndex() == listIndex)
					{
						action = (SunAction)Enum.Parse(typeof(SunAction), names[get.Option().CurrentListOptionIndex]);
					}
					continue;
				}
				if (r == GetResult.Nothing)
				{
					break;
				}
				return Result.Cancel;
			}
			if (action == SunAction.Restore)
			{
				return SunActions.Run(doc, action, o);
			}
			var fields = new List<string>(SunWizardModel.PlaceAndTimeFields);
			fields.AddRange(action == SunAction.Series ? SunWizardModel.SeriesFieldsFor(o.SeriesKind) : SunWizardModel.DetailFields(action));
			if (!SunOptionMenu.Run("sun.cmd.menu", o, fields))
			{
				return Result.Cancel;
			}
		}
		else
		{
			var dialog = new SunDialog(o, opts => RhinoSunSite.Read(doc, opts), action, RhinoSunApply.CanRestore(doc));
			bool run = dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);
			if (!run)
			{
				return Result.Cancel;
			}
			action = dialog.Action;
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return SunActions.Run(doc, action, o);
	}
}

/// <summary>Sun position, sun path and Rhino sun for any place and moment (the sun dialog).</summary>
public sealed class TerrainSun : SunCommandBase
{
	public override string EnglishName => "TerrainSun";

	protected override SunAction DefaultAction => SunAction.SetSun;
}

/// <summary>Shadows and hours of direct sun on the model over a day or a period.</summary>
public sealed class TerrainSunStudy : SunCommandBase
{
	public override string EnglishName => "TerrainSunStudy";

	protected override SunAction DefaultAction => SunAction.Hours;
}

/// <summary>A series of pictures of the model in the natural light of a place, "Picture n of m". It is a script runner command: the pictures are rendered by command scripts that must finish before the next line, and RhinoApp.RunScript is documented to do that only there.</summary>
[CommandStyle(Rhino.Commands.Style.ScriptRunner)]
public sealed class TerrainSunSeries : SunCommandBase
{
	public override string EnglishName => "TerrainSunSeries";

	protected override SunAction DefaultAction => SunAction.Series;
}
