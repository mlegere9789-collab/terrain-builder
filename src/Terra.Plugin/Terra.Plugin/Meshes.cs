using System.Collections.Generic;
using Rhino.Geometry;

namespace Terra.Plugin;

internal static class Meshes
{
	public static (double[] v, int[] t) ToArrays(Mesh mesh)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		double[] array = new double[mesh.Vertices.Count * 3];
		List<int> list = new List<int>();
		for (int i = 0; i < mesh.Vertices.Count; i++)
		{
			Point3d val = mesh.Vertices.Point3dAt(i);
			array[3 * i] = val.X;
			array[3 * i + 1] = val.Y;
			array[3 * i + 2] = val.Z;
		}
		foreach (MeshFace face in mesh.Faces)
		{
			MeshFace current = face;
			list.Add(current.A);
			list.Add(current.B);
			list.Add(current.C);
			if (current.IsQuad)
			{
				list.Add(current.A);
				list.Add(current.C);
				list.Add(current.D);
			}
		}
		return (v: array, t: list.ToArray());
	}
}
