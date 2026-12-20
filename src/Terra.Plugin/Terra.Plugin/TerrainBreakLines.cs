using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.IO;

namespace Terra.Plugin;

public sealed class TerrainBreakLines : TerraCommand
{
	public override string EnglishName => "TerrainBreakLines";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Invalid comparison between Unknown and I4
		//IL_01f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0241: Unknown result type (might be due to invalid IL or missing references)
		Job job = TerraPlugin.Instance.LoadDefaults();
		GetOption val = new GetOption();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainBreakLines.1", job.Tin.BreakLines.Count));
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Add"));
		int num2 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Clear"));
		((GetBaseClass)val).AddOption(CmdOpt.Pair("FromFile"));
		if ((int)val.Get() == 3)
		{
			int index = ((GetBaseClass)val).Option().Index;
			if (index == num2)
			{
				job.Tin.BreakLines.Clear();
			}
			else if (index == num)
			{
				bool cancelled;
				List<(string, double[], bool)> list = Pick.Curves(doc, Terra.Core.Localization.T("cmd.pick.curves.breaks"), Pick.Transform(doc), out cancelled);
				if (cancelled)
				{
					return (Result)1;
				}
				foreach (var item4 in list)
				{
					string item = item4.Item1;
					double[] item2 = item4.Item2;
					bool item3 = item4.Item3;
					BreakLine breakLine = new BreakLine
					{
						Name = item,
						XY = item2,
						Closed = item3
					};
					try
					{
						breakLine.Validate();
						job.Tin.BreakLines.Add(breakLine);
					}
					catch (TerraException ex)
					{
						RhinoApp.WriteLine(ex.Msg.ToString());
					}
				}
				if (job.Surface.Mode != SurfaceMode.AdaptiveTin)
				{
					job.Surface.Mode = SurfaceMode.AdaptiveTin;
					if (job.Surface.MaxError <= 0.0)
					{
						job.Surface.MaxError = 0.02;
					}
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.Terrain.3"));
				}
			}
			else
			{
				string text = Ui.OpenPath(Terra.Core.Localization.T("cmd.dlg.breaks.title"), Terra.Core.Localization.T("cmd.dlg.breaks.filter"));
				if (text == null)
				{
					return (Result)1;
				}
				try
				{
					job.Tin.BreakLines.AddRange(BreakLineIO.Read(text));
				}
				catch (TerraException ex2)
				{
					RhinoApp.WriteLine(ex2.Msg.ToString());
					return (Result)3;
				}
			}
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainBreakLines.2", job.Tin.BreakLines.Count));
			return (Result)0;
		}
		return (Result)1;
	}
}
