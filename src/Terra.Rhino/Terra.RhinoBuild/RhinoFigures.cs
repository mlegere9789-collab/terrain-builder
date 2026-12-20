using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Terra.Core;
using Terra.Figures;

namespace Terra.RhinoBuild;

/// <summary>Compile-only Rhino shell of the figures module: turns a <see cref="FigureMesh"/> into block definitions and instances. Every decision is made by the Terra.Figures helpers.</summary>
public static class RhinoFigures
{
	public static int EnsureLayer(RhinoDoc doc, string fullPath)
	{
		string path = string.IsNullOrWhiteSpace(fullPath) ? "Terrain Builder::Figures" : fullPath.Trim();
		int idx = doc.Layers.FindByFullPath(path, -1);
		if (idx >= 0)
		{
			return idx;
		}
		idx = doc.Layers.AddPath(path);
		return idx;
	}

	/// <summary>Meshes of one figure in model units: one per material, or a single textured mesh when a texture is used.</summary>
	public static List<(Mesh mesh, MaterialInfo material)> ToMeshes(FigureMesh fm, double unitsPerMetre, bool textured)
	{
		List<(Mesh, MaterialInfo)> result = new List<(Mesh, MaterialInfo)>();
		if (textured)
		{
			result.Add((Build(fm, unitsPerMetre, -1, true), new MaterialInfo { Key = "Atlas", Rgb = 0xFFFFFF, Roughness = 0.7 }));
			return result;
		}
		for (int m = 0; m < fm.Materials.Count; m++)
		{
			Mesh mesh = Build(fm, unitsPerMetre, m, false);
			if (mesh != null && mesh.Faces.Count > 0)
			{
				result.Add((mesh, fm.Materials[m]));
			}
		}
		return result;
	}

	private static Mesh Build(FigureMesh fm, double scale, int material, bool uv)
	{
		Mesh mesh = new Mesh();
		Dictionary<int, int> map = new Dictionary<int, int>();
		for (int t = 0; t < fm.TriangleCount; t++)
		{
			if (material >= 0 && fm.TriangleMaterial[t] != material)
			{
				continue;
			}
			int[] idx = new int[3];
			for (int k = 0; k < 3; k++)
			{
				int v = fm.Triangles[t * 3 + k];
				if (!map.TryGetValue(v, out int nv))
				{
					nv = mesh.Vertices.Add(fm.Vertices[v * 3] * scale, fm.Vertices[v * 3 + 1] * scale, fm.Vertices[v * 3 + 2] * scale);
					mesh.Normals.SetNormal(nv, fm.Normals[v * 3], fm.Normals[v * 3 + 1], fm.Normals[v * 3 + 2]);
					if (uv)
					{
						mesh.TextureCoordinates.Add(fm.Uv[v * 2], fm.Uv[v * 2 + 1]);
					}
					map[v] = nv;
				}
				idx[k] = nv;
			}
			mesh.Faces.AddFace(idx[0], idx[1], idx[2]);
		}
		mesh.Compact();
		return mesh;
	}

	private static int EnsureMaterial(RhinoDoc doc, string name, int rgb, double roughness, double opacity, string texturePath)
	{
		int idx = doc.Materials.Find(name, true);
		if (idx >= 0)
		{
			return idx;
		}
		Material m = new Material { Name = name };
		m.DiffuseColor = Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
		m.Shine = (1.0 - M01(roughness)) * Material.MaxShine * 0.5;
		m.Transparency = 1.0 - M01(opacity);
		if (texturePath != null)
		{
			m.DiffuseColor = Color.White;
			m.SetBitmapTexture(texturePath);
		}
		return doc.Materials.Add(m);
	}

	private static double M01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

	/// <summary>Creates (or reuses, when a block of that name exists) the block definition of a figure. Returns its index.</summary>
	public static int EnsureBlock(RhinoDoc doc, string blockName, FigureMesh fm, string description, bool texture, string textureFolder)
	{
		InstanceDefinition existing = doc.InstanceDefinitions.Find(blockName, true);
		if (existing != null)
		{
			return existing.Index;
		}
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		string texturePath = null;
		if (texture)
		{
			Directory.CreateDirectory(textureFolder);
			texturePath = Path.Combine(textureFolder, blockName + ".png");
			File.WriteAllBytes(texturePath, FigureTexture.AtlasPng(fm, 1024));
		}
		List<GeometryBase> geo = new List<GeometryBase>();
		List<ObjectAttributes> att = new List<ObjectAttributes>();
		foreach ((Mesh mesh, MaterialInfo mat) in ToMeshes(fm, upm, texture))
		{
			ObjectAttributes a = new ObjectAttributes
			{
				MaterialSource = ObjectMaterialSource.MaterialFromObject,
				MaterialIndex = EnsureMaterial(doc, texture ? "Terrain figure " + blockName : "Terrain figure " + mat.Key + " " + FigureColours.Hex(mat.Rgb), mat.Rgb, mat.Roughness, mat.Opacity, texturePath),
				Name = mat.Key
			};
			geo.Add(mesh);
			att.Add(a);
		}
		try
		{
			return doc.InstanceDefinitions.Add(blockName, description, Point3d.Origin, geo, att);
		}
		finally
		{
			foreach (GeometryBase g in geo)
			{
				g.Dispose(); // Rhino copies the geometry into the definition
			}
		}
	}

