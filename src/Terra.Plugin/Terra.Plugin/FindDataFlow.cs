using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.UI;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Pipeline;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// The wizard's "Find data for my place": ask for the place in the "Where?" window, then list what is published for it with the data finder (TerrainProviders), and bring the place, the area
/// and any files downloaded back into the wizard's job (QC-4 M-4). It works for any place on Earth; nothing is sent unless Online data is on.
/// </summary>
internal static class FindDataFlow
{
	/// <summary>Runs inside the Terrain command, after the wizard window has closed. <paramref name="job"/> is the wizard's job and receives the result.</summary>
	public static void Run(RhinoDoc doc, Job job)
	{
		Loc.French = Help.French;
		TerraPlugin.Instance.SaveDefaults(job);
		Job before = TerraPlugin.Instance.LoadDefaults();
		PanelPlaceHost host = new PanelPlaceHost();
		PlaceDialog dlg = new PlaceDialog(host);
		if (!dlg.ShowModal(RhinoEtoApp.MainWindow))
		{
			return;
		}
		Job after = TerraPlugin.Instance.LoadDefaults();
		bool movedTo = !string.Equals(before.Place.Position, after.Place.Position, StringComparison.Ordinal);
		if (!PlaceWorkflow.TryReadPosition(after.Place.Position, out _, out _))
		{
			RhinoApp.WriteLine(Loc.T("cmd.prov.noplace"));
			return;
		}
		TerrainProviders.DownloadedPaths.Clear();
		TerrainProviders.Run(doc);
		Job done = TerraPlugin.Instance.LoadDefaults();
		// what the place and the finder decided goes into the wizard's job; the wizard's own area stays unless the place moved
		job.Place = done.Place;
		if (movedTo && done.Aoi != null)
		{
			job.Aoi = done.Aoi;
			job.Document.AoiCurveId = "";
		}
		foreach (string path in TerrainProviders.DownloadedPaths.ToList())
		{
			if (!job.Sources.Any(s => string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase)))
			{
				TerraApi.AddSource(job, path);
			}
		}
	}
}
