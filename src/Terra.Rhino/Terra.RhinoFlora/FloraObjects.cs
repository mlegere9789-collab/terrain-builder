using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Flora;
using Terra.RhinoBuild;

namespace Terra.RhinoFlora;

/// <summary>Creates, reads and changes tree and lawn objects in a Rhino document. Runs on the UI thread. Trees are instances of shared block definitions; lawns are meshes.</summary>
public static class FloraObjects
{
	public const string TreeLayer = "Terrain::Trees";

	public const string LawnLayer = "Terrain::Lawns";

	private static int TreeLayerIndex(RhinoDoc doc)
	{
		return RhinoBuilders.EnsureLayer(doc, TreeLayer, Color.FromArgb(0x3F, 0x7A, 0x3A));
	}

	private static int LawnLayerIndex(RhinoDoc doc)
	{
		return RhinoBuilders.EnsureLayer(doc, LawnLayer, Color.FromArgb(0x5A, 0x9A, 0x40));
	}

	// ------------------------------------------------------------------ records on objects

	/// <summary>The flora record stored on an object, or null when it was not made by this module.</summary>
	public static FloraRecord Read(RhinoObject o)
	{
		string json = o.Attributes.GetUserString(FloraRecord.UserKeyData);
		if (string.IsNullOrEmpty(json))
		{
			return null;
		}
		return FloraRecord.FromJson(json);
	}

	public static bool IsFlora(RhinoObject o)
	{
		return !string.IsNullOrEmpty(o.Attributes.GetUserString(FloraRecord.UserKeyData));
	}

	public static List<RhinoObject> All(RhinoDoc doc)
	{
		return RhinoBuilders.AllObjects(doc).Where((RhinoObject o) => IsFlora(o)).ToList();
	}

	private static void WriteRecord(ObjectAttributes a, FloraRecord r)
	{
		a.SetUserString(FloraRecord.UserKeyKind, r.Kind == FloraKind.Tree ? "tree" : "lawn");
		a.SetUserString(FloraRecord.UserKeyData, r.ToJson());
	}

	// ------------------------------------------------------------------ blocks

	/// <summary>Fingerprint kept in the definition's description so an up-to-date block is not rebuilt.</summary>
	private static string Describe(string fingerprint)
	{
		return Localization.T("flora.block.description") + " [fp:" + fingerprint.Substring(0, 16) + "]";
	}

	/// <summary>Makes sure the block definition exists with the given geometry. Returns its index. When an equal one is already there nothing is touched.</summary>
	public static int EnsureBlock(RhinoDoc doc, BlockDef def, FMesh mesh, double unitsPerMetre, out bool created)
	{
		string fp = mesh.Fingerprint();
		InstanceDefinition existing = doc.InstanceDefinitions.Find(def.Name);
		if (existing != null && (existing.Description ?? "").Contains("[fp:" + fp.Substring(0, 16) + "]"))
		{
			created = false;
			return existing.Index;
		}
		List<GeometryBase> geo = new List<GeometryBase>();
		List<ObjectAttributes> att = new List<ObjectAttributes>();
		foreach (FloraMeshes.Part p in FloraMeshes.ToRhino(mesh, unitsPerMetre, false))
		{
			geo.Add(p.Mesh);
			ObjectAttributes a = new ObjectAttributes();
			a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
			a.MaterialIndex = FloraMaterials.Index(doc, p.Slot);
			a.Name = p.Slot.ToString();
			att.Add(a);
		}
		created = true;
		if (existing != null)
		{
			doc.InstanceDefinitions.ModifyGeometry(existing.Index, geo, att);
			return existing.Index;
		}
		return doc.InstanceDefinitions.Add(def.Name, Describe(fp), Point3d.Origin, geo, att);
	}

	/// <summary>Deletes flora block definitions that no instance uses any more.</summary>
	public static int PurgeUnusedBlocks(RhinoDoc doc)
	{
		int n = 0;
		foreach (InstanceDefinition d in doc.InstanceDefinitions.GetList(true).ToList())
		{
			if (d.Name != null && d.Name.StartsWith(BlockPlanner.Prefix, StringComparison.Ordinal) && d.UseCount() == 0)
			{
				if (doc.InstanceDefinitions.Delete(d.Index, true, false))
				{
					n++;
				}
			}
		}
		return n;
	}

