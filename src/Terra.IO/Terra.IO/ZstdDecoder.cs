using System;
using System.Buffers.Binary;
using System.IO;

namespace Terra.IO;

public static class ZstdDecoder
{
	private sealed class Fse
	{
		public int AccLog;

		public byte[] Symbol = Array.Empty<byte>();

		public byte[] NbBits = Array.Empty<byte>();

		public ushort[] NewState = Array.Empty<ushort>();
	}

	private sealed class RevBits
	{
		private readonly byte[] _b;

		private readonly int _off;

		public long Pos;

		public bool Overflow => Pos < 0;

		public RevBits(byte[] b, int off, int len)
		{
			if (len < 1 || b[off + len - 1] == 0)
			{
				throw Bad("bitstream has no end marker");
			}
			_b = b;
			_off = off;
			Pos = (long)(len - 1) * 8L + HighBit(b[off + len - 1]);
		}

		private int Bit(long i)
		{
			if (i >= 0)
			{
				return (_b[_off + (int)(i >> 3)] >> (int)(i & 7)) & 1;
			}
			return 0;
		}

		public long Peek(int n)
		{
			if (n == 0)
			{
				return 0L;
			}
			long num = Pos - n;
			long num2 = 0L;
			for (int i = 0; i < n; i++)
			{
				num2 |= (long)Bit(num + i) << i;
			}
			return num2;
		}

		public long Read(int n)
		{
			long result = Peek(n);
			Pos -= n;
			return result;
		}
	}

	private sealed class Huff
	{
		public int MaxBits;

		public byte[] Symbol = Array.Empty<byte>();

		public byte[] NbBits = Array.Empty<byte>();
	}

	private static readonly short[] LlNorm = new short[36]
	{
		4, 3, 2, 2, 2, 2, 2, 2, 2, 2,
		2, 2, 2, 1, 1, 1, 2, 2, 2, 2,
		2, 2, 2, 2, 2, 3, 2, 1, 1, 1,
		1, 1, -1, -1, -1, -1
	};

	private static readonly short[] MlNorm = new short[53]
	{
		1, 4, 3, 2, 2, 2, 2, 2, 2, 1,
		1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 1, 1, 1, 1, 1, -1, -1, -1, -1,
		-1, -1, -1
	};

	private static readonly short[] OfNorm = new short[29]
	{
		1, 1, 1, 1, 1, 1, 2, 2, 2, 1,
		1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
		1, 1, 1, 1, -1, -1, -1, -1, -1
	};

	private static readonly int[] LlBase = new int[36]
	{
		0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
		10, 11, 12, 13, 14, 15, 16, 18, 20, 22,
		24, 28, 32, 40, 48, 64, 128, 256, 512, 1024,
		2048, 4096, 8192, 16384, 32768, 65536
	};

	private static readonly byte[] LlBits = new byte[36]
	{
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 1, 1, 1, 1,
		2, 2, 3, 3, 4, 6, 7, 8, 9, 10,
		11, 12, 13, 14, 15, 16
	};

	private static readonly int[] MlBase = new int[53]
	{
		3, 4, 5, 6, 7, 8, 9, 10, 11, 12,
		13, 14, 15, 16, 17, 18, 19, 20, 21, 22,
		23, 24, 25, 26, 27, 28, 29, 30, 31, 32,
		33, 34, 35, 37, 39, 41, 43, 47, 51, 59,
		67, 83, 99, 131, 259, 515, 1027, 2051, 4099, 8195,
		16387, 32771, 65539
	};

	private static readonly byte[] MlBits = new byte[53]
	{
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 1, 1, 1, 1, 2, 2, 3, 3,
		4, 4, 5, 7, 8, 9, 10, 11, 12, 13,
		14, 15, 16
	};

	private static Exception Bad(string why)
	{
		return new InvalidDataException("zstd: " + why);
	}

	private static Exception Full()
	{
		InvalidDataException ex = new InvalidDataException("zstd: the decoded data are larger than the destination buffer");
		ex.Data["terra.zstdOutputFull"] = true;
		return ex;
	}

	public static bool IsOutputFull(Exception e)
	{
		return e.Data.Contains("terra.zstdOutputFull");
	}

	private static int HighBit(uint v)
	{
		int num = 0;
		while (v > 1)
		{
			v >>= 1;
			num++;
		}
		return num;
	}

