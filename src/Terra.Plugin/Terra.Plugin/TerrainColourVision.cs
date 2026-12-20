using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.Style;

namespace Terra.Plugin;

public sealed class TerrainColourVision : TerraCommand
{
	public override string EnglishName => "TerrainColourVision";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Expected O, but got Unknown
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Invalid comparison between Unknown and I4
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Expected O, but got Unknown
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Invalid comparison between Unknown and I4
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Invalid comparison between Unknown and I4
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0208: Unknown result type (might be due to invalid IL or missing references)
		//IL_020f: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)32,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainColourVision.1"));
		val.EnablePreSelect(true, true);
		if ((int)val.Get() == 12)
		{
			Mesh val2 = val.Object(0).Mesh();
			Guid objectId = val.Object(0).ObjectId;
			if (val2 == null || val2.VertexColors.Count != val2.Vertices.Count)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainColourVision.4"));
				return (Result)3;
			}
			string[] array = (from n in Compat.EnumGetNames<Deficiency>()
				where n != "None"
				select n).ToArray();
			GetOption val3 = new GetOption();
			((GetBaseClass)val3).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainColourVision.2"));
			((GetBaseClass)val3).AddOptionList(CmdOpt.Pair("Vision"), CmdOpt.List((IEnumerable<string>)array), 0);
			((GetBaseClass)val3).AcceptNothing(true);
			GetResult val4 = val3.Get();
			if ((int)val4 != 1)
			{
				Deficiency deficiency = Compat.EnumParse<Deficiency>(array[((int)val4 == 3) ? ((GetBaseClass)val3).Option().CurrentListOptionIndex : 0]);
				Mesh val5 = val2.DuplicateMesh();
				val5.VertexColors.Clear();
				for (int i = 0; i < val2.VertexColors.Count; i++)
				{
					Color color = val2.VertexColors[i];
					Rgb rgb = ColorVisionSim.Simulate(new Rgb(color.R, color.G, color.B), deficiency);
					val5.VertexColors.Add(Color.FromArgb(color.A, rgb.R, rgb.G, rgb.B));
				}
				PreviewConduit obj = new PreviewConduit
				{
					HeatMap = val5
				};
				((DisplayConduit)obj).Enabled = true;
				PreviewConduit previewConduit = obj;
				bool flag = doc.Objects.Hide(objectId, true);
				try
				{
					doc.Views.Redraw();
					if (!Ui.Scripted)
					{
						GetOption val6 = new GetOption();
						((GetBaseClass)val6).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainColourVision.3", deficiency));
						((GetBaseClass)val6).AcceptNothing(true);
						val6.Get();
					}
				}
				finally
				{
					previewConduit.Close();
					if (flag)
					{
						doc.Objects.Show(objectId, true);
					}
					doc.Views.Redraw();
				}
				return (Result)0;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
