using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Figures;
using Terra.Flora;
using Terra.Materials;
using Terra.Render;
using Terra.RhinoBuild;
using RV3 = Terra.Render.V3;

namespace Terra.RhinoRender;

/// <summary>What was found when the document was turned into a render scene.</summary>
public sealed class CollectedScene
{
	public RenderScene Scene { get; set; }

	/// <summary>Document units in one metre, as the one unit table gives them.</summary>
	public double UnitsPerMetre { get; set; } = 1.0;

	/// <summary>Document coordinates (in model units) subtracted from every point so that the scene is near the origin: x, y of the centre and the lowest z.</summary>
	public Point3d Shift { get; set; }

	/// <summary>Trees that were rebuilt from their flora settings (for animations over a year).</summary>
	public List<TreeSlot> Trees { get; } = new List<TreeSlot>();

	public int Objects { get; set; }

	public int Skipped { get; set; }

	public int WithoutMaterial { get; set; }

	public List<Msg> Messages { get; } = new List<Msg>();
}

/// <summary>
/// Turns the visible objects of the Rhino document into a <see cref="RenderScene"/> (compile-only shell: every decision about light, materials, seasons and levels of detail is made by Terra.Render).
/// Terrain Builder objects are rebuilt from what they carry: trees from their flora record (so that the leaves match the date of the picture), people and animals from their figure settings, materials from the material stamp.
/// Must run on the UI thread; the result is plain data for worker threads.
/// </summary>
public static class RhinoRenderScene
{
	internal sealed class Context
	{
		public RhinoDoc Doc;
		public double Mpu;
		public Point3d Shift;
		public SceneBuilder Builder;
		public RenderOptions Options;
		public PlaceRequest Place;
		public QualityPlan Plan;
		public List<TreeSlot> Trees = new List<TreeSlot>();
		public Dictionary<string, int> FigureMeshes = new Dictionary<string, int>(StringComparer.Ordinal);
		public Dictionary<string, int> Materials = new Dictionary<string, int>(StringComparer.Ordinal);
		public int Skipped;
		public int WithoutMaterial;
		public int Objects;
		public bool HasTerrain;
		public double MinZ = double.MaxValue;
		/// <summary>Meshes of brep-like objects, made on a worker thread from standalone copies before the scene is built (by object id; a block definition's object is meshed once however many instances use it).</summary>
		public Dictionary<Guid, List<Mesh>> PreMeshed = new Dictionary<Guid, List<Mesh>>();
	}

