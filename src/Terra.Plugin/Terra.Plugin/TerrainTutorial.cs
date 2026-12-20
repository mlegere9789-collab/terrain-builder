using System;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainTutorial : TerraCommand
{
	public override string EnglishName => "TerrainTutorial";

	public static string DataPath
	{
		get
		{
			string how;
			return Resolve(out how) ?? Path.Combine(Path.GetDirectoryName(typeof(TerraPlugin).Assembly.Location) ?? ".", "tutorial", "E-1027_MNT_300m.tif");
		}
	}

	public static string? Resolve(out string how)
	{
		return TutorialData.Resolve(Path.GetDirectoryName(typeof(TerraPlugin).Assembly.Location) ?? ".", () => typeof(TerraPlugin).Assembly.GetManifestResourceStream("Terra.Tutorial.E-1027_MNT_300m.tif"), Path.GetTempPath(), out how);
	}

	private static bool Pause(string key)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Invalid comparison between Unknown and I4
		RhinoApp.WriteLine(Loc.T(key));
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt(Loc.T("tutorial.continue"));
		((GetBaseClass)val).AcceptNothing(true);
		return (int)val.Get() == 2;
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0256: Unknown result type (might be due to invalid IL or missing references)
		//IL_0233: Unknown result type (might be due to invalid IL or missing references)
		//IL_0238: Unknown result type (might be due to invalid IL or missing references)
		//IL_0239: Unknown result type (might be due to invalid IL or missing references)
		//IL_023c: Unknown result type (might be due to invalid IL or missing references)
		Loc.French = Help.French;
		string how;
		string text = Resolve(out how);
		if (text == null || !File.Exists(text))
		{
			RhinoApp.WriteLine(Loc.T("tutorial.missing") + DataPath);
			return (Result)3;
		}
		if (how == "embedded")
		{
			RhinoApp.WriteLine("The tutorial data is not in the package folders; using the copy inside the plug-in: " + text);
		}
		if (!Pause("tutorial.1"))
		{
			return (Result)1;
		}
		Job job = new Job
		{
			Sources = 
			{
				new JobSource
				{
					Path = text
				}
			}
		};
		if (!Pause("tutorial.2"))
		{
			return (Result)1;
		}
		try
		{
			(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
			AuditReport item = tuple.audit;
			foreach (IDisposable item2 in tuple.handles)
			{
				item2.Dispose();
			}
			foreach (AuditItem item3 in item.Items)
			{
				RhinoApp.WriteLine($"{item3.Id,-6} {item3.Status,-6} {item3.Name}: {item3.Evidence}");
			}
		}
		catch (TerraException ex)
		{
			RhinoApp.WriteLine(ex.Msg.ToString());
			return (Result)3;
		}
		if (!Pause("tutorial.3"))
		{
			return (Result)1;
		}
		job.Aoi = Aoi.Rect(1059242.0, 6305757.0, 1059342.0, 6305857.0, "E-1027");
		job.Surface.Mode = SurfaceMode.ExactGrid;
		job.Solid.Enabled = true;
		job.Solid.CleanWalls = false;
		job.AcknowledgeAllWarnings = true;
		if (!Pause("tutorial.4"))
		{
			return (Result)1;
		}
		if (!Pause("tutorial.5"))
		{
			return (Result)1;
		}
		Result val = BuildRunner.Run(doc, job, asBrep: false);
		if ((int)val != 0)
		{
			return val;
		}
		Pause("tutorial.6");
		Help.Open("quick-start");
		return (Result)0;
	}
}