	private static Fse BuildFse(short[] norm, int count, int accLog)
	{
		int num = 1 << accLog;
		Fse fse = new Fse
		{
			AccLog = accLog,
			Symbol = new byte[num],
			NbBits = new byte[num],
			NewState = new ushort[num]
		};
		int[] array = new int[count];
		int num2 = num - 1;
		for (int i = 0; i < count; i++)
		{
			if (norm[i] == -1)
			{
				fse.Symbol[num2--] = (byte)i;
				array[i] = 1;
			}
		}
		int num3 = (num >> 1) + (num >> 3) + 3;
		int num4 = num - 1;
		int num5 = 0;
		for (int j = 0; j < count; j++)
		{
			if (norm[j] <= 0)
			{
				continue;
			}
			array[j] = norm[j];
			for (int k = 0; k < norm[j]; k++)
			{
				fse.Symbol[num5] = (byte)j;
				do
				{
					num5 = (num5 + num3) & num4;
				}
				while (num5 > num2);
			}
		}
		if (num5 != 0)
		{
			throw Bad("FSE spread did not close");
		}
		for (int l = 0; l < num; l++)
		{
			int num6 = fse.Symbol[l];
			int num7 = array[num6]++;
			int num8 = accLog - HighBit((uint)num7);
			fse.NbBits[l] = (byte)num8;
			fse.NewState[l] = (ushort)((num7 << num8) - num);
		}
		return fse;
	}

	private static int ReadFseTable(byte[] src, int off, int len, int maxSymbol, int maxAccLog, out short[] norm, out int symbols, out int accLog)
	{
		byte[] src2 = src;
		long bitPos = 0L;
		accLog = 5 + (int)Bits(4);
		bitPos += 4L;
		if (accLog > maxAccLog)
		{
			throw Bad("FSE accuracy log too large");
		}
		norm = new short[maxSymbol + 1];
		int num = (1 << accLog) + 1;
		int num2 = 1 << accLog;
		int num3 = accLog + 1;
		int num4 = 0;
		bool flag = false;
		while (num > 1 && num4 <= maxSymbol)
		{
			if (flag)
			{
				int num5 = num4;
				while (Bits(16) == 65535)
				{
					num5 += 24;
					bitPos += 16L;
					if (bitPos > (long)len * 8L + 16)
					{
						throw Bad("FSE table overruns");
					}
				}
				while ((Bits(2) & 3) == 3)
				{
					num5 += 3;
					bitPos += 2L;
				}
				num5 += (int)(Bits(2) & 3);
				bitPos += 2L;
				if (num5 > maxSymbol + 1)
				{
					throw Bad("FSE zero run too long");
				}
				while (num4 < num5)
				{
					norm[num4++] = 0;
				}
				if (num4 > maxSymbol)
				{
					break;
				}
			}
			int num6 = 2 * num2 - 1 - num;
			long num7 = Bits(num3 - 1);
			int num9;
			int num8;
			if (num7 < num6)
			{
				num8 = (int)num7;
				num9 = num3 - 1;
			}
			else
			{
				num8 = (int)Bits(num3) & (2 * num2 - 1);
				if (num8 >= num2)
				{
					num8 -= num6;
				}
				num9 = num3;
			}
			num8--;
			num -= ((num8 < 0) ? (-num8) : num8);
			norm[num4++] = (short)num8;
			flag = num8 == 0;
			bitPos += num9;
			while (num < num2)
			{
				num3--;
				num2 >>= 1;
			}
		}
		if (num != 1)
		{
			throw Bad("FSE counts do not add up");
		}
		symbols = num4;
		int num10 = (int)(bitPos + 7 >> 3);
		if (num10 > len)
		{
			throw Bad("FSE table overruns its block");
		}
		return num10;
		long Bits(int n)
		{
			long num11 = 0L;
			for (int i = 0; i < n; i++)
			{
				long num12 = bitPos + i;
				int num13 = (int)(num12 >> 3);
				int num14 = ((num13 < len) ? ((src2[off + num13] >> (int)(num12 & 7)) & 1) : 0);
				num11 |= (long)num14 << i;
			}
			return num11;
		}
	}

