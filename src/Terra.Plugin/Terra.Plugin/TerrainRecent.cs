using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainRecent : TerraCommand
{
	public override string EnglishName => "TerrainRecent";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_01d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Expected O, but got Unknown
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Invalid comparison between Unknown and I4
		//IL_022a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Expected O, but got Unknown
		//IL_00f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Invalid comparison between Unknown and I4
		RecentStore recentStore = new RecentStore();
		IReadOnlyList<RecentEntry> readOnlyList = recentStore.List();
		if (readOnlyList.Count == 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRecent.2"));
			return (Result)2;
		}
		GetOption go = new GetOption();
		((GetBaseClass)go).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainRecent.1"));
		((GetBaseClass)go).AcceptNothing(true);
		List<int> list = readOnlyList.Select((RecentEntry e, int i) => ((GetBaseClass)go).AddOption(CmdOpt.Pair("Item" + (i + 1)), CmdOpt.Value((e.Pinned ? "* " : "") + e.Path))).ToList();
		if ((int)go.Get() == 3)
		{
			RecentEntry recentEntry = readOnlyList[list.IndexOf(((GetBaseClass)go).Option().Index)];
			GetOption val = new GetOption();
			val.AcceptNothing(true);
			((GetBaseClass)val).SetCommandPrompt(recentEntry.Path);
			((GetBaseClass)val).AddOption(CmdOpt.Pair("Use"));
			int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair(recentEntry.Pinned ? "Unpin" : "Pin"));
			int num2 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Remove"));
			if ((int)val.Get() == 3)
			{
				int index = ((GetBaseClass)val).Option().Index;
				if (index == num)
				{
					recentStore.SetPinned(recentEntry.Path, recentEntry.Kind, !recentEntry.Pinned);
				}
				else if (index == num2)
				{
					recentStore.Remove(recentEntry.Path, recentEntry.Kind);
				}
				else
				{
					Job job = TerraPlugin.Instance.LoadDefaults();
					if (recentEntry.Kind == RecentKind.Job)
					{
						try
						{
							job = Terra.Pipeline.TerraApi.LoadJob(recentEntry.Path);
							if (Terra.Pipeline.TerraApi.LastLoadNotice != null) { RhinoApp.WriteLine(Terra.Pipeline.TerraApi.LastLoadNotice.ToString()); }
						}
						catch (Exception ex) when (((ex is IOException || ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
						{
							RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainRecent.3", ex.Message));
							return (Result)3;
						}
					}
					else
					{
						job.Sources = new List<JobSource>
						{
							new JobSource
							{
								Path = recentEntry.Path
							}
						};
					}
					TerraPlugin.Instance.SaveDefaults(job);
					recentStore.Touch(recentEntry.Path, recentEntry.Kind);
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainRecent.4"));
				}
				return (Result)0;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
