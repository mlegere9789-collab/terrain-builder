using System;
using System.IO;
using Terra.Core;

namespace Terra.IO.Imaging;

public static class JpegEncoder
{
	private static readonly byte[] LumQ = new byte[64]
	{
		16, 11, 10, 16, 24, 40, 51, 61, 12, 12,
		14, 19, 26, 58, 60, 55, 14, 13, 16, 24,
		40, 57, 69, 56, 14, 17, 22, 29, 51, 87,
		80, 62, 18, 22, 37, 56, 68, 109, 103, 77,
		24, 35, 55, 64, 81, 104, 113, 92, 49, 64,
		78, 87, 103, 121, 120, 101, 72, 92, 95, 98,
		112, 100, 103, 99
	};

	private static readonly byte[] ChrQ = new byte[64]
	{
		17, 18, 24, 47, 99, 99, 99, 99, 18, 21,
		26, 66, 99, 99, 99, 99, 24, 26, 56, 99,
		99, 99, 99, 99, 47, 66, 99, 99, 99, 99,
		99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
		99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
		99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
		99, 99, 99, 99
	};

	private static readonly byte[] Zz = new byte[64]
	{
		0, 1, 8, 16, 9, 2, 3, 10, 17, 24,
		32, 25, 18, 11, 4, 5, 12, 19, 26, 33,
		40, 48, 41, 34, 27, 20, 13, 6, 7, 14,
		21, 28, 35, 42, 49, 56, 57, 50, 43, 36,
		29, 22, 15, 23, 30, 37, 44, 51, 58, 59,
		52, 45, 38, 31, 39, 46, 53, 60, 61, 54,
		47, 55, 62, 63
	};

	private static readonly byte[] DcLumBits = new byte[16]
	{
		0, 1, 5, 1, 1, 1, 1, 1, 1, 0,
		0, 0, 0, 0, 0, 0
	};

	private static readonly byte[] DcVals = new byte[12]
	{
		0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
		10, 11
	};

	private static readonly byte[] DcChrBits = new byte[16]
	{
		0, 3, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 0, 0, 0, 0, 0
	};

	private static readonly byte[] AcLumBits = new byte[16]
	{
		0, 2, 1, 3, 3, 2, 4, 3, 5, 5,
		4, 4, 0, 0, 1, 125
	};

	private static readonly byte[] AcLumVals = new byte[162]
	{
		1, 2, 3, 0, 4, 17, 5, 18, 33, 49,
		65, 6, 19, 81, 97, 7, 34, 113, 20, 50,
		129, 145, 161, 8, 35, 66, 177, 193, 21, 82,
		209, 240, 36, 51, 98, 114, 130, 9, 10, 22,
		23, 24, 25, 26, 37, 38, 39, 40, 41, 42,
		52, 53, 54, 55, 56, 57, 58, 67, 68, 69,
		70, 71, 72, 73, 74, 83, 84, 85, 86, 87,
		88, 89, 90, 99, 100, 101, 102, 103, 104, 105,
		106, 115, 116, 117, 118, 119, 120, 121, 122, 131,
		132, 133, 134, 135, 136, 137, 138, 146, 147, 148,
		149, 150, 151, 152, 153, 154, 162, 163, 164, 165,
		166, 167, 168, 169, 170, 178, 179, 180, 181, 182,
		183, 184, 185, 186, 194, 195, 196, 197, 198, 199,
		200, 201, 202, 210, 211, 212, 213, 214, 215, 216,
		217, 218, 225, 226, 227, 228, 229, 230, 231, 232,
		233, 234, 241, 242, 243, 244, 245, 246, 247, 248,
		249, 250
	};

	private static readonly byte[] AcChrBits = new byte[16]
	{
		0, 2, 1, 2, 4, 4, 3, 4, 7, 5,
		4, 4, 0, 1, 2, 119
	};

