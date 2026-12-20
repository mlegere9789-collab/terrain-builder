using System;
using System.Numerics;
using Terra.Core;

namespace Terra.Surface;

public static class Simd
{
	public static (float min, float max) MinMax(ReadOnlySpan<float> a)
	{
		if (a.Length == 0)
		{
			return (min: 0f, max: 0f);
		}
		int i = 0;
		float num = a[0];
		float num2 = a[0];
		if (Vector.IsHardwareAccelerated && a.Length >= 2 * Vector<float>.Count)
		{
			int count = Vector<float>.Count;
			Vector<float> vector = Compat.LoadVector(a.Slice(0, count));
			Vector<float> left = vector;
			for (i = count; i + count <= a.Length; i += count)
			{
				Vector<float> right = Compat.LoadVector(a.Slice(i, count));
				vector = Vector.Min(vector, right);
				left = Vector.Max(left, right);
			}
			for (int j = 0; j < count; j++)
			{
				num = Math.Min(num, vector[j]);
				num2 = Math.Max(num2, left[j]);
			}
		}
		for (; i < a.Length; i++)
		{
			if (a[i] < num)
			{
				num = a[i];
			}
			if (a[i] > num2)
			{
				num2 = a[i];
			}
		}
		return (min: num, max: num2);
	}
}
