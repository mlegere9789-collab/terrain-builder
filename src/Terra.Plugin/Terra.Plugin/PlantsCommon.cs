using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Terra.RhinoFlora;
using Terra.RhinoPlants;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Shared pieces of TerrainGarden and TerrainGardenSchedule: saved settings, the dialog, and writing the calendar files.</summary>
internal static class PlantsCommon
{
	private const string SettingsKey = "plants.settings";

	/// <summary>The site of the plants: the measured climate of the site report that is saved in the file when it is for this place (QC-8 M7), else the estimate from the climate class.</summary>
	public static PlantsSite.Resolved ResolveSite(RhinoDoc doc, PlantsSettings s, double latitude, double longitude)
	{
		MonthlyClimate monthly = null;
		double extremeMin = double.NaN;
		try
		{
			Terra.Env.EnvDocSummary summary = Terra.RhinoSite.RhinoEnvStore.Load(doc);
			if (summary != null && summary.TryMeasuredAt(latitude, longitude, 25.0, out monthly, out extremeMin))
			{
				RhinoApp.WriteLine(Loc.F("plants.cmd.measuredclimate", summary.Name, summary.HardinessZone));
			}
			else
			{
				monthly = null;
				extremeMin = double.NaN;
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is System.Text.Json.JsonException || ex is FormatException)
		{
			monthly = null;
			extremeMin = double.NaN;
		}
		return PlantsSite.Resolve(s, latitude, longitude, monthly, extremeMin);
	}

	public static PlantsSettings Load()
	{
		try
		{
			return PlantsSettings.FromJson(TerraPlugin.Instance.Settings.GetString(SettingsKey, ""));
		}
		catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is TerraException)
		{
			return new PlantsSettings();
		}
	}

	public static void Save(PlantsSettings s)
	{
		TerraPlugin.Instance.Settings.SetString(SettingsKey, s.ToJson());
	}

	public static void Say(Msg m)
	{
		RhinoApp.WriteLine(m.ToString());
		TerraPlugin.Log(m.ToString(), false, m.Severity == Severity.Block ? LogLevel.Error : LogLevel.Information);
	}

	public static void SayAll(IEnumerable<Msg> msgs)
	{
		foreach (Msg m in msgs)
		{
			Say(m);
		}
	}

	/// <summary>Shows the dialog (or, when run from a script, uses the saved settings as they are). Returns null when the person pressed Exit.</summary>
	public static PlantsDialogResult Ask(PlantsSettings settings, PlantsDialogContext ctx)
	{
		if (Ui.Scripted)
		{
			PlantsDialogResult r = new PlantsDialogResult();
			r.Settings = settings;
			r.Latitude = FM.Finite(ctx.Latitude) ? ctx.Latitude : settings.Num("Site.Latitude");
			r.Longitude = ctx.Longitude;
			return r;
		}
		PlantsDialog dlg = new PlantsDialog(settings, ctx);
		return dlg.ShowModal(RhinoEtoApp.MainWindow);
	}

	public static PlantsDialogContext Context(double latitude, double longitude)
	{
		PlantsDialogContext c = new PlantsDialogContext();
		c.Latitude = latitude;
		c.Longitude = longitude;
		c.Today = DateTime.Today;
		return c;
	}

	/// <summary>Where to save a calendar file: asks with a save dialog, or, when scripted, writes next to the document (or in the temporary folder).</summary>
	public static string ChooseSavePath(RhinoDoc doc, string extension, string titleKey)
	{
		string baseName = string.IsNullOrEmpty(doc.Name) ? "garden" : Path.GetFileNameWithoutExtension(doc.Name);
		string folder = string.IsNullOrEmpty(doc.Path) ? Path.GetTempPath() : Path.GetDirectoryName(doc.Path);
		string file = baseName + "-garden-calendar." + extension;
		if (Ui.Scripted)
		{
			return Path.Combine(folder, file);
		}
		SaveFileDialog dlg = new SaveFileDialog();
		dlg.Title = Loc.T(titleKey);
		dlg.FileName = file;
		dlg.DefaultExt = extension;
		dlg.Filter = "*." + extension + "|*." + extension;
		return dlg.ShowSaveDialog() ? dlg.FileName : null;
	}

	/// <summary>Writes the calendar in the chosen formats and tells the person where the files are.</summary>
	public static void WriteCalendar(RhinoDoc doc, string save, IList<ScheduleItem> items, int year)
	{
		if (save == "csv" || save == "both")
		{
			string path = ChooseSavePath(doc, "csv", "plants.cmd.savecsv");
			if (path != null)
			{
				File.WriteAllText(path, GardenSchedule.ToCsv(items, year), new UTF8Encoding(true));
				RhinoApp.WriteLine(PlantsText.F("plants.cmd.wrote", path));
			}
		}
		if (save == "ics" || save == "both")
		{
			string path = ChooseSavePath(doc, "ics", "plants.cmd.saveics");
			if (path != null)
			{
				File.WriteAllText(path, GardenSchedule.ToIcs(items, year, "Terrain Builder"), new UTF8Encoding(false));
				RhinoApp.WriteLine(PlantsText.F("plants.cmd.wrote", path));
			}
		}
	}

	public static int YearOf(PlantsSettings s)
	{
		int y = s.Int("Calendar.Year");
		return y > 0 ? y : DateTime.Today.Year;
	}
}
