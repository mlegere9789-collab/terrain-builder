using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Flora;
using Terra.Plants;
using Terra.RhinoBuild;
using Terra.RhinoFlora;

namespace Terra.RhinoPlants;

/// <summary>Creates, reads and changes garden objects in a Rhino document. Runs on the UI thread. Plants are instances of shared block definitions; a bed is a ground patch carrying the whole recipe.</summary>
public static class PlantsObjects
{
	public const string PlantLayer = "Terrain::Plants";

	public const string BedLayer = "Terrain::Garden beds";

	private static int PlantLayerIndex(RhinoDoc doc)
	{
		return RhinoBuilders.EnsureLayer(doc, PlantLayer, Color.FromArgb(0x4A, 0x8A, 0x3A));
	}

	private static int BedLayerIndex(RhinoDoc doc)
	{
		return RhinoBuilders.EnsureLayer(doc, BedLayer, Color.FromArgb(0x7A, 0x5A, 0x3A));
	}

	// ------------------------------------------------------------------ records on objects

	/// <summary>The garden record stored on an object, or null when it was not made by this module.</summary>
	public static GardenRecord Read(RhinoObject o)
	{
		string json = o.Attributes.GetUserString(GardenRecord.UserKeyData);
		if (string.IsNullOrEmpty(json))
		{
			return null;
		}
		return GardenRecord.FromJson(json);
	}

	public static bool IsGarden(RhinoObject o)
	{
		return !string.IsNullOrEmpty(o.Attributes.GetUserString(GardenRecord.UserKeyData));
	}

	public static List<RhinoObject> All(RhinoDoc doc)
	{
		return RhinoBuilders.AllObjects(doc).Where((RhinoObject o) => IsGarden(o)).ToList();
	}

	private static void WriteRecord(ObjectAttributes a, GardenRecord r)
	{
		a.SetUserString(GardenRecord.UserKeyKind, GardenRecord.KindText(r.Kind));
		a.SetUserString(GardenRecord.UserKeyData, r.ToJson());
	}

	// ------------------------------------------------------------------ blocks

	/// <summary>Fingerprint kept in the definition's description so an up-to-date block is not rebuilt.</summary>
	private static string Describe(string fingerprint)
	{
		return Localization.T("plants.block.description") + " [fp:" + fingerprint.Substring(0, 16) + "]";
	}

	/// <summary>Makes sure the block definition exists with the given geometry. Returns its index. When an equal one is already there nothing is touched.</summary>
	public static int EnsureBlock(RhinoDoc doc, GardenBlock block, FMesh mesh, double unitsPerMetre, out bool created)
	{
		string fp = mesh.Fingerprint();
		InstanceDefinition existing = doc.InstanceDefinitions.Find(block.Name, true);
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
		return doc.InstanceDefinitions.Add(block.Name, Describe(fp), Point3d.Origin, geo, att);
	}

	/// <summary>Deletes plant block definitions that no instance uses any more.</summary>
	public static int PurgeUnusedBlocks(RhinoDoc doc)
	{
		int n = 0;
		foreach (InstanceDefinition d in doc.InstanceDefinitions.GetList(true).ToList())
		{
			if (d.Name != null && d.Name.StartsWith(GardenPlanner.BlockPrefix, StringComparison.Ordinal) && d.UseCount() == 0)
			{
				if (doc.InstanceDefinitions.Delete(d.Index, true, false))
				{
					n++;
				}
			}
		}
		return n;
	}

	// ------------------------------------------------------------------ plants

	public static GardenRecord RecordFor(GardenInstance gi, string bedId)
	{
		GardenRecord r = new GardenRecord();
		r.Kind = GardenKind.Plant;
		r.BedId = bedId;
		r.Species = gi.Species.Id;
		r.Height = gi.Height;
		r.X = gi.X;
		r.Y = gi.Y;
		r.Z = gi.Z;
		r.Rotation = gi.RotationDeg;
		r.Variant = gi.Variant;
		r.BlockName = gi.BlockName;
		return r;
	}

	public static Guid AddPlant(RhinoDoc doc, int definitionIndex, GardenRecord rec, StampInfo stamp, double scale, double unitsPerMetre)
	{
		ObjectAttributes a = new ObjectAttributes();
		a.LayerIndex = PlantLayerIndex(doc);
		a.Name = PlantLibrary.Get(rec.Species).NameEn;
		WriteRecord(a, rec);
		RhinoStamp.Apply(a, stamp, "plant");
		return doc.Objects.AddInstanceObject(definitionIndex, FloraObjects.InstanceTransform(rec.X * unitsPerMetre, rec.Y * unitsPerMetre, rec.Z * unitsPerMetre, rec.Rotation, scale), a);
	}

	// ------------------------------------------------------------------ beds

	public static GardenRecord BedRecord(string bedId, IList<Vec2> outer, IEnumerable<IList<Vec2>> holes, PlantsSettings settings, PlantsSite.Resolved site, ulong seed, DateTime date)
	{
		GardenRecord r = new GardenRecord();
		r.Kind = GardenKind.Bed;
		r.BedId = bedId;
		r.Outer = outer.ToList();
		r.Holes = holes.Select((IList<Vec2> h) => h.ToList()).ToList();
		r.Settings = settings.ToJson();
		r.Latitude = site.Latitude;
		r.Longitude = site.Longitude;
		r.Climate = site.Climate.Koppen;
		r.Hardiness = SiteClimates.ZoneOf(site.Climate);
		r.Region = site.Region ?? "";
		r.Seed = seed;
		r.Date = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
		return r;
	}

	/// <summary>Adds the bed's ground patch (one mesh) with its record.</summary>
	public static Guid AddBed(RhinoDoc doc, FMesh surface, GardenRecord rec, StampInfo stamp, double unitsPerMetre)
	{
		List<FloraMeshes.Part> parts = FloraMeshes.ToRhino(surface, unitsPerMetre, true);
		ObjectAttributes a = new ObjectAttributes();
		a.LayerIndex = BedLayerIndex(doc);
		a.Name = Localization.T("plants.layer.beds");
		a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
		a.MaterialIndex = FloraMaterials.Index(doc, Slot.Soil);
		WriteRecord(a, rec);
		RhinoStamp.Apply(a, stamp, "bed");
		return doc.Objects.AddMesh(parts[0].Mesh, a);
	}
}
