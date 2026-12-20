using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// Lists the data published for the place (elevation, LiDAR, buildings, images), finds the tiles that cover the area and downloads them.
/// Online only when "Online data" is on; every file is checked against its published checksum and keeps its credit and licence beside it.
/// </summary>
public sealed class TerrainProviders : TerraCommand
{
	public override string EnglishName => "TerrainProviders";

	private static readonly ProviderKind[] Kinds = PlacePlan.Kinds;

	/// <summary>The files the finder downloaded during this run (the wizard adds them to its job; the defaults never keep file lists).</summary>
	internal static readonly List<string> DownloadedPaths = new List<string>();

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		return Run(doc);
	}

	/// <summary>The finder itself, callable from the wizard's "Find data for my place" as well as from the command.</summary>
	internal static Result Run(RhinoDoc doc)
	{
		Loc.French = Help.French;
		bool french = Loc.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		double lat;
		double lon;
		if (!PlaceWorkflow.TryReadPosition(job.Place.Position, out lat, out lon))
		{
			RhinoApp.WriteLine(Loc.T("cmd.prov.noplace"));
			return Result.Nothing;
		}
		PlaceFix fix = new PlaceFix(lat, lon, PlaceKind.Decimal, job.Place.Text, 1.0);
		PlacePlan plan = PlacePlan.For(fix, job.Place.AreaSide);
		RhinoApp.WriteLine(plan.Describe(french));
		foreach (Msg w in plan.Warnings)
		{
			RhinoApp.WriteLine(w.ToString());
		}
		int kindIndex = 0;
		int providerIndex = 0;
		TileSelection last = null;
		OptionToggle onlineData = new OptionToggle(AnyPlaceSettings.OnlineData, Loc.T("opt.no"), Loc.T("opt.yes"));
		while (true)
		{
			ProviderKind kind = Kinds[kindIndex];
			IReadOnlyList<Provider> list = plan.Providers[kind];
			if (providerIndex >= list.Count)
			{
				providerIndex = 0;
			}
			GetOption go = new GetOption();
			go.SetCommandPrompt(Loc.T("cmd.prov.prompt"));
			go.AcceptNothing(true);
			List<LocalizeStringPair> kindNames = Kinds.Select(k => OptionPair.Of(KindKey(k, false), Loc.T("kind." + KindKey(k, true)))).ToList();
			go.AddOptionList(OptionPair.Of("Kind", Loc.T("opt.kind")), kindNames, kindIndex);
			int optProvider = -1;
			if (list.Count > 0)
			{
				List<LocalizeStringPair> names = list.Select((p, i) => OptionPair.Of("P" + (i + 1).ToString(CultureInfo.InvariantCulture), "P" + (i + 1).ToString(CultureInfo.InvariantCulture))).ToList();
				optProvider = go.AddOptionList(OptionPair.Of("Provider", Loc.T("opt.provider")), names, providerIndex);
			}
			int optFind = go.AddOption(OptionPair.Of("Find", Loc.T("opt.find")));
			int optDownload = go.AddOption(OptionPair.Of("Download", Loc.T("opt.download")));
			int optOpen = go.AddOption(OptionPair.Of("OpenPage", Loc.T("opt.open")));
			go.AddOptionToggle(OptionPair.Of("OnlineData", Loc.T("opt.onlineData")), ref onlineData);
			PrintList(kind, list, providerIndex, french);
			GetResult r = go.Get();
			if (r == GetResult.Nothing || r == GetResult.Cancel)
			{
				break;
			}
			if (r != GetResult.Option)
			{
				continue;
			}
			CommandLineOption chosen = go.Option();
			AnyPlaceSettings.OnlineData = onlineData.CurrentValue;
			if (chosen.EnglishName == "Kind")
			{
				kindIndex = chosen.CurrentListOptionIndex;
				providerIndex = 0;
			}
			else if (chosen.EnglishName == "Provider")
			{
				providerIndex = chosen.CurrentListOptionIndex;
			}
			else if (list.Count == 0)
			{
				continue;
			}
			else if (chosen.EnglishName == "Find")
			{
				Provider p = list[providerIndex];
				last = Find(plan, p, kind, french);
			}
			else if (chosen.EnglishName == "OpenPage")
			{
				string url = list[providerIndex].Homepage;
				RhinoApp.WriteLine(Loc.F("cmd.prov.page", url));
				if (!Ui.Scripted && url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
				{
					Ui.Open(url);
				}
			}
			else if (chosen.EnglishName == "Download")
			{
				Provider p = list[providerIndex];
				if (last == null || last.Provider.Id != p.Id || last.Tiles.Count == 0)
				{
					RhinoApp.WriteLine(Loc.T("cmd.prov.nothing"));
					continue;
				}
				Download(doc, job, fix, p, kind, last, french);
			}
		}
		PlaceWorkflow.SetChosen(job, Kinds[kindIndex], plan.Providers[Kinds[kindIndex]].Count > providerIndex ? plan.Providers[Kinds[kindIndex]][providerIndex].Id : "");
		TerraPlugin.Instance.SaveDefaults(job);
		return Result.Success;
	}

	private static string KindKey(ProviderKind k, bool forLoc)
	{
		switch (k)
		{
		case ProviderKind.Lidar:
			return forLoc ? "lidar" : "Lidar";
		case ProviderKind.Dem:
			return forLoc ? "dem" : "Elevation";
		case ProviderKind.Buildings:
			return forLoc ? "buildings" : "Buildings";
		default:
			return forLoc ? "imagery" : "Images";
		}
	}

	private static void PrintList(ProviderKind kind, IReadOnlyList<Provider> list, int current, bool french)
	{
		RhinoApp.WriteLine(PlacePlan.KindName(kind, french));
		if (list.Count == 0)
		{
			RhinoApp.WriteLine("  " + AnyPlaceMessages.E1043(TileSelector.KindWord(kind), "").ToString());
			return;
		}
		for (int i = 0; i < list.Count; i++)
		{
			Provider p = list[i];
			string name = french && p.NameFr.Length > 0 ? p.NameFr : p.Name;
			RhinoApp.WriteLine((i == current ? " > P" : "   P") + (i + 1).ToString(CultureInfo.InvariantCulture) + "  " + name + (p.ResolutionM > 0 ? " (" + p.ResolutionM.ToString("0.##", CultureInfo.InvariantCulture) + " m)" : "") + "  [" + p.AccessKind + (p.KeyRequired ? Terra.Core.Localization.T("cmd.prov.keyneeded") : "") + "]  " + p.Licence);
		}
		Provider cur = list[Math.Min(current, list.Count - 1)];
		RhinoApp.WriteLine("  " + Loc.F("cmd.prov.credit", cur.Credit));
		RhinoApp.WriteLine("  " + (cur.Checked.Length > 0 ? Loc.F("cmd.prov.checked", cur.Checked) : Loc.T("cmd.prov.unchecked")));
		string note = french && cur.NoteFr.Length > 0 ? cur.NoteFr : cur.Note;
		if (note.Length > 0)
		{
			RhinoApp.WriteLine("  " + note);
		}
	}

	private static TileSelection Find(PlacePlan plan, Provider p, ProviderKind kind, bool french)
	{
		if (p.AccessKind == AccessKind.Portal)
		{
			RhinoApp.WriteLine(Loc.F("cmd.prov.page", p.Homepage));
			if (p.KeyRequired)
			{
				RhinoApp.WriteLine(Loc.T("cmd.prov.key"));
			}
			return null;
		}
		bool onlineNeeded = p.AccessKind == AccessKind.Stac || p.AccessKind == AccessKind.StaticStac || p.AccessKind == AccessKind.Index || p.AccessKind == AccessKind.Tnm;
		if (onlineNeeded && !NetworkGate.IsOpen(NetPurpose.Finder))
		{
			RhinoApp.WriteLine(Loc.T("cmd.prov.offline"));
			return null;
		}
		if (onlineNeeded)
		{
			RhinoApp.WriteLine(Loc.F("cmd.prov.searching", p.Name));
		}
		string cache = SelectionContext.DefaultCacheFolder();
		TileSelection sel;
		using (HttpClientGet http = new HttpClientGet(null, ProviderHosts.RedirectAllowed))
		{
			SelectionContext ctx = new SelectionContext { OnlineAllowed = NetworkGate.IsOpen(NetPurpose.Finder), Http = http, CacheDir = cache };
			sel = RhinoWait.Run((ct, msgs) => TileSelector.SelectAsync(p, plan.Area, ctx, ct, kind));
		}
		foreach (Msg w in sel.Warnings)
		{
			RhinoApp.WriteLine(w.ToString());
		}
		RhinoApp.WriteLine(PlaceWorkflow.DescribeSelection(sel, french));
		foreach (TileRef t in sel.Tiles.Take(12))
		{
			RhinoApp.WriteLine("   " + t.Id + (t.SizeBytes >= 0 ? "  " + (t.SizeBytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB" : "") + (t.Date.Length > 0 ? "  " + t.Date : ""));
		}
		if (sel.Tiles.Count > 12)
		{
			RhinoApp.WriteLine("   ... +" + (sel.Tiles.Count - 12).ToString(CultureInfo.InvariantCulture));
		}
		return sel;
	}

	private static void Download(RhinoDoc doc, Job job, PlaceFix fix, Provider p, ProviderKind kind, TileSelection sel, bool french)
	{
		if (!NetworkGate.IsOpen(NetPurpose.Download))
		{
			RhinoApp.WriteLine(Loc.T("cmd.prov.offline"));
			return;
		}
		(long bytes, int unknown) = sel.Size;
		string size = (bytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB" + (unknown > 0 ? " + ?" : "");
		GetOption confirm = new GetOption();
		confirm.AcceptNothing(true);
		confirm.SetCommandPrompt(Loc.F("cmd.prov.confirm", sel.Tiles.Count.ToString(CultureInfo.InvariantCulture), size, p.Name, p.Credit + " / " + p.Licence + (string.IsNullOrWhiteSpace(p.Checked) ? " " + Credit.NotVerifiedText : ""), string.Join(", ", ProviderHosts.HostsOfUrls(sel.Tiles.Select(t => t.Url)))));
		confirm.AcceptNothing(true);
		int yes = confirm.AddOption(OptionPair.Of("Yes", Loc.T("opt.yes")));
		int no = confirm.AddOption(OptionPair.Of("No", Loc.T("opt.no")));
		if (confirm.Get() != GetResult.Option || confirm.OptionIndex() != yes)
		{
			return;
		}
		string folder = PlaceWorkflow.DataFolder(BuildRunner.OutputFolder(doc), fix, p);
		IReadOnlyList<DownloadOutcome> outcomes;
		using (HttpBlobGet blob = new HttpBlobGet())
		{
			IReadOnlyList<TileRef> tiles = sel.Tiles;
			outcomes = RhinoWait.Run((ct, msgs) =>
			{
				DownloadSettings ds = new DownloadSettings
				{
					OnlineAllowed = NetworkGate.IsOpen(NetPurpose.Download),
					Http = blob,
					Folder = folder,
					OnProgress = pr => msgs.Enqueue(Loc.F("cmd.prov.downloading", pr.Index.ToString(CultureInfo.InvariantCulture), pr.Count.ToString(CultureInfo.InvariantCulture), pr.File))
				};
				return TileDownloader.DownloadAsync(tiles, ds, ct);
			});
		}
		int ok = 0;
		int failed = 0;
		foreach (DownloadOutcome o in outcomes)
		{
			if (o.State == DownloadState.Downloaded || o.State == DownloadState.AlreadyHave)
			{
				ok++;
				DownloadedPaths.Add(o.Path);
				if (!job.Sources.Any(s => string.Equals(s.Path, o.Path, StringComparison.OrdinalIgnoreCase)))
				{
					TerraApi.AddSource(job, o.Path);
				}
			}
			else
			{
				failed++;
				if (o.Problem != null)
				{
					RhinoApp.WriteLine(o.Problem.ToString());
				}
			}
		}
		if (ok > 0)
		{
			// the credit is not stored in the job: every build reads it again from the record beside each downloaded file
			PlaceWorkflow.SetChosen(job, kind, p.Id);
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine(Loc.F("cmd.prov.done", ok.ToString(CultureInfo.InvariantCulture), folder));
		}
		if (failed > 0)
		{
			RhinoApp.WriteLine(Loc.F("cmd.prov.failed", failed.ToString(CultureInfo.InvariantCulture)));
		}
		if (p.Licence.Length > 0)
		{
			RhinoApp.WriteLine(Loc.F("cmd.prov.warn", p.Licence + " " + p.LicenceUrl));
		}
	}
}