	/// <summary>Visible, normal or locked objects that make geometry (annotation and Terrain Builder helper curves are left out).</summary>
	public static IEnumerable<RhinoObject> Visible(RhinoDoc doc)
	{
		var settings = new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = false,
			VisibleFilter = true,
			ActiveObjects = true,
			IncludeLights = false,
			IncludeGrips = false,
			IncludePhantoms = false,
		};
		return doc.Objects.GetObjectList(settings).Where(o => o.ObjectType != ObjectType.Annotation && !(o.Attributes.GetUserString("Terra.Kind") ?? "").StartsWith("sun-", StringComparison.Ordinal));
	}

	/// <summary>A quick guess of the number of triangles the objects will make (meshes counted, solids and surfaces assumed, trees assumed), for the time estimate before anything is built.</summary>
	public static long EstimateTriangles(IEnumerable<RhinoObject> objects)
	{
		long n = 0;
		foreach (RhinoObject o in objects)
		{
			if (o is InstanceObject inst)
			{
				n += !string.IsNullOrEmpty(inst.Attributes.GetUserString(FloraRecord.UserKeyData)) ? 6000 : 1500;
			}
			else if (o.Geometry is Mesh m)
			{
				n += m.Faces.Count + m.Faces.QuadCount;
			}
			else
			{
				n += 2000;
			}
		}
		return n;
	}

	public static CollectedScene Collect(RhinoDoc doc, IEnumerable<RhinoObject> objects, RenderOptions o, PlaceRequest place, QualityPlan plan)
	{
		PendingCollect p = Begin(doc, objects, o, place, plan, background: false);
		return Finish(p);
	}

	/// <summary>
	/// A collection of the scene in progress. With <c>background: true</c> the meshing of the breps and surfaces runs on a worker thread, from standalone copies, while the caller (the timer of the live window) goes on:
	/// ask <see cref="IsCompleted"/> and call <see cref="Finish"/> on the UI thread when it is true (QC10-09: the live window no longer waits for the meshing of a large terrain after every edit).
	/// </summary>
	public sealed class PendingCollect : IDisposable
	{
		internal CollectedScene Res;
		internal Context C;
		internal List<RhinoObject> List;
		internal RenderScene Scene;
		internal RenderOptions Options;
		internal MeshingParameters Mp;
		internal List<KeyValuePair<Guid, GeometryBase>> Copies;
		internal System.Threading.Tasks.Task<Dictionary<Guid, List<Mesh>>> Meshing;
		internal bool Done;

		/// <summary>True when nothing is being meshed any more (or nothing had to be): <see cref="Finish"/> will not wait.</summary>
		public bool IsCompleted => Meshing == null || Meshing.IsCompleted;

		/// <summary>Releases what is held without finishing (the window was closed while the meshing ran): the copies and the meshes made are disposed when the worker is done.</summary>
		public void Dispose()
		{
			if (Done)
			{
				return;
			}
			Done = true;
			System.Threading.Tasks.Task<Dictionary<Guid, List<Mesh>>> t = Meshing;
			List<KeyValuePair<Guid, GeometryBase>> copies = Copies;
			Context c = C;
			Action cleanup = delegate
			{
				try
				{
					if (t != null && t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
					{
						DisposeAll(t.Result);
					}
				}
				finally
				{
					if (copies != null)
					{
						foreach (KeyValuePair<Guid, GeometryBase> kv in copies)
						{
							kv.Value.Dispose();
						}
					}
					if (c != null)
					{
						DisposeAll(c.PreMeshed);
					}
				}
			};
			if (t != null && !t.IsCompleted)
			{
				t.ContinueWith(_ => cleanup(), System.Threading.Tasks.TaskScheduler.Default);
			}
			else
			{
				cleanup();
			}
		}
	}

	/// <summary>The first part of the collection, on the UI thread: reads the document, makes standalone copies of what must be meshed and, with <paramref name="background"/>, starts the meshing on a worker thread and returns at once.</summary>
	public static PendingCollect Begin(RhinoDoc doc, IEnumerable<RhinoObject> objects, RenderOptions o, PlaceRequest place, QualityPlan plan, bool background)
	{
		List<RhinoObject> list = objects.Where(x => x != null && x.IsValid).ToList();
		CollectedScene res = new CollectedScene();
		double upm = RhinoUnits.UnitsPerMetre(doc, out bool assumed);
		res.UnitsPerMetre = upm;
		BoundingBox box = BoundingBox.Empty;
		foreach (RhinoObject r in list)
		{
			box.Union(r.Geometry.GetBoundingBox(true));
		}
		Point3d shift = box.IsValid ? new Point3d(0.5 * (box.Min.X + box.Max.X), 0.5 * (box.Min.Y + box.Max.Y), box.Min.Z) : Point3d.Origin;
		res.Shift = shift;
		RenderScene scene = new RenderScene { Name = string.IsNullOrEmpty(doc.Name) ? "Rhino model" : System.IO.Path.GetFileNameWithoutExtension(doc.Name) };
		SunPlacing sp = SunPlacing.Apply(scene, place);
		res.Messages.AddRange(sp.Messages);
		res.Scene = scene;
		if (!sp.Ok)
		{
			return new PendingCollect { Res = res, Done = true, Scene = scene };
		}
		Context c = new Context
		{
			Doc = doc,
			Mpu = 1.0 / upm,
			Shift = shift,
			Builder = new SceneBuilder(scene, Math.Max(16, plan.TextureSize == 0 ? 64 : plan.TextureSize), plan.TextureSize > 0),
			Options = o,
			Place = place,
			Plan = plan,
		};
		MeshingParameters mp = MeshingParameters.FastRenderMesh;
		PendingCollect p = new PendingCollect { Res = res, C = c, List = list, Scene = scene, Options = o, Mp = mp };
		try
		{
			if (background)
			{
				p.Copies = MakeCopies(list);
				if (p.Copies.Count > 0)
				{
					List<KeyValuePair<Guid, GeometryBase>> copies = p.Copies;
					p.Meshing = System.Threading.Tasks.Task.Run(() => MeshAll(copies, mp));
				}
			}
			else
			{
				PreMesh(c, list, mp);
			}
		}
		catch
		{
			p.Dispose();
			throw;
		}
		return p;
	}

	/// <summary>The second part of the collection, on the UI thread, once <see cref="PendingCollect.IsCompleted"/>: takes the meshes and builds the scene from the document objects.</summary>
	public static CollectedScene Finish(PendingCollect p)
	{
		if (p.Done)
		{
			return p.Res;
		}
		Context c = p.C;
		RenderScene scene = p.Scene;
		RenderOptions o = p.Options;
		CollectedScene res = p.Res;
		MeshingParameters mp = p.Mp;
		try
		{
			if (p.Meshing != null)
			{
				Dictionary<Guid, List<Mesh>> made = p.Meshing.GetAwaiter().GetResult();
				p.Meshing = null;
				foreach (KeyValuePair<Guid, List<Mesh>> kv in made)
				{
					c.PreMeshed[kv.Key] = kv.Value;
				}
			}
			foreach (RhinoObject r in p.List)
			{
				AddObject(c, r, Transform.Identity, mp, 0);
			}
		}
		finally
		{
			DisposeAll(c.PreMeshed);
			if (p.Copies != null)
			{
				foreach (KeyValuePair<Guid, GeometryBase> kv in p.Copies)
				{
					kv.Value.Dispose();
				}
				p.Copies = null;
			}
			p.Done = true;
		}
		if (c.Objects == 0)
		{
			res.Skipped = c.Skipped;
			return res;
		}
		double minZm = c.MinZ == double.MaxValue ? 0.0 : c.MinZ;
		if (o.GroundPlane)
		{
			c.Builder.AddGroundPlane(minZm - 0.3, 20000.0);
		}
		if (o.SeasonalGrass)
		{
			SeasonLook.ApplyGrassTint(scene);
		}
		SeasonLook.MatchGround(scene);
		SeasonLook.ApplySnow(scene, o.Snow);
		res.Objects = c.Objects;
		res.Trees.AddRange(c.Trees);
		res.Skipped = c.Skipped;
		res.WithoutMaterial = c.WithoutMaterial;
		if (c.Skipped > 0)
		{
			res.Messages.Add(RenderMessages.W1088(c.Skipped));
		}
		if (c.WithoutMaterial > 0)
		{
			res.Messages.Add(RenderMessages.W1097(c.WithoutMaterial));
		}
		return res;
	}

	/// <summary>True for an instance that the library rebuilds itself (a tree or a figure): its block geometry is not used, so it is not meshed.</summary>
	private static bool RebuiltByLibrary(InstanceObject inst)
	{
		return !string.IsNullOrEmpty(inst.Attributes.GetUserString(FloraRecord.UserKeyData)) || !string.IsNullOrEmpty(inst.Attributes.GetUserString(FigureStamp.KeyKind));
	}

	/// <summary>Standalone copies (made on the UI thread) of the objects and block-definition objects whose geometry must be meshed: breps, extrusions, surfaces and SubD, once per object id.</summary>
	private static List<KeyValuePair<Guid, GeometryBase>> MakeCopies(List<RhinoObject> list)
	{
		var copies = new List<KeyValuePair<Guid, GeometryBase>>();
		var seen = new HashSet<Guid>();
		var stack = new Stack<(RhinoObject obj, int depth)>();
		foreach (RhinoObject r in list)
		{
			stack.Push((r, 0));
		}
		while (stack.Count > 0)
		{
			(RhinoObject obj, int depth) = stack.Pop();
			if (obj == null || !obj.IsValid || depth > 6)
			{
				continue;
			}
			InstanceObject inst = obj as InstanceObject;
			if (inst != null)
			{
				if (RebuiltByLibrary(inst) || inst.InstanceDefinition == null)
				{
					continue;
				}
				foreach (RhinoObject child in inst.InstanceDefinition.GetObjects())
				{
					stack.Push((child, depth + 1));
				}
				continue;
			}
			GeometryBase g = obj.Geometry;
			if ((g is Brep || g is Extrusion || g is Rhino.Geometry.Surface || g is SubD) && seen.Add(obj.Id))
			{
				copies.Add(new KeyValuePair<Guid, GeometryBase>(obj.Id, g.Duplicate()));
			}
		}
		return copies;
	}

	/// <summary>Meshes the copies (any thread: they belong to no document).</summary>
	private static Dictionary<Guid, List<Mesh>> MeshAll(List<KeyValuePair<Guid, GeometryBase>> copies, MeshingParameters mp)
	{
		var res = new Dictionary<Guid, List<Mesh>>();
		try
		{
			for (int i = 0; i < copies.Count; i++)
			{
				res[copies[i].Key] = MeshesOfCopy(copies[i].Value, mp);
			}
		}
		catch
		{
			DisposeAll(res);
			throw;
		}
		return res;
	}

	/// <summary>
	/// Meshes the breps, extrusions, surfaces and SubD of the objects (and of the block definitions) on a worker thread, from standalone copies made here on the UI thread, with progress and Esc.
	/// The slow part of collecting the scene no longer freezes Rhino (AUD-2 m-1); AddGeometry then finds the meshes by object id.
	/// </summary>
	private static void PreMesh(Context c, List<RhinoObject> list, MeshingParameters mp)
	{
		var copies = MakeCopies(list);
		if (copies.Count == 0)
		{
			return;
		}
		try
		{
			Dictionary<Guid, List<Mesh>> made = Terra.RhinoBuild.NativeStage.Run(Terra.Core.Localization.T("render.meshing"), ctx =>
			{
				var res = new Dictionary<Guid, List<Mesh>>();
				try
				{
					for (int i = 0; i < copies.Count; i++)
					{
						ctx.Step("render geometry", i, copies.Count);
						res[copies[i].Key] = MeshesOfCopy(copies[i].Value, mp);
					}
				}
				catch
				{
					DisposeAll(res);
					throw;
				}
				return res;
			}, discarded => DisposeAll(discarded));
			foreach (KeyValuePair<Guid, List<Mesh>> kv in made)
			{
				c.PreMeshed[kv.Key] = kv.Value;
			}
		}
		finally
		{
			foreach (KeyValuePair<Guid, GeometryBase> kv in copies)
			{
				kv.Value.Dispose();
			}
		}
	}

	private static void DisposeAll(Dictionary<Guid, List<Mesh>> meshes)
	{
		foreach (List<Mesh> done in meshes.Values)
		{
			foreach (Mesh m in done)
			{
				m.Dispose();
			}
		}
		meshes.Clear();
	}

	private static List<Mesh> MeshesOfCopy(GeometryBase g, MeshingParameters mp)
	{
		var meshes = new List<Mesh>();
		Brep brep = g as Brep;
		Brep temp = null;
		if (brep == null)
		{
			if (g is Extrusion ext)
			{
				temp = ext.ToBrep(true);
			}
			else if (g is Rhino.Geometry.Surface srf)
			{
				temp = srf.ToBrep();
			}
			brep = temp;
		}
		try
		{
			if (brep != null)
			{
				Mesh[] ms = Mesh.CreateFromBrep(brep, mp);
				if (ms != null)
				{
					meshes.AddRange(ms.Where(m => m != null));
				}
				return meshes;
			}
		}
		finally
		{
			temp?.Dispose();
		}
		if (g is SubD subd)
		{
			Mesh m = Mesh.CreateFromSubD(subd, 2);
			if (m != null)
			{
				meshes.Add(m);
			}
		}
		return meshes;
	}

	private static void AddObject(Context c, RhinoObject obj, Transform xf, MeshingParameters mp, int depth)
	{
		if (obj == null || !obj.IsValid || depth > 6)
		{
			return;
		}
		InstanceObject inst = obj as InstanceObject;
		if (inst != null)
		{
			if (depth == 0 && TryRebuilt(c, inst, xf))
			{
				return;
			}
			if (inst.InstanceDefinition == null)
			{
				c.Skipped++;
				return;
			}
			Transform inner = xf * inst.InstanceXform;
			foreach (RhinoObject child in inst.InstanceDefinition.GetObjects())
			{
				AddObject(c, child, inner, mp, depth + 1);
			}
			return;
		}
		int before = c.Builder.Scene.Instances.Count;
		AddGeometry(c, obj, xf, mp);
		if (c.Builder.Scene.Instances.Count == before)
		{
			c.Skipped++;
		}
		else
		{
			c.Objects++;
		}
	}

	/// <summary>Trees and figures carry their own settings: the library builds them again for the date and quality of this picture.</summary>
	private static bool TryRebuilt(Context c, InstanceObject inst, Transform outer)
	{
		string floraJson = inst.Attributes.GetUserString(FloraRecord.UserKeyData);
		Transform xf = outer * inst.InstanceXform;
		if (!string.IsNullOrEmpty(floraJson))
		{
			FloraRecord rec;
			try
			{
				rec = FloraRecord.FromJson(floraJson);
			}
			catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is InvalidOperationException || ex is FormatException)
			{
				return false;
			}
			if (rec.Kind != FloraKind.Tree)
			{
				return false;
			}
			TreeSpec spec = FloraEdit.ToSpec(rec, c.Place.Latitude, c.Place.Local.Date);
			spec.Date = c.Place.Local.Date;
			spec.Latitude = c.Place.Latitude;
			spec.Lod = c.Plan.Preset == QualityPreset.Draft ? TreeLod.Low : (c.Plan.Preset == QualityPreset.Good ? TreeLod.Medium : TreeLod.High);
			int mesh = c.Builder.TreeMeshQuantised(spec, out double heightScale);
			Mat4 metric = Metric(c, xf);
			c.Builder.Scene.AddInstance(mesh, metric * Mat4.Scale(heightScale, heightScale, heightScale), spec.SpeciesId, inst.Id.ToString());
			c.Trees.Add(new TreeSlot { InstanceIndex = c.Builder.Scene.Instances.Count - 1, Spec = spec, Transform = metric, Source = inst.Id.ToString() });
			Track(c, new Point3d(xf.M03, xf.M13, xf.M23));
			c.Objects++;
			return true;
		}
		if (!string.IsNullOrEmpty(inst.Attributes.GetUserString(FigureStamp.KeyKind)))
		{
			try
			{
				FigureKind kind = FigureStamp.Read(k => inst.Attributes.GetUserString(k), out FigurePersonOptions person, out FigureAnimalOptions animal, out FigureDetail detail);
				FigureDetail d = c.Plan.Preset == QualityPreset.Best ? FigureDetail.Medium : FigureDetail.Low;
				string key = kind == FigureKind.Person ? PersonSpecs.Key(person, d) : AnimalBuilder.Key(animal, d);
				if (!c.FigureMeshes.TryGetValue(key, out int mesh))
				{
					FigureMesh fm = kind == FigureKind.Person ? PersonBuilder.Build(person, d).Mesh : AnimalBuilder.Build(animal, d).Mesh;
					mesh = c.Builder.FigureMesh(fm, key);
					c.FigureMeshes[key] = mesh;
				}
				c.Builder.Scene.AddInstance(mesh, Metric(c, xf), "figure", inst.Id.ToString());
				Track(c, new Point3d(xf.M03, xf.M13, xf.M23));
				c.Objects++;
				return true;
			}
			catch (TerraException)
			{
				return false;
			}
		}
		return false;
	}

	private static void Track(Context c, Point3d p)
	{
		double z = (p.Z - c.Shift.Z) * c.Mpu;
		if (z < c.MinZ)
		{
			c.MinZ = z;
		}
	}

	/// <summary>The instance transform in metres relative to the shifted origin, for geometry that is already in metres (library meshes): rotation of the document transform, translation converted.</summary>
	private static Mat4 Metric(Context c, Transform xf)
	{
		Mat4 m = new Mat4();
		double s = Math.Pow(Math.Abs(Det3(xf)), 1.0 / 3.0);
		s = s > 1e-9 ? s : 1.0;
		double[] rot = { xf.M00 / s, xf.M01 / s, xf.M02 / s, xf.M10 / s, xf.M11 / s, xf.M12 / s, xf.M20 / s, xf.M21 / s, xf.M22 / s };
		m.M[0] = rot[0];
		m.M[1] = rot[1];
		m.M[2] = rot[2];
		m.M[4] = rot[3];
		m.M[5] = rot[4];
		m.M[6] = rot[5];
		m.M[8] = rot[6];
		m.M[9] = rot[7];
		m.M[10] = rot[8];
		m.M[3] = (xf.M03 - c.Shift.X) * c.Mpu;
		m.M[7] = (xf.M13 - c.Shift.Y) * c.Mpu;
		m.M[11] = (xf.M23 - c.Shift.Z) * c.Mpu;
		return m;
	}

	private static double Det3(Transform t)
	{
		return t.M00 * (t.M11 * t.M22 - t.M12 * t.M21) - t.M01 * (t.M10 * t.M22 - t.M12 * t.M20) + t.M02 * (t.M10 * t.M21 - t.M11 * t.M20);
	}

	private static void AddGeometry(Context c, RhinoObject obj, Transform xf, MeshingParameters mp)
	{
		GeometryBase g = obj.Geometry;
		List<Mesh> meshes = new List<Mesh>();
		Mesh mesh = g as Mesh;
		if (mesh != null)
		{
			meshes.Add(mesh);
		}
		else if (c.PreMeshed.TryGetValue(obj.Id, out List<Mesh> made))
		{
			meshes.AddRange(made); // made on a worker thread before the scene was built; Collect disposes them
		}
		if (meshes.Count == 0)
		{
			return;
		}
		string kind = obj.Attributes.GetUserString("Terra.Kind") ?? "";
		SceneKind sk = kind == "terrain" ? SceneKind.Terrain : (kind.StartsWith("city-", StringComparison.Ordinal) ? SceneKind.Building : (kind == "lawn" || obj.Attributes.GetUserString(FloraRecord.UserKeyKind) == "lawn" ? SceneKind.Lawn : SceneKind.Other));
		if (sk == SceneKind.Terrain)
		{
			c.HasTerrain = true;
		}
		foreach (Mesh m0 in meshes)
		{
			Mesh m = m0;
			if (!xf.IsIdentity)
			{
				m = (Mesh)m0.DuplicateShallow();
				m.Transform(xf);
			}
			SceneMesh sm = ToSceneMesh(c, obj, m, sk, kind);
			if (sm != null)
			{
				c.Builder.Scene.AddObject(sm, kind.Length > 0 ? kind : sm.Name, obj.Id.ToString());
			}
			if (!ReferenceEquals(m, m0))
			{
				m.Dispose(); // the transformed shallow copy; the original belongs to the document or to the pre-meshing step
			}
		}
	}

	private static SceneMesh ToSceneMesh(Context c, RhinoObject obj, Mesh m, SceneKind kind, string terraKind)
	{
		int nv = m.Vertices.Count;
		if (nv == 0 || m.Faces.Count == 0)
		{
			return null;
		}
		double[] xyzUnits = new double[nv * 3];
		float[] pos = new float[nv * 3];
		for (int i = 0; i < nv; i++)
		{
			Point3f p = m.Vertices[i];
			xyzUnits[3 * i] = p.X;
			xyzUnits[3 * i + 1] = p.Y;
			xyzUnits[3 * i + 2] = p.Z;
			pos[3 * i] = (float)((p.X - c.Shift.X) * c.Mpu);
			pos[3 * i + 1] = (float)((p.Y - c.Shift.Y) * c.Mpu);
			float z = (float)((p.Z - c.Shift.Z) * c.Mpu);
			pos[3 * i + 2] = z;
			if (z < c.MinZ)
			{
				c.MinZ = z;
			}
		}
		List<int> idx = new List<int>();
		foreach (MeshFace f in m.Faces)
		{
			idx.Add(f.A);
			idx.Add(f.B);
			idx.Add(f.C);
			if (f.IsQuad)
			{
				idx.Add(f.A);
				idx.Add(f.C);
				idx.Add(f.D);
			}
		}
		SceneMesh sm = new SceneMesh { Name = string.IsNullOrEmpty(obj.Name) ? obj.ObjectType.ToString() : obj.Name, Kind = kind, Pos = pos, Indices = idx.ToArray() };
		if (m.Normals.Count == nv)
		{
			float[] n = new float[nv * 3];
			for (int i = 0; i < nv; i++)
			{
				n[3 * i] = m.Normals[i].X;
				n[3 * i + 1] = m.Normals[i].Y;
				n[3 * i + 2] = m.Normals[i].Z;
			}
			sm.Normals = n;
		}
		int mat = MaterialOf(c, obj, sm, xyzUnits, kind, terraKind, m);
		sm.TriMaterial = Enumerable.Repeat(mat, sm.TriangleCount).ToArray();
		return sm;
	}

	private static int MaterialOf(Context c, RhinoObject obj, SceneMesh sm, double[] xyzUnits, SceneKind kind, string terraKind, Mesh m)
	{
		// 1. a Terrain Builder material stamp: the library material with its mapping
		if (MaterialStamp.TryRead(k => obj.Attributes.GetUserString(k), out PbrMaterial pm, out MaterialStyle style, out MappingPlan plan))
		{
			int mi = c.Builder.Bank.FromLibrary(pm.Id, style);
			if (plan != null)
			{
				double[] nrm = new double[sm.Pos.Length];
				float[] fn = sm.ComputeNormals();
				for (int i = 0; i < nrm.Length; i++)
				{
					nrm[i] = fn[i];
				}
				double[] uv = plan.VertexUvs(xyzUnits, nrm);
				sm.Uv = uv.Select(v => (float)v).ToArray();
			}
			return mi;
		}
		// 2. terrain without a material: the library ground (the colours painted by the style tools already contain light)
		if (kind == SceneKind.Terrain)
		{
			int mi = c.Builder.Bank.FromLibrary("grass-lawn");
			sm.Uv = PlanarUv(sm.Pos, c.Builder.Scene.Materials[mi].TileMetres);
			return mi;
		}
		// 3. the Rhino material of the object
		Material rm = null;
		try
		{
			rm = obj.GetMaterial(true);
		}
		catch (InvalidOperationException)
		{
			rm = null;
		}
		bool lawn = kind == SceneKind.Lawn;
		if (rm == null)
		{
			c.WithoutMaterial++;
			return c.Builder.Bank.Plain("neutral grey", 0xB0B0B0, 0.8);
		}
		int argb = rm.DiffuseColor.ToArgb() & 0xFFFFFF;
		string key = "rh:" + rm.Name + ":" + argb.ToString("X6", CultureInfo.InvariantCulture) + ":" + Rm.Inv(rm.Transparency) + ":" + Rm.Inv(rm.Shine) + ":" + Rm.Inv(rm.IndexOfRefraction) + (lawn ? ":lawn" : "");
		int idx = c.Builder.Bank.Custom(key, () => new SceneMaterial
		{
			Name = string.IsNullOrEmpty(rm.Name) ? "rhino material" : rm.Name,
			BaseColor = Col.FromSrgbPacked(argb),
			Roughness = Rm.Clamp(1.0 - rm.Shine / 255.0, 0.05, 1.0),
			Metallic = 0.0,
			Transmission = Rm.Sat(rm.Transparency),
			Ior = Math.Max(1.0, rm.IndexOfRefraction),
			Thin = true,
			CanSnow = rm.Transparency < 0.3,
			SeasonalGround = lawn,
		});
		if (m.TextureCoordinates.Count == m.Vertices.Count && m.TextureCoordinates.Count > 0)
		{
			// the document's own texture coordinates are kept for completeness; no image is read from a Rhino material
			sm.Uv = null;
		}
		return idx;
	}

	private static float[] PlanarUv(float[] pos, double tileMetres)
	{
		float[] uv = new float[pos.Length / 3 * 2];
		double inv = 1.0 / Math.Max(0.01, tileMetres);
		for (int i = 0; i < pos.Length / 3; i++)
		{
			uv[2 * i] = (float)(pos[3 * i] * inv);
			uv[2 * i + 1] = (float)(pos[3 * i + 1] * inv);
		}
		return uv;
	}

	/// <summary>The camera of a Rhino viewport in scene coordinates (metres, shifted). Parallel views become orthographic cameras.</summary>
	public static RenderCamera CameraOf(Rhino.Display.RhinoViewport vp, CollectedScene cs, out double aspect)
	{
		double mpu = 1.0 / cs.UnitsPerMetre;
		Point3d eye = vp.CameraLocation;
		Point3d target = vp.CameraTarget;
		Vector3d up = vp.CameraUp;
		System.Drawing.Size size = vp.Size;
		aspect = size.Height > 0 ? (double)size.Width / size.Height : 16.0 / 9.0;
		RenderCamera cam = new RenderCamera
		{
			Eye = new RV3((eye.X - cs.Shift.X) * mpu, (eye.Y - cs.Shift.Y) * mpu, (eye.Z - cs.Shift.Z) * mpu),
			Target = new RV3((target.X - cs.Shift.X) * mpu, (target.Y - cs.Shift.Y) * mpu, (target.Z - cs.Shift.Z) * mpu),
			Up = new RV3(up.X, up.Y, up.Z),
		};
		if (vp.GetFrustum(out double l, out double r, out double b, out double t, out double near, out double far))
		{
			if (vp.IsParallelProjection)
			{
				cam.Kind = CameraKind.Orthographic;
				cam.OrthoHeight = Math.Max(1e-3, (t - b) * mpu);
			}
			else
			{
				cam.Kind = CameraKind.Perspective;
				cam.FovDeg = Rm.Clamp(2.0 * Math.Atan((t - b) * 0.5 / Math.Max(near, 1e-9)) / Rm.DegToRad, 5.0, 150.0);
			}
		}
		else
		{
			cam.Kind = CameraKind.Perspective;
			cam.FovDeg = 50.0;
		}
		return cam;
	}
}
