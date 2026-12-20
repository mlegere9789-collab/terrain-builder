using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainZones : TerraCommand
{
	public override string EnglishName => "TerrainZones";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Invalid comparison between Unknown and I4
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Expected O, but got Unknown
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		GetOption val = new GetOption();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainZones.1", job.Tin.Zones.Count));
		((GetBaseClass)val).AddOption(CmdOpt.Pair("Add"));
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Clear"));
		if ((int)val.Get() == 3)
		{
			if (((GetBaseClass)val).Option().Index == num)
			{
				job.Tin.Zones.Clear();
			}
			else
			{
				GetNumber val2 = new GetNumber();
				val2.AcceptNothing(true);
				((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainZones.2"));
				((GetBaseClass)val2).SetDefaultNumber(0.005);
				val2.SetLowerLimit(0.0, true);
				if ((int)val2.Get() != 4)
				{
					return (Result)1;
				}
				double e = ((GetBaseClass)val2).Number();
				bool cancelled;
				List<(string, double[], bool)> list = Pick.Curves(doc, Terra.Core.Localization.T("cmd.pick.curves.zones"), Pick.Transform(doc), out cancelled);
				if (cancelled)
				{
					return (Result)1;
				}
				int num2 = 0;
				foreach (var item in list)
				{
					var (text, xy, _) = item;
					if (!item.Item3)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainZones.3", text));
						continue;
					}
					try
					{
						Aoi aoi = AoiFactory.FromRing(xy, text);
						DetailZone detailZone = ((aoi.Shape == AoiShape.Rectangle) ? DetailZone.Rect(text, aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax, e) : DetailZone.Polygon(text, aoi.PolygonXY, e));
						detailZone.Validate();
						job.Tin.Zones.Add(detailZone);
						num2++;
					}
					catch (TerraException ex)
					{
						RhinoApp.WriteLine(ex.Msg.ToString());
					}
				}
				if (num2 > 0 && job.Surface.Mode != SurfaceMode.AdaptiveTin)
				{
					job.Surface.Mode = SurfaceMode.AdaptiveTin;
					if (job.Surface.MaxError <= 0.0)
					{
						job.Surface.MaxError = 0.02;
					}
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainZones.4"));
				}
			}
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainZones.5", job.Tin.Zones.Count));
			return (Result)0;
		}
		return (Result)1;
	}
}
