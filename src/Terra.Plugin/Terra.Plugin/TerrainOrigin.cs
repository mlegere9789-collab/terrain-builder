using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;

namespace Terra.Plugin;

public sealed class TerrainOrigin : TerraCommand
{
	public override string EnglishName => "TerrainOrigin";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Invalid comparison between Unknown and I4
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Expected O, but got Unknown
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fe: Invalid comparison between Unknown and I4
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0166: Expected O, but got Unknown
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_011f: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a7: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		GetOption val = new GetOption();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainOrigin.1"));
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("SouthWestCorner"));
		int num2 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("AreaCentre"));
		int num3 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("PickedPoint"));
		int num4 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("CustomXYZ"));
		((GetBaseClass)val).AddOption(CmdOpt.Pair("RawCoordinates"));
		int num5 = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Default"));
		if ((int)val.Get() == 3)
		{
			int index = ((GetBaseClass)val).Option().Index;
			if (index == num5)
			{
				job.OriginChoice = null;
			}
			else if (index == num)
			{
				int num6 = RoundTo();
				if (num6 < 0)
				{
					return (Result)1;
				}
				job.OriginChoice = OriginChoice.SouthWest(num6);
			}
			else if (index == num2)
			{
				int num7 = RoundTo();
				if (num7 < 0)
				{
					return (Result)1;
				}
				job.OriginChoice = OriginChoice.Center(num7);
			}
			else if (index == num3)
			{
				GetPoint val2 = new GetPoint();
				val2.AcceptNothing(true);
				((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainOrigin.2"));
				if ((int)val2.Get() != 8)
				{
					return (Result)1;
				}
				ModelTransform t = Pick.Transform(doc);
				Point3d val3 = ((GetBaseClass)val2).Point();
				double x = val3.X;
				val3 = ((GetBaseClass)val2).Point();
				(double X, double Y, double Z) tuple = t.Invert(x, val3.Y, 0.0);
				double item = tuple.X;
				double item2 = tuple.Y;
				job.OriginChoice = OriginChoice.Picked(item, item2);
			}
			else if (index == num4)
			{
				GetNumber val4 = new GetNumber();
				val4.AcceptNothing(true);
				double[] array = new double[3];
				string[] array2 = new string[3] { Terra.Core.Localization.T("cmd.TerrainOrigin.fixX"), Terra.Core.Localization.T("cmd.TerrainOrigin.fixY"), Terra.Core.Localization.T("cmd.TerrainOrigin.fixZ") };
				for (int i = 0; i < 3; i++)
				{
					((GetBaseClass)val4).SetCommandPrompt(array2[i]);
					if ((int)val4.Get() != 4)
					{
						return (Result)1;
					}
					array[i] = ((GetBaseClass)val4).Number();
				}
				job.OriginChoice = OriginChoice.CustomXyz(array[0], array[1], array[2]);
			}
			else
			{
				job.OriginChoice = OriginChoice.Lambert93();
			}
			if (job.Aoi != null && job.OriginChoice != null)
			{
				foreach (Msg message in job.OriginChoice.Build(job.Aoi, job.Origin).Messages)
				{
					RhinoApp.WriteLine(message.ToString());
				}
			}
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine((job.OriginChoice == null) ? Terra.Core.Localization.T("cmd.TerrainOrigin.default") : Terra.Core.Localization.T("cmd.TerrainOrigin.stored"));
			return (Result)0;
		}
		return (Result)1;
		static int RoundTo()
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0006: Expected O, but got Unknown
			//IL_004c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0051: Unknown result type (might be due to invalid IL or missing references)
			//IL_0052: Unknown result type (might be due to invalid IL or missing references)
			//IL_0054: Invalid comparison between Unknown and I4
			//IL_0069: Unknown result type (might be due to invalid IL or missing references)
			//IL_006b: Invalid comparison between Unknown and I4
			GetOption val5 = new GetOption();
			((GetBaseClass)val5).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainOrigin.3"));
			((GetBaseClass)val5).AddOptionList(CmdOpt.Pair("Metres"), CmdOpt.List((IEnumerable<string>)new string[4] { "1", "10", "100", "1000" }), 2);
			((GetBaseClass)val5).AcceptNothing(true);
			GetResult val6 = val5.Get();
			if ((int)val6 == 1)
			{
				return -1;
			}
			return (new int[4] { 1, 10, 100, 1000 })[((int)val6 == 3) ? ((GetBaseClass)val5).Option().CurrentListOptionIndex : 2];
		}
	}
}
