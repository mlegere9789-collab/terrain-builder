using Rhino.Geometry;
using Terra.Core;
using Terra.Verify;

namespace Terra.RhinoBuild;

public static class DeviationMesh
{
	public static Mesh Build(IElevationSource src, Aoi aoi, double[] verts, int[] tris, ModelTransform xf, double scale)
	{
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Expected O, but got Unknown
		(GridWindow window, float[] diff) tuple = Verifier.NodeDifferences(src, aoi, verts, tris, xf);
		GridWindow item = tuple.window;
		float[] item2 = tuple.diff;
		GridInfo info = src.Info;
		Mesh val = new Mesh();
		int[] array = new int[item.Count];
		Compat.Fill(array, -1);
		float[] array2 = new float[item.Count];
		src.Read(item, array2);
		for (int i = 0; i < item.Rows; i++)
		{
			for (int j = 0; j < item.Cols; j++)
			{
				int num = i * item.Cols + j;
				if (!float.IsNaN(item2[num]))
				{
					var (num2, num3, num4) = xf.Apply(info.X(item.Col0 + j), info.Y(item.Row0 + i), array2[num]);
					array[num] = val.Vertices.Add(num2, num3, num4 + 0.0);
					val.VertexColors.Add(DeviationMap.Color(item2[num], scale));
				}
			}
		}
		for (int k = 0; k < item.Rows - 1; k++)
		{
			for (int l = 0; l < item.Cols - 1; l++)
			{
				int num5 = array[k * item.Cols + l];
				int num6 = array[k * item.Cols + l + 1];
				int num7 = array[(k + 1) * item.Cols + l];
				int num8 = array[(k + 1) * item.Cols + l + 1];
				if (num5 >= 0 && num6 >= 0 && num7 >= 0 && num8 >= 0)
				{
					val.Faces.AddFace(num5, num7, num8, num6);
				}
			}
		}
		val.Normals.ComputeNormals();
		return val;
	}
}