	private static Huff BuildHuff(byte[] weights, int n)
	{
		long num = 0L;
		for (int i = 0; i < n; i++)
		{
			if (weights[i] > 0)
			{
				num += 1L << weights[i] - 1;
			}
		}
		if (num == 0L)
		{
			throw Bad("empty Huffman tree");
		}
		int num2 = HighBit((uint)num) + 1;
		long num3 = (1L << num2) - num;
		if ((num3 & (num3 - 1)) != 0L || num3 == 0L)
		{
			throw Bad("Huffman weights do not complete the tree");
		}
		if (num2 > 11)
		{
			throw Bad("Huffman depth over 11");
		}
		byte[] array = new byte[n + 1];
		Array.Copy(weights, array, n);
		array[n] = (byte)(HighBit((uint)num3) + 1);
		Huff huff = new Huff
		{
			MaxBits = num2,
			Symbol = new byte[1 << num2],
			NbBits = new byte[1 << num2]
		};
		int num4 = 0;
		for (int j = 1; j <= num2; j++)
		{
			for (int k = 0; k <= n; k++)
			{
				if (array[k] == j)
				{
					int num5 = 1 << j - 1;
					for (int l = 0; l < num5; l++)
					{
						huff.Symbol[num4] = (byte)k;
						huff.NbBits[num4] = (byte)(num2 + 1 - j);
						num4++;
					}
				}
			}
		}
		return huff;
	}

	private static int HuffStream(byte[] src, int off, int len, Huff h, byte[] dst, int dOff, int count)
	{
		RevBits revBits = new RevBits(src, off, len);
		for (int i = 0; i < count; i++)
		{
			int num = (int)revBits.Peek(h.MaxBits);
			dst[dOff + i] = h.Symbol[num];
			revBits.Pos -= h.NbBits[num];
			if (revBits.Overflow)
			{
				throw Bad("Huffman stream overrun");
			}
		}
		return count;
	}

	public static int Decode(byte[] src, byte[] dst, int stopAt = -1)
	{
		try
		{
			return DecodeCore(src, dst, stopAt);
		}
		catch (Exception ex) when (((ex is IndexOutOfRangeException || ex is ArgumentException || ex is OverflowException) ? 1 : 0) != 0)
		{
			throw Bad("the data are cut or damaged (" + ex.GetType().Name + ")");
		}
	}

	public static long ContentSize(byte[] src)
	{
		int i;
		long num;
		for (i = 0; i + 8 <= src.Length && (BinaryPrimitives.ReadUInt32LittleEndian(src.AsSpan(i)) & 0xFFFFFFF0u) == 407710288; i += 8 + (int)num)
		{
			num = BinaryPrimitives.ReadUInt32LittleEndian(src.AsSpan(i + 4));
			if (num > src.Length - i - 8)
			{
				return -1L;
			}
		}
		if (i + 5 > src.Length || BinaryPrimitives.ReadUInt32LittleEndian(src.AsSpan(i)) != 4247762216u)
		{
			return -1L;
		}
		byte num2 = src[i + 4];
		bool flag = (num2 & 0x20) != 0;
		int num3 = num2 >> 6;
		int num4 = num2 & 3;
		int num5 = num3 switch
		{
			0 => flag ? 1 : 0, 
			1 => 2, 
			2 => 4, 
			_ => 8, 
		};
		if (num5 == 0)
		{
			return -1L;
		}
		int num6 = i + 5 + ((!flag) ? 1 : 0) + ((num4 == 3) ? 4 : num4);
		if (num6 + num5 > src.Length)
		{
			return -1L;
		}
		long num7 = 0L;
		for (int j = 0; j < num5; j++)
		{
			num7 |= (long)((ulong)src[num6 + j] << 8 * j);
		}
		if (num5 != 2)
		{
			return num7;
		}
		return num7 + 256;
	}

