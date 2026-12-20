using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Plugin;

internal static class Ui
{
	[ThreadStatic]
	public static bool Scripted;

	public static void Open(string path)
	{
		try
		{
			Process.Start(new ProcessStartInfo(path)
			{
				UseShellExecute = true
			});
		}
		catch (Exception)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.Ui.5", path));
		}
	}

	private static Job? LoadJob(RhinoDoc doc, string? id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		string value = doc.Strings.GetValue("Terra.Job." + id);
		if (string.IsNullOrEmpty(value))
		{
			return null;
		}
		try
		{
			return Job.FromJson(value);
		}
		catch (Exception ex) when (((ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static Job? JobOf(RhinoDoc doc, RhinoObject? o, out string? jobId)
	{
		jobId = ((o != null) ? o.Attributes.GetUserString("Terra.JobId") : null);
		if (string.IsNullOrEmpty(jobId))
		{
			jobId = null;
			return null;
		}
		Job? job = LoadJob(doc, jobId);
		if (job == null)
		{
			jobId = null;
		}
		return job;
	}

	public static Job? CurrentJob(RhinoDoc doc, out string? jobId)
	{
		foreach (RhinoObject selectedObject in doc.Objects.GetSelectedObjects(false, false))
		{
			Job job = JobOf(doc, selectedObject, out jobId);
			if (job != null)
			{
				return job;
			}
		}
		string value = doc.Strings.GetValue("Terra.LastJob");
		Job job2 = LoadJob(doc, value);
		if (job2 != null)
		{
			jobId = value;
			return job2;
		}
		foreach (RhinoObject item in RhinoBuilders.AllObjects(doc))
		{
			Job job3 = JobOf(doc, item, out jobId);
			if (job3 != null)
			{
				return job3;
			}
		}
		jobId = null;
		return null;
	}

	public static ModelTransform TransformOf(RhinoDoc doc, string? jobId, RhinoObject? obj = null)
	{
		string text = ((obj != null) ? obj.Attributes.GetUserString("Terra.Transform") : null);
		if (string.IsNullOrEmpty(text))
		{
			text = ((jobId != null) ? doc.Strings.GetValue("Terra.Transform." + jobId) : null) ?? doc.Strings.GetValue("Terra.Transform");
		}
		try
		{
			return string.IsNullOrEmpty(text) ? new ModelTransform() : (JsonSerializer.Deserialize<ModelTransform>(text) ?? new ModelTransform());
		}
		catch (JsonException)
		{
			return new ModelTransform();
		}
	}

	public static Mesh? MeshOf(ObjRef r)
	{
		Mesh val = r.Mesh();
		if (val != null)
		{
			return val;
		}
		Brep val2 = r.Brep();
		if (val2 != null)
		{
			return NativeStage.BrepToMesh(val2);
		}
		return null;
	}

	private static string? AskLine(string prompt)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Invalid comparison between Unknown and I4
		GetString val = new GetString();
		((GetBaseClass)val).SetCommandPrompt(prompt);
		((GetBaseClass)val).AcceptNothing(true);
		if ((int)val.GetLiteralString() != 13)
		{
			return null;
		}
		return ((GetBaseClass)val).StringResult().Trim().Trim('"');
	}

	public static string? OpenPath(string title, string filter)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Expected O, but got Unknown
		if (Scripted)
		{
			return AskLine(Terra.Core.Localization.F("cmd.dlg.pathprompt", title));
		}
		Rhino.UI.OpenFileDialog val = new Rhino.UI.OpenFileDialog
		{
			Title = title,
			Filter = filter
		};
		if (!val.ShowOpenDialog())
		{
			return null;
		}
		return val.FileName;
	}

	public static string? SavePath(string title, string ext, string filter)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected O, but got Unknown
		if (Scripted)
		{
			return AskLine(Terra.Core.Localization.F("cmd.dlg.pathprompt", title));
		}
		Rhino.UI.SaveFileDialog val = new Rhino.UI.SaveFileDialog
		{
			Title = title,
			DefaultExt = ext,
			Filter = filter
		};
		if (!val.ShowSaveDialog())
		{
			return null;
		}
		return val.FileName;
	}

	private static List<string> OpenPaths(string title)
	{
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Expected O, but got Unknown
		if (Scripted)
		{
			return (from x in Compat.SplitTrimmed(AskLine(Terra.Core.Localization.F("cmd.dlg.pathsprompt", title)) ?? "", ';', removeEmpty: true)
				select x.Trim('"')).ToList();
		}
		Rhino.UI.OpenFileDialog val = new Rhino.UI.OpenFileDialog
		{
			Title = title,
			MultiSelect = true
		};
		if (!val.ShowOpenDialog())
		{
			return new List<string>();
		}
		return val.FileNames.ToList();
	}

	public static List<JobSource> PickSources()
	{
		return (from f in OpenPaths(Terra.Core.Localization.T("cmd.dlg.sources"))
			where !f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
			select new JobSource
			{
				Path = f
			}).ToList();
	}

	public static List<JobImage> PickPhotos()
	{
		return (from f in OpenPaths(Terra.Core.Localization.T("cmd.dlg.photos"))
			select new JobImage
			{
				Path = f
			}).ToList();
	}

	public static string? PickFolder(string? title = null)
	{
		title = title ?? Terra.Core.Localization.T("cmd.dlg.tilesfolder");
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Expected O, but got Unknown
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Invalid comparison between Unknown and I4
		if (Scripted)
		{
			return AskLine(Terra.Core.Localization.F("cmd.dlg.pathprompt", title));
		}
		SelectFolderDialog val = new SelectFolderDialog
		{
			Title = title
		};
		if ((int)((CommonDialog)val).ShowDialog(RhinoEtoApp.MainWindow) != 1)
		{
			return null;
		}
		return val.Directory;
	}

	public static string CrsLabel(RhinoDoc? doc)
	{
		string text = SourceCrsCode(doc);
		if (text.Length == 0)
		{
			return Terra.UI.Loc.T("crs.none");
		}
		// every system gets its name from the CRS library (for example "EPSG:32631 (WGS 84 / UTM zone 31N)"), none is singled out (QC-4 m-12)
		return Terra.Geodesy.ModelCrs.Describe(text);
	}

	public static string SourceCrsCode(RhinoDoc? doc)
	{
		string text = null;
		try
		{
			text = ((doc != null) ? doc.Strings.GetValue("Terra.SourceCrs") : null);
		}
		catch (InvalidOperationException)
		{
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			// no country default: the document has no recorded coordinate system until data or the user names one (E201)
			return "";
		}
		text = text.Trim();
		if (!text.All(char.IsDigit))
		{
			return text;
		}
		return "EPSG:" + text;
	}

	public static bool GetRect(out Aoi? aoi)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Invalid comparison between Unknown and I4
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Invalid comparison between Unknown and I4
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Invalid comparison between Unknown and I4
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Invalid comparison between Unknown and I4
		aoi = null;
		string text = CrsLabel(RhinoDoc.ActiveDoc);
		string crsCode = SourceCrsCode(RhinoDoc.ActiveDoc);
		if (crsCode.Length > 0)
		{
			// the coordinates are in the unit of that system (metres, feet, US survey feet), not always metres (QC-4 m-9)
			text += " (" + Terra.Pipeline.CrsUnits.Symbol(crsCode) + ")";
		}
		GetNumber val = new GetNumber();
		val.AcceptNothing(true);
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.Ui.1", text));
		if ((int)val.Get() != 4)
		{
			return false;
		}
		double xmin = ((GetBaseClass)val).Number();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.Ui.2", text));
		if ((int)val.Get() != 4)
		{
			return false;
		}
		double ymin = ((GetBaseClass)val).Number();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.Ui.3", text));
		if ((int)val.Get() != 4)
		{
			return false;
		}
		double xmax = ((GetBaseClass)val).Number();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.F("cmd.Ui.4", text));
		if ((int)val.Get() != 4)
		{
			return false;
		}
		double ymax = ((GetBaseClass)val).Number();
		aoi = Aoi.Rect(xmin, ymin, xmax, ymax);
		return true;
	}
}
