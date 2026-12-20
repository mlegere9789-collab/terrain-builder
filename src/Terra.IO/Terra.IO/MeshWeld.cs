using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public static class MeshWeld
{
	public static MeshData Weld(MeshData m, bool dropUnused = true)
	{
		int num = m.Vertices.Length / 3;
		int[] array = new int[num];
		List<double> list = new List<double>(m.Vertices.Length);
		int num2;
		for (num2 = 16; num2 < 2L * (long)num; num2 <<= 1)
		{
		}
		int[] array2 = new int[num2];
		Compat.Fill(array2, -1);
		int num3 = num2 - 1;
		int num4 = 0;
		for (int i = 0; i < num; i++)
		{
			double num5 = m.Vertices[3 * i] + 0.0;
			double num6 = m.Vertices[3 * i + 1] + 0.0;
			double num7 = m.Vertices[3 * i + 2] + 0.0;
			int num8 = (int)((long)Mix(Mix(Mix(0x9E3779B97F4A7C15uL ^ (ulong)BitConverter.DoubleToInt64Bits(num5)) ^ (ulong)BitConverter.DoubleToInt64Bits(num6)) ^ (ulong)BitConverter.DoubleToInt64Bits(num7)) & (long)num3);
			int num9 = -1;
			while (true)
			{
				int num10 = array2[num8];
				if (num10 < 0)
				{
					break;
				}
				if (list[3 * num10] == num5 && list[3 * num10 + 1] == num6 && list[3 * num10 + 2] == num7)
				{
					num9 = num10;
					break;
				}
				num8 = (num8 + 1) & num3;
			}
			if (num9 < 0)
			{
				num9 = (array2[num8] = num4++);
				list.Add(num5);
				list.Add(num6);
				list.Add(num7);
			}
			array[i] = num9;
		}
		List<int> list2 = new List<int>(m.Triangles.Length);
		for (int j = 0; j < m.Triangles.Length; j += 3)
		{
			int num11 = array[m.Triangles[j]];
			int num12 = array[m.Triangles[j + 1]];
			int num13 = array[m.Triangles[j + 2]];
			if (num11 != num12 && num12 != num13 && num11 != num13)
			{
				list2.Add(num11);
				list2.Add(num12);
				list2.Add(num13);
			}
		}
		return new MeshData(list.ToArray(), list2.ToArray());
	}

	private static ulong Mix(ulong z)
	{
		z = (z ^ (z >> 30)) * 13787848793156543929uL;
		z = (z ^ (z >> 27)) * 10723151780598845931uL;
		return z ^ (z >> 31);
	}

	public static MeshData Scale(MeshData m, double factor)
	{
		if (factor == 1.0)
		{
			return m;
		}
		double[] array = new double[m.Vertices.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = m.Vertices[i] * factor;
		}
		return new MeshData(array, m.Triangles);
	}

	public static (double volume, bool closedOriented, int edges) VolumeAndClosure(MeshData m)
	{
		double[] vertices = m.Vertices;
		int[] triangles = m.Triangles;
		double num = 0.0;
		double num2 = 0.0;
		ulong[] array = new ulong[triangles.Length];
		for (int i = 0; i < triangles.Length; i += 3)
		{
			int num3 = triangles[i];
			int num4 = triangles[i + 1];
			int num5 = triangles[i + 2];
			double num6 = (vertices[3 * num3] * (vertices[3 * num4 + 1] * vertices[3 * num5 + 2] - vertices[3 * num4 + 2] * vertices[3 * num5 + 1]) - vertices[3 * num3 + 1] * (vertices[3 * num4] * vertices[3 * num5 + 2] - vertices[3 * num4 + 2] * vertices[3 * num5]) + vertices[3 * num3 + 2] * (vertices[3 * num4] * vertices[3 * num5 + 1] - vertices[3 * num4 + 1] * vertices[3 * num5])) / 6.0 - num2;
			double num7 = num + num6;
			num2 = num7 - num - num6;
			num = num7;
			for (int j = 0; j < 3; j++)
			{
				uint num8 = (uint)triangles[i + j];
				uint num9 = (uint)triangles[i + (j + 1) % 3];
				array[i + j] = ((num8 < num9) ? ((((ulong)num8 << 32) | num9) << 1) : (((((ulong)num9 << 32) | num8) << 1) | 1));
			}
		}
		Array.Sort(array);
		bool item = true;
		int num10 = 0;
		int num11 = 0;
		while (num11 < array.Length)
		{
			ulong num12 = array[num11] >> 1;
			int k = num11;
			bool flag = false;
			bool flag2 = false;
			int num13 = 0;
			for (; k < array.Length && array[k] >> 1 == num12; k++)
			{
				if ((array[k] & 1) == 0L)
				{
					flag = true;
				}
				else
				{
					flag2 = true;
				}
				num13++;
			}
			num10++;
			if (num13 != 2 || !flag || !flag2)
			{
				item = false;
			}
			num11 = k;
		}
		return (volume: num, closedOriented: item, edges: num10);
	}
}
