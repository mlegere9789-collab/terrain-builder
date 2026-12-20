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
			array[3 * i] = ((Point3d)(ref val)).X;
			array[3 * i + 1] = ((Point3d)(ref val)).Y;
			array[3 * i + 2] = ((Point3d)(ref val)).Z;
		}
		foreach (MeshFace face in mesh.Faces)
		{
			MeshFace current = face;
			list.Add(((MeshFace)(ref current)).A);
			list.Add(((MeshFace)(ref current)).B);
			list.Add(((MeshFace)(ref current)).C);
			if (((MeshFace)(ref current)).IsQuad)
			{
				list.Add(((MeshFace)(ref current)).A);
				list.Add(((MeshFace)(ref current)).C);
				list.Add(((MeshFace)(ref current)).D);
			}
		}
		return (v: array, t: list.ToArray());
	}
}