	// ------------------------------------------------------------------ trees

	public static Transform InstanceTransform(double x, double y, double z, double rotationDeg, double scale)
	{
		Transform t = Transform.Translation(x, y, z);
		Transform r = Transform.Rotation(rotationDeg * FM.Deg, Vector3d.ZAxis, Point3d.Origin);
		Transform s = Transform.Scale(Point3d.Origin, scale);
		return t * r * s;
	}

	/// <summary>Positions in the record are in metres (the library's unit); the shell converts with the document's units per metre.</summary>
	public static FloraRecord RecordFor(PlantRequest req, InstancePlan ip, BlockSettings bs, FloraSettings fs, double latitude)
	{
		FloraRecord r = new FloraRecord();
		r.Kind = FloraKind.Tree;
		r.Species = req.SpeciesId;
		r.Height = req.Height;
		r.Seed = bs.BaseSeed;
		r.Season = fs.Get("Tree.Season");
		r.Date = fs.Get("Tree.Date");
		r.Latitude = latitude;
		r.Detail = fs.Get("Tree.Detail");
		r.CrownScale = bs.CrownScale;
		r.Vigour = bs.Vigour;
		r.Variants = bs.Variants;
		r.HeightTolerance = bs.HeightTolerancePercent;
		r.X = req.Position.X;
		r.Y = req.Position.Y;
		r.Z = req.Position.Z;
		r.Rotation = req.RotationDeg;
		r.BlockName = ip.BlockName;
		return r;
	}

	public static Guid AddTree(RhinoDoc doc, int definitionIndex, FloraRecord rec, StampInfo stamp, double scale, double unitsPerMetre)
	{
		ObjectAttributes a = new ObjectAttributes();
		a.LayerIndex = TreeLayerIndex(doc);
		a.Name = SpeciesLibrary.Get(rec.Species).NameEn;
		WriteRecord(a, rec);
		RhinoStamp.Apply(a, stamp, "tree");
		return doc.Objects.AddInstanceObject(definitionIndex, InstanceTransform(rec.X * unitsPerMetre, rec.Y * unitsPerMetre, rec.Z * unitsPerMetre, rec.Rotation, scale), a);
	}

	/// <summary>Moves, turns or rescales an existing tree instance (edit effect Transform).</summary>
	public static void TransformTree(RhinoDoc doc, InstanceObject obj, FloraRecord newRec, double scale, double unitsPerMetre)
	{
		Transform t = InstanceTransform(newRec.X * unitsPerMetre, newRec.Y * unitsPerMetre, newRec.Z * unitsPerMetre, newRec.Rotation, scale);
		Transform back = obj.InstanceXform;
		Transform inv;
		if (!back.TryGetInverse(out inv))
		{
			throw new InvalidOperationException("the tree instance transform cannot be inverted");
		}
		doc.Objects.Transform(obj, t * inv, true);
		UpdateRecord(doc, obj, newRec);
	}

	/// <summary>Replaces a tree by one using another block (edit effect Block): same layer and name, new definition and record.</summary>
	public static Guid ReplaceTree(RhinoDoc doc, InstanceObject old, int definitionIndex, FloraRecord newRec, double scale, double unitsPerMetre)
	{
		ObjectAttributes a = old.Attributes.Duplicate();
		a.Name = SpeciesLibrary.Get(newRec.Species).NameEn;
		WriteRecord(a, newRec);
		Guid id = doc.Objects.AddInstanceObject(definitionIndex, InstanceTransform(newRec.X * unitsPerMetre, newRec.Y * unitsPerMetre, newRec.Z * unitsPerMetre, newRec.Rotation, scale), a);
		doc.Objects.Delete(old, true);
		return id;
	}

	public static void UpdateRecord(RhinoDoc doc, RhinoObject obj, FloraRecord rec)
	{
		ObjectAttributes a = obj.Attributes.Duplicate();
		WriteRecord(a, rec);
		doc.Objects.ModifyAttributes(obj, a, true);
	}

	// ------------------------------------------------------------------ lawns

