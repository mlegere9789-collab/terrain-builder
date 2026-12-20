using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>Turns Rhino objects into plain triangle meshes (Terra.Sun.TriMesh) in model units. Must run on the UI thread; everything after it works on the copies and may run on workers.</summary>
public static class RhinoSunGeometry
{
	/// <summary>Meshes of the objects: meshes as they are (quads split), breps, extrusions, SubD and surfaces through a fast render mesh, block instances by their definition. Objects of other types are ignored.</summary>
	public static List<TriMesh> Collect(RhinoDoc doc, IEnumerable<RhinoObject> objects, out int skipped)
	{
		var res = new List<TriMesh>();
		skipped = 0;
		MeshingParameters mp = MeshingParameters.FastRenderMesh;
		foreach (RhinoObject o in objects)
		{
			if (o == null || !o.IsValid)
			{
				continue;
			}
			int before = res.Count;
			var inst = o as InstanceObject;
			if (inst != null)
			{
				AddInstance(res, inst, Transform.Identity, o.Id.ToString(), mp, 0);
			}
			else
			{
				Add(res, o.Geometry, Transform.Identity, o.Id.ToString(), mp, 0);
			}
			if (res.Count == before)
			{
				skipped++;
			}
		}
		return res;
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

	private static void AddInstance(List<TriMesh> res, InstanceObject inst, Transform outer, string tag, MeshingParameters mp, int depth)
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
				AddInstance(res, nested, xf, tag, mp, depth + 1);
			}
			else
			{
				Add(res, child.Geometry, xf, tag, mp, depth + 1);
			}
		}
	}

	private static void Add(List<TriMesh> res, GeometryBase g, Transform xf, string tag, MeshingParameters mp, int depth)
	{
		if (g == null)
		{
			return;
		}
		var mesh = g as Mesh;
		if (mesh != null)
		{
			AddMesh(res, mesh, xf, tag);
			return;
		}
		var brep = g as Brep;
		if (brep != null)
		{
			AddMeshes(res, Mesh.CreateFromBrep(brep, mp), xf, tag);
			return;
		}
		var ext = g as Extrusion;
		if (ext != null)
		{
			Brep b = ext.ToBrep(true);
			if (b != null)
			{
				AddMeshes(res, Mesh.CreateFromBrep(b, mp), xf, tag);
			}
			return;
		}
		var srf = g as Rhino.Geometry.Surface;
		if (srf != null)
		{
			Brep b = srf.ToBrep();
			if (b != null)
			{
				AddMeshes(res, Mesh.CreateFromBrep(b, mp), xf, tag);
			}
			return;
		}
		var subd = g as SubD;
		if (subd != null)
		{
			Mesh m = Mesh.CreateFromSubD(subd, 2);
			if (m != null)
			{
				AddMesh(res, m, xf, tag);
			}
		}
	}

	private static void AddMeshes(List<TriMesh> res, Mesh[] meshes, Transform xf, string tag)
	{
		if (meshes == null)
		{
			return;
		}
		foreach (Mesh m in meshes)
		{
			if (m != null)
			{
				AddMesh(res, m, xf, tag);
			}
		}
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
