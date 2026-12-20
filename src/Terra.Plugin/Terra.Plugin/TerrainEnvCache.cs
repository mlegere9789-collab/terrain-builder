using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Env;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Shows, deletes or opens the answers of the online services that site data keeps on this computer (nothing else of Terrain Builder is touched).</summary>
public sealed class TerrainEnvCache : TerraCommand
{
	public override string EnglishName => "TerrainEnvCache";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		EnvCacheAction action = EnvCacheAction.Show;
		GetOption get = new GetOption();
		get.SetCommandPrompt(Loc.T("env.cmd.pickAction"));
		get.AcceptNothing(true);
		string[] names = Enum.GetNames(typeof(EnvCacheAction));
		List<Rhino.UI.LocalizeStringPair> items = new List<Rhino.UI.LocalizeStringPair>();
		foreach (string n in names)
		{
			items.Add(new Rhino.UI.LocalizeStringPair(n, Loc.T("env.enum.EnvCacheAction." + n)));
		}
		int listIndex = get.AddOptionList(new Rhino.UI.LocalizeStringPair("Action", Loc.T("env.opt.CacheAction")), items, Array.IndexOf(names, action.ToString()));
		while (true)
		{
			GetResult r = get.Get();
			if (r == GetResult.Option)
			{
				if (get.OptionIndex() == listIndex)
				{
					action = (EnvCacheAction)Enum.Parse(typeof(EnvCacheAction), names[get.Option().CurrentListOptionIndex]);
				}
				continue;
			}
			if (r == GetResult.Nothing)
			{
				break;
			}
			return Result.Cancel;
		}
		if (action == EnvCacheAction.Clear && !Ui.Scripted)
		{
			int n = new EnvCache(job.Env.CacheFolder).Count();
			if (n > 0 && Rhino.UI.Dialogs.ShowMessage(Loc.F("env.cache.confirm", n), Loc.T("env.ui.cache.clear"), Rhino.UI.ShowMessageButton.YesNo, Rhino.UI.ShowMessageIcon.Question) != Rhino.UI.ShowMessageResult.Yes)
			{
				return Result.Cancel;
			}
		}
		return EnvActions.RunCache(action, job.Env);
	}
}