	private static int DecodeCore(byte[] src, byte[] dst, int stopAt)
	{
		int num = 0;
		int num2 = 0;
		int num3 = ((stopAt < 0) ? dst.Length : Math.Min(stopAt, dst.Length));
		while (num + 4 <= src.Length && num2 < dst.Length)
		{
			uint num4 = BinaryPrimitives.ReadUInt32LittleEndian(src.AsSpan(num));
			if ((num4 & 0xFFFFFFF0u) == 407710288)
			{
				if (num + 8 > src.Length)
				{
					throw Bad("skippable frame cut");
				}
				long num5 = BinaryPrimitives.ReadUInt32LittleEndian(src.AsSpan(num + 4));
				if (num5 > src.Length - num - 8)
				{
					throw Bad("skippable frame overruns the data");
				}
				num += 8 + (int)num5;
				continue;
			}
			if (num4 != 4247762216u)
			{
				throw Bad("bad frame magic");
			}
			if (num + 5 > src.Length)
			{
				throw Bad("frame header cut");
			}
			num += 4;
			byte num6 = src[num++];
			bool flag = (num6 & 0x20) != 0;
			bool flag2 = (num6 & 4) != 0;
			int num7 = num6 & 3;
			int num8 = num6 >> 6;
			if (!flag)
			{
				num++;
			}
			if (num7 != 0)
			{
				int num9 = ((num7 == 3) ? 4 : num7);
				if (num + num9 > src.Length)
				{
					throw Bad("frame header cut");
				}
				long num10 = 0L;
				for (int i = 0; i < num9; i++)
				{
					num10 |= (long)((ulong)src[num + i] << 8 * i);
				}
				num += num9;
				if (num10 != 0L)
				{
					throw new NotSupportedException($"a zstd frame that needs dictionary {num10} (RFC 8878 section 3.1.1.1.2; TIFF compression 50000 has no way to carry a dictionary)");
				}
			}
			int num11 = num;
			num = num11 + num8 switch
			{
				0 => flag ? 1 : 0, 
				1 => 2, 
				2 => 4, 
				_ => 8, 
			};
			Huff prevHuff = null;
			Fse prevLl = null;
			Fse prevOf = null;
			Fse prevMl = null;
			int[] rep = new int[3] { 1, 4, 8 };
			bool flag3;
			do
			{
				if (num + 3 > src.Length)
				{
					throw Bad("block header cut");
				}
				int num12 = src[num] | (src[num + 1] << 8) | (src[num + 2] << 16);
				num += 3;
				flag3 = (num12 & 1) != 0;
				int num13 = (num12 >> 1) & 3;
				int num14 = num12 >> 3;
				switch (num13)
				{
				case 0:
					if (num + num14 > src.Length)
					{
						throw Bad("raw block overruns");
					}
					if (num2 + num14 > dst.Length)
					{
						throw Full();
					}
					Buffer.BlockCopy(src, num, dst, num2, num14);
					num += num14;
					num2 += num14;
					break;
				case 1:
				{
					if (num >= src.Length)
					{
						throw Bad("RLE block overruns");
					}
					if (num2 + num14 > dst.Length)
					{
						throw Full();
					}
					for (int j = 0; j < num14; j++)
					{
						dst[num2 + j] = src[num];
					}
					num++;
					num2 += num14;
					break;
				}
				case 2:
					if (num + num14 > src.Length)
					{
						throw Bad("compressed block overruns");
					}
					num2 = Block(src, num, num14, dst, num2, ref prevHuff, ref prevLl, ref prevOf, ref prevMl, rep);
					num += num14;
					break;
				default:
					throw Bad("reserved block type");
				}
			}
			while (!flag3);
			if (flag2)
			{
				num += 4;
			}
			if (num2 >= num3)
			{
				break;
			}
		}
		return num2;
	}

