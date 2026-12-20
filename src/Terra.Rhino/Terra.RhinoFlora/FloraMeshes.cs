using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino.Geometry;
using Terra.Flora;

namespace Terra.RhinoFlora;

/// <summary>Converts flora meshes to RhinoCommon meshes, one mesh per material slot. Pure geometry: safe to run on a worker thread (no document access).</summary>
public static class FloraMeshes
{
	public sealed class Part
	{
		public Slot Slot;

		public Mesh Mesh;
	}

	/// <param name="doublePrecision">Keep double precision vertices (needed for lawns at large world coordinates).</param>
	public static List<Part> ToRhino(FMesh m, double unitsPerMetre, bool doublePrecision)
	{
		List<Part> parts = new List<Part>();
		Vec3[] normals = m.Normals();
		for (int s = 0; s < 8; s++)
		{
			Mesh mesh = null;
			Dictionary<int, int> map = null;
			for (int t = 0; t < m.TriangleCount; t++)
			{
				if (m.TriSlot[t] != s)
				{
					continue;
				}
				if (mesh == null)
				{
					mesh = new Mesh();
					if (doublePrecision)
					{
						mesh.Vertices.UseDoublePrecisionVertices = true;
					}
					map = new Dictionary<int, int>();
				}
				int[] idx = new int[3];
				for (int k = 0; k < 3; k++)
				{
					int v = m.T[3 * t + k];
					int j;
					if (!map.TryGetValue(v, out j))
					{
						j = mesh.Vertices.Count;
						Vec3 p = m.V[v];
						if (doublePrecision)
						{
							mesh.Vertices.Add(p.X * unitsPerMetre, p.Y * unitsPerMetre, p.Z * unitsPerMetre);
						}
						else
						{
							mesh.Vertices.Add((float)(p.X * unitsPerMetre), (float)(p.Y * unitsPerMetre), (float)(p.Z * unitsPerMetre));
						}
						int c = m.Color[v];
						if (c >= 0)
						{
							mesh.VertexColors.Add(Color.FromArgb((c >> 16) & 255, (c >> 8) & 255, c & 255));
						}
						mesh.TextureCoordinates.Add((float)m.UV[v].X, (float)m.UV[v].Y);
						mesh.Normals.Add((float)normals[v].X, (float)normals[v].Y, (float)normals[v].Z);
						map[v] = j;
					}
					idx[k] = j;
				}
				mesh.Faces.AddFace(idx[0], idx[1], idx[2]);
			}
			if (mesh != null)
			{
				if (mesh.VertexColors.Count != mesh.Vertices.Count)
				{
					mesh.VertexColors.Clear();
				}
				mesh.Compact();
				Part part = new Part();
				part.Slot = (Slot)s;
				part.Mesh = mesh;
				parts.Add(part);
			}
		}
		return parts;
	}
}