	private static readonly byte[] AcChrVals = new byte[162]
	{
		0, 1, 2, 3, 17, 4, 5, 33, 49, 6,
		18, 65, 81, 7, 97, 113, 19, 34, 50, 129,
		8, 20, 66, 145, 161, 177, 193, 9, 35, 51,
		82, 240, 21, 98, 114, 209, 10, 22, 36, 52,
		225, 37, 241, 23, 24, 25, 26, 38, 39, 40,
		41, 42, 53, 54, 55, 56, 57, 58, 67, 68,
		69, 70, 71, 72, 73, 74, 83, 84, 85, 86,
		87, 88, 89, 90, 99, 100, 101, 102, 103, 104,
		105, 106, 115, 116, 117, 118, 119, 120, 121, 122,
		130, 131, 132, 133, 134, 135, 136, 137, 138, 146,
		147, 148, 149, 150, 151, 152, 153, 154, 162, 163,
		164, 165, 166, 167, 168, 169, 170, 178, 179, 180,
		181, 182, 183, 184, 185, 186, 194, 195, 196, 197,
		198, 199, 200, 201, 202, 210, 211, 212, 213, 214,
		215, 216, 217, 218, 226, 227, 228, 229, 230, 231,
		232, 233, 234, 242, 243, 244, 245, 246, 247, 248,
		249, 250
	};

	private static readonly double[,] CosT = BuildCos();

	private static (int[] code, int[] size) Codes(byte[] bits, byte[] vals)
	{
		int[] array = new int[256];
		int[] array2 = new int[256];
		int num = 0;
		int num2 = 0;
		for (int i = 1; i <= 16; i++)
		{
			for (int j = 0; j < bits[i - 1]; j++)
			{
				array[vals[num2]] = num;
				array2[vals[num2]] = i;
				num++;
				num2++;
			}
			num <<= 1;
		}
		return (code: array, size: array2);
	}

	private static double[,] BuildCos()
	{
		double[,] array = new double[8, 8];
		for (int i = 0; i < 8; i++)
		{
			for (int j = 0; j < 8; j++)
			{
				array[i, j] = ((i == 0) ? Math.Sqrt(0.125) : 0.5) * Math.Cos((double)((2 * j + 1) * i) * Math.PI / 16.0);
			}
		}
		return array;
	}

