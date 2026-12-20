using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.City;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Reads the same sources again and changes only what changed: new or changed buildings are made again, the rest is left alone.</summary>
public sealed class TerrainCityUpdate : TerraCommand
{
	public override string EnglishName => "TerrainCityUpdate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		CityModel old = CityCommands.RequireModel(doc);
		if (old == null)
		{
			return Result.Failure;
		}
		CityStoredSource src = CityStoredSource.Load(doc);
		if (src == null)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.memberless"));
			return Result.Failure;
		}
		Job job = TerraPlugin.Instance.LoadDefaults();
		CityOptions opt = CityDialogModel.Clone(job.City);
		opt.Enabled = true;
		CityOpt keep = CityCommands.Choose("city.cmd.keepedits", CityCommandOptions.YesNo, CityCommandOptions.YesNo[opt.KeepEdits ? 0 : 1], out bool cancelled);
		if (cancelled)
		{
			return Result.Cancel;
		}
		opt.KeepEdits = keep.Name == "Yes";
		bool fromDoc = src.Source == "document";
		double upm = RhinoCity.UnitsPerMetre(doc, out bool _);
		CityCloud docCloud = null;
		if (fromDoc)
		{
			List<RhinoObject> sources = RhinoCity.PointSources(doc, RhinoBuilders.AllObjects(doc));
			if (sources.Count == 0)
			{
				RhinoApp.WriteLine(Loc.T("city.cmd.nopoints"));
				return Result.Failure;
			}
			docCloud = RhinoCity.CloudFromObjects(doc, sources, out bool _);
		}
		CityPlacement probe = RhinoCity.PlacementFor(doc, old, fromDoc);
		double[] areaWorld = src.AreaXy.Length >= 6 ? src.AreaXy.Select((double v, int i) => v / upm).ToArray() : null;
		if (areaWorld != null && probe.How == CityPlacement.Mode.OnTerrain && probe.Transform != null)
		{
			areaWorld = new double[src.AreaXy.Length];
			for (int i = 0; i + 1 < src.AreaXy.Length; i += 2)
			{
				var inv = probe.Transform.Invert(src.AreaXy[i], src.AreaXy[i + 1], 0.0);
				areaWorld[i] = inv.Item1;
				areaWorld[i + 1] = inv.Item2;
			}
		}
		List<string> files = src.Files;
		string crs = src.Crs;
		ICityPointProvider provider = src.Source == "provider" ? CityProviderRegistry.Find(src.Provider) : null;
		if (src.Source == "provider" && provider == null)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.memberless"));
			return Result.Failure;
		}
		CityResult result;
		try
		{
			result = NativeStage.Run(Loc.T("city.cmd.working"), delegate(WorkContext ctx)
			{
				List<Msg> pre = new List<Msg>();
				CityCloud cloud = docCloud;
				if (provider != null)
				{
					if (provider.NeedsNetwork && !opt.OnlineConsent)
					{
						throw new TerraException(CityMessages.NoPoints("the provider " + provider.Id + " needs the network, which was not allowed"));
					}
					CityArea area = new CityArea(double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, crs);
					for (int i = 0; areaWorld != null && i + 1 < areaWorld.Length; i += 2)
					{
						area.MinX = Math.Min(area.MinX, areaWorld[i]);
						area.MaxX = Math.Max(area.MaxX, areaWorld[i]);
						area.MinY = Math.Min(area.MinY, areaWorld[i + 1]);
						area.MaxY = Math.Max(area.MaxY, areaWorld[i + 1]);
					}
					CityPointBatch fetched = provider.Fetch(area, new CityFetchOptions { OnlineConsent = opt.OnlineConsent, Progress = (string s2, int d, int t) => ctx.Step(Loc.T(s2), d, t) }, ctx.Token);
					cloud = CityPreflight.ToCloud(fetched.Points, fetched.Crs, fetched.VerticalCrs, pre);
				}
				if (cloud == null)
				{
					cloud = CityCommands.ReadFiles(files, crs, areaWorld, ctx.Token, (string s, int d, int t) => ctx.Step(Loc.T(s), d, t), pre, out CityPointBatch _);
				}
				CityRequest req = new CityRequest
				{
					Cloud = cloud,
					Options = opt,
					Name = old.Name,
					Credit = old.Credit,
					Licence = old.Licence,
					Progress = delegate(CityProgress p)
					{
						ctx.Step(Loc.T(p.Step), p.Done, p.Total);
					},
					Cancelled = () => ctx.IsCancelled
				};
				CityResult r = CityBuilder.Update(req, old);
				r.Messages.InsertRange(0, pre);
				return r;
			});
		}
		catch (OperationCanceledException)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.cancelled"));
			return Result.Cancel;
		}
		CityModel now = result.Model;
		Dictionary<string, CityObject> before = old.Objects.ToDictionary((CityObject o) => o.Id, StringComparer.Ordinal);
		HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);
		HashSet<string> removed = new HashSet<string>(before.Keys, StringComparer.Ordinal);
		int added = 0;
		foreach (CityObject o in now.Objects)
		{
			removed.Remove(o.Id);
			if (!before.TryGetValue(o.Id, out CityObject prev))
			{
				changed.Add(o.Id);
				added++;
			}
			else if (CityModelIo.ToJson(new CityModel { Objects = new List<CityObject> { prev } }) != CityModelIo.ToJson(new CityModel { Objects = new List<CityObject> { o } }))
			{
				changed.Add(o.Id);
			}
		}
		CityPlacement pl = RhinoCity.PlacementFor(doc, now, fromDoc);
		List<KeyValuePair<CityObject, Mesh>> meshes = NativeStage.Run(Loc.T("city.step.rhino"), (WorkContext ctx) => RhinoCity.BuildMeshes(now, now.Objects.Where((CityObject o) => changed.Contains(o.Id)).ToList(), pl, (int n) => ctx.Step(Loc.T("city.step.rhino"), n, changed.Count)));
		uint undo = doc.BeginUndoRecord(Terra.Core.Localization.T("cmd.undo.cityUpdate"));
		try
		{
			RhinoCity.Remove(doc, new HashSet<string>(changed.Concat(removed), StringComparer.Ordinal));
			RhinoCity.AddMeshes(doc, meshes, Guid.NewGuid().ToString("N").Substring(0, 8));
			RhinoCity.SaveModel(doc, now);
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		RhinoApp.WriteLine(Loc.F("city.cmd.replaced", changed.Count - added, added, removed.Count));
		CityCommands.PrintMessages(result.Messages);
		doc.Views.Redraw();
		return Result.Success;
	}
}
