using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Figures;
using Terra.Flora;
using Terra.Intent;
using Terra.Materials;
using Terra.RhinoFlora;
using Terra.RhinoSun;
using Terra.Sun;

namespace Terra.RhinoBuild;

/// <summary>
/// Reads the Rhino document into the plain facts the language layer works on (compile-only shell: every decision is made by Terra.Intent).
/// Lengths leave here in metres, converted with RhinoUnits.
/// </summary>
public static class RhinoIntentScene
{
	private const int MaxItems = 800;

	public static IntentContext Read(RhinoDoc doc, Lang lang)
	{
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		IntentContext ctx = new IntentContext { Lang = lang, Today = DateTime.Today, UnitsPerMetre = 1.0 / upm };
		try
		{
			SunSite site = SunSiteResolver.Resolve(RhinoSunSite.Read(doc, new SunOptions()));
			if (site != null && site.Ok && site.Observer != null)
			{
				ctx.Latitude = site.Observer.Latitude;
				ctx.Longitude = site.Observer.Longitude;
				ctx.SiteName = "";
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException || ex is TerraException)
		{
			ctx.Latitude = double.NaN;
			ctx.Longitude = double.NaN;
		}
		HashSet<Guid> seen = new HashSet<Guid>();
		List<RhinoObject> selected = doc.Objects.GetSelectedObjects(false, false).ToList();
		HashSet<int> layers = new HashSet<int>(selected.Select(o => o.Attributes.LayerIndex));
		HashSet<int> groups = new HashSet<int>(selected.SelectMany(o => o.Attributes.GetGroupList() ?? new int[0]));
		foreach (RhinoObject o in selected)
		{
			Add(doc, ctx, o, true, upm, seen);
		}
		// the objects around the selection that could be its peers: same layer or same group
		ObjectEnumeratorSettings es = new ObjectEnumeratorSettings { HiddenObjects = false, LockedObjects = true, DeletedObjects = false, NormalObjects = true };
		foreach (RhinoObject o in doc.Objects.GetObjectList(es))
		{
			if (ctx.Scene.Count >= MaxItems)
			{
				break;
			}
			if (seen.Contains(o.Id))
			{
				continue;
			}
			bool sameLayer = layers.Contains(o.Attributes.LayerIndex);
			bool sameGroup = (o.Attributes.GetGroupList() ?? new int[0]).Any(g => groups.Contains(g));
			if (sameLayer || sameGroup)
			{
				Add(doc, ctx, o, false, upm, seen);
			}
		}
		return ctx;
	}

	private static void Add(RhinoDoc doc, IntentContext ctx, RhinoObject o, bool selected, double upm, HashSet<Guid> seen)
	{
		if (!seen.Add(o.Id) || o.IsDeleted)
		{
			return;
		}
		SceneItem item = new SceneItem { Id = o.Id.ToString(), Name = o.Attributes.Name ?? "", Selected = selected };
		try
		{
			item.Layer = doc.Layers[o.Attributes.LayerIndex].FullPath;
		}
		catch (ArgumentOutOfRangeException)
		{
			item.Layer = "";
		}
		int[] groupList = o.Attributes.GetGroupList();
		item.GroupId = groupList != null && groupList.Length > 0 ? "g" + groupList[0].ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
		BoundingBox bb = o.Geometry.GetBoundingBox(true);
		if (bb.IsValid)
		{
			Point3d c = bb.Center;
			item.X = c.X / upm;
			item.Y = c.Y / upm;
			item.Z = c.Z / upm;
			item.HeightM = (bb.Max.Z - bb.Min.Z) / upm;
		}
		Classify(o, item);
		if (item.Kind == SceneKind.Part || item.Kind == SceneKind.Other || item.Kind == SceneKind.Wall || item.Kind == SceneKind.Unknown)
		{
			item.Outline = PlanPoints(o.Geometry, upm);
		}
		ctx.Scene.Add(item);
	}

	private static void Classify(RhinoObject o, SceneItem item)
	{
		try
		{
			if (o is InstanceObject)
			{
				FigureKind k = RhinoFigures.ReadStamp(o, out FigurePersonOptions person, out FigureAnimalOptions animal, out FigureDetail detail);
				item.Kind = k == FigureKind.Person ? SceneKind.Person : k == FigureKind.Animal ? SceneKind.Animal : SceneKind.Crowd;
				item.Person = person;
				return;
			}
		}
		catch (TerraException)
		{
		}
		if (FloraObjects.IsFlora(o))
		{
			FloraRecord rec = FloraObjects.Read(o);
			item.Kind = rec != null && rec.Kind == FloraKind.Lawn ? SceneKind.Lawn : SceneKind.Tree;
			return;
		}
		if (RhinoCity.IdOf(o).Length > 0)
		{
			item.Kind = SceneKind.Building;
			return;
		}
		string label = (item.Name + " " + item.Layer).ToLowerInvariant();
		SurfaceUse use = MaterialSearch.UseFromName(label);
		switch (use)
		{
		case SurfaceUse.Wall:
			item.Kind = SceneKind.Wall;
			return;
		case SurfaceUse.Roof:
			item.Kind = SceneKind.Roof;
			return;
		case SurfaceUse.Ground:
		case SurfaceUse.Floor:
			item.Kind = SceneKind.Ground;
			return;
		case SurfaceUse.Water:
			item.Kind = SceneKind.Water;
			return;
		case SurfaceUse.Glass:
			item.Kind = SceneKind.Glass;
			return;
		}
		bool fence = label.Contains("fence") || label.Contains("clot") || label.Contains("rail") || label.Contains("post") || label.Contains("panel") || label.Contains("panneau") || label.Contains("poteau") || label.Contains("barri");
		item.Kind = fence ? SceneKind.Part : SceneKind.Other;
	}

	/// <summary>Plan points (metres) that outline the object: vertices of a mesh or brep, control points of a curve, else the corners of its box.</summary>
	public static List<double[]> PlanPoints(GeometryBase g, double upm)
	{
		List<double[]> pts = new List<double[]>();
		void Add(Point3d p)
		{
			pts.Add(new[] { p.X / upm, p.Y / upm });
		}
		Mesh mesh = g as Mesh;
		Brep brep = g as Brep;
		Extrusion ext = g as Extrusion;
		if (ext != null)
		{
			brep = ext.ToBrep();
		}
		if (mesh != null)
		{
			int step = Math.Max(1, mesh.Vertices.Count / 2000);
			for (int i = 0; i < mesh.Vertices.Count; i += step)
			{
				Add(mesh.Vertices[i]);
			}
		}
		else if (brep != null)
		{
			foreach (BrepVertex v in brep.Vertices)
			{
				Add(v.Location);
			}
		}
		else if (g is Curve curve)
		{
			NurbsCurve nc = curve.ToNurbsCurve();
			if (nc != null)
			{
				for (int i = 0; i < nc.Points.Count; i++)
				{
					Add(nc.Points[i].Location);
				}
			}
		}
		if (pts.Count < 3)
		{
			BoundingBox bb = g.GetBoundingBox(true);
			if (bb.IsValid)
			{
				foreach (Point3d p in bb.GetCorners())
				{
					Add(p);
				}
			}
		}
		return pts;
	}
}

/// <summary>Turns, moves and scales selected objects. Distances come in metres and are converted with RhinoUnits.</summary>
public sealed class RhinoGeometryHost : IGeometryIntentHost
{
	private readonly RhinoDoc _doc;