	public static byte[] Encode(byte[] rgba, int w, int h, int quality = 90, bool subsample420 = false)
	{
		quality = Compat.Clamp(quality, 1, 100);
		int num = ((quality < 50) ? (5000 / quality) : (200 - quality * 2));
		int[] array = new int[64];
		int[] array2 = new int[64];
		for (int i = 0; i < 64; i++)
		{
			array[i] = Compat.Clamp((LumQ[i] * num + 50) / 100, 1, 255);
			array2[i] = Compat.Clamp((ChrQ[i] * num + 50) / 100, 1, 255);
		}
		MemoryStream o = new MemoryStream();
		uint bitBuf;
		int bitCnt;
		double[] blk;
		int[] q2;
		double[] tmp;
		try
		{
			o.WriteByte(byte.MaxValue);
			o.WriteByte(216);
			o.WriteByte(byte.MaxValue);
			o.WriteByte(224);
			W16(16);
			o.Write(new byte[14]
			{
				74, 70, 73, 70, 0, 1, 1, 0, 0, 1,
				0, 1, 0, 0
			});
			for (int j = 0; j < 2; j++)
			{
				o.WriteByte(byte.MaxValue);
				o.WriteByte(219);
				W16(67);
				o.WriteByte((byte)j);
				int[] array3 = ((j == 0) ? array : array2);
				for (int k = 0; k < 64; k++)
				{
					o.WriteByte((byte)array3[Zz[k]]);
				}
			}
			int num2 = ((!subsample420) ? 1 : 2);
			o.WriteByte(byte.MaxValue);
			o.WriteByte(192);
			W16(17);
			o.WriteByte(8);
			W16(h);
			W16(w);
			o.WriteByte(3);
			o.WriteByte(1);
			o.WriteByte((byte)((num2 << 4) | num2));
			o.WriteByte(0);
			o.WriteByte(2);
			o.WriteByte(17);
			o.WriteByte(1);
			o.WriteByte(3);
			o.WriteByte(17);
			o.WriteByte(1);
			Dht(0, 0, DcLumBits, DcVals);
			Dht(1, 0, AcLumBits, AcLumVals);
			Dht(0, 1, DcChrBits, DcVals);
			Dht(1, 1, AcChrBits, AcChrVals);
			o.WriteByte(byte.MaxValue);
			o.WriteByte(218);
			W16(12);
			o.WriteByte(3);
			o.WriteByte(1);
			o.WriteByte(0);
			o.WriteByte(2);
			o.WriteByte(17);
			o.WriteByte(3);
			o.WriteByte(17);
			o.WriteByte(0);
			o.WriteByte(63);
			o.WriteByte(0);
			(int[] code, int[] size) tuple = Codes(DcLumBits, DcVals);
			int[] item = tuple.code;
			int[] item2 = tuple.size;
			(int[] code, int[] size) tuple2 = Codes(AcLumBits, AcLumVals);
			int[] item3 = tuple2.code;
			int[] item4 = tuple2.size;
			(int[] code, int[] size) tuple3 = Codes(DcChrBits, DcVals);
			int[] item5 = tuple3.code;
			int[] item6 = tuple3.size;
			(int[] code, int[] size) tuple4 = Codes(AcChrBits, AcChrVals);
			int[] item7 = tuple4.code;
			int[] item8 = tuple4.size;
			int num3 = 8 * num2;
			int num4 = 8 * num2;
			int num5 = (w + num3 - 1) / num3 * num3;
			int num6 = (h + num4 - 1) / num4 * num4;
			double[] array4 = new double[num5 * num6];
			double[] array5 = new double[num5 * num6];
			double[] array6 = new double[num5 * num6];
			for (int l = 0; l < num6; l++)
			{
				for (int m = 0; m < num5; m++)
				{
					long num7 = ((long)Math.Min(l, h - 1) * (long)w + Math.Min(m, w - 1)) * 4;
					double num8 = (int)rgba[num7];
					double num9 = (int)rgba[num7 + 1];
					double num10 = (int)rgba[num7 + 2];
					array4[l * num5 + m] = 0.299 * num8 + 0.587 * num9 + 0.114 * num10 - 128.0;
					array5[l * num5 + m] = -0.168736 * num8 - 0.331264 * num9 + 0.5 * num10;
					array6[l * num5 + m] = 0.5 * num8 - 0.418688 * num9 - 0.081312 * num10;
				}
			}
			bitBuf = 0u;
			bitCnt = 0;
			blk = new double[64];
			q2 = new int[64];
			tmp = new double[64];
			int pred2 = 0;
			int pred3 = 0;
			int pred4 = 0;
			for (int n = 0; n < num6; n += num4)
			{
				for (int num11 = 0; num11 < num5; num11 += num3)
				{
					for (int num12 = 0; num12 < num2; num12++)
					{
						for (int num13 = 0; num13 < num2; num13++)
						{
							Block(array4, num5, num11 + 8 * num13, n + 8 * num12, 1, array, item, item2, item3, item4, ref pred2);
						}
					}
					Block(array5, num5, num11, n, num2, array2, item5, item6, item7, item8, ref pred3);
					Block(array6, num5, num11, n, num2, array2, item5, item6, item7, item8, ref pred4);
				}
			}
			if (bitCnt > 0)
			{
				Put(127, 8 - bitCnt);
			}
			o.WriteByte(byte.MaxValue);
			o.WriteByte(217);
			return o.ToArray();
		}
		finally
		{
			if (o != null)
			{
				((IDisposable)o).Dispose();
			}
		}
		void Block(double[] plane, int stride, int bx, int by, int step, int[] q, int[] dcC, int[] dcS, int[] acC, int[] acS, ref int pred)
		{
			for (int num15 = 0; num15 < 8; num15++)
			{
				for (int num16 = 0; num16 < 8; num16++)
				{
					double num17 = 0.0;
					if (step == 1)
					{
						num17 = plane[(by + num15) * stride + bx + num16];
					}
					else
					{
						int num18 = by + 2 * num15;
						int num19 = bx + 2 * num16;
						num17 = (plane[num18 * stride + num19] + plane[num18 * stride + num19 + 1] + plane[(num18 + 1) * stride + num19] + plane[(num18 + 1) * stride + num19 + 1]) / 4.0;
					}
					blk[num15 * 8 + num16] = num17;
				}
			}
			for (int num20 = 0; num20 < 8; num20++)
			{
				for (int num21 = 0; num21 < 8; num21++)
				{
					double num22 = 0.0;
					for (int num23 = 0; num23 < 8; num23++)
					{
						num22 += CosT[num20, num23] * blk[num23 * 8 + num21];
					}
					tmp[num20 * 8 + num21] = num22;
				}
			}
			for (int num24 = 0; num24 < 8; num24++)
			{
				for (int num25 = 0; num25 < 8; num25++)
				{
					double num26 = 0.0;
					for (int num27 = 0; num27 < 8; num27++)
					{
						num26 += CosT[num25, num27] * tmp[num24 * 8 + num27];
					}
					q2[num24 * 8 + num25] = (int)Math.Round(num26 / (double)q[num24 * 8 + num25], MidpointRounding.AwayFromZero);
				}
			}
			int num28 = q2[0];
			int num29 = num28 - pred;
			pred = num28;
			int num30 = Math.Abs(num29);
			int num31 = 0;
			while (num30 > 0)
			{
				num31++;
				num30 >>= 1;
			}
			Put(dcC[num31], dcS[num31]);
			if (num31 > 0)
			{
				Put((num29 < 0) ? (num29 - 1) : num29, num31);
			}
			int num32 = 0;
			for (int num33 = 1; num33 < 64; num33++)
			{
				int num34 = q2[Zz[num33]];
				if (num34 == 0)
				{
					num32++;
				}
				else
				{
					while (num32 > 15)
					{
						Put(acC[240], acS[240]);
						num32 -= 16;
					}
					int num35 = Math.Abs(num34);
					int num36 = 0;
					while (num35 > 0)
					{
						num36++;
						num35 >>= 1;
					}
					int num37 = (num32 << 4) | num36;
					Put(acC[num37], acS[num37]);
					Put((num34 < 0) ? (num34 - 1) : num34, num36);
					num32 = 0;
				}
			}
			if (num32 > 0)
			{
				Put(acC[0], acS[0]);
			}
		}
		void Dht(int cls, int id, byte[] bits, byte[] vals)
		{
			o.WriteByte(byte.MaxValue);
			o.WriteByte(196);
			W16(19 + vals.Length);
			o.WriteByte((byte)((cls << 4) | id));
			o.Write(bits);
			o.Write(vals);
		}
		void Put(int code, int size)
		{
			if (size != 0)
			{
				bitBuf = (bitBuf << size) | (uint)(code & ((1 << size) - 1));
				bitCnt += size;
				for (; bitCnt >= 8; bitCnt -= 8)
				{
					int num14 = (int)((bitBuf >> bitCnt - 8) & 0xFF);
					o.WriteByte((byte)num14);
					if (num14 == 255)
					{
						o.WriteByte(0);
					}
				}
			}
		}
		void W16(int v)
		{
			o.WriteByte((byte)(v >> 8));
			o.WriteByte((byte)v);
		}
	}
}
