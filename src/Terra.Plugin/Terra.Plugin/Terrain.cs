using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.PlugIns;
using Rhino.UI;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.Style;
using Terra.UI;

namespace Terra.Plugin;

public sealed class Terrain : TerraCommand
{
	public override string EnglishName => "Terrain";

	private static Aoi RenamedAoi(Aoi a, string name)
	{
		switch (a.Shape)
		{
		case AoiShape.Circle:
			return Aoi.Circle(a.CenterX, a.CenterY, a.Radius, name);
		case AoiShape.Polygon:
			if (a.PolygonXY != null)
			{
				return Aoi.Polygon(a.PolygonXY, name);
			}
			break;
		}
		return Aoi.Rect(a.XMin, a.YMin, a.XMax, a.YMax, name);
	}

	private static bool PickAoi(RhinoDoc doc, out Aoi? aoi, out string curveId)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Expected O, but got Unknown
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Invalid comparison between Unknown and I4
		//IL_0225: Unknown result type (might be due to invalid IL or missing references)
		//IL_0228: Invalid comparison between Unknown and I4
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		aoi = null;
		curveId = "";
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)2097164,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt("Select a closed planar curve or a surface that outlines the site, or choose Rectangle to draw one");
		val.EnablePreSelect(true, true);
		int num = ((GetBaseClass)val).AddOption("Rectangle");
		GetResult val2 = val.Get();
		ModelTransform modelTransform = Pick.Transform(doc);
		if ((int)val2 == 3 && ((GetBaseClass)val).Option().Index == num)
		{
			Point3d[] array = default(Point3d[]);
			if ((int)RhinoGet.GetRectangle(ref array) != 0 || array == null || array.Length < 4)
			{
				return false;
			}
			List<double> list = new List<double>();
			for (int i = 0; i < 4; i++)
			{
				Point3d val3 = array[i];
				var (item, item2, _) = modelTransform.Invert(((Point3d)(ref val3)).X, ((Point3d)(ref val3)).Y, 0.0);
				list.Add(item);
				list.Add(item2);
			}
			double num2 = Math.Min(Math.Min(list[0], list[2]), Math.Min(list[4], list[6]));
			double num3 = Math.Max(Math.Max(list[0], list[2]), Math.Max(list[4], list[6]));
			double num4 = Math.Min(Math.Min(list[1], list[3]), Math.Min(list[5], list[7]));
			double num5 = Math.Max(Math.Max(list[1], list[3]), Math.Max(list[5], list[7]));
			bool flag = Math.Abs(Math.Abs(AoiFactory.SignedArea(list.ToArray())) - (num3 - num2) * (num5 - num4)) < 1E-06 * Math.Max(1.0, (num3 - num2) * (num5 - num4));
			if (!(num3 > num2) || !(num5 > num4))
			{
				return false;
			}
			aoi = (flag ? Aoi.Rect(num2, num4, num3, num5, "Rectangle") : Aoi.Polygon(list.ToArray(), "Rectangle"));
			return true;
		}
		if ((int)val2 != 12)
		{
			return false;
		}
		RhinoObject val4 = val.Object(0).Object();
		if (!RhinoAoi.TryFromObject(val4, modelTransform, doc.ModelAbsoluteTolerance, out Aoi aoi2, out string error))
		{
			RhinoApp.WriteLine(error);
			return false;
		}
		aoi = aoi2;
		curveId = ((val4.Geometry is Curve) ? val.Object(0).ObjectId.ToString() : "");
		return true;
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a5: Expected O, but got Unknown
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Invalid comparison between Unknown and I4
		//IL_0377: Unknown result type (might be due to invalid IL or missing references)
		//IL_0399: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a38: Unknown result type (might be due to invalid IL or missing references)
		//IL_065e: Unknown result type (might be due to invalid IL or missing references)
		//IL_07af: Unknown result type (might be due to invalid IL or missing references)
		//IL_08eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a14: Unknown result type (might be due to invalid IL or missing references)
		//IL_0926: Unknown result type (might be due to invalid IL or missing references)
		//IL_092b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0936: Unknown result type (might be due to invalid IL or missing references)
		//IL_093b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0946: Unknown result type (might be due to invalid IL or missing references)
		//IL_094b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0956: Unknown result type (might be due to invalid IL or missing references)
		//IL_095b: Unknown result type (might be due to invalid IL or missing references)
		RhinoDoc doc2 = doc;
		Loc.French = Help.French;
		if (Ui.Scripted)
		{
			RhinoApp.WriteLine("The wizard needs a window. In a macro or script use -_TerrainBuild (every setting is an option) or -_TerrainSet.");
			return (Result)3;
		}
		if (!((PlugIn)TerraPlugin.Instance).Settings.GetBool("panelHinted", false))
		{
			((PlugIn)TerraPlugin.Instance).Settings.SetBool("panelHinted", true);
			RhinoApp.WriteLine(Loc.T("panel.firstrun"));
		}
		if (!Ui.Scripted && !((PlugIn)TerraPlugin.Instance).Settings.GetBool("tutorialOffered", false))
		{
			((PlugIn)TerraPlugin.Instance).Settings.SetBool("tutorialOffered", true);
			GetOption val = new GetOption();
			((GetBaseClass)val).SetCommandPrompt(Loc.T("tutorial.offer"));
			((GetBaseClass)val).AddOptionList("Tutorial", (IEnumerable<string>)new string[2]
			{
				Loc.T("tutorial.later"),
				Loc.T("tutorial.run")
			}, 0);
			((GetBaseClass)val).AcceptNothing(true);
			if ((int)val.Get() == 3 && ((GetBaseClass)val).Option().CurrentListOptionIndex == 1)
			{
				RhinoApp.RunScript("_TerrainTutorial", false);
				return (Result)0;
			}
		}
		Job job = TerraPlugin.Instance.LoadDefaults();
		WizardSession session = new WizardSession(doc2);
		try
		{
			int pendingTab = -1;
			AuditReport auditReport = null;
			while (true)
			{
				RecentStore recents = new RecentStore();
				TerrainWizard terrainWizard = new TerrainWizard(job, ((PlugIn)TerraPlugin.Instance).Settings.GetString("wizardPlacement", ""))
				{
					PlacementChanged = delegate(string t)
					{
						((PlugIn)TerraPlugin.Instance).Settings.SetString("wizardPlacement", t);
					},
					AuditStarter = delegate(Job j)
					{
						Job i = j;
						AuditOptions ao = BuildRunner.AuditOptionsFor(doc2, i);
						return delegate(Action<int, int> onSource, CancellationToken ct)
						{
							try
							{
								(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(i, ao, ct, onSource);
								AuditReport item5 = tuple.audit;
								foreach (IDisposable item6 in tuple.handles)
								{
									item6.Dispose();
								}
								return item5;
							}
							catch (TerraException ex4)
							{
								TerraException ex5 = ex4;
								TerraException ex3 = ex5;
								RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate
								{
									RhinoApp.WriteLine(ex3.Msg.ToString());
								}, Array.Empty<object>());
								return (AuditReport?)null;
							}
						};
					},
					EstimateFor = session.Estimate,
					EstimateRefined = session.EstimateRefined,
					AreaStats = session.AreaStats,
					ShowHelp = delegate(string topic)
					{
						Help.Open(topic);
					},
					LivePreview = session.StartPreview,
					CancelLivePreview = delegate
					{
						session.CancelPreview();
					},
					EditRamp = delegate(string? json, (double min, double max)? range)
					{
						RampDefinition start = null;
						try
						{
							if (!string.IsNullOrWhiteSpace(json))
							{
								start = RampDefinition.FromJson(json);
							}
						}
						catch (TerraException)
						{
						}
						return ((Dialog<string>)(object)new RampEditorDialog(start, range?.min ?? 0.0, range?.max ?? 100.0)).ShowModal((Control)(object)RhinoEtoApp.MainWindow);
					},
					Recents = () => (from e in recents.List()
						select (Path: e.Path, e.Kind == RecentKind.Job, Pinned: e.Pinned)).ToList(),
					RecentTouched = delegate(string p, bool isJob)
					{
						recents.Touch(p, isJob ? RecentKind.Job : RecentKind.Folder);
					},
					PendingTab = pendingTab,
					QuickPlanFor = session.QuickPlan,
					LevelChanged = delegate(WizardLevel l)
					{
						((PlugIn)TerraPlugin.Instance).Settings.SetString("wizardLevel", WizardLevels.Format(l));
					}
				};
				try
				{
					terrainWizard.Level = WizardLevels.Parse(((PlugIn)TerraPlugin.Instance).Settings.GetString("wizardLevel", ""));
					terrainWizard.ShowAudit(auditReport);
					session.Ready = terrainWizard.RefreshEstimateNow;
					WizardResult wizardResult = ((Dialog<WizardResult>)(object)terrainWizard).ShowModal((Control)(object)RhinoEtoApp.MainWindow);
					session.Ready = null;
					session.CancelPreview();
					if (wizardResult == null)
					{
						terrainWizard.Collect();
						TerraPlugin.Instance.SaveDefaults(terrainWizard.CurrentJob);
						return (Result)1;
					}
					if (wizardResult.Action == WizardAction.Close)
					{
						TerraPlugin.Instance.SaveDefaults(wizardResult.Job);
						return (Result)1;
					}
					job = wizardResult.Job;
					pendingTab = terrainWizard.CurrentTab;
					auditReport = wizardResult.Audit ?? auditReport;
					if (wizardResult.Action == WizardAction.PickArea)
					{
						if (PickAoi(doc2, out Aoi aoi, out string curveId))
						{
							job.Aoi = aoi;
							job.Document.AoiCurveId = curveId;
						}
						continue;
					}
					string curveId2;
					if (wizardResult.Action == WizardAction.PickExtraArea)
					{
						if (PickAoi(doc2, out Aoi aoi2, out curveId2) && aoi2 != null)
						{
							aoi2 = RenamedAoi(aoi2, "Area " + (job.DataOps.Areas.Count + 2));
							job.DataOps.Areas.Add(new AreaSpec
							{
								Name = aoi2.Name,
								Aoi = aoi2
							});
						}
						continue;
					}
					if (wizardResult.Action == WizardAction.PickZone || wizardResult.Action == WizardAction.PickRedetail)
					{
						if (!PickAoi(doc2, out Aoi aoi3, out curveId2) || aoi3 == null)
						{
							continue;
						}
						double e2 = WizardUi.ZoneError(wizardResult.Detail, job.Surface.MaxError);
						if (wizardResult.Action == WizardAction.PickZone)
						{
							job.Tin.Zones.Add(DetailZone.FromAoi(aoi3, "Zone " + (job.Tin.Zones.Count + 1), e2));
							continue;
						}
						job.Tin.Redetails.Add(RedetailRegion.From(aoi3, "Redetail " + (job.Tin.Redetails.Count + 1), e2));
						if (job.Surface.Mode == SurfaceMode.ExactGrid)
						{
							job.Surface.Mode = SurfaceMode.AdaptiveTin;
							if (job.Surface.MaxError <= 0.0)
							{
								job.Surface.MaxError = 0.05;
							}
						}
						continue;
					}
					if (wizardResult.Action == WizardAction.PickSection)
					{
						bool cancelled;
						List<(string, double[], bool)> list = Pick.Curves(doc2, "Select the curve or line that gives the section", Pick.Transform(doc2), out cancelled);
						if (!cancelled && list.Count > 0)
						{
							double[] item = list[0].Item2;
							string name = "Section " + (job.Derived.Sections.Count + 1);
							job.Derived.Sections.Add((item.Length == 4) ? SectionSpec.Plane(name, item[0], item[1], item[2], item[3]) : SectionSpec.Curve(name, item));
						}
						continue;
					}
					if (wizardResult.Action == WizardAction.Tutorial)
					{
						TerraPlugin.Instance.SaveDefaults(job);
						RhinoApp.RunScript("_TerrainTutorial", false);
						return (Result)0;
					}
					if (wizardResult.Action == WizardAction.PickBreakLines)
					{
						bool cancelled2;
						List<(string, double[], bool)> list2 = Pick.Curves(doc2, "Select curves to keep as TIN edges (roads, walls, ridge lines)", Pick.Transform(doc2), out cancelled2);
						if (cancelled2)
						{
							continue;
						}
						foreach (var item7 in list2)
						{
							string item2 = item7.Item1;
							double[] item3 = item7.Item2;
							bool item4 = item7.Item3;
							BreakLine breakLine = new BreakLine
							{
								Name = item2,
								XY = item3,
								Closed = item4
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
						if (job.Surface.Mode != SurfaceMode.AdaptiveTin && list2.Count > 0)
						{
							job.Surface.Mode = SurfaceMode.AdaptiveTin;
							if (job.Surface.MaxError <= 0.0)
							{
								job.Surface.MaxError = 0.02;
							}
							RhinoApp.WriteLine("Surface mode set to AdaptiveTin: break lines apply to the adaptive TIN.");
						}
						continue;
					}
					if (wizardResult.Action == WizardAction.Download)
					{
						TerraPlugin.Instance.SaveDefaults(job);
						TerraPlugin.Instance.LastDownloadFolder = null;
						TerrainDownload.DownloadCore(doc2);
						string dl = TerraPlugin.Instance.LastDownloadFolder;
						if (dl != null && !job.Sources.Any((JobSource x) => x.Path == dl))
						{
							job.Sources.Add(new JobSource
							{
								Path = dl
							});
						}
						continue;
					}
					TerraPlugin.Instance.SaveDefaults(wizardResult.Job);
					foreach (JobSource source in wizardResult.Job.Sources)
					{
						recents.Touch((source.Origin.Length > 0) ? source.Origin : (Path.GetDirectoryName(source.Path) ?? source.Path), RecentKind.Folder);
					}
					if (wizardResult.Action == WizardAction.Preview)
					{
						return TerrainPreview.Run(doc2, Job.FromJson(wizardResult.Job.ToJson()));
					}
					session.Dispose();
					BuildRunner.ClearOutcome();
					Result result = BuildRunner.Run(doc2, Job.FromJson(wizardResult.Job.ToJson()), asBrep: false);
					BuildOutcome lastOutcome = BuildRunner.LastOutcome;
					if ((object)lastOutcome != null && !Ui.Scripted)
					{
						Loc.French = Help.French;
						Window mainWindow = RhinoEtoApp.MainWindow;
						(int, int, int, int)? obj;
						if (mainWindow != null)
						{
							Point location = mainWindow.Location;
							int x2 = ((Point)(ref location)).X;
							location = mainWindow.Location;
							int y = ((Point)(ref location)).Y;
							Size size = ((Control)mainWindow).Size;
							int width = ((Size)(ref size)).Width;
							size = ((Control)mainWindow).Size;
							obj = (x2, y, width, ((Size)(ref size)).Height);
						}
						else
						{
							obj = null;
						}
						(int, int, int, int)? mainWindow2 = obj;
						ResultDialog resultDialog = new ResultDialog(lastOutcome, wizardResult.Job, ((PlugIn)TerraPlugin.Instance).Settings.GetString("wizardPlacement", ""), mainWindow2);
						string pressed = ((Dialog<string>)(object)resultDialog).ShowModal((Control)(object)RhinoEtoApp.MainWindow) ?? "done";
						if (pressed == "report")
						{
							if (BuildRunner.LastReport != null)
							{
								Ui.Open(BuildRunner.LastReport);
							}
						}
						else
						{
							NextStep nextStep = NextSteps.All.FirstOrDefault((NextStep n) => n.Id == pressed);
							if ((object)nextStep != null)
							{
								RhinoApp.RunScript(nextStep.Script, false);
							}
						}
					}
					return result;
				}
				finally
				{
					((IDisposable)(object)terrainWizard)?.Dispose();
				}
			}
		}
		finally
		{
			if (session != null)
			{
				((IDisposable)session).Dispose();
			}
		}
	}
}