	public static FloraRecord RecordFor(LawnSpec spec, FloraSettings fs, double latitude, double longitude = double.NaN)
	{
		FloraRecord r = new FloraRecord();
		r.Kind = FloraKind.Lawn;
		r.Outer = spec.Outer.ToList();
		r.Holes = spec.Holes.Select((List<Vec2> h) => h.ToList()).ToList();
		r.Mix = spec.Mix.ToText();
		r.MowHeight = spec.Care.MowHeightMm;
		r.Irrigation = fs.Get("Lawn.Irrigation");
		r.IrrigationTarget = spec.Care.IrrigationTarget;
		r.StripeStrength = spec.StripeStrength;
		r.StripeAngle = spec.StripeAngleDeg;
		r.StripeWidth = spec.StripeWidth;
		r.MaxEdge = spec.MaxEdge;
		r.Zone = spec.Zone;
		r.Season = fs.Get("Tree.Season");
		r.Date = fs.Get("Tree.Date");
		r.Latitude = latitude;
		r.Longitude = longitude;
		r.Seed = spec.Seed;
		return r;
	}

	/// <summary>Adds the lawn as one mesh per material (usually only grass). Returns the ids.</summary>
	public static List<Guid> AddLawn(RhinoDoc doc, LawnResult res, FloraRecord rec, StampInfo stamp, double unitsPerMetre)
	{
		List<Guid> ids = new List<Guid>();
		foreach (FloraMeshes.Part p in FloraMeshes.ToRhino(res.Mesh, unitsPerMetre, true))
		{
			ObjectAttributes a = new ObjectAttributes();
			a.LayerIndex = LawnLayerIndex(doc);
			a.Name = "Lawn";
			a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
			a.MaterialIndex = FloraMaterials.Index(doc, p.Slot);
			WriteRecord(a, rec);
			RhinoStamp.Apply(a, stamp, "lawn");
			ids.Add(doc.Objects.AddMesh(p.Mesh, a));
		}
		return ids;
	}

	/// <summary>Replaces the geometry of an existing lawn with a rebuilt mesh and stores the new record.</summary>
	public static void ReplaceLawn(RhinoDoc doc, RhinoObject old, LawnResult res, FloraRecord rec, double unitsPerMetre)
	{
		List<FloraMeshes.Part> parts = FloraMeshes.ToRhino(res.Mesh, unitsPerMetre, true);
		if (parts.Count == 0)
		{
			return;
		}
		doc.Objects.Replace(old.Id, parts[0].Mesh, true);
		RhinoObject now = doc.Objects.FindId(old.Id);
		UpdateRecord(doc, now ?? old, rec);
	}

	/// <summary>Adds blade tufts as instances of one shared block per grass.</summary>
	public static int AddTufts(RhinoDoc doc, LawnResult res, StampInfo stamp, double unitsPerMetre)
	{
		Dictionary<string, int> defs = new Dictionary<string, int>(StringComparer.Ordinal);
		int n = 0;
		foreach (TuftPlacement t in res.Tufts)
		{
			int idx;
			if (!defs.TryGetValue(t.GrassId, out idx))
			{
				string name = "Terra.Flora.Tuft." + t.GrassId;
				InstanceDefinition ex = doc.InstanceDefinitions.Find(name);
				if (ex != null)
				{
					idx = ex.Index;
				}
				else
				{
					FMesh tuft = LawnBuilder.TuftMesh(GrassLibrary.Get(t.GrassId));
					List<GeometryBase> geo = new List<GeometryBase>();
					List<ObjectAttributes> att = new List<ObjectAttributes>();
					foreach (FloraMeshes.Part p in FloraMeshes.ToRhino(tuft, unitsPerMetre, false))
					{
						geo.Add(p.Mesh);
						ObjectAttributes a = new ObjectAttributes();
						a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
						a.MaterialIndex = FloraMaterials.Index(doc, p.Slot);
						att.Add(a);
					}
					idx = doc.InstanceDefinitions.Add(name, Localization.T("flora.block.description"), Point3d.Origin, geo, att);
				}
				defs[t.GrassId] = idx;
			}
			ObjectAttributes ia = new ObjectAttributes();
			ia.LayerIndex = LawnLayerIndex(doc);
			ia.Name = "Tuft";
			RhinoStamp.Apply(ia, stamp, "lawn-tuft");
			doc.Objects.AddInstanceObject(idx, InstanceTransform(t.Position.X * unitsPerMetre, t.Position.Y * unitsPerMetre, t.Position.Z * unitsPerMetre, t.RotationDeg, t.Scale), ia);
			n++;
		}
		return n;
	}
}
