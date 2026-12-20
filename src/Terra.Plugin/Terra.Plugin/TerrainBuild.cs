using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainBuild : TerrainHistoryCommand
{
	public static TerrainBuild Instance { get; private set; }

	public override string EnglishName => "TerrainBuild";

	public TerrainBuild()
	{
		Instance = this;
		TerrainHistoryCommand.Rebuilder = HistoryRebuild.Run;
	}

	protected override Result RunCommand(RhinoDoc doc, RunMode mode)
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		RhinoDoc doc2 = doc;
		return TerraCommand.Run(mode, () => Execute(doc2, mode));
	}

	private Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		//IL_0366: Unknown result type (might be due to invalid IL or missing references)
		//IL_036b: Unknown result type (might be due to invalid IL or missing references)
		//IL_036d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0370: Invalid comparison between Unknown and I4
		//IL_0375: Unknown result type (might be due to invalid IL or missing references)
		//IL_0378: Invalid comparison between Unknown and I4
		//IL_0ddc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0415: Unknown result type (might be due to invalid IL or missing references)
		//IL_041c: Expected O, but got Unknown
		//IL_043b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0441: Invalid comparison between Unknown and I4
		//IL_04f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_04fd: Expected O, but got Unknown
		//IL_050b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0511: Invalid comparison between Unknown and I4
		//IL_0538: Unknown result type (might be due to invalid IL or missing references)
		//IL_053f: Expected O, but got Unknown
		//IL_056f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0575: Invalid comparison between Unknown and I4
		//IL_05a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_05aa: Expected O, but got Unknown
		//IL_05c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_05cf: Invalid comparison between Unknown and I4
		//IL_073b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0742: Expected O, but got Unknown
		//IL_07c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_07cd: Invalid comparison between Unknown and I4
		//IL_0abb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ac2: Expected O, but got Unknown
		//IL_0b0c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0b12: Invalid comparison between Unknown and I4
		//IL_0cbc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0cc1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0ccc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0cd5: Expected O, but got Unknown
		//IL_0ce3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0cea: Invalid comparison between Unknown and I4
		//IL_0a35: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a3f: Expected O, but got Unknown
		//IL_0a57: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a5e: Invalid comparison between Unknown and I4
		//IL_0c37: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c3e: Expected O, but got Unknown
		//IL_0c4c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0c53: Invalid comparison between Unknown and I4
		//IL_09ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_09b2: Expected O, but got Unknown
		//IL_09ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_09f3: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		string text = null;
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt("Terrain build options (Enter to build)");
		((GetBaseClass)val).AcceptNothing(true);
		while (true)
		{
			((GetBaseClass)val).ClearCommandOptions();
			int num = ((GetBaseClass)val).AddOption("Sources", $"{job.Sources.Count}");
			int num2 = ((GetBaseClass)val).AddOption("Area", (job.Aoi == null) ? "none" : $"{job.Aoi.XMin:F0},{job.Aoi.YMin:F0}");
			int num3 = ((GetBaseClass)val).AddOption("Mode", job.Surface.Mode.ToString());
			int num4 = ((GetBaseClass)val).AddOption("MaxError", job.Surface.MaxError.ToString("0.###"));
			int num5 = ((GetBaseClass)val).AddOption("Diagonal", job.Surface.Diagonal.ToString());
			int num6 = ((GetBaseClass)val).AddOption("Nodata", job.Surface.Nodata.ToString());
			int num7 = ((GetBaseClass)val).AddOption("Solid", job.Solid.Enabled ? "Yes" : "No");
			int num8 = ((GetBaseClass)val).AddOption("BaseElevation", job.Solid.BaseElevation?.ToString() ?? "auto");
			int num9 = ((GetBaseClass)val).AddOption("Exaggeration", job.Origin.Exaggeration.ToString("0.###"));
			int num10 = ((GetBaseClass)val).AddOption("Contours", job.Style.ContourInterval.ToString("0.###"));
			int num11 = ((GetBaseClass)val).AddOption("Output", job.Solid.Output.ToString());
			int num12 = ((GetBaseClass)val).AddOption("AcknowledgeWarnings", job.AcknowledgeAllWarnings ? "Yes" : "No");
			int num13 = ((GetBaseClass)val).AddOption("JobFile", text ?? "none");
			int num14 = ((GetBaseClass)val).AddOption("Settings");
			int num15 = ((GetBaseClass)val).AddOption("AreaFromCurve");
			int num16 = ((GetBaseClass)val).AddOption("Areas", job.DataOps.Areas.Count.ToString());
			int num17 = ((GetBaseClass)val).AddOption("SavedAreas", AoiLibrary.List(job).Count().ToString());
			int num18 = ((GetBaseClass)val).AddOption("Folder");
			int num19 = ((GetBaseClass)val).AddOption("Photos", job.Images.Count.ToString());
			int num20 = ((GetBaseClass)val).AddOption("PhotoMode", job.Texture.Mode.ToString());
			int num21 = ((GetBaseClass)val).AddOption("PhotoFitsArea", job.Images.Any((JobImage i) => i.FitToArea) ? "Yes" : "No");
			GetResult val2 = val.Get();
			if ((int)val2 == 2)
			{
				break;
			}
			if ((int)val2 != 3)
			{
				return (Result)1;
			}
			int index = ((GetBaseClass)val).Option().Index;
			if (index == num)
			{
				List<JobSource> list = Ui.PickSources();
				if (list.Count > 0)
				{
					job.Sources = list;
				}
			}
			else if (index == num2)
			{
				if (Ui.GetRect(out Aoi aoi))
				{
					job.Aoi = aoi;
				}
			}
			else if (index == num3)
			{
				SurfaceOptions surface = job.Surface;
				surface.Mode = job.Surface.Mode switch
				{
					SurfaceMode.ExactGrid => SurfaceMode.AdaptiveTin, 
					SurfaceMode.AdaptiveTin => SurfaceMode.NurbsPatches, 
					_ => SurfaceMode.ExactGrid, 
				};
			}
			else if (index == num4)
			{
				GetNumber val3 = new GetNumber();
				((GetBaseClass)val3).SetCommandPrompt("Maximum vertical error e in metres (0 = exact grid)");
				val3.SetLowerLimit(0.0, false);
				if ((int)val3.Get() == 4)
				{
					job.Surface.MaxError = ((GetBaseClass)val3).Number();
					if (job.Surface.MaxError > 0.0)
					{
						job.Surface.Mode = SurfaceMode.AdaptiveTin;
					}
				}
			}
			else if (index == num5)
			{
				job.Surface.Diagonal = (DiagonalRule)((int)(job.Surface.Diagonal + 1) % 5);
			}
			else if (index == num6)
			{
				job.Surface.Nodata = (NodataPolicy)((int)(job.Surface.Nodata + 1) % 3);
			}
			else if (index == num7)
			{
				job.Solid.Enabled = !job.Solid.Enabled;
			}
			else if (index == num8)
			{
				GetNumber val4 = new GetNumber();
				((GetBaseClass)val4).SetCommandPrompt("Base elevation in metres");
				if ((int)val4.Get() == 4)
				{
					job.Solid.BaseElevation = ((GetBaseClass)val4).Number();
				}
			}
			else if (index == num9)
			{
				GetNumber val5 = new GetNumber();
				((GetBaseClass)val5).SetCommandPrompt("Vertical exaggeration (1 = true scale; any other value is stamped on names, layers and the report)");
				val5.SetLowerLimit(0.1, false);
				val5.SetUpperLimit(20.0, false);
				if ((int)val5.Get() == 4)
				{
					job.Origin = job.Origin with
					{
						Exaggeration = ((GetBaseClass)val5).Number()
					};
				}
			}
			else if (index == num10)
			{
				GetNumber val6 = new GetNumber();
				((GetBaseClass)val6).SetCommandPrompt("Contour interval in metres (0 = none)");
				val6.SetLowerLimit(0.0, false);
				if ((int)val6.Get() == 4)
				{
					job.Style.ContourInterval = ((GetBaseClass)val6).Number();
				}
			}
			else if (index == num11)
			{
				job.Solid.Output = (OutputType)((int)(job.Solid.Output + 1) % 4);
			}
			else if (index == num12)
			{
				job.AcknowledgeAllWarnings = !job.AcknowledgeAllWarnings;
			}
			else if (index == num18)
			{
				string text2 = Ui.PickFolder();
				if (text2 != null)
				{
					job.Sources.Add(new JobSource
					{
						Path = text2
					});
				}
			}
			else if (index == num19)
			{
				List<JobImage> list2 = Ui.PickPhotos();
				if (list2.Count > 0)
				{
					job.Images = list2;
				}
			}
			else if (index == num20)
			{
				job.Texture.Mode = (PhotoMode)((int)(job.Texture.Mode + 1) % 3);
			}
			else if (index == num21)
			{
				bool fitToArea = !job.Images.Any((JobImage i) => i.FitToArea);
				foreach (JobImage image in job.Images)
				{
					image.FitToArea = fitToArea;
				}
			}
			else if (index == num14)
			{
				if (!JobOptionPrompt.EditAll(job))
				{
					return (Result)1;
				}
			}
			else if (index == num16)
			{
				GetOption val7 = new GetOption();
				((GetBaseClass)val7).SetCommandPrompt($"Additional areas ({job.DataOps.Areas.Count})");
				((GetBaseClass)val7).AddOptionList("Do", (IEnumerable<string>)new string[4] { "List", "Add", "Remove", "Clear" }, 0);
				((GetBaseClass)val7).AcceptNothing(true);
				if ((int)val7.Get() != 3)
				{
					continue;
				}
				switch (((GetBaseClass)val7).Option().CurrentListOptionIndex)
				{
				case 0:
					foreach (AreaSpec area in job.DataOps.Areas)
					{
						RhinoApp.WriteLine($"{area.Name}: {area.Aoi?.Shape} {area.Aoi?.XMin:F1},{area.Aoi?.YMin:F1} to {area.Aoi?.XMax:F1},{area.Aoi?.YMax:F1}");
					}
					if (job.DataOps.Areas.Count == 0)
					{
						RhinoApp.WriteLine("No additional areas.");
					}
					break;
				case 1:
				{
					if (Ui.GetRect(out Aoi aoi2) && aoi2 != null)
					{
						GetString val8 = new GetString();
						((GetBaseClass)val8).SetCommandPrompt("Name of the area");
						((GetBaseClass)val8).SetDefaultString("Area " + (job.DataOps.Areas.Count + 2));
						if ((int)val8.GetLiteralString() == 13)
						{
							job.DataOps.Areas.Add(new AreaSpec
							{
								Name = ((GetBaseClass)val8).StringResult().Trim(),
								Aoi = aoi2
							});
						}
					}
					break;
				}
				case 2:
				{
					GetString gr2 = new GetString();
					((GetBaseClass)gr2).SetCommandPrompt("Name of the area to remove");
					if ((int)gr2.GetLiteralString() == 13)
					{
						RhinoApp.WriteLine(job.DataOps.Areas.RemoveAll((AreaSpec x) => x.Name.Equals(((GetBaseClass)gr2).StringResult().Trim(), StringComparison.OrdinalIgnoreCase)) + " area(s) removed.");
					}
					break;
				}
				case 3:
					job.DataOps.Areas.Clear();
					break;
				}
			}
			else if (index == num17)
			{
				GetOption val9 = new GetOption();
				((GetBaseClass)val9).SetCommandPrompt("Saved areas");
				((GetBaseClass)val9).AddOptionList("Do", (IEnumerable<string>)new string[4] { "List", "Save", "Recall", "Delete" }, 0);
				((GetBaseClass)val9).AcceptNothing(true);
				if ((int)val9.Get() != 3)
				{
					continue;
				}
				int currentListOptionIndex = ((GetBaseClass)val9).Option().CurrentListOptionIndex;
				if (currentListOptionIndex == 0)
				{
					foreach (NamedAoi item in AoiLibrary.List(job))
					{
						RhinoApp.WriteLine($"{item.Name}: {item.Aoi.Shape} {item.Aoi.XMin:F1},{item.Aoi.YMin:F1} to {item.Aoi.XMax:F1},{item.Aoi.YMax:F1}");
					}
					continue;
				}
				GetString val10 = new GetString();
				((GetBaseClass)val10).SetCommandPrompt("Name");
				if ((int)val10.GetLiteralString() != 13)
				{
					continue;
				}
				try
				{
					string name = ((GetBaseClass)val10).StringResult().Trim();
					switch (currentListOptionIndex)
					{
					case 1:
						AoiLibrary.SaveCurrent(job, name, "", replace: true);
						break;
					case 2:
						job.Aoi = AoiLibrary.Recall(job, name);
						break;
					default:
						AoiLibrary.Remove(job, name);
						break;
					}
				}
				catch (TerraException ex)
				{
					RhinoApp.WriteLine(ex.Msg.ToString());
				}
			}
			else if (index == num15)
			{
				GetObject val11 = new GetObject
				{
					GeometryFilter = (ObjectType)2097164,
					SubObjectSelect = false
				};
				((GetBaseClass)val11).SetCommandPrompt("Select a closed planar curve or a surface");
				if ((int)val11.Get() == 12)
				{
					if (RhinoAoi.TryFromObject(val11.Object(0).Object(), Pick.Transform(doc), doc.ModelAbsoluteTolerance, out Aoi aoi3, out string error))
					{
						job.Aoi = aoi3;
						job.Document.AoiCurveId = ((val11.Object(0).Object().Geometry is Curve) ? val11.Object(0).ObjectId.ToString() : "");
					}
					else
					{
						RhinoApp.WriteLine(error);
					}
				}
			}
			else if (index == num13)
			{
				string text3 = Ui.OpenPath("Terrain job file", "Terrain job (*.terrajob)|*.terrajob");
				if (text3 != null)
				{
					text = text3;
					job = Terra.Pipeline.TerraApi.LoadJob(text);
					if (Terra.Pipeline.TerraApi.LastLoadNotice != null) { RhinoApp.WriteLine(Terra.Pipeline.TerraApi.LastLoadNotice.ToString()); }
				}
			}
		}
		if (job.Aoi == null || job.Sources.Count == 0)
		{
			RhinoApp.WriteLine("Choose sources and an area first.");
			return (Result)3;
		}
		TerraPlugin.Instance.SaveDefaults(job);
		return BuildRunner.Run(doc, job, asBrep: false);
	}
}
