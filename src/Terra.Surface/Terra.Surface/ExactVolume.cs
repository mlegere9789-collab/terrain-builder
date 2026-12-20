using System;
using System.Numerics;

namespace Terra.Surface;

public readonly record struct ExactVolume(BigInteger Numerator, int Exponent)
{
	public double Value => (double)Numerator * Math.Pow(2.0, Exponent) / 6.0;

	public static ExactVolume Zero => new ExactVolume(BigInteger.Zero, 0);

	public static ExactVolume operator +(ExactVolume a, ExactVolume b)
	{
		if (a.Numerator.IsZero)
		{
			return b;
		}
		if (b.Numerator.IsZero)
		{
			return a;
		}
		int num = Math.Min(a.Exponent, b.Exponent);
		return new ExactVolume((a.Numerator << a.Exponent - num) + (b.Numerator << b.Exponent - num), num);
	}

	public bool SameAs(ExactVolume o)
	{
		if (Numerator.IsZero || o.Numerator.IsZero)
		{
			if (Numerator.IsZero)
			{
				return o.Numerator.IsZero;
			}
			return false;
		}
		int num = Math.Min(Exponent, o.Exponent);
		return Numerator << Exponent - num == o.Numerator << o.Exponent - num;
	}

	public static ExactVolume Of(double[] v, int[] t)
	{
		int num = v.Length;
		if (num == 0)
		{
			return Zero;
		}
		long[] array = new long[num];
		int[] array2 = new int[num];
		int num2 = int.MaxValue;
		for (int i = 0; i < num; i++)
		{
			long num3 = BitConverter.DoubleToInt64Bits(v[i]);
			int num4 = (int)((num3 >> 52) & 0x7FF);
			long num5 = num3 & 0xFFFFFFFFFFFFFL;
			switch (num4)
			{
			case 2047:
				throw new ArgumentException("non-finite coordinate");
			case 0:
				num4 = 1;
				break;
			default:
				num5 |= 0x10000000000000L;
				break;
			}
			if (num3 < 0)
			{
				num5 = -num5;
			}
			int num6 = num4 - 1075;
			if (num5 != 0L)
			{
				while ((num5 & 1) == 0L)
				{
					num5 >>= 1;
					num6++;
				}
				num2 = Math.Min(num2, num6);
			}
			array[i] = num5;
			array2[i] = num6;
		}
		if (num2 == int.MaxValue)
		{
			return Zero;
		}
		BigInteger[] array3 = new BigInteger[num];
		for (int j = 0; j < num; j++)
		{
			array3[j] = ((array[j] == 0L) ? BigInteger.Zero : (new BigInteger(array[j]) << array2[j] - num2));
		}
		BigInteger bigInteger = array3[0];
		BigInteger bigInteger2 = array3[1];
		BigInteger bigInteger3 = array3[2];
		BigInteger zero = BigInteger.Zero;
		for (int k = 0; k < t.Length; k += 3)
		{
			int num7 = 3 * t[k];
			int num8 = 3 * t[k + 1];
			int num9 = 3 * t[k + 2];
			BigInteger bigInteger4 = array3[num7] - bigInteger;
			BigInteger bigInteger5 = array3[num7 + 1] - bigInteger2;
			BigInteger bigInteger6 = array3[num7 + 2] - bigInteger3;
			BigInteger bigInteger7 = array3[num8] - bigInteger;
			BigInteger bigInteger8 = array3[num8 + 1] - bigInteger2;
			BigInteger bigInteger9 = array3[num8 + 2] - bigInteger3;
			BigInteger bigInteger10 = array3[num9] - bigInteger;
			BigInteger bigInteger11 = array3[num9 + 1] - bigInteger2;
			BigInteger bigInteger12 = array3[num9 + 2] - bigInteger3;
			zero += bigInteger4 * (bigInteger8 * bigInteger12 - bigInteger9 * bigInteger11) - bigInteger5 * (bigInteger7 * bigInteger12 - bigInteger9 * bigInteger10) + bigInteger6 * (bigInteger7 * bigInteger11 - bigInteger8 * bigInteger10);
		}
		return new ExactVolume(zero, 3 * num2);
	}
}
