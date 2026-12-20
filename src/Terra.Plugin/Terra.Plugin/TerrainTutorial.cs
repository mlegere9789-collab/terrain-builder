using System;
using System.Collections.Generic;
using System.IO;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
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

	/// <summary>The path of the file of one example: next to the plug-in, or a copy written from the embedded resource.</summary>
	public static string? Resolve(TutorialEntry entry, out string how)
	{
		return TutorialData.Resolve(Path.GetDirectoryName(typeof(TerraPlugin).Assembly.Location) ?? ".", entry.FileName, () => typeof(TerraPlugin).Assembly.GetManifestResourceStream(entry.EmbeddedName), Path.GetTempPath(), out how);
	}

	/// <summary>The text of one step of an example: the real example has plain texts, the synthetic ones take the coordinate system, the area and the unit.</summary>
	public static string StepText(TutorialEntry entry, int n)
	{
		string key = entry.StepPrefix + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
		if (!entry.Synthetic)
		{
			return Loc.T(key);
		}
		System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
		return Loc.F(key, entry.CrsName, entry.XMin.ToString("0.###", inv), entry.XMax.ToString("0.###", inv), entry.YMin.ToString("0.###", inv), entry.YMax.ToString("0.###", inv), entry.Unit, entry.AoiName);
	}

	private static bool Pause(string text)
	{
		RhinoApp.WriteLine(text);
		GetOption val = new GetOption();
		val.SetCommandPrompt(Loc.T("tutorial.continue"));
		val.AcceptNothing(true);
		return val.Get() == GetResult.Nothing;
	}

	/// <summary>Asks which example to build: Enter takes the first one.</summary>
	private static TutorialEntry? Choose()
	{
		foreach (TutorialEntry e in TutorialCatalog.All)
		{
			RhinoApp.WriteLine(Loc.T(e.ChoiceKey));
		}
		GetOption val = new GetOption();
		val.SetCommandPrompt(Loc.T("tutorial.choose"));
		val.AcceptNothing(true);
		List<int> indices = new List<int>();
		foreach (TutorialEntry e in TutorialCatalog.All)
		{
			indices.Add(val.AddOption(OptionPair.Of(e.Id, Loc.T(e.ChoiceKey + ".opt"))));
		}
		GetResult result = val.Get();
		if (result == GetResult.Nothing)
		{
			return TutorialCatalog.Default;
		}
		if (result != GetResult.Option)
		{
			return null;
		}
		int pick = indices.IndexOf(val.Option().Index);
		return pick >= 0 ? TutorialCatalog.All[pick] : TutorialCatalog.Default;
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		TutorialEntry entry = Choose();
		if (entry == null)
		{
			return Result.Cancel;
		}
		string how;
		string text = Resolve(entry, out how);
		if (text == null || !File.Exists(text))
		{
			string wanted = Path.Combine(Path.GetDirectoryName(typeof(TerraPlugin).Assembly.Location) ?? ".", TutorialData.FolderName, entry.FileName);
			RhinoApp.WriteLine(Loc.T("tutorial.missing") + wanted);
			return Result.Failure;
		}
		if (how == "embedded")
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainTutorial.1", text));
		}
		if (!Pause(StepText(entry, 1)))
		{
			return Result.Cancel;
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
		if (!Pause(StepText(entry, 2)))
		{
			return Result.Cancel;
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
			return Result.Failure;
		}
		if (!Pause(StepText(entry, 3)))
		{
			return Result.Cancel;
		}
		job.Aoi = Aoi.Rect(entry.XMin, entry.YMin, entry.XMax, entry.YMax, entry.AoiName);
		job.Surface.Mode = SurfaceMode.ExactGrid;
		job.Solid.Enabled = true;
		job.Solid.CleanWalls = entry.CleanWalls;
		job.AcknowledgeAllWarnings = true;
		if (!Pause(StepText(entry, 4)))
		{
			return Result.Cancel;
		}
		if (!Pause(StepText(entry, 5)))
		{
			return Result.Cancel;
		}
		Result val = BuildRunner.Run(doc, job, asBrep: false);
		if ((int)val != 0)
		{
			return val;
		}
		Pause(StepText(entry, 6));
		Help.Open("quick-start");
		return Result.Success;
	}
}