	public static Transform InstanceTransform(RhinoDoc doc, double x, double y, double z, double headingDeg, double scale)
	{
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		Transform rot = Transform.Rotation(FigurePlacement.YawRadians(headingDeg), Vector3d.ZAxis, Point3d.Origin);
		Transform sc = Transform.Scale(Point3d.Origin, scale);
		Transform tr = Transform.Translation(x, y, z);
		return tr * rot * sc;
	}

	public static Guid AddInstance(RhinoDoc doc, int blockIndex, Transform xform, IDictionary<string, string> stamp, int layerIndex)
	{
		ObjectAttributes a = new ObjectAttributes { LayerIndex = layerIndex };
		if (stamp != null)
		{
			foreach (KeyValuePair<string, string> kv in stamp)
			{
				a.SetUserString(kv.Key, kv.Value);
			}
		}
		return doc.Objects.AddInstanceObject(blockIndex, xform, a);
	}

	/// <summary>Reads the stamp of a selected object; throws E1303/E1304 when it is not a readable figure.</summary>
	public static FigureKind ReadStamp(RhinoObject obj, out FigurePersonOptions person, out FigureAnimalOptions animal, out FigureDetail detail)
	{
		return FigureStamp.Read(k => obj.Attributes.GetUserString(k), out person, out animal, out detail);
	}

	/// <summary>The terrain meshes of the document: objects carrying the Terrain Builder job stamp, visible and unlocked or locked alike.</summary>
	public static List<Mesh> TerrainMeshes(RhinoDoc doc)
	{
		List<Mesh> list = new List<Mesh>();
		foreach (RhinoObject o in doc.Objects.GetObjectList(ObjectType.Mesh))
		{
			if (o.IsDeleted || !o.Visible)
			{
				continue;
			}
			if (string.IsNullOrEmpty(o.Attributes.GetUserString(StampKeys.Job)))
			{
				continue;
			}
			if (o.Geometry is Mesh m)
			{
				list.Add(m);
			}
		}
		return list;
	}

	/// <summary>Height of the highest terrain mesh surface below (x, y) in model units, or null when no terrain mesh lies there.</summary>
	public static double? TerrainHeight(IList<Mesh> meshes, double x, double y)
	{
		double? best = null;
		foreach (Mesh m in meshes)
		{
			BoundingBox bb = m.GetBoundingBox(false);
			if (x < bb.Min.X || x > bb.Max.X || y < bb.Min.Y || y > bb.Max.Y)
			{
				continue;
			}
			Ray3d ray = new Ray3d(new Point3d(x, y, bb.Max.Z + 1.0), new Vector3d(0, 0, -1));
			double t = Intersection.MeshRay(m, ray);
			if (t >= 0)
			{
				double z = bb.Max.Z + 1.0 - t;
				if (!best.HasValue || z > best.Value)
				{
					best = z;
				}
			}
		}
		return best;
	}

	/// <summary>Points of a closed planar curve in model units, as a polygon (corners of a polyline, else a fine subdivision).</summary>
	public static List<(double x, double y)> CurvePolygon(Curve curve)
	{
		List<(double, double)> pts = new List<(double, double)>();
		if (curve.TryGetPolyline(out Polyline pl))
		{
			for (int i = 0; i < pl.Count - (curve.IsClosed ? 1 : 0); i++)
			{
				pts.Add((pl[i].X, pl[i].Y));
			}
			return pts;
		}
		double len = curve.GetLength();
		int n = Math.Max(24, Math.Min(400, (int)Math.Ceiling(len / Math.Max(len / 200.0, 1e-9))));
		Point3d[] p;
		curve.DivideByCount(n, true, out p);
		if (p != null)
		{
			for (int i = 0; i < p.Length - (curve.IsClosed ? 1 : 0); i++)
			{
				pts.Add((p[i].X, p[i].Y));
			}
		}
		return pts;
	}
}
