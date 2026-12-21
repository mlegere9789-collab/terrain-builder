using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>The triangles of one mesh that share a material (and are either under snow or not).</summary>
public sealed class ExportPrimitive
{
	public int Material { get; set; }

	public List<int> Triangles { get; } = new List<int>();
}

public sealed class ExportMeshPlan
{
	public int SceneMesh { get; set; }

	public SceneMesh Mesh { get; set; }

	public List<ExportPrimitive> Primitives { get; } = new List<ExportPrimitive>();
}

/// <summary>Which meshes are written, how their triangles are grouped, and the materials and images. Shared by the glTF and USD writers so that both files say the same thing.</summary>
public sealed class ExportPlan
{
	public RenderScene Scene { get; set; }

	public ExportAssets Assets { get; set; }

	/// <summary>Only the meshes that at least one instance uses, in scene order.</summary>
	public List<ExportMeshPlan> Meshes { get; } = new List<ExportMeshPlan>();

	/// <summary>Scene mesh index to position in <see cref="Meshes"/>, or -1.</summary>
	public int[] MeshSlot { get; set; }

	public long Triangles { get; set; }

	public static ExportPlan Build(RenderScene scene, string textureFolder = "textures")
	{
		ExportPlan p = new ExportPlan { Scene = scene, Assets = ExportAssets.Build(scene, textureFolder) };
		p.MeshSlot = new int[scene.Meshes.Count];
		for (int i = 0; i < p.MeshSlot.Length; i++)
		{
			p.MeshSlot[i] = -1;
		}
		foreach (SceneInstance inst in scene.Instances)
		{
			if (inst.Mesh < 0 || inst.Mesh >= scene.Meshes.Count || p.MeshSlot[inst.Mesh] >= 0)
			{
				continue;
			}
			SceneMesh m = scene.Meshes[inst.Mesh];
			if (m.TriangleCount == 0)
			{
				continue;
			}
			ExportMeshPlan mp = new ExportMeshPlan { SceneMesh = inst.Mesh, Mesh = m };
			SortedDictionary<int, ExportPrimitive> groups = new SortedDictionary<int, ExportPrimitive>();
			for (int t = 0; t < m.TriangleCount; t++)
			{
				int mat = t < m.TriMaterial.Length ? m.TriMaterial[t] : 0;
				mat = Math.Max(0, Math.Min(scene.Materials.Count - 1, mat));
				int em = p.Assets.Plain(mat);
				if (m.Snow != null && scene.Materials[mat].CanSnow)
				{
					double s = (m.Snow[m.Indices[3 * t]] + m.Snow[m.Indices[3 * t + 1]] + m.Snow[m.Indices[3 * t + 2]]) / 3.0;
					if (s >= ExportAssets.SnowThreshold)
					{
						em = p.Assets.Snow(mat);
					}
				}
				if (!groups.TryGetValue(em, out ExportPrimitive prim))
				{
					prim = new ExportPrimitive { Material = em };
					groups[em] = prim;
				}
				prim.Triangles.Add(t);
			}
			mp.Primitives.AddRange(groups.Values);
			p.MeshSlot[inst.Mesh] = p.Meshes.Count;
			p.Meshes.Add(mp);
			p.Triangles += m.TriangleCount;
		}
		return p;
	}

	/// <summary>Total triangles counting every instance.</summary>
	public long InstancedTriangles
	{
		get
		{
			long n = 0;
			foreach (SceneInstance i in Scene.Instances)
			{
				if (i.Mesh >= 0 && i.Mesh < MeshSlot.Length && MeshSlot[i.Mesh] >= 0)
				{
					n += Scene.Meshes[i.Mesh].TriangleCount;
				}
			}
			return n;
		}
	}
}
