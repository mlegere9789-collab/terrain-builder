using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.City;
using Terra.Core;

namespace Terra.RhinoBuild;

/// <summary>
/// The Rhino side of the city module: reads points from the document, puts the city into it as meshes on layers with user strings,
/// and stores the model so that edits and updates can find it again. Every decision (placement, units, layer names, what to replace)
/// is made by the headless helpers in Terra.City; this file only talks to RhinoCommon.
/// </summary>
public static class RhinoCity
{
	public static bool French => Localization.French;

	public static double UnitsPerMetre(RhinoDoc doc, out bool assumed)
	{
		if (doc.ModelUnitSystem == UnitSystem.CustomUnits)
		{
			return RhinoUnits.UnitsPerMetre(doc, out assumed);
		}
		return CityUnitTable.ModelUnitsPerMetre(doc.ModelUnitSystem.ToString(), out assumed);
	}

	/// <summary>The id of the city object an object stands for ("" when it is not a city object).</summary>
	public static string IdOf(RhinoObject o)
	{
		return o.Attributes.GetUserString(CityKeys.ObjectId) ?? "";
	}

	public static List<RhinoObject> CityObjects(RhinoDoc doc)
	{
		return RhinoBuilders.AllObjects(doc).Where((RhinoObject o) => IdOf(o).Length > 0).ToList();
	}

	/// <summary>Point cloud, point and mesh objects of the document that can serve as a source of points.</summary>
	public static List<RhinoObject> PointSources(RhinoDoc doc, IEnumerable<RhinoObject> selection)
	{
		return selection.Where((RhinoObject o) => IdOf(o).Length == 0 && (o.ObjectType == ObjectType.PointSet || o.ObjectType == ObjectType.Point || o.ObjectType == ObjectType.Mesh)).ToList();
	}

	public static int CountPointSources(RhinoDoc doc)
	{
		return PointSources(doc, RhinoBuilders.AllObjects(doc)).Count;
	}

	/// <summary>
	/// Copies the coordinates of the chosen objects into a standalone cloud (metres, as the document says), so that the worker thread
	/// never touches a Rhino object. Points of meshes are their vertices and carry no class.
	/// </summary>
	public static CityCloud CloudFromObjects(RhinoDoc doc, IEnumerable<RhinoObject> objects, out bool assumedUnits)
	{
		double upm = UnitsPerMetre(doc, out assumedUnits);
		PointSet ps = new PointSet();
		foreach (RhinoObject o in objects)
		{
			Point3d[] pts = null;
			if (o.Geometry is PointCloud cloud)
			{
				pts = cloud.GetPoints();
			}
			else if (o.Geometry is Rhino.Geometry.Point pt)
			{
				pts = new Point3d[1] { pt.Location };
			}
			else if (o.Geometry is Mesh mesh)
			{
				pts = new Point3d[mesh.Vertices.Count];
				for (int i = 0; i < pts.Length; i++)
				{
					pts[i] = new Point3d(mesh.Vertices[i]);
				}
			}
			if (pts == null)
			{
				continue;
			}
			foreach (Point3d p in pts)
			{
				ps.Add(p.X / upm, p.Y / upm, p.Z / upm, LasClass.Unclassified, 1, 1, 0);
			}
		}
		CityCloud c = CityCloud.FromPointSet(ps, 1.0, 1.0, "");
		c.HorizontalToMetre = 1.0;
		c.VerticalToMetre = 1.0;
		return c;
	}

	public static string DocumentCrs(RhinoDoc doc)
	{
		try
		{
			return doc.Strings.GetValue("Terra.SourceCrs") ?? "";
		}
		catch (InvalidOperationException)
		{
			return "";
		}
	}

