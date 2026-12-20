using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>
/// Turns Rhino objects into plain triangle meshes (Terra.Sun.TriMesh) in model units. Taking the copies of the geometry is the only part that touches the document and runs on the UI thread
/// (<see cref="TakeSnapshot"/>, a plain copy of each geometry); the meshing of breps, extrusions, surfaces and SubD, which is slow, runs on a worker thread on those copies
/// (<see cref="Collect"/> does both, with progress and Esc through NativeStage), and the copies and the meshes made are disposed afterwards (AUD-2 m-1, m-9).
/// </summary>
public static class RhinoSunGeometry
{
	/// <summary>One piece of geometry to mesh: a standalone copy (shared between the instances of a block), where it goes and which object it came from.</summary>
	public sealed class SnapshotItem
	{
		public GeometryBase Geometry;

		public Transform Xf;

		public string Tag;
	}

	/// <summary>Standalone copies of the geometry of some objects. Owns the copies; dispose it when the meshing is done.</summary>
	public sealed class Snapshot : IDisposable
	{
		public readonly List<SnapshotItem> Items = new List<SnapshotItem>();

		/// <summary>The objects that were looked at (valid ones).</summary>
		public int Objects;

		internal readonly List<GeometryBase> Owned = new List<GeometryBase>();

		public void Dispose()
		{
			foreach (GeometryBase g in Owned)
			{
				g.Dispose();
			}
			Owned.Clear();
			Items.Clear();
		}
	}

	/// <summary>UI thread: copies the geometry of the objects (block instances by their definition; a definition's geometry is copied once however many instances there are).</summary>
	public static Snapshot TakeSnapshot(IEnumerable<RhinoObject> objects)
	{
		var snap = new Snapshot();
		var cache = new Dictionary<Guid, GeometryBase>();
		foreach (RhinoObject o in objects)
		{
			if (o == null || !o.IsValid)
			{
				continue;
			}
			snap.Objects++;
			var inst = o as InstanceObject;
			if (inst != null)
			{
				SnapInstance(snap, cache, inst, Transform.Identity, o.Id.ToString(), 0);
			}
			else
			{
				SnapGeometry(snap, cache, o, Transform.Identity, o.Id.ToString());
			}
		}
		return snap;
	}

	private static void SnapInstance(Snapshot snap, Dictionary<Guid, GeometryBase> cache, InstanceObject inst, Transform outer, string tag, int depth)
	{
		if (depth > 8 || inst.InstanceDefinition == null)
		{
			return;
		}
		Transform xf = outer * inst.InstanceXform;
		foreach (RhinoObject child in inst.InstanceDefinition.GetObjects())
		{
			var nested = child as InstanceObject;
			if (nested != null)
			{
				SnapInstance(snap, cache, nested, xf, tag, depth + 1);
			}
			else
			{
				SnapGeometry(snap, cache, child, xf, tag);
			}
		}
	}

	private static void SnapGeometry(Snapshot snap, Dictionary<Guid, GeometryBase> cache, RhinoObject o, Transform xf, string tag)
	{
		GeometryBase g = o.Geometry;
		if (!(g is Mesh) && !(g is Brep) && !(g is Extrusion) && !(g is Rhino.Geometry.Surface) && !(g is SubD))
		{
			return;
		}
		GeometryBase copy;
		if (!cache.TryGetValue(o.Id, out copy))
		{
			copy = g.Duplicate();
			cache[o.Id] = copy;
			snap.Owned.Add(copy);
		}
		snap.Items.Add(new SnapshotItem { Geometry = copy, Xf = xf, Tag = tag });
	}

	/// <summary>Any thread: meshes the copies. Meshes made here are disposed before it returns. Calls <paramref name="check"/> (cancellation and progress) between items.</summary>
	public static List<TriMesh> MeshSnapshot(Snapshot snap, Action<string> check)
	{
		var res = new List<TriMesh>();
		MeshingParameters mp = MeshingParameters.FastRenderMesh;
		var made = new Dictionary<GeometryBase, List<Mesh>>();
		var owned = new List<Mesh>();
		try
		{
			foreach (SnapshotItem item in snap.Items)
			{
				check?.Invoke(Terra.Core.Localization.T("check.sungeometry"));
				List<Mesh> meshes;
				if (!made.TryGetValue(item.Geometry, out meshes))
				{
					meshes = MeshesOf(item.Geometry, mp, owned);
					made[item.Geometry] = meshes;
				}
				foreach (Mesh m in meshes)
				{
					AddMesh(res, m, item.Xf, item.Tag);
				}
			}
		}
		finally
		{
			foreach (Mesh m in owned)
			{
				m.Dispose();
			}
		}
		return res;
	}

