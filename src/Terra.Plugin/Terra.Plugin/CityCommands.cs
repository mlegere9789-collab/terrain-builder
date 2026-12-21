using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.City;
using Terra.Core;
using Terra.IO;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>What a city was built from, kept in the document so that TerrainCityUpdate can read the same sources again.</summary>
public sealed class CityStoredSource
{
	public string Source { get; set; } = "files";

	public List<string> Files { get; set; } = new List<string>();

	public string Crs { get; set; } = "";

	public string Provider { get; set; } = "";

	/// <summary>The area as x,y pairs in the document's model units ("" for all the data).</summary>
	public double[] AreaXy { get; set; } = new double[0];

	public string AreaKind { get; set; } = "whole";

	public const string Key = "Terra.City.Source";

	public static CityStoredSource Load(RhinoDoc doc)
	{
		string text = null;
		try
		{
			text = doc.Strings.GetValue(Key);
		}
		catch (InvalidOperationException)
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		try
		{
			return JsonSerializer.Deserialize<CityStoredSource>(text);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public void Save(RhinoDoc doc)
	{
		DocStateUndo.Remember(doc, "Terrain Builder city", Key);
		doc.Strings.SetString(Key, JsonSerializer.Serialize(this));
	}
}

/// <summary>The pieces the city commands share: option prompts, reading the sources, building on a worker thread and putting the result in the model.</summary>
internal static class CityCommands
{
	public static bool French => Terra.Core.Localization.French;

	public static string Local(CityOpt o)
	{
		return Loc.T(o.LabelKey);
	}

	/// <summary>Adds the options of a list to a GetOption (English names, localised labels) and returns their indices in list order.</summary>
	public static List<int> AddOptions(GetBaseClass g, IReadOnlyList<CityOpt> list)
	{
		return list.Select((CityOpt o) => g.AddOption(OptionPair.Of(o.Name, Local(o)))).ToList();
	}

	/// <summary>Asks for one of a short list (Enter keeps <paramref name="current"/>).</summary>
	public static CityOpt Choose(string promptKey, IReadOnlyList<CityOpt> list, CityOpt current, out bool cancelled)
	{
		cancelled = false;
		GetOption g = new GetOption();
		g.SetCommandPrompt(Loc.T(promptKey));
		g.AcceptNothing(true);
		List<int> ix = AddOptions(g, list);
		GetResult r = g.Get();
		if (r == GetResult.Nothing)
		{
			return current;
		}
		if (r != GetResult.Option)
		{
			cancelled = true;
			return current;
		}
		int pick = ix.IndexOf(g.Option().Index);
		return pick >= 0 ? list[pick] : current;
	}

	/// <summary>Asks for a number (Enter keeps the default).</summary>
	public static bool AskNumber(string promptKey, double def, double min, double max, out double value)
	{
		value = def;
		GetNumber g = new GetNumber();
		g.SetCommandPrompt(Loc.T(promptKey));
		g.SetDefaultNumber(def);
		g.AcceptNothing(true);
		g.SetLowerLimit(min, false);
		g.SetUpperLimit(max, false);
		GetResult r = g.Get();
		if (r == GetResult.Nothing)
		{
			return true;
		}
		if (r != GetResult.Number)
		{
			return false;
		}
		value = g.Number();
		return true;
	}

	/// <summary>Asks for one city object in the model; returns its id or "" when cancelled.</summary>
	public static string PickObject(RhinoDoc doc, out RhinoObject obj)
	{
		obj = null;
		GetObject g = new GetObject
		{
			GeometryFilter = ObjectType.Mesh,
			SubObjectSelect = false
		};
		g.SetCommandPrompt(Loc.T("city.cmd.pickobject"));
		g.AcceptNothing(true);
		g.EnablePreSelect(true, true);
		GetResult r = g.Get();
		if (r != GetResult.Object)
		{
			return "";
		}
		obj = g.Object(0).Object();
		string id = obj == null ? "" : RhinoCity.IdOf(obj);
		if (id.Length == 0)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.notcity"));
		}
		return id;
	}

	public static CityModel RequireModel(RhinoDoc doc)
	{
		CityModel m = RhinoCity.LoadModel(doc);
		if (m == null)
		{
			RhinoApp.WriteLine(Loc.T("city.cmd.nocity"));
		}
		return m;
	}

	/// <summary>Replaces the Rhino objects of the given ids by fresh meshes of the model's objects (undo is the caller's record).</summary>
	public static void Refresh(RhinoDoc doc, CityModel model, IEnumerable<string> ids, bool fromDocument)
	{
		HashSet<string> set = new HashSet<string>(ids, StringComparer.Ordinal);
		CityPlacement pl = RhinoCity.PlacementFor(doc, model, fromDocument);
		List<CityObject> objs = model.Objects.Where((CityObject o) => set.Contains(o.Id)).ToList();
		List<KeyValuePair<CityObject, Mesh>> meshes = RhinoCity.BuildMeshes(model, objs, pl);
		RhinoCity.Remove(doc, set);
		RhinoCity.AddMeshes(doc, meshes, Guid.NewGuid().ToString("N").Substring(0, 8));
	}

	public static bool StoredFromDocument(RhinoDoc doc)
	{
		CityStoredSource s = CityStoredSource.Load(doc);
		return s != null && s.Source == "document";
	}

	public static void PrintMessages(IEnumerable<Msg> messages)
	{
		foreach (Msg m in messages)
		{
			RhinoApp.WriteLine(m.ToString());
		}
	}

	/// <summary>The polygon of a closed curve, sampled finely, in model coordinates.</summary>
	public static double[] CurveXy(Curve c)
	{
		double[] t = c.DivideByCount(96, true);
		if (t == null || t.Length < 3)
		{
			return new double[0];
		}
		List<double> xy = new List<double>();
		foreach (double p in t)
		{
			Point3d q = c.PointAt(p);
			xy.Add(q.X);
			xy.Add(q.Y);
		}
		return xy.ToArray();
	}

	/// <summary>Reads the points of a source into a standalone cloud (worker thread: no Rhino objects).</summary>
	public static CityCloud ReadFiles(IList<string> files, string crsOverride, double[] areaWorldXy, CancellationToken ct, Action<string, int, int> progress, List<Msg> messages, out CityPointBatch batch)
	{
		FilePointProvider prov = new FilePointProvider(files)
		{
			CrsOverride = crsOverride
		};
		CityArea area = new CityArea(-1E15, -1E15, 1E15, 1E15, crsOverride);
		if (areaWorldXy != null && areaWorldXy.Length >= 6)
		{
			area.MinX = double.MaxValue;
			area.MinY = double.MaxValue;
			area.MaxX = double.MinValue;
			area.MaxY = double.MinValue;
			for (int i = 0; i + 1 < areaWorldXy.Length; i += 2)
			{
				area.MinX = Math.Min(area.MinX, areaWorldXy[i]);
				area.MaxX = Math.Max(area.MaxX, areaWorldXy[i]);
				area.MinY = Math.Min(area.MinY, areaWorldXy[i + 1]);
				area.MaxY = Math.Max(area.MaxY, areaWorldXy[i + 1]);
			}
		}
		batch = prov.Fetch(area, new CityFetchOptions { Progress = progress }, ct);
		if (areaWorldXy != null && areaWorldXy.Length >= 6)
		{
			Polygon poly = new Polygon(Enumerable.Range(0, areaWorldXy.Length / 2).Select((int k) => new Pt(areaWorldXy[k * 2], areaWorldXy[k * 2 + 1])).ToArray());
			PointSet inside = new PointSet();
			PointSet src = batch.Points;
			for (int i = 0; i < src.Count; i++)
			{
				if (poly.Contains(src.X[i], src.Y[i]))
				{
					inside.Add(src.X[i], src.Y[i], src.Z[i], src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
				}
			}
			batch.Points = inside;
		}
		return CityPreflight.ToCloud(batch.Points, batch.Crs, batch.VerticalCrs, messages);
	}

	/// <summary>Cheap facts about files: the CRS they name, whether they hold classes, how many points on what area.</summary>
	public static void InspectFiles(CityDialogModel model)
	{
		model.FileCrs = "";
		long points = 0L;
		double x0 = double.MaxValue;
		double y0 = double.MaxValue;
		double x1 = double.MinValue;
		double y1 = double.MinValue;
		ClassSummary classes = new ClassSummary();
		bool bridge = false;
		foreach (string f in model.Files)
		{
			try
			{
				using (PointCloudFile p = PointCloudFile.Open(f))
				{
					points += p.PointCount;
					x0 = Math.Min(x0, p.Bounds.MinX);
					x1 = Math.Max(x1, p.Bounds.MaxX);
					y0 = Math.Min(y0, p.Bounds.MinY);
					y1 = Math.Max(y1, p.Bounds.MaxY);
					string crs = p.Crs;
					if (string.IsNullOrWhiteSpace(crs))
					{
						crs = FilePointProvider.WktOf(p);
					}
					if (string.IsNullOrWhiteSpace(model.FileCrs) && !string.IsNullOrWhiteSpace(crs))
					{
						model.FileCrs = crs;
					}
					PointCensus census = p.Census();
					long[] counts = new long[256];
					for (int c = 0; c < 256; c++)
					{
						counts[c] += census.ByClass[c];
					}
					ClassSummary s = counts.Summarize();
					classes.Total += s.Total;
					classes.Ground += s.Ground;
					classes.Building += s.Building;
					classes.Vegetation += s.Vegetation;
					classes.BridgeDeck += s.BridgeDeck;
					bridge |= counts[LasClass.BridgeDeck] > 0;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is TerraException || ex is InvalidDataException)
			{
				// the file name first, in the language of the run: a bare operating-system message does not say which file
				RhinoApp.WriteLine(Terra.Core.Localization.F("city.cmd.readfail", System.IO.Path.GetFileName(f), ex.Message));
			}
		}
		classes.HasGround = classes.Total > 0 && classes.Ground * 50 >= classes.Total;
		classes.Informative = classes.HasGround && (classes.Building + classes.Vegetation + classes.BridgeDeck) * 200 >= classes.Total;
		if (points == 0L)
		{
			model.Facts = null;
			return;
		}
		string effective = model.EffectiveCrs;
		PreflightResult pre = CityPreflight.Check(effective, "", x0, y0, x1, y1);
		double h2m = pre.HorizontalToMetre;
		model.Facts = new CityFacts
		{
			Points = points,
			AreaM2 = Math.Max(1.0, (x1 - x0) * h2m * (y1 - y0) * h2m),
			Crs = effective,
			Geographic = pre.Geographic,
			HorizontalToMetre = pre.HorizontalToMetre,
			VerticalToMetre = pre.VerticalToMetre,
			Classes = classes,
			HasBridgeClass = bridge,
			CentreLon = (x0 + x1) / 2.0,
			CentreLat = (y0 + y1) / 2.0
		};
	}
}

/// <summary>The dialog's helper: picking an area in the model, choosing files, reading facts.</summary>
internal sealed class CityHost : ICityDialogHost
{
	private readonly RhinoDoc _doc;

	public double[] AreaXy { get; private set; } = new double[0];

	public CityHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	public bool PickArea(CityAreaChoice kind)
	{
		AreaXy = new double[0];
		if (kind == CityAreaChoice.Curve)
		{
			GetObject g = new GetObject
			{
				GeometryFilter = ObjectType.Curve
			};
			g.SetCommandPrompt(Loc.T("city.cmd.outlinepick"));
			g.AcceptNothing(true);
			if (g.Get() != GetResult.Object)
			{
				return false;
			}
			Curve c = g.Object(0).Curve();
			if (c == null || !c.IsClosed)
			{
				return false;
			}
			AreaXy = CityCommands.CurveXy(c);
			return AreaXy.Length >= 6;
		}
		Point3d[] corners;
		if (RhinoGet.GetRectangle(out corners) != Result.Success || corners == null || corners.Length < 4)
		{
			return false;
		}
		AreaXy = corners.Take(4).SelectMany((Point3d p) => new double[2] { p.X, p.Y }).ToArray();
		return true;
	}

	public void Inspect(CityDialogModel model)
	{
		model.DocumentPointObjects = RhinoCity.CountPointSources(_doc);
		if (model.Source == CitySource.Files)
		{
			CityCommands.InspectFiles(model);
		}
		else if (model.Source == CitySource.Document)
		{
			double upm = RhinoCity.UnitsPerMetre(_doc, out bool _);
			List<RhinoObject> objs = RhinoCity.PointSources(_doc, _doc.Objects.GetSelectedObjects(false, false).Concat(RhinoBuilders.AllObjects(_doc)).Distinct().ToList());
			long n = 0L;
			double x0 = double.MaxValue;
			double y0 = double.MaxValue;
			double x1 = double.MinValue;
			double y1 = double.MinValue;
			foreach (RhinoObject o in objs)
			{
				BoundingBox bb = o.Geometry.GetBoundingBox(true);
				x0 = Math.Min(x0, bb.Min.X);
				y0 = Math.Min(y0, bb.Min.Y);
				x1 = Math.Max(x1, bb.Max.X);
				y1 = Math.Max(y1, bb.Max.Y);
				n += o.Geometry is PointCloud pc ? pc.Count : (o.Geometry is Mesh m ? m.Vertices.Count : 1);
			}
			model.Facts = new CityFacts
			{
				Points = n,
				AreaM2 = Math.Max(1.0, (x1 - x0) * (y1 - y0) / (upm * upm)),
				Crs = "",
				Classes = new ClassSummary()
			};
		}
	}

	public IReadOnlyList<string> ChooseFiles()
	{
		Eto.Forms.OpenFileDialog d = new Eto.Forms.OpenFileDialog
		{
			Title = Loc.T("city.cmd.pickfile"),
			MultiSelect = true
		};
		d.Filters.Add(new Eto.Forms.FileFilter("LAS / LAZ / COPC", ".las", ".laz"));
		d.Filters.Add(new Eto.Forms.FileFilter("*", ".*"));
		return d.ShowDialog(RhinoEtoApp.MainWindow) == Eto.Forms.DialogResult.Ok ? d.Filenames.ToList() : new List<string>();
	}
}
