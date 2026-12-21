using System.Collections.Generic;

namespace Terra.Verify;

public static class FaultInjection
{
	public static double[] ShiftXY(double[] v, double dx, double dy)
	{
		double[] array = (double[])v.Clone();
		for (int i = 0; i < array.Length; i += 3)
		{
			array[i] += dx;
			array[i + 1] += dy;
		}
		return array;
	}

	public static int[] FlipFace(int[] t, int face)
	{
		int[] obj = (int[])t.Clone();
		ref int reference = ref obj[3 * face + 1];
		ref int reference2 = ref obj[3 * face + 2];
		int num = obj[3 * face + 2];
		int num2 = obj[3 * face + 1];
		reference = num;
		reference2 = num2;
		return obj;
	}

	public static int[] DropFace(int[] t, int face)
	{
		List<int> list = new List<int>(t);
		list.RemoveRange(3 * face, 3);
		return list.ToArray();
	}

	public static double[] BumpVertex(double[] v, int vertex, double dz)
	{
		double[] obj = (double[])v.Clone();
		obj[3 * vertex + 2] += dz;
		return obj;
	}

	/// <summary>Plan 10.5d "dropped vertex": every face that uses the vertex is removed, which leaves a hole in the surface (the vertex itself stays in the array, unused).</summary>
	public static int[] DropVertex(int[] t, int vertex)
	{
		List<int> list = new List<int>(t.Length);
		for (int i = 0; i < t.Length; i += 3)
		{
			if (t[i] != vertex && t[i + 1] != vertex && t[i + 2] != vertex)
			{
				list.Add(t[i]);
				list.Add(t[i + 1]);
				list.Add(t[i + 2]);
			}
		}
		return list.ToArray();
	}

	/// <summary>Plan 10.5d "duplicated node": a copy of the vertex is appended at the same position and the first face that uses the vertex is moved to the copy, so the surface is cut open along that vertex.</summary>
	public static (double[] vertices, int[] triangles) DuplicateVertex(double[] v, int[] t, int vertex)
	{
		double[] array = new double[v.Length + 3];
		System.Array.Copy(v, array, v.Length);
		array[v.Length] = v[3 * vertex];
		array[v.Length + 1] = v[3 * vertex + 1];
		array[v.Length + 2] = v[3 * vertex + 2];
		int[] array2 = (int[])t.Clone();
		int num = v.Length / 3;
		for (int i = 0; i < array2.Length; i++)
		{
			if (array2[i] == vertex)
			{
				array2[i] = num;
				break;
			}
		}
		return (array, array2);
	}

	/// <summary>Plan 10.5d "swapped axes": x and y of every vertex are exchanged, which mirrors the model (orientation flips) and moves it off its source.</summary>
	public static double[] SwapXY(double[] v)
	{
		double[] array = (double[])v.Clone();
		for (int i = 0; i < array.Length; i += 3)
		{
			double num = array[i];
			array[i] = array[i + 1];
			array[i + 1] = num;
		}
		return array;
	}
}
