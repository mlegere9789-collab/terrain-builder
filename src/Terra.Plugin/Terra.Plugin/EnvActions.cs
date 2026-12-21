using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Rhino;
using Rhino.Commands;
using Terra.Core;
using Terra.Env;
using Terra.RhinoSite;
using Terra.UI;
using IoPath = System.IO.Path;

namespace Terra.Plugin;

/// <summary>The work of TerrainReport (site report) and TerrainEnvCache. Every decision is taken by Terra.Env; this class reads the document, runs the loading on a worker thread and writes the results (compile-only shell around headless, tested code).</summary>
internal static class EnvActions
{
	private static void Say(string text)
	{
		RhinoApp.WriteLine(text);
	}

	/// <summary>Makes the site report of the document for the settings.</summary>
	public static Result RunReport(RhinoDoc doc, EnvOptions o)
	{
		EnvRunRequest req = new EnvRunRequest
		{
			Site = RhinoEnvSite.Read(doc, o),
			Options = o,
			French = Loc.French,
			OutputFolder = RhinoEnvSite.OutputFolder(doc, o)
		};
		EnvRunResult res = EnvWork.Run(Loc.T("env.cmd.working"), (progress, ct) =>
		{
			req.Progress = (step, done, total) => progress.Report(total <= 0 ? 0.0 : (double)done / total);
			return EnvRunner.Run(req, ct);
		}, out bool cancelled);
		if (cancelled)
		{
			Say(Loc.T("env.cmd.cancelled"));
			return Result.Cancel;
		}
		if (res.Error != null)
		{
			Say(res.Error.ToString());
			return Result.Failure;
		}
		SiteData d = res.Data;
		Say(Loc.F("env.cmd.place", d.Place.Name.Length > 0 ? d.Place.Name + " (" + d.Place.Describe() + ")" : d.Place.Describe()));
		foreach (Msg m in d.Messages)
		{
			Say(m.ToString());
		}
		string koppen = d.Climate != null && d.Climate.Koppen.Length > 0 ? d.Climate.Koppen : (d.RoughClimateZone.Length > 0 ? d.RoughClimateZone : Loc.T("env.val.unknown"));
		Say(Loc.F("env.cmd.summary", d.Place.Slug(), d.Clock.ZoneId, koppen));
		foreach (string f in res.Files)
		{
			Say(Loc.F("env.cmd.written", f));
		}
		uint undo = UndoRecord.Begin(doc, "cmd.undo.siteReport");
		try
		{
			if (o.StoreInDocument)
			{
				RhinoEnvStore.Save(doc, d);
				Say(Loc.T("env.cmd.stored"));
			}
			if (o.AddNoteToModel)
			{
				RhinoEnvStore.AddNote(doc, d, Loc.French);
				Say(Loc.F("env.cmd.noteadded", RhinoEnvStore.NoteLayer));
			}
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		string html = res.Files.FirstOrDefault(f => f.EndsWith(".html", StringComparison.Ordinal));
		if (o.OpenReport && html != null && !Ui.Scripted)
		{
			Ui.Open(html);
		}
		return res.ExitCode == 0 ? Result.Success : Result.Failure;
	}

	/// <summary>Opens the verification report of the last terrain build (what TerrainReport did before the site report existed).</summary>
	public static Result OpenBuildReport(RhinoDoc doc)
	{
		string job = PanelReader.CurrentJobId(doc);
		string path = null;
		if (job != null)
		{
			try
			{
				path = Directory.GetFiles(BuildRunner.OutputFolder(doc), "terrain-report-" + job + "*.html").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				path = null;
			}
		}
		if (path == null)
		{
			path = BuildRunner.LastReport != null && File.Exists(BuildRunner.LastReport) ? BuildRunner.LastReport : null;
		}
		if (path == null)
		{
			Say(Loc.T("env.cmd.nobuild"));
			return Result.Nothing;
		}
		Say(Loc.T("panel.report") + path);
		if (!Ui.Scripted)
		{
			Ui.Open(path);
		}
		return Result.Success;
	}

	/// <summary>True when there is a build report to open.</summary>
	public static bool HasBuildReport(RhinoDoc doc)
	{
		string job = PanelReader.CurrentJobId(doc);
		if (job != null)
		{
			try
			{
				if (Directory.GetFiles(BuildRunner.OutputFolder(doc), "terrain-report-" + job + "*.html").Length > 0)
				{
					return true;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}
		return BuildRunner.LastReport != null && File.Exists(BuildRunner.LastReport);
	}

	public static Result RunCache(EnvCacheAction action, EnvOptions o)
	{
		EnvCache cache = new EnvCache(o.CacheFolder);
		int count = cache.Count();
		switch (action)
		{
			case EnvCacheAction.Clear:
				Say(Loc.F("env.cache.cleared", cache.Clear()));
				return Result.Success;
			case EnvCacheAction.Open:
				if (!Directory.Exists(cache.Folder))
				{
					Say(Loc.T("env.cache.empty"));
					return Result.Nothing;
				}
				if (!Ui.Scripted)
				{
					Ui.Open(cache.Folder);
				}
				Say(Loc.F("env.cache.opened", cache.Folder));
				return Result.Success;
			default:
				Say(count == 0 ? Loc.T("env.cache.empty") : Loc.F("env.cache.show", count, (cache.SizeBytes() / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture), cache.Folder));
				return Result.Success;
		}
	}
}
