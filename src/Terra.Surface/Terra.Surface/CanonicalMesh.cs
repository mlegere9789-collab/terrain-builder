using System;
using Terra.Core;

namespace Terra.Surface;

public static class CanonicalMesh
{
	public static int[] Triangles(int[] tris)
	{
		int num = tris.Length / 3;
		long[] array = new long[num];
		int[] array2 = new int[num];
		int[] array3 = new int[num];
		for (int i = 0; i < num; i++)
		{
			int num2 = tris[3 * i];
			int num3 = tris[3 * i + 1];
			int num4 = tris[3 * i + 2];
			if (num3 < num2 && num3 < num4)
			{
				int num5 = num3;
				int num6 = num4;
				num4 = num2;
				num3 = num6;
				num2 = num5;
			}
			else if (num4 < num2 && num4 < num3)
			{
				int num7 = num4;
				int num8 = num2;
				num4 = num3;
				num3 = num8;
				num2 = num7;
			}
			array[i] = ((long)num2 << 32) | (uint)num3;
			array2[i] = num4;
			array3[i] = i;
		}
		Array.Sort(array, array3);
		int[] array4 = new int[tris.Length];
		int[] array5 = new int[num];
		for (int j = 0; j < num; j++)
		{
			array5[j] = array2[array3[j]];
		}
		for (int k = 0; k < num; k++)
		{
			array4[3 * k] = (int)(array[k] >> 32);
			array4[3 * k + 1] = (int)(array[k] & 0xFFFFFFFFu);
			array4[3 * k + 2] = array5[k];
		}
		return array4;
	}

	public static string Hash(double[] verts, int[] tris)
	{
		return Hashing.GeometryHash(verts, Triangles(tris));
	}
}