	public RhinoGeometryHost(RhinoDoc doc)
	{
		_doc = doc;
	}

	private double Upm => RhinoUnits.ModelUnitsPerMetre(_doc);

	private List<RhinoObject> Selected()
	{
		return _doc.Objects.GetSelectedObjects(false, false).Where(o => !o.IsLocked && !o.IsDeleted).ToList();
	}

	public bool RotateAbout(string objectId, double angleDeg, double pivotX, double pivotY)
	{
		if (!Guid.TryParse(objectId, out Guid id))
		{
			return false;
		}
		RhinoObject o = _doc.Objects.FindId(id);
		if (o == null || o.IsLocked)
		{
			return false;
		}
		BoundingBox bb = o.Geometry.GetBoundingBox(true);
		Point3d pivot = new Point3d(pivotX * Upm, pivotY * Upm, bb.IsValid ? bb.Center.Z : 0.0);
		Transform x = Transform.Rotation(RhinoMath.ToRadians(angleDeg), Vector3d.ZAxis, pivot);
		return _doc.Objects.Transform(id, x, true) != Guid.Empty;
	}

	public int RotateSelection(double angleDeg)
	{
		int n = 0;
		foreach (RhinoObject o in Selected())
		{
			BoundingBox bb = o.Geometry.GetBoundingBox(true);
			if (!bb.IsValid)
			{
				continue;
			}
			Transform x = Transform.Rotation(RhinoMath.ToRadians(angleDeg), Vector3d.ZAxis, bb.Center);
			if (_doc.Objects.Transform(o.Id, x, true) != Guid.Empty)
			{
				n++;
			}
		}
		_doc.Views.Redraw();
		return n;
	}

	public int MoveSelection(double dx, double dy, double dz)
	{
		int n = 0;
		Transform x = Transform.Translation(new Vector3d(dx * Upm, dy * Upm, dz * Upm));
		foreach (RhinoObject o in Selected())
		{
			if (_doc.Objects.Transform(o.Id, x, true) != Guid.Empty)
			{
				n++;
			}
		}
		_doc.Views.Redraw();
		return n;
	}

	public int ScaleSelection(double factor)
	{
		int n = 0;
		foreach (RhinoObject o in Selected())
		{
			BoundingBox bb = o.Geometry.GetBoundingBox(true);
			if (!bb.IsValid)
			{
				continue;
			}
			Transform x = Transform.Scale(bb.Center, factor);
			if (_doc.Objects.Transform(o.Id, x, true) != Guid.Empty)
			{
				n++;
			}
		}
		_doc.Views.Redraw();
		return n;
	}
}