	private static List<Mesh> MeshesOf(GeometryBase g, MeshingParameters mp, List<Mesh> owned)
	{
		var list = new List<Mesh>();
		var mesh = g as Mesh;
		if (mesh != null)
		{
			list.Add(mesh); // the snapshot owns it
			return list;
		}
		Brep brep = g as Brep;
		Brep temp = null;
		if (brep == null)
		{
			var ext = g as Extrusion;
			if (ext != null)
			{
				temp = ext.ToBrep(true);
			}
			else
			{
				var srf = g as Rhino.Geometry.Surface;
				if (srf != null)
				{
					temp = srf.ToBrep();
				}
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
					foreach (Mesh m in ms)
					{
						if (m != null)
						{
							owned.Add(m);
							list.Add(m);
						}
					}
				}
				return list;
			}
		}
		finally
		{
			if (temp != null)
			{
				temp.Dispose();
			}
		}
		var subd = g as SubD;
		if (subd != null)
		{
			Mesh m = Mesh.CreateFromSubD(subd, 2);
			if (m != null)
			{
				owned.Add(m);
				list.Add(m);
			}
		}
		return list;
	}

	/// <summary>Meshes of the objects: meshes as they are (quads split), breps, extrusions, SubD and surfaces through a fast render mesh, block instances by their definition. Objects of other types are ignored. The geometry is copied here (UI thread) and meshed on a worker with progress and Esc.</summary>
	public static List<TriMesh> Collect(RhinoDoc doc, IEnumerable<RhinoObject> objects, out int skipped)
	{
		using (Snapshot snap = TakeSnapshot(objects))
		{
			int total = snap.Objects;
			List<TriMesh> res = MeshOnWorker(snap);
			skipped = total - res.Select(m => m.Tag).Distinct().Count();
			return res;
		}
	}

	private static List<TriMesh> MeshOnWorker(Snapshot snap)
	{
		if (snap.Items.Count == 0)
		{
			return new List<TriMesh>();
		}
		return Terra.RhinoBuild.NativeStage.Run(Terra.Core.Localization.T("sun.meshing"), ctx => MeshSnapshot(snap, what => ctx.Check(what)));
	}

	/// <summary>Visible, non-hidden objects of the document that can cast shadows.</summary>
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

	private static void AddMesh(List<TriMesh> res, Mesh m, Transform xf, string tag)
	{
		int nv = m.Vertices.Count;
		var v = new double[3 * nv];
		for (int i = 0; i < nv; i++)
		{
			Point3d p = m.Vertices.Point3dAt(i);
			p.Transform(xf);
			v[3 * i] = p.X;
			v[3 * i + 1] = p.Y;
			v[3 * i + 2] = p.Z;
		}
		var t = new List<int>(m.Faces.Count * 6);
		foreach (MeshFace f in m.Faces)
		{
			t.Add(f.A);
			t.Add(f.B);
			t.Add(f.C);
			if (f.IsQuad)
			{
				t.Add(f.A);
				t.Add(f.C);
				t.Add(f.D);
			}
		}
		if (t.Count > 0)
		{
			res.Add(new TriMesh(v, t.ToArray()) { Tag = tag });
		}
	}

	/// <summary>Bounding box size facts of the meshes for the planner.</summary>
	public static SceneStats Stats(IReadOnlyList<TriMesh> casters, IReadOnlyList<TriMesh> receivers, SurfaceKind kind)
	{
		var s = new SceneStats();
		double[] mn = { double.MaxValue, double.MaxValue, double.MaxValue }, mx = { double.MinValue, double.MinValue, double.MinValue };
		foreach (TriMesh m in casters.Concat(receivers))
		{
			for (int i = 0; i < m.VertexCount; i++)
			{
				for (int k = 0; k < 3; k++)
				{
					double c = m.Vertices[3 * i + k];
					mn[k] = Math.Min(mn[k], c);
					mx[k] = Math.Max(mx[k], c);
				}
			}
			s.Triangles += m.TriangleCount;
		}
		if (mn[0] <= mx[0])
		{
			s.Diagonal = Math.Sqrt((mx[0] - mn[0]) * (mx[0] - mn[0]) + (mx[1] - mn[1]) * (mx[1] - mn[1]) + (mx[2] - mn[2]) * (mx[2] - mn[2]));
		}
		foreach (TriMesh m in receivers)
		{
			for (int t = 0; t < m.TriangleCount; t++)
			{
				if (Sampler.Accepts(kind, m.Normal(t)))
				{
					s.ReceiverArea += m.Area(t);
				}
			}
		}
		return s;
	}
}
