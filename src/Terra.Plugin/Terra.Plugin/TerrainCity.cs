using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.UI;
using Terra.City;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Builds the city (buildings, sheds, towers, walls, fences, bridges) from LiDAR points and adds it to the model.</summary>
public sealed class TerrainCity : TerraCommand
{
	public override string EnglishName => "TerrainCity";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Job job = TerraPlugin.Instance.LoadDefaults();
		CityDialogModel model = new CityDialogModel(job.City);
		CityHost host = new CityHost(doc);
		model.DocumentPointObjects = RhinoCity.CountPointSources(doc);
		model.LoadProviders();
		foreach (string suggestion in CrsSuggestionsFor(doc, job))
		{
			model.CrsSuggestions.Add(suggestion);
		}
		if (doc.Objects.GetSelectedObjects(false, false).Any((RhinoObject o) => RhinoCity.PointSources(doc, new RhinoObject[1] { o }).Count > 0))
		{
			model.SourceId = "document";
		}
		if (mode == RunMode.Interactive)
		{
			CityDialog dlg = new CityDialog(model, job, host);
			if (!dlg.ShowModal(RhinoEtoApp.MainWindow))
			{
				return Result.Cancel;
			}
		}
		else if (!AskScripted(model, host, doc))
		{
			return Result.Cancel;
		}
		return RunBuild(doc, model, host, job);
	}

	/// <summary>The systems offered for a file without one: the one already named for the model, then the UTM zone of the place or of the document's Earth anchor point.</summary>
	private static IEnumerable<string> CrsSuggestionsFor(RhinoDoc doc, Job job)
	{
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(job.Place.Crs))
		{
			list.Add(job.Place.Crs.Trim());
		}
		double lat = double.NaN;
		double lon = double.NaN;
		if (Terra.Geodesy.LocationParser.TryParse(job.Place.Position ?? "", out Terra.Geodesy.LocationFix fix, out string _, ""))
		{
			lat = fix.Lat;
			lon = fix.Lon;
		}
		else if (doc.EarthAnchorPoint.EarthBasepointLatitude != 0.0 || doc.EarthAnchorPoint.EarthBasepointLongitude != 0.0)
		{
			lat = doc.EarthAnchorPoint.EarthBasepointLatitude;
			lon = doc.EarthAnchorPoint.EarthBasepointLongitude;
		}
		if (!double.IsNaN(lat))
		{
			string utm = Terra.Geodesy.LocationParser.AutoUtmId(lat, lon);
			if (!list.Contains(utm))
			{
				list.Add(utm);
			}
		}
		return list;
	}

	/// <summary>The command-line form: source, detail, then the files.</summary>
	private static bool AskScripted(CityDialogModel model, CityHost host, RhinoDoc doc)
	{
		bool cancelled;
		CityOpt src = CityCommands.Choose("city.cmd.source", CityCommandOptions.Sources, CityCommandOptions.Sources[model.Source == CitySource.Document ? 1 : 0], out cancelled);
		if (cancelled)
		{
			return false;
		}
		model.SourceId = src.Name == "Document" ? "document" : "files";
		CityOpt det = CityCommands.Choose("city.cmd.detail", CityCommandOptions.Details, CityCommandOptions.Details[model.Options.Lod == CityLod.Lod1 ? 0 : 1], out cancelled);
		if (cancelled)
		{
			return false;
		}
		model.DetailId = det.Name == "Blocks" ? "blocks" : "roofs";
		if (model.Source == CitySource.Files)
		{
			string path = Ui.OpenPath(Loc.T("city.cmd.pickfile"), "LAS, LAZ|*.las;*.laz|*|*.*");
			if (string.IsNullOrEmpty(path))
			{
				return false;
			}
			model.Files.Add(path);
			CityCommands.InspectFiles(model);
			if (string.IsNullOrWhiteSpace(model.FileCrs))
			{
				Rhino.Input.Custom.GetString g = new Rhino.Input.Custom.GetString();
				g.AcceptNothing(true);
				g.SetCommandPrompt(Loc.T("city.cmd.crs"));
				if (g.Get() != Rhino.Input.GetResult.String)
				{
					return false;
				}
				model.CrsText = g.StringResult().Trim();
			}
		}
		else
		{
			host.Inspect(model);
		}
		model.Refresh();
		model.Confirm();
		return true;
	}

	private static Result RunBuild(RhinoDoc doc, CityDialogModel model, CityHost host, Job job)
	{
		bool fromDoc = model.Source == CitySource.Document;
		if (!model.CanBuild(out string reason) && model.Advice != null)
		{
			RhinoApp.WriteLine(Loc.T(reason));
			CityCommands.PrintMessages(model.Advice.Items.Where((AdviceItem a) => a.Severity == Severity.Block).Select((AdviceItem a) => new Msg(a.Code, Severity.Block, a.ToString(), "", "")));
			return Result.Failure;
		}
		CityOptions opt = model.Options;
		opt.Enabled = true;
		double upm = RhinoCity.UnitsPerMetre(doc, out bool assumed);
		if (assumed)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.assumed"));
		}
		CityCloud docCloud = null;
		string crs = model.EffectiveCrs;
		CityPlacement probe = RhinoCity.PlacementFor(doc, new CityModel { Crs = crs }, fromDoc);
		double[] areaWorld = null;
		if (host.AreaXy.Length >= 6)
		{
			areaWorld = ToWorldXy(host.AreaXy, probe, fromDoc, upm);
		}
		if (fromDoc)
		{
			List<RhinoObject> sources = RhinoCity.PointSources(doc, doc.Objects.GetSelectedObjects(false, false).Count() > 0 ? doc.Objects.GetSelectedObjects(false, false) : RhinoBuilders.AllObjects(doc));
			if (sources.Count == 0)
			{
				RhinoApp.WriteLine(Loc.T("city.cmd.nopoints"));
				return Result.Failure;
			}
			docCloud = RhinoCity.CloudFromObjects(doc, sources, out bool _);
			if (areaWorld != null)
			{
				Polygon poly = new Polygon(Enumerable.Range(0, areaWorld.Length / 2).Select((int k) => new Pt(areaWorld[k * 2], areaWorld[k * 2 + 1])).ToArray());
				docCloud = FilterCloud(docCloud, poly);
			}
		}
		List<string> files = model.Files.ToList();
		string crsOverride = model.CrsText;
		string name = string.IsNullOrEmpty(doc.Name) ? "City" : System.IO.Path.GetFileNameWithoutExtension(doc.Name);
		CityCloud ownCloud = docCloud;
		ICityPointProvider provider = model.Source == CitySource.Provider ? CityProviderRegistry.Find(model.ProviderId) : null;
		CityArea providerArea = null;
		if (provider != null && areaWorld != null)
		{
			providerArea = new CityArea(double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, crs);
			for (int i = 0; i + 1 < areaWorld.Length; i += 2)
			{
				providerArea.MinX = Math.Min(providerArea.MinX, areaWorld[i]);
				providerArea.MaxX = Math.Max(providerArea.MaxX, areaWorld[i]);
				providerArea.MinY = Math.Min(providerArea.MinY, areaWorld[i + 1]);
				providerArea.MaxY = Math.Max(providerArea.MaxY, areaWorld[i + 1]);
			}
		}
		else if (model.Source == CitySource.Provider)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.noaoi"));
			return Result.Failure;
		}
		CityResult result;
		try
		{
			result = NativeStage.Run(Loc.T("city.cmd.working"), delegate(WorkContext ctx)
			{
				List<Msg> pre = new List<Msg>();
				CityCloud cloud = ownCloud;
				CityPointBatch batch = null;
				if (provider != null)
				{
					CityRequest template = new CityRequest
					{
						Name = name,
						Progress = delegate(CityProgress p)
						{
							ctx.Step(Loc.T(p.Step), p.Done, p.Total);
						},
						Cancelled = () => ctx.IsCancelled
					};
					return CityRunner.Run(provider, providerArea, opt, null, template, ctx.Token);
				}
				if (cloud == null)
				{
					cloud = CityCommands.ReadFiles(files, crsOverride, areaWorld, ctx.Token, (string s, int d, int t) => ctx.Step(Loc.T(s), d, t), pre, out batch);
				}
				CityRequest req = new CityRequest
				{
					Cloud = cloud,
					Options = opt,
					Name = name,
					Credit = batch?.Credit ?? "",
					Licence = batch?.Licence ?? "",
					Progress = delegate(CityProgress p)
					{
						ctx.Step(Loc.T(p.Step), p.Done, p.Total);
					},
					Cancelled = () => ctx.IsCancelled
				};
				CityFacts facts = null;
				_ = facts;
				CityResult r = CityBuilder.Build(req);
				r.Messages.InsertRange(0, pre);
				return r;
			});
		}
		catch (OperationCanceledException)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.cancelled"));
			return Result.Cancel;
		}
		CityModel city = result.Model;
		CityPlacement pl = RhinoCity.PlacementFor(doc, city, fromDoc);
		List<KeyValuePair<CityObject, Mesh>> meshes = NativeStage.Run(Loc.T("city.step.rhino"), (WorkContext ctx) => RhinoCity.BuildMeshes(city, city.Objects, pl, (int n) => ctx.Step(Loc.T("city.step.rhino"), n, city.Objects.Count)));
		uint undo = doc.BeginUndoRecord("Terrain city");
		try
		{
			RhinoCity.Remove(doc, new HashSet<string>(RhinoCity.CityObjects(doc).Select((RhinoObject o) => RhinoCity.IdOf(o)), StringComparer.Ordinal));
			List<Guid> ids = RhinoCity.AddMeshes(doc, meshes, Guid.NewGuid().ToString("N").Substring(0, 8));
			RhinoCity.SaveModel(doc, city);
			new CityStoredSource
			{
				Source = fromDoc ? "document" : (model.Source == CitySource.Provider ? "provider" : "files"),
				Provider = model.ProviderId,
				Files = files,
				Crs = crs,
				AreaXy = host.AreaXy,
				AreaKind = model.AreaId
			}.Save(doc);
			RhinoApp.WriteLine(Loc.F("city.cmd.added", ids.Count));
		}
		finally
		{
			doc.EndUndoRecord(undo);
		}
		job.City = opt;
		TerraPlugin.Instance.SaveDefaults(job);
		doc.Views.Redraw();
		CityCommands.PrintMessages(result.Messages);
		RhinoApp.WriteLine(CityReportText.Render(result, CityCommands.French));
		if (model.ExportFormat != "none")
		{
			TerrainCityExport.ExportModel(city, model.ExportFormat, null);
		}
		return Result.Success;
	}

	/// <summary>Model coordinates of an area to the coordinates of the points (metres of the points' CRS, or document metres).</summary>
	private static double[] ToWorldXy(double[] xy, CityPlacement pl, bool fromDoc, double upm)
	{
		double[] w = new double[xy.Length];
		for (int i = 0; i + 1 < xy.Length; i += 2)
		{
			if (pl.How == CityPlacement.Mode.OnTerrain && pl.Transform != null)
			{
				var inv = pl.Transform.Invert(xy[i], xy[i + 1], 0.0);
				w[i] = inv.Item1;
				w[i + 1] = inv.Item2;
			}
			else
			{
				w[i] = xy[i] / upm;
				w[i + 1] = xy[i + 1] / upm;
			}
		}
		return w;
	}

	private static CityCloud FilterCloud(CityCloud c, Polygon worldMetres)
	{
		CityCloud o = c.Empty();
		for (int i = 0; i < c.Count; i++)
		{
			if (worldMetres.Contains(c.X[i] + c.OriginX, c.Y[i] + c.OriginY))
			{
				o.Add(c.X[i], c.Y[i], c.Z[i], c.Class[i], c.ReturnNumber[i], c.NumberOfReturns[i], c.Intensity[i]);
			}
		}
		return o;
	}
}