	private static int Block(byte[] src, int ip, int size, byte[] dst, int op, ref Huff? prevHuff, ref Fse? prevLl, ref Fse? prevOf, ref Fse? prevMl, int[] rep)
	{
		byte[] src2 = src;
		int end = ip + size;
		int num = src2[ip];
		int num2 = num & 3;
		int num3 = (num >> 2) & 3;
		int num4;
		byte[] array;
		if (num2 <= 1)
		{
			int num5;
			if ((num3 == 0 || num3 == 2) ? true : false)
			{
				num4 = num >> 3;
				num5 = 1;
			}
			else if (num3 == 1)
			{
				num4 = (num >> 4) | (src2[ip + 1] << 4);
				num5 = 2;
			}
			else
			{
				num4 = (num >> 4) | (src2[ip + 1] << 4) | (src2[ip + 2] << 12);
				num5 = 3;
			}
			ip += num5;
			array = new byte[num4];
			if (num2 == 0)
			{
				if (ip + num4 > end)
				{
					throw Bad("raw literals overrun");
				}
				Buffer.BlockCopy(src2, ip, array, 0, num4);
				ip += num4;
			}
			else
			{
				for (int i = 0; i < num4; i++)
				{
					array[i] = src2[ip];
				}
				ip++;
			}
		}
		else
		{
			int num7;
			int num8;
			int num9;
			switch (num3)
			{
			case 0:
			case 1:
			{
				int num11 = src2[ip] | (src2[ip + 1] << 8) | (src2[ip + 2] << 16);
				num7 = (num11 >>> 4) & 0x3FF;
				num8 = (num11 >>> 14) & 0x3FF;
				num9 = 3;
				break;
			}
			case 2:
			{
				uint num10 = BinaryPrimitives.ReadUInt32LittleEndian(src2.AsSpan(ip));
				num7 = (int)((num10 >> 4) & 0x3FFF);
				num8 = (int)((num10 >> 18) & 0x3FFF);
				num9 = 4;
				break;
			}
			default:
			{
				ulong num6 = src2[ip] | ((ulong)src2[ip + 1] << 8) | ((ulong)src2[ip + 2] << 16) | ((ulong)src2[ip + 3] << 24) | ((ulong)src2[ip + 4] << 32);
				num7 = (int)((num6 >> 4) & 0x3FFFF);
				num8 = (int)((num6 >> 22) & 0x3FFFF);
				num9 = 5;
				break;
			}
			}
			int num12 = ((num3 == 0) ? 1 : 4);
			ip += num9;
			int num13 = ip + num8;
			if (num13 > end)
			{
				throw Bad("literals overrun the block");
			}
			num4 = num7;
			array = new byte[num7];
			if (num2 == 2)
			{
				int num14 = src2[ip++];
				byte[] array2 = new byte[256];
				int num15;
				if (num14 >= 128)
				{
					num15 = num14 - 127;
					int num16 = (num15 + 1) / 2;
					for (int j = 0; j < num15; j++)
					{
						int num17 = src2[ip + j / 2];
						array2[j] = (byte)((j % 2 == 0) ? ((uint)(num17 >> 4)) : ((uint)num17 & 0xFu));
					}
					ip += num16;
				}
				else
				{
					short[] norm;
					int symbols;
					int accLog;
					int num18 = ReadFseTable(src2, ip, num14, 12, 6, out norm, out symbols, out accLog);
					Fse fse = BuildFse(norm, symbols, accLog);
					RevBits revBits = new RevBits(src2, ip + num18, num14 - num18);
					int num19 = (int)revBits.Read(accLog);
					int num20 = (int)revBits.Read(accLog);
					num15 = 0;
					while (true)
					{
						if (num15 >= 255)
						{
							throw Bad("too many Huffman weights");
						}
						array2[num15++] = fse.Symbol[num19];
						num19 = fse.NewState[num19] + (int)revBits.Read(fse.NbBits[num19]);
						if (revBits.Overflow)
						{
							array2[num15++] = fse.Symbol[num20];
							break;
						}
						if (num15 >= 255)
						{
							throw Bad("too many Huffman weights");
						}
						array2[num15++] = fse.Symbol[num20];
						num20 = fse.NewState[num20] + (int)revBits.Read(fse.NbBits[num20]);
						if (revBits.Overflow)
						{
							array2[num15++] = fse.Symbol[num19];
							break;
						}
					}
					ip += num14;
				}
				prevHuff = BuildHuff(array2, num15);
			}
			else if (prevHuff == null)
			{
				throw Bad("treeless literals without a previous tree");
			}
			Huff h = prevHuff;
			if (num12 == 1)
			{
				HuffStream(src2, ip, num13 - ip, h, array, 0, num7);
			}
			else
			{
				if (ip + 6 > num13)
				{
					throw Bad("jump table cut");
				}
				int num21 = BinaryPrimitives.ReadUInt16LittleEndian(src2.AsSpan(ip));
				int num22 = BinaryPrimitives.ReadUInt16LittleEndian(src2.AsSpan(ip + 2));
				int num23 = BinaryPrimitives.ReadUInt16LittleEndian(src2.AsSpan(ip + 4));
				int num24 = ip + 6;
				int num25 = num13 - num24 - num21 - num22 - num23;
				if (num25 < 1)
				{
					throw Bad("stream sizes overrun");
				}
				int num26 = (num7 + 3) / 4;
				int num27 = 0;
				HuffStream(src2, num24, num21, h, array, 0, num26);
				num24 += num21;
				num27 += num26;
				HuffStream(src2, num24, num22, h, array, num27, num26);
				num24 += num22;
				num27 += num26;
				HuffStream(src2, num24, num23, h, array, num27, num26);
				num24 += num23;
				num27 += num26;
				HuffStream(src2, num24, num25, h, array, num27, num7 - num27);
			}
			ip = num13;
		}
		if (ip >= end)
		{
			if (op + num4 > dst.Length)
			{
				throw Full();
			}
			Buffer.BlockCopy(array, 0, dst, op, num4);
			return op + num4;
		}
		int num28 = src2[ip++];
		if (num28 == 0)
		{
			if (op + num4 > dst.Length)
			{
				throw Full();
			}
			Buffer.BlockCopy(array, 0, dst, op, num4);
			return op + num4;
		}
		if (num28 >= 128)
		{
			if (num28 < 255)
			{
				num28 = (num28 - 128 << 8) + src2[ip++];
			}
			else
			{
				num28 = src2[ip] + (src2[ip + 1] << 8) + 32512;
				ip += 2;
			}
		}
		byte num29 = src2[ip++];
		Fse fse2 = Table((num29 >> 6) & 3, ref prevLl, LlNorm, LlNorm.Length, 6, 35, 9);
		Fse fse3 = Table((num29 >> 4) & 3, ref prevOf, OfNorm, OfNorm.Length, 5, 31, 8);
		Fse fse4 = Table((num29 >> 2) & 3, ref prevMl, MlNorm, MlNorm.Length, 6, 52, 9);
		RevBits revBits2 = new RevBits(src2, ip, end - ip);
		int num30 = (int)revBits2.Read(fse2.AccLog);
		int num31 = (int)revBits2.Read(fse3.AccLog);
		int num32 = (int)revBits2.Read(fse4.AccLog);
		int num33 = 0;
		for (int k = 0; k < num28; k++)
		{
			int num34 = fse3.Symbol[num31];
			int num35 = fse4.Symbol[num32];
			int num36 = fse2.Symbol[num30];
			if (num35 > 52 || num36 > 35 || num34 > 31)
			{
				throw Bad("sequence code out of range");
			}
			long num37 = (1L << num34) + revBits2.Read(num34);
			int num38 = MlBase[num35] + (int)revBits2.Read(MlBits[num35]);
			int num39 = LlBase[num36] + (int)revBits2.Read(LlBits[num36]);
			long num40;
			if (num37 > 3)
			{
				num40 = num37 - 3;
				rep[2] = rep[1];
				rep[1] = rep[0];
				rep[0] = (int)num40;
			}
			else
			{
				int num41 = (int)num37 - 1 + ((num39 == 0) ? 1 : 0);
				if (num41 == 0)
				{
					num40 = rep[0];
				}
				else
				{
					num40 = ((num41 == 3) ? (rep[0] - 1) : rep[num41]);
					if (num40 <= 0)
					{
						throw Bad("bad repeat offset");
					}
					if (num41 >= 2)
					{
						rep[2] = rep[1];
					}
					rep[1] = rep[0];
					rep[0] = (int)num40;
				}
			}
			if (num33 + num39 > num4)
			{
				throw Bad("sequence overruns its literals");
			}
			if (op + num39 + num38 > dst.Length)
			{
				throw Full();
			}
			Buffer.BlockCopy(array, num33, dst, op, num39);
			num33 += num39;
			op += num39;
			if (num40 > op || num40 <= 0)
			{
				throw Bad("match offset before the start");
			}
			for (int l = 0; l < num38; l++)
			{
				dst[op] = dst[op - (int)num40];
				op++;
			}
			if (k + 1 < num28)
			{
				num30 = fse2.NewState[num30] + (int)revBits2.Read(fse2.NbBits[num30]);
				num32 = fse4.NewState[num32] + (int)revBits2.Read(fse4.NbBits[num32]);
				num31 = fse3.NewState[num31] + (int)revBits2.Read(fse3.NbBits[num31]);
				if (revBits2.Overflow)
				{
					throw Bad("sequence stream overrun");
				}
			}
		}
		if (op + (num4 - num33) > dst.Length)
		{
			throw Full();
		}
		Buffer.BlockCopy(array, num33, dst, op, num4 - num33);
		op += num4 - num33;
		return op;
		Fse Table(int mode, ref Fse? prev, short[] def, int defSyms, int defLog, int maxSym, int maxLog)
		{
			switch (mode)
			{
			case 0:
				return prev = BuildFse(def, defSyms, defLog);
			case 1:
			{
				short[] array3 = new short[maxSym + 1];
				int num42 = src2[ip++];
				array3[num42] = 1;
				Fse fse5 = new Fse
				{
					AccLog = 0,
					Symbol = new byte[1] { (byte)num42 },
					NbBits = new byte[1],
					NewState = new ushort[1]
				};
				return prev = fse5;
			}
			case 2:
			{
				short[] norm2;
				int symbols2;
				int accLog2;
				int num43 = ReadFseTable(src2, ip, end - ip, maxSym, maxLog, out norm2, out symbols2, out accLog2);
				ip += num43;
				return prev = BuildFse(norm2, symbols2, accLog2);
			}
			default:
				return prev ?? throw Bad("repeat table without a previous one");
			}
		}
	}
}
