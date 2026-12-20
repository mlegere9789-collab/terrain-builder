using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.RhinoBuild;
using Terra.Verify;

namespace Terra.Plugin;

public sealed class TerrainPrinterCheck : TerraCommand
{
	public override string EnglishName => "TerrainPrinterCheck";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Expected O, but got Unknown
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Invalid comparison between Unknown and I4
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected O, but got Unknown
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Invalid comparison between Unknown and I4
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Invalid comparison between Unknown and I4
		//IL_0125: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainPrinterCheck.1"));
		val.EnablePreSelect(true, true);
		if ((int)val.Get() == 12)
		{
			GetOption val2 = new GetOption();
			((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainPrinterCheck.2"));
			string[] source = MachineProfile.Presets.Select((MachineProfile p) => p.Name).ToArray();
			((GetBaseClass)val2).AddOptionList(CmdOpt.Pair("Profile"), CmdOpt.List((IEnumerable<string>)source.Select((string n) => new string(n.Where(char.IsLetterOrDigit).ToArray())).ToArray()), 0);
			((GetBaseClass)val2).AcceptNothing(true);
			GetResult val3 = val2.Get();
			if ((int)val3 != 1)
			{
				MachineProfile profile = MachineProfile.Presets[((int)val3 == 3) ? ((GetBaseClass)val2).Option().CurrentListOptionIndex : 0];
				Mesh val4 = val.Object(0).Mesh();
				if (val4 == null)
				{
					Brep val5 = val.Object(0).Brep();
					if (val5 != null)
					{
						val4 = NativeStage.BrepToMesh(val5);
					}
				}
				if (val4 != null)
				{
					(double[] v, int[] t) tuple = Meshes.ToArrays(val4);
					double[] item = tuple.v;
					int[] item2 = tuple.t;
					double unitsToMm = RhinoMath.UnitScale(doc.ModelUnitSystem, (UnitSystem)2);
					ReadinessReport readinessReport = PrinterReadiness.Check(item, item2, profile, unitsToMm);
					RhinoApp.WriteLine(readinessReport.ToText());
					string path = Path.Combine(Path.GetTempPath(), "terrain-printer-check.html");
					File.WriteAllText(path, readinessReport.ToHtml());
					Ui.Open(path);
					return (Result)0;
				}
				return (Result)3;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
