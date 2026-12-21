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
	/// <returns>False when the person pressed Exit (the wizard then ends too); true otherwise (the wizard opens again).</returns>
	public static bool Run(RhinoDoc doc, Job job)
	{
		Loc.French = Help.French;
		TerraPlugin.Instance.SaveDefaults(job);
		Job before = TerraPlugin.Instance.LoadDefaults();
		DialogHost host = new DialogHost(new PanelPlaceHost());
		PlaceDialog dlg = new PlaceDialog(host);
		// the "Find data..." button of the box inside this window closes it; the finder below is what that button asks for (a command cannot be started from inside a running command)
		host.CloseDialog = delegate
		{
			dlg.Close(PlaceDialog.Go);
		};
		string left = dlg.ShowModal(RhinoEtoApp.MainWindow);
		if (left != PlaceDialog.Go)
		{
			return !DialogNav.EndsTool(left);
		}
		Job after = TerraPlugin.Instance.LoadDefaults();
		bool movedTo = !string.Equals(before.Place.Position, after.Place.Position, StringComparison.Ordinal);
		if (!PlaceWorkflow.TryReadPosition(after.Place.Position, out _, out _))
		{
			RhinoApp.WriteLine(Loc.T("cmd.prov.noplace"));
			return true;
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
		return true;
	}

	/// <summary>The settings and the job of the panel's "Where?" box, with one difference: the button that runs TerrainProviders closes the window, because the finder is run by the flow right after it.</summary>
	private sealed class DialogHost : IPlaceHost
	{
		private readonly PanelPlaceHost _inner;

		public Action CloseDialog { get; set; }

		public DialogHost(PanelPlaceHost inner)
		{
			_inner = inner;
		}

		public bool OnlineSearch { get => _inner.OnlineSearch; set => _inner.OnlineSearch = value; }

		public bool OnlineData { get => _inner.OnlineData; set => _inner.OnlineData = value; }

		public string KnownCrs => _inner.KnownCrs;

		public double AreaSide { get => _inner.AreaSide; set => _inner.AreaSide = value; }

		public string LastText => _inner.LastText;

		public bool FirstRunHintPending => _inner.FirstRunHintPending;

		public void FirstRunHintShown()
		{
			_inner.FirstRunHintShown();
		}

		public PlaceArea UsePlace(PlaceFix fix, string typed, double side, bool autoZone)
		{
			return _inner.UsePlace(fix, typed, side, autoZone);
		}

		public void RunCommand(string command)
		{
			CloseDialog?.Invoke();
		}
	}
}
