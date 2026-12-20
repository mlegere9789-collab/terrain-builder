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
}