	/// <summary>Converts one city object to a Rhino mesh: roofs and walls with their own vertex colours, in model units.</summary>
	public static Mesh ToMesh(CityModel model, CityObject o, CityPlacement placement)
	{
		CityMesh m = RoofMesher.BuildSolid(o);
		Mesh mesh = new Mesh();
		for (int t = 0; t < m.TriangleCount; t++)
		{
			byte surface = m.Surface[t];
			int[] c = ExportCommon.Colour(o.Kind, surface);
			Color colour = Color.FromArgb(c[0], c[1], c[2]);
			int first = mesh.Vertices.Count;
			for (int k = 0; k < 3; k++)
			{
				int v = m.Tri[t * 3 + k];
				placement.ToDocument(model, m.Pos[v * 3], m.Pos[v * 3 + 1], m.Pos[v * 3 + 2], out double x, out double y, out double z);
				mesh.Vertices.Add(x, y, z);
				mesh.VertexColors.Add(colour);
			}
			mesh.Faces.AddFace(first, first + 1, first + 2);
		}
		mesh.Vertices.CombineIdentical(true, false);
		mesh.Compact();
		mesh.Normals.ComputeNormals();
		return mesh;
	}

	private static void Stamp(ObjectAttributes a, CityObject o, string runId)
	{
		a.Name = o.Id;
		a.SetUserString(CityKeys.ObjectId, o.Id);
		a.SetUserString(CityKeys.Kind, o.Kind.ToString());
		a.SetUserString(CityKeys.Roof, o.Roof.Type.ToString());
		a.SetUserString(CityKeys.Height, o.Height.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
		a.SetUserString(CityKeys.BaseZ, o.BaseZ.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
		a.SetUserString(CityKeys.Fingerprint, o.Fingerprint);
		a.SetUserString(CityKeys.Edited, o.Edited ? "1" : "0");
		a.SetUserString(CityKeys.Locked, o.Locked ? "1" : "0");
		a.SetUserString(CityKeys.RunId, runId);
	}

	/// <summary>Makes the Rhino meshes of the objects. Standalone geometry: this may run on a worker thread.</summary>
	public static List<KeyValuePair<CityObject, Mesh>> BuildMeshes(CityModel model, IEnumerable<CityObject> objects, CityPlacement placement, Action<int> step = null)
	{
		List<KeyValuePair<CityObject, Mesh>> res = new List<KeyValuePair<CityObject, Mesh>>();
		int n = 0;
		foreach (CityObject o in objects)
		{
			res.Add(new KeyValuePair<CityObject, Mesh>(o, ToMesh(model, o, placement)));
			step?.Invoke(++n);
		}
		return res;
	}

	/// <summary>
	/// Moves the objects of the layers that older versions named "Terra Builder::City..." onto "Terrain Builder::City..." and deletes the old layers (QC12-08). The plan is made by the headless
	/// <see cref="CityLayerMigration"/>; this only carries it out. Returns the number of objects moved (0 when the document holds nothing of the old spelling). Compile-only here: step CY-7 asks the owner.
	/// </summary>
	public static int MigrateLegacyLayers(RhinoDoc doc)
	{
		List<string> paths = new List<string>();
		foreach (Layer l in doc.Layers)
		{
			if (!l.IsDeleted)
			{
				paths.Add(l.FullPath);
			}
		}
		IReadOnlyList<CityLayerMove> plan = CityLayerMigration.Plan(paths);
		if (plan.Count == 0)
		{
			return 0;
		}
		int moved = 0;
		foreach (CityLayerMove m in plan)
		{
			int from = doc.Layers.FindByFullPath(m.From, -1);
			if (from < 0)
			{
				continue;
			}
			Layer old = doc.Layers[from];
			if (old.IsLocked)
			{
				old.IsLocked = false;
				doc.Layers.Modify(old, from, true);
			}
			int to = RhinoBuilders.EnsureLayer(doc, m.To, old.Color);
			foreach (RhinoObject o in doc.Objects.FindByLayer(old))
			{
				ObjectAttributes a2 = o.Attributes.Duplicate();
				a2.LayerIndex = to;
				if (doc.Objects.ModifyAttributes(o, a2, true))
				{
					moved++;
				}
			}
		}
		// the old layers go deepest first, then the old root when nothing is left under it
		for (int i = plan.Count - 1; i >= 0; i--)
		{
			int idx = doc.Layers.FindByFullPath(plan[i].From, -1);
			if (idx >= 0 && doc.Objects.FindByLayer(doc.Layers[idx]).Length == 0 && (doc.Layers[idx].GetChildren() ?? new Layer[0]).Length == 0)
			{
				doc.Layers.Delete(idx, true);
			}
		}
		int top = doc.Layers.FindByFullPath(CityLayerMigration.LegacyTop, -1);
		if (top >= 0 && doc.Objects.FindByLayer(doc.Layers[top]).Length == 0 && (doc.Layers[top].GetChildren() ?? new Layer[0]).Length == 0)
		{
			doc.Layers.Delete(top, true);
		}
		return moved;
	}

	/// <summary>Adds ready meshes to the document (one per object, on the layer of its kind) and returns their ids.</summary>
	public static List<Guid> AddMeshes(RhinoDoc doc, IEnumerable<KeyValuePair<CityObject, Mesh>> meshes, string runId)
	{
		MigrateLegacyLayers(doc);
		List<Guid> ids = new List<Guid>();
		StampInfo stamp = RhinoStamp.FromDocument(doc, null);
		foreach (KeyValuePair<CityObject, Mesh> kv in meshes)
		{
			CityObject o = kv.Key;
			int[] col = CityLayers.Colour(o.Kind);
			int layer = RhinoBuilders.EnsureLayer(doc, CityLayers.Path(o.Kind, French), Color.FromArgb(col[0], col[1], col[2]));
			ObjectAttributes a = new ObjectAttributes
			{
				LayerIndex = layer
			};
			Stamp(a, o, runId);
			Guid id = RhinoStamp.AddMesh(doc, kv.Value, a, stamp, "city-" + o.Kind.ToString().ToLowerInvariant());
			if (id != Guid.Empty)
			{
				ids.Add(id);
			}
		}
		return ids;
	}

	/// <summary>Removes the objects of the document that stand for the given city ids.</summary>
	public static int Remove(RhinoDoc doc, ISet<string> cityIds)
	{
		int n = 0;
		foreach (RhinoObject o in CityObjects(doc).Where((RhinoObject q) => cityIds.Contains(IdOf(q))).ToList())
		{
			if (RhinoBuilders.DeleteObject(doc, o.Id))
			{
				n++;
			}
		}
		return n;
	}

	public static CityModel LoadModel(RhinoDoc doc)
	{
		string packed;
		try
		{
			packed = doc.Strings.GetValue(CityKeys.ModelStore);
		}
		catch (InvalidOperationException)
		{
			return null;
		}
		return string.IsNullOrEmpty(packed) ? null : CityStoreCodec.Unpack(packed);
	}

	public static void SaveModel(RhinoDoc doc, CityModel model)
	{
		DocStateUndo.Remember(doc, "Terrain Builder city", CityKeys.ModelStore);
		doc.Strings.SetString(CityKeys.ModelStore, CityStoreCodec.Pack(model));
	}

	public static CityPlacement PlacementFor(RhinoDoc doc, CityModel model, bool fromDocument)
	{
		double upm = UnitsPerMetre(doc, out bool _);
		ModelTransform xf = null;
		string stored = null;
		try
		{
			stored = doc.Strings.GetValue("Terra.Transform");
		}
		catch (InvalidOperationException)
		{
		}
		if (!string.IsNullOrEmpty(stored))
		{
			try
			{
				xf = System.Text.Json.JsonSerializer.Deserialize<ModelTransform>(stored);
			}
			catch (System.Text.Json.JsonException)
			{
				xf = null;
			}
		}
		return CityPlacement.Choose(model, fromDocument, DocumentCrs(doc), xf, upm);
	}
}
