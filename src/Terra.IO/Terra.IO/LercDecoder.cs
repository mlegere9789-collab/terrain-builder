using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Terra.Core;

namespace Terra.IO;

public static class LercDecoder
{
	public enum Dt
	{
		Char,
		Byte,
		Short,
		UShort,
		Int,
		UInt,
		Float,
		Double
	}

	public sealed record Header(int Version, int Rows, int Cols, int Depth, int Valid, int MicroBlock, int BlobSize, Dt Type, double MaxZError, double ZMin, double ZMax, int Size, int More = 0, bool PassNoData = false, double NoData = 0.0, double NoDataOrig = 0.0);

	private sealed class Huff
	{
		private readonly int[] _lut;

		private readonly int _lutBits;

		private readonly int _maxLen;

		private readonly Dictionary<long, int> _long = new Dictionary<long, int>();

		public Huff(byte[] b, ref int p, int version)
		{
			if (p + 16 > b.Length)
			{
				throw Bad("Huffman table cut");
			}
			int num = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p));
			int num2 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p + 4));
			int num3 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p + 8));
			int num4 = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p + 12));
			p += 16;
			if (num < 2 || num2 <= 0 || num2 > 65536 || num3 < 0 || num4 <= num3 || num4 > 2 * num2)
			{
				throw Bad("bad Huffman table header");
			}
			int num5 = num4 - num3;
			uint[] array = new uint[num5];
			Unstuff(b, ref p, array, num5, version);
			long num6 = 0L;
			uint[] array2 = array;
			foreach (uint num7 in array2)
			{
				if (num7 > 32)
				{
					throw Bad("Huffman code longer than 32 bits");
				}
				num6 += num7;
				if (num7 > _maxLen)
				{
					_maxLen = (int)num7;
				}
			}
			int num8 = (int)((num6 + 31) / 32);
			if (p + num8 * 4 > b.Length)
			{
				throw Bad("Huffman codes cut");
			}
			if (_maxLen == 0)
			{
				throw Bad("empty Huffman table");
			}
			uint[] array3 = new uint[num8 + 2];
			for (int j = 0; j < num8; j++)
			{
				array3[j] = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p + 4 * j));
			}
			_lutBits = Math.Min(_maxLen, 12);
			_lut = new int[1 << _lutBits];
			Array.Clear(_lut, 0, _lut.Length);
			for (int k = 0; k < _lut.Length; k++)
			{
				_lut[k] = -1;
			}
			int num9 = 0;
			int num10 = 0;
			for (int l = 0; l < num5; l++)
			{
				int num11 = (int)array[l];
				if (num11 == 0)
				{
					continue;
				}
				uint num12 = 0u;
				for (int m = 0; m < num11; m++)
				{
					num12 = (num12 << 1) | ((array3[num10] >> 31 - num9) & 1u);
					if (++num9 == 32)
					{
						num9 = 0;
						num10++;
					}
				}
				int num13 = (num3 + l) % num2;
				if (num11 <= _lutBits)
				{
					int num14 = (int)(num12 << _lutBits - num11);
					int num15 = 1 << _lutBits - num11;
					for (int n = 0; n < num15; n++)
					{
						_lut[num14 + n] = (num11 << 16) | num13;
					}
				}
				else
				{
					_long[((long)num11 << 32) | num12] = num13;
				}
			}
			p += num8 * 4;
		}

		public int Next(uint[] w, int nWords, ref long bit)
		{
			int num = (int)(bit >> 5);
			if (num >= nWords)
			{
				throw Bad("Huffman data cut");
			}
			ulong num2 = (((ulong)w[num] << 32) | w[num + 1]) << (int)(bit & 0x1F);
			int num3 = _lut[(uint)(num2 >> 64 - _lutBits)];
			if (num3 >= 0)
			{
				bit += num3 >> 16;
				return num3 & 0xFFFF;
			}
			for (int i = _lutBits + 1; i <= _maxLen; i++)
			{
				if (_long.TryGetValue(((long)i << 32) | (long)(num2 >> 64 - i), out var value))
				{
					bit += i;
					return value;
				}
			}
			throw Bad("bad Huffman code in the data");
		}
	}

	private const long MaxValues = 268435456L;

	private static Exception Bad(string why)
	{
		return new InvalidDataException("LERC: " + why);
	}

	public static int SizeOf(Dt t)
	{
		switch (t)
		{
		case Dt.Char:
		case Dt.Byte:
			return 1;
		case Dt.Short:
		case Dt.UShort:
			return 2;
		case Dt.Int:
		case Dt.UInt:
		case Dt.Float:
			return 4;
		default:
			return 8;
		}
	}

	public static byte[] ReadHeaderAfterZstd(byte[] frame, long maxBytes = 2147483591L)
	{
		byte[] frame2 = frame;
		long num = ZstdDecoder.ContentSize(frame2);
		if (num > maxBytes)
		{
			throw Bad(System.FormattableString.Invariant($"the zstd wrapper claims {num:N0} bytes, a blob of this chunk cannot be larger than {maxBytes:N0}"));
		}
		return Unwrap(delegate(byte[] t)
		{
			try
			{
				return ZstdDecoder.Decode(frame2, t);
			}
			catch (InvalidDataException e) when (ZstdDecoder.IsOutputFull(e))
			{
				return t.Length;
			}
		}, (num >= 0) ? (num + 1) : ((long)frame2.Length * 8L), maxBytes);
	}

	public static byte[] Unwrap(Func<byte[], int> decode, long initial, long maxBytes)
	{
		maxBytes = Math.Min(maxBytes, 2147483591L);
		long num = Math.Min(Math.Max(initial, 65536L), maxBytes);
		while (true)
		{
			byte[] array = new byte[num];
			int num2 = decode(array);
			if (num2 < num)
			{
				return array.AsSpan(0, num2).ToArray();
			}
			if (num >= maxBytes)
			{
				break;
			}
			num = Math.Min(maxBytes, num * 4);
		}
		throw Bad(System.FormattableString.Invariant($"the wrapped blob is larger than the {maxBytes:N0} bytes a chunk of this size can hold"));
	}

	public static bool IsLerc2(byte[] b, int s = 0)
	{
		if (b.Length - s > 10 && b[s] == 76 && b[s + 1] == 101 && b[s + 2] == 114 && b[s + 3] == 99 && b[s + 4] == 50)
		{
			return b[s + 5] == 32;
		}
		return false;
	}

	public static Header ReadHeader(byte[] b, int start = 0)
	{
		byte[] b2 = b;
		if (!IsLerc2(b2, start))
		{
			throw Bad("not a Lerc2 blob");
		}
		int p = start + 6;
		int num = Int();
		switch (num)
		{
		default:
			throw new NotSupportedException($"Lerc2 version {num} (versions 1 to 6 are read)");
		case 3:
		case 4:
		case 5:
		case 6:
			p += 4;
			break;
		case 1:
		case 2:
			break;
		}
		int num2 = Int();
		int num3 = Int();
		int num4 = ((num < 4) ? 1 : Int());
		int num5 = Int();
		int num6 = Int();
		int num7 = Int();
		int num8 = Int();
		if (num8 < 0 || num8 > 7)
		{
			throw Bad("unknown data type");
		}
		int more = 0;
		bool passNoData = false;
		if (num >= 6)
		{
			more = Int();
			if (p + 4 > b2.Length)
			{
				throw Bad("header cut");
			}
			passNoData = b2[p] != 0;
			p += 4;
		}
		double maxZError = Dbl();
		double zMin = Dbl();
		double zMax = Dbl();
		double noData = 0.0;
		double noDataOrig = 0.0;
		if (num >= 6)
		{
			noData = Dbl();
			noDataOrig = Dbl();
		}
		if (num2 <= 0 || num3 <= 0 || num4 < 1 || num5 < 0 || (long)num2 * (long)num3 > int.MaxValue || num5 > (long)num2 * (long)num3 || num6 <= 0 || num6 > 32 || num7 <= 0 || (long)num2 * (long)num3 * num4 * SizeOf((Dt)num8) > int.MaxValue || (long)num2 * (long)num3 * num4 > 268435456)
		{
			throw Bad("bad header");
		}
		return new Header(num, num2, num3, num4, num5, num6, num7, (Dt)num8, maxZError, zMin, zMax, p, more, passNoData, noData, noDataOrig);
		double Dbl()
		{
			if (p + 8 > b2.Length)
			{
				throw Bad("header cut");
			}
			double result = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b2.AsSpan(p)));
			p += 8;
			return result;
		}
		int Int()
		{
			if (p + 4 > b2.Length)
			{
				throw Bad("header cut");
			}
			int result2 = BinaryPrimitives.ReadInt32LittleEndian(b2.AsSpan(p));
			p += 4;
			return result2;
		}
	}

	private static uint Fletcher32(byte[] b, int pos, int len)
	{
		uint num = 65535u;
		uint num2 = 65535u;
		int num3 = len / 2;
		while (num3 > 0)
		{
			int num4 = Math.Min(num3, 359);
			num3 -= num4;
			do
			{
				num += (uint)(b[pos++] << 8);
				num += b[pos++];
				num2 += num;
			}
			while (--num4 > 0);
			num = (num & 0xFFFF) + (num >> 16);
			num2 = (num2 & 0xFFFF) + (num2 >> 16);
		}
		if (((uint)len & (true ? 1u : 0u)) != 0)
		{
			num += (uint)(b[pos] << 8);
			num2 += num;
		}
		num = (num & 0xFFFF) + (num >> 16);
		num2 = (num2 & 0xFFFF) + (num2 >> 16);
		return (num2 << 16) | num;
	}

	private static Dt Used(Dt dt, int tc)
	{
		switch (dt)
		{
		case Dt.Short:
		case Dt.Int:
			return dt - tc;
		case Dt.UShort:
		case Dt.UInt:
			return dt - 2 * tc;
		case Dt.Float:
			return tc switch
			{
				1 => Dt.Short, 
				0 => dt, 
				_ => Dt.Byte, 
			};
		case Dt.Double:
			if (tc != 0)
			{
				return dt - 2 * tc + 1;
			}
			return dt;
		default:
			return dt;
		}
	}

	private static double ReadVar(byte[] b, ref int p, Dt t)
	{
		double result;
		switch (t)
		{
		case Dt.Char:
			result = (sbyte)b[p];
			p++;
			break;
		case Dt.Byte:
			result = (int)b[p];
			p++;
			break;
		case Dt.Short:
			result = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(p));
			p += 2;
			break;
		case Dt.UShort:
			result = (int)BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p));
			p += 2;
			break;
		case Dt.Int:
			result = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p));
			p += 4;
			break;
		case Dt.UInt:
			result = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p));
			p += 4;
			break;
		case Dt.Float:
			result = Compat.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p)));
			p += 4;
			break;
		default:
			result = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(p)));
			p += 8;
			break;
		}
		return result;
	}

	public static double[] Decode(byte[] b, out Header h, int expectRows = 0, int expectCols = 0, int maxValuesPerPixel = 0)
	{
		try
		{
			return DecodeCore(b, out h, expectRows, expectCols, maxValuesPerPixel);
		}
		catch (Exception ex) when (((ex is IndexOutOfRangeException || ex is ArgumentException || ex is OverflowException) ? 1 : 0) != 0)
		{
			throw Bad("the blob is cut or damaged (" + ex.GetType().Name + ")");
		}
	}

	private static double[] DecodeCore(byte[] b, out Header h, int expectRows, int expectCols, int maxValuesPerPixel)
	{
		List<double[]> list = new List<double[]>();
		List<Header> list2 = new List<Header>();
		bool[] validOut = null;
		int num = 0;
		int num2 = 0;
		while (true)
		{
			if (expectRows > 0 || maxValuesPerPixel > 0)
			{
				Header header = ReadHeader(b, num);
				num2 += header.Depth;
				if ((expectRows > 0 && header.Rows != expectRows) || (expectCols > 0 && header.Cols != expectCols))
				{
					throw Bad($"the blob is {header.Cols} x {header.Rows}, the chunk {expectCols} x {expectRows}");
				}
				if (maxValuesPerPixel > 0 && num2 > maxValuesPerPixel)
				{
					throw Bad($"the blobs hold more than the {maxValuesPerPixel} values per pixel the chunk has");
				}
			}
			Header h2;
			double[] item = DecodeBlob(b, num, validOut, out h2, out validOut);
			list.Add(item);
			list2.Add(h2);
			num += h2.BlobSize;
			bool num3;
			if (h2.Version < 6)
			{
				if (num + 10 >= b.Length)
				{
					break;
				}
				num3 = IsLerc2(b, num);
			}
			else
			{
				num3 = h2.More > 0;
			}
			if (!num3)
			{
				break;
			}
			if (!IsLerc2(b, num))
			{
				throw Bad("the next blob is missing");
			}
		}
		h = list2[0];
		if (list.Count == 1)
		{
			return list[0];
		}
		int num4 = h.Rows * h.Cols;
		foreach (Header item2 in list2)
		{
			if (item2.Rows != h.Rows || item2.Cols != h.Cols)
			{
				throw Bad("blobs of different sizes");
			}
		}
		int num5 = 0;
		foreach (Header item3 in list2)
		{
			num5 += item3.Depth;
		}
		if ((long)num4 * (long)num5 > int.MaxValue)
		{
			throw Bad("too many values");
		}
		double[] array = new double[num4 * num5];
		int i = 0;
		int num6 = 0;
		for (; i < num4; i++)
		{
			for (int j = 0; j < list.Count; j++)
			{
				int depth = list2[j].Depth;
				Array.Copy(list[j], i * depth, array, num6, depth);
				num6 += depth;
			}
		}
		return array;
	}

	public static int ValuesPerPixel(byte[] b)
	{
		int num = 0;
		int num2 = 0;
		while (true)
		{
			Header header = ReadHeader(b, num2);
			num += header.Depth;
			num2 += header.BlobSize;
			bool num3;
			if (header.Version < 6)
			{
				if (num2 + 10 >= b.Length)
				{
					goto IL_0047;
				}
				num3 = IsLerc2(b, num2);
			}
			else
			{
				num3 = header.More > 0;
			}
			if (num3)
			{
				if (!IsLerc2(b, num2))
				{
					break;
				}
				continue;
			}
			goto IL_0047;
			IL_0047:
			return num;
		}
		throw Bad("the next blob is missing");
	}

	private static double Cast(Dt t, double v)
	{
		if (t != Dt.Float)
		{
			return v;
		}
		return (float)v;
	}

	private static double[] DecodeBlob(byte[] all, int start, bool[]? prevValid, out Header h, out bool[]? validOut)
	{
		validOut = null;
		bool[] valid = null;
		h = ReadHeader(all, start);
		if (h.Size - start > h.BlobSize || (long)start + (long)h.BlobSize > all.Length)
		{
			throw Bad("the blob is cut");
		}
		byte[] array = ((start == 0 && h.BlobSize == all.Length) ? all : all.AsSpan(start, h.BlobSize).ToArray());
		int num = h.Size - start;
		if (h.Version >= 3 && BinaryPrimitives.ReadUInt32LittleEndian(array.AsSpan(10)) != Fletcher32(array, 14, array.Length - 14))
		{
			throw Bad("checksum mismatch (damaged blob)");
		}
		int i = h.Rows * h.Cols;
		int depth = h.Depth;
		double[] z = new double[i * depth];
		if (num + 4 > array.Length)
		{
			throw Bad("mask size is missing");
		}
		int num2 = BinaryPrimitives.ReadInt32LittleEndian(array.AsSpan(num));
		num += 4;
		if (h.Valid == 0)
		{
			for (int j = 0; j < z.Length; j++)
			{
				z[j] = double.NaN;
			}
			return z;
		}
		if (h.Valid < i)
		{
			if (num2 < 0 || num + num2 > array.Length)
			{
				throw Bad("validity mask is missing");
			}
			if (num2 == 0)
			{
				if (prevValid == null)
				{
					throw Bad("validity mask is missing");
				}
				valid = prevValid;
			}
			else
			{
				byte[] array2 = new byte[(i + 7) / 8];
				int num3 = num;
				int num4 = 0;
				while (true)
				{
					if (num3 + 2 > num + num2)
					{
						throw Bad("mask run-length data cut");
					}
					short num5 = BinaryPrimitives.ReadInt16LittleEndian(array.AsSpan(num3));
					num3 += 2;
					if (num5 == short.MinValue)
					{
						break;
					}
					if (num5 > 0)
					{
						if (num3 + num5 > num + num2 || num4 + num5 > array2.Length)
						{
							throw Bad("mask literal overruns");
						}
						Buffer.BlockCopy(array, num3, array2, num4, num5);
						num3 += num5;
						num4 += num5;
						continue;
					}
					int num6 = -num5;
					if (num3 >= num + num2 || num4 + num6 > array2.Length)
					{
						throw Bad("mask run overruns");
					}
					for (int k = 0; k < num6; k++)
					{
						array2[num4++] = array[num3];
					}
					num3++;
				}
				valid = new bool[i];
				for (int l = 0; l < i; l++)
				{
					valid[l] = (array2[l >> 3] & (1 << 7 - (l & 7))) != 0;
				}
				num += num2;
			}
			int num7 = 0;
			for (int m = 0; m < i; m++)
			{
				if (valid[m])
				{
					num7++;
				}
			}
			if (num7 != h.Valid)
			{
				throw Bad("mask does not match the valid pixel count");
			}
		}
		else if (num2 != 0)
		{
			num += num2;
		}
		validOut = valid;
		double[] array3 = new double[depth];
		double[] array4 = new double[depth];
		if (h.ZMin == h.ZMax)
		{
			for (int n = 0; n < depth; n++)
			{
				array3[n] = (array4[n] = h.ZMin);
			}
			Fill(array3);
			return z;
		}
		if (h.Version >= 4)
		{
			int num8 = SizeOf(h.Type);
			if (num + 2 * num8 * depth > array.Length)
			{
				throw Bad("data ranges cut");
			}
			for (int num9 = 0; num9 < depth; num9++)
			{
				array3[num9] = ReadVar(array, ref num, h.Type);
			}
			for (int num10 = 0; num10 < depth; num10++)
			{
				array4[num10] = ReadVar(array, ref num, h.Type);
			}
			bool flag = true;
			for (int num11 = 0; num11 < depth; num11++)
			{
				if (BitConverter.DoubleToInt64Bits(array3[num11]) != BitConverter.DoubleToInt64Bits(array4[num11]))
				{
					flag = false;
				}
			}
			if (flag)
			{
				Fill(array3);
				return z;
			}
		}
		else
		{
			array3[0] = h.ZMin;
			array4[0] = h.ZMax;
		}
		if (num >= array.Length)
		{
			throw Bad("data cut");
		}
		switch (array[num++])
		{
		case 1:
		{
			int num13 = SizeOf(h.Type);
			for (int num14 = 0; num14 < i; num14++)
			{
				if (valid == null || valid[num14])
				{
					if (num + num13 * depth > array.Length)
					{
						throw Bad("data cut");
					}
					for (int num15 = 0; num15 < depth; num15++)
					{
						z[num14 * depth + num15] = ReadVar(array, ref num, h.Type);
					}
				}
			}
			break;
		}
		default:
			throw Bad("unknown data layout flag");
		case 0:
		{
			bool flag2 = h.Version >= 2;
			if (flag2)
			{
				Dt type = h.Type;
				bool flag3 = (uint)type <= 1u;
				flag2 = flag3;
			}
			bool flag4 = flag2 && h.MaxZError == 0.5;
			bool flag5 = h.Version >= 6 && h.Type >= Dt.Float && h.MaxZError == 0.0;
			int num12 = 0;
			if (flag4 || flag5)
			{
				if (num >= array.Length)
				{
					throw Bad("data cut");
				}
				num12 = array[num++];
				if (num12 > 3 || (num12 > 2 && h.Version < 6) || (num12 > 1 && h.Version < 4))
				{
					throw Bad("unknown image coding mode");
				}
			}
			if (num12 == 0)
			{
				Tiles(array, ref num, h, valid, array3, array4, z);
				break;
			}
			if (flag4 && (num12 == 1 || (h.Version >= 4 && num12 == 2)))
			{
				HuffmanBytes(array, ref num, h, valid, z, num12 == 1);
				break;
			}
			if (flag5 && num12 == 3)
			{
				LosslessFloat(array, ref num, h, z);
				break;
			}
			throw Bad("coding mode does not fit the data type");
		}
		}
		if (h.PassNoData && depth > 1 && Cast(h.Type, h.NoData) != Cast(h.Type, h.NoDataOrig))
		{
			double num16 = Cast(h.Type, h.NoData);
			double num17 = Cast(h.Type, h.NoDataOrig);
			for (int num18 = 0; num18 < i; num18++)
			{
				if (valid != null && !valid[num18])
				{
					continue;
				}
				for (int num19 = 0; num19 < depth; num19++)
				{
					if (z[num18 * depth + num19] == num16)
					{
						z[num18 * depth + num19] = num17;
					}
				}
			}
		}
		Finish();
		return z;
		void Fill(double[] vals)
		{
			for (int num22 = 0; num22 < i; num22++)
			{
				if (valid == null || valid[num22])
				{
					for (int num23 = 0; num23 < depth; num23++)
					{
						z[num22 * depth + num23] = vals[num23];
					}
				}
			}
			Finish();
		}
		void Finish()
		{
			if (valid != null)
			{
				for (int num20 = 0; num20 < i; num20++)
				{
					if (!valid[num20])
					{
						for (int num21 = 0; num21 < depth; num21++)
						{
							z[num20 * depth + num21] = double.NaN;
						}
					}
				}
			}
		}
	}

	private static void Tiles(byte[] b, ref int p, Header h, bool[]? valid, double[] zMin, double[] zMax, double[] z)
	{
		int microBlock = h.MicroBlock;
		int depth = h.Depth;
		int cols = h.Cols;
		uint[] array = new uint[microBlock * microBlock];
		int num = ((h.Version >= 5) ? 14 : 15);
		double num2 = 2.0 * h.MaxZError;
		int num3 = SizeOf(h.Type);
		for (int i = 0; i < h.Rows; i += microBlock)
		{
			for (int j = 0; j < cols; j += microBlock)
			{
				int num4 = Math.Min(h.Rows, i + microBlock);
				int num5 = Math.Min(cols, j + microBlock);
				for (int k = 0; k < depth; k++)
				{
					if (p >= b.Length)
					{
						throw Bad("tile data cut");
					}
					int num6 = b[p++];
					bool flag = h.Version >= 5 && (num6 & 4) != 0;
					if (((num6 >> 2) & num) != ((j >> 3) & num))
					{
						throw Bad("tile header check failed (damaged data)");
					}
					if (flag && k == 0)
					{
						throw Bad("difference-coded tile in the first depth");
					}
					int tc = num6 >> 6;
					int num7 = num6 & 3;
					double val = ((h.Version >= 4 && depth > 1) ? zMax[k] : h.ZMax);
					switch (num7)
					{
					case 2:
					{
						for (int l = i; l < num4; l++)
						{
							for (int m = j; m < num5; m++)
							{
								int num8 = l * cols + m;
								if (valid == null || valid[num8])
								{
									z[num8 * depth + k] = (flag ? z[num8 * depth + k - 1] : 0.0);
								}
							}
						}
						continue;
					}
					case 0:
					{
						if (flag)
						{
							throw Bad("raw tile coded as differences");
						}
						for (int n = i; n < num4; n++)
						{
							for (int num9 = j; num9 < num5; num9++)
							{
								int num10 = n * cols + num9;
								if (valid == null || valid[num10])
								{
									if (p + num3 > b.Length)
									{
										throw Bad("raw tile cut");
									}
									z[num10 * depth + k] = ReadVar(b, ref p, h.Type);
								}
							}
						}
						continue;
					}
					}
					Dt dt = Used((flag && h.Type < Dt.Float) ? Dt.Int : h.Type, tc);
					if (dt < Dt.Char || dt > Dt.Double)
					{
						throw Bad("bad offset type");
					}
					if (p + SizeOf(dt) > b.Length)
					{
						throw Bad("tile offset cut");
					}
					double num11 = ReadVar(b, ref p, dt);
					if (num7 == 3)
					{
						for (int num12 = i; num12 < num4; num12++)
						{
							for (int num13 = j; num13 < num5; num13++)
							{
								int num14 = num12 * cols + num13;
								if (valid == null || valid[num14])
								{
									int num15 = num14 * depth + k;
									z[num15] = (flag ? Cast(h.Type, Math.Min(num11 + z[num15 - 1], val)) : Cast(h.Type, num11));
								}
							}
						}
						continue;
					}
					int num16 = 0;
					for (int num17 = i; num17 < num4; num17++)
					{
						for (int num18 = j; num18 < num5; num18++)
						{
							if (valid == null || valid[num17 * cols + num18])
							{
								num16++;
							}
						}
					}
					int num19 = Unstuff(b, ref p, array, num16, h.Version);
					int num20 = 0;
					if (num19 != num16)
					{
						throw Bad("tile value count differs from its valid pixels");
					}
					for (int num21 = i; num21 < num4; num21++)
					{
						for (int num22 = j; num22 < num5; num22++)
						{
							int num23 = num21 * cols + num22;
							if (valid == null || valid[num23])
							{
								int num24 = num23 * depth + k;
								double num25 = num11 + (double)array[num20++] * num2;
								if (flag)
								{
									num25 += z[num24 - 1];
								}
								z[num24] = Cast(h.Type, Math.Min(num25, val));
							}
						}
					}
				}
			}
		}
	}

	private static uint[] Words(byte[] b, int p, int end)
	{
		int num = (end - p) / 4;
		uint[] array = new uint[num + 2];
		for (int i = 0; i < num; i++)
		{
			array[i] = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p + 4 * i));
		}
		return array;
	}

	private static void HuffmanBytes(byte[] b, ref int p, Header h, bool[]? valid, double[] z, bool delta)
	{
		Huff huff = new Huff(b, ref p, h.Version);
		uint[] array = Words(b, p, b.Length);
		int num = array.Length - 2;
		long bit = 0L;
		int cols = h.Cols;
		int depth = h.Depth;
		int rows = h.Rows;
		bool flag = h.Type == Dt.Char;
		int num2 = (flag ? 128 : 0);
		if (!delta)
		{
			for (int i = 0; i < rows * cols; i++)
			{
				if (valid == null || valid[i])
				{
					for (int j = 0; j < depth; j++)
					{
						z[i * depth + j] = huff.Next(array, num, ref bit) - num2;
					}
				}
			}
		}
		else
		{
			for (int k = 0; k < depth; k++)
			{
				int num3 = 0;
				int l = 0;
				int num4 = 0;
				for (; l < rows; l++)
				{
					int num5 = 0;
					while (num5 < cols)
					{
						if (valid == null || valid[num4])
						{
							int num6 = huff.Next(array, num, ref bit) - num2;
							int num7 = num3;
							if (num5 > 0 && (valid == null || valid[num4 - 1]))
							{
								num7 = num3;
							}
							else if (l > 0 && (valid == null || valid[num4 - cols]))
							{
								num7 = (int)z[(num4 - cols) * depth + k];
							}
							int num8 = (flag ? ((int)(sbyte)(num7 + num6)) : ((int)(byte)(num7 + num6)));
							z[num4 * depth + k] = num8;
							num3 = num8;
						}
						num5++;
						num4++;
					}
				}
			}
		}
		if (bit > (long)num * 32L)
		{
			throw Bad("Huffman data cut");
		}
		p += (int)Math.Min(b.Length - p, ((bit + 31) / 32 + 1) * 4);
	}

	private static byte[] EsriHuffman(byte[] b, int p, int size, int expected)
	{
		if (size < 1)
		{
			throw Bad("empty byte plane");
		}
		byte[] array = new byte[expected];
		int num = p + size;
		switch (b[p])
		{
		case 1:
		{
			if (size < 6 || BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p + 2)) != (uint)expected)
			{
				throw Bad("bad run-length byte plane");
			}
			for (int j = 0; j < expected; j++)
			{
				array[j] = b[p + 1];
			}
			return array;
		}
		case 2:
			if (size < 1 + expected)
			{
				throw Bad("stored byte plane cut");
			}
			Buffer.BlockCopy(b, p + 1, array, 0, expected);
			return array;
		case 3:
		{
			int num2 = 0;
			int num3 = p + 1;
			while (num3 < num)
			{
				int num4 = b[num3++];
				if (num4 <= 127)
				{
					int num5 = num4 + 1;
					if (num2 + num5 > expected || num3 + num5 > num)
					{
						throw Bad("PackBits literal overruns");
					}
					Buffer.BlockCopy(b, num3, array, num2, num5);
					num2 += num5;
					num3 += num5;
					continue;
				}
				int num6 = num4 - 126;
				if (num2 + num6 > expected || num3 >= num)
				{
					throw Bad("PackBits run overruns");
				}
				byte b2 = b[num3++];
				for (int k = 0; k < num6; k++)
				{
					array[num2 + k] = b2;
				}
				num2 += num6;
			}
			if (num2 != expected)
			{
				throw Bad("PackBits plane has the wrong size");
			}
			return array;
		}
		case 0:
		{
			int p2 = p + 1;
			Huff huff = new Huff(b, ref p2, 5);
			uint[] array2 = Words(b, p2, num);
			int nWords = array2.Length - 2;
			long bit = 0L;
			for (int i = 0; i < expected; i++)
			{
				array[i] = (byte)huff.Next(array2, nWords, ref bit);
			}
			return array;
		}
		default:
			throw Bad("unknown byte plane coding");
		}
	}

	private static void LosslessFloat(byte[] b, ref int p, Header h, double[] z)
	{
		bool flag = h.Type == Dt.Double;
		int num = (flag ? 8 : 4);
		int num2;
		int num3;
		if (h.Depth == 1)
		{
			num2 = h.Cols;
			num3 = h.Rows;
		}
		else
		{
			num2 = h.Depth;
			num3 = h.Rows * h.Cols;
		}
		int num4 = num2 * num3;
		if (p >= b.Length)
		{
			throw Bad("float data cut");
		}
		int num5 = b[p++];
		if (num5 > 2)
		{
			throw Bad("unknown float predictor");
		}
		byte[][] array = new byte[num][];
		for (int i = 0; i < num; i++)
		{
			if (p + 6 > b.Length)
			{
				throw Bad("byte plane header cut");
			}
			int num6 = b[p++];
			if (num6 >= num || array[num6] != null)
			{
				throw Bad("bad byte plane index");
			}
			byte num7 = b[p++];
			if (num7 > 5)
			{
				throw Bad("bad byte plane delta level");
			}
			uint num8 = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p));
			p += 4;
			if (num8 > (uint)(b.Length - p))
			{
				throw Bad("byte plane cut");
			}
			byte[] array2 = EsriHuffman(b, p, (int)num8, num4);
			p += (int)num8;
			for (int num9 = num7; num9 > 0; num9--)
			{
				for (int j = num9; j < num4; j++)
				{
					array2[j] += array2[j - 1];
				}
			}
			array[num6] = array2;
		}
		if (flag)
		{
			ulong[] array3 = new ulong[num4];
			for (int k = 0; k < num4; k++)
			{
				ulong num10 = 0uL;
				for (int l = 0; l < 8; l++)
				{
					num10 |= (ulong)array[l][k] << 8 * l;
				}
				array3[k] = num10;
			}
			if (num5 == 2)
			{
				for (int m = 0; m < num2; m++)
				{
					for (int n = 1; n < num3; n++)
					{
						array3[n * num2 + m] = Add(array3[n * num2 + m], array3[(n - 1) * num2 + m]);
					}
				}
			}
			if (num5 != 0)
			{
				for (int num11 = 0; num11 < num3; num11++)
				{
					for (int num12 = 1; num12 < num2; num12++)
					{
						array3[num11 * num2 + num12] = Add(array3[num11 * num2 + num12], array3[num11 * num2 + num12 - 1]);
					}
				}
			}
			for (int num13 = 0; num13 < num4; num13++)
			{
				z[num13] = BitConverter.Int64BitsToDouble((long)array3[num13]);
			}
			return;
		}
		uint[] array4 = new uint[num4];
		for (int num14 = 0; num14 < num4; num14++)
		{
			uint num15 = 0u;
			for (int num16 = 0; num16 < 4; num16++)
			{
				num15 |= (uint)(array[num16][num14] << 8 * num16);
			}
			array4[num14] = num15;
		}
		if (num5 == 2)
		{
			for (int num17 = 0; num17 < num2; num17++)
			{
				for (int num18 = 1; num18 < num3; num18++)
				{
					array4[num18 * num2 + num17] = Add32(array4[num18 * num2 + num17], array4[(num18 - 1) * num2 + num17]);
				}
			}
		}
		if (num5 != 0)
		{
			for (int num19 = 0; num19 < num3; num19++)
			{
				for (int num20 = 1; num20 < num2; num20++)
				{
					array4[num19 * num2 + num20] = Add32(array4[num19 * num2 + num20], array4[num19 * num2 + num20 - 1]);
				}
			}
		}
		for (int num21 = 0; num21 < num4; num21++)
		{
			uint num22 = array4[num21];
			uint value = (num22 & 0x7FFFFFu) | (((num22 >> 24) & 0xFF) << 23) | (((num22 >> 23) & 1) << 31);
			z[num21] = Compat.Int32BitsToSingle((int)value);
		}
		static ulong Add(ulong a, ulong c)
		{
			return ((a + c) & 0xFFFFFFFFFFFFFuL) | ((((a >> 52) + (c >> 52)) & 0xFFF) << 52);
		}
		static uint Add32(uint a, uint c)
		{
			return ((a + c) & 0x7FFFFFu) | ((((a >> 23) + (c >> 23)) & 0x1FF) << 23);
		}
	}

	private static int Unstuff(byte[] b, ref int p, uint[] dst, int expect, int version)
	{
		if (p >= b.Length)
		{
			throw Bad("bit-stuffed header cut");
		}
		byte num = b[p++];
		int num2 = num & 0x1F;
		int num3 = num >> 6;
		bool flag = (num & 0x20) != 0;
		int num4 = ((num3 == 0) ? 4 : (3 - num3));
		if (num4 < 1 || num4 > 4)
		{
			throw Bad("bad count size");
		}
		if (p + num4 > b.Length)
		{
			throw Bad("bit-stuffed count cut");
		}
		uint num5 = 0u;
		for (int i = 0; i < num4; i++)
		{
			num5 |= (uint)(b[p + i] << 8 * i);
		}
		p += num4;
		if (num5 > dst.Length || num5 != (uint)expect)
		{
			throw Bad("bit-stuffed count does not fit the tile");
		}
		if (num2 >= 32)
		{
			throw Bad("bit width over 31");
		}
		if (!flag)
		{
			if (num2 == 0)
			{
				for (int j = 0; j < num5; j++)
				{
					dst[j] = 0u;
				}
				return (int)num5;
			}
			Pack(b, ref p, dst, (int)num5, num2, version);
			return (int)num5;
		}
		if (num2 == 0)
		{
			throw Bad("LUT without a bit width");
		}
		if (p >= b.Length)
		{
			throw Bad("LUT size cut");
		}
		int num6 = b[p++] - 1;
		if (num6 < 1 || num6 > 255)
		{
			throw Bad("bad LUT size");
		}
		uint[] array = new uint[num6 + 1];
		uint[] array2 = new uint[num6];
		Pack(b, ref p, array2, num6, num2, version);
		for (int k = 0; k < num6; k++)
		{
			array[k + 1] = array2[k];
		}
		int l;
		for (l = 0; num6 >> l != 0; l++)
		{
		}
		Pack(b, ref p, dst, (int)num5, l, version);
		for (int m = 0; m < num5; m++)
		{
			if (dst[m] > (uint)num6)
			{
				throw Bad("LUT index out of range");
			}
			dst[m] = array[dst[m]];
		}
		return (int)num5;
	}

	private static void Pack(byte[] b, ref int p, uint[] dst, int n, int bits, int version)
	{
		int num = (int)(((long)n * (long)bits + 7) / 8);
		if (p + num > b.Length)
		{
			throw Bad("bit-stuffed data cut");
		}
		if (version < 3)
		{
			int num2 = (int)(((long)n * (long)bits + 31) / 32);
			uint[] array = new uint[num2 + 1];
			for (int i = 0; i < num2; i++)
			{
				int val = num - 4 * i;
				uint num3 = 0u;
				int num4 = Math.Min(4, val);
				for (int j = 0; j < num4; j++)
				{
					num3 |= (uint)(b[p + 4 * i + j] << 8 * j);
				}
				if (num4 < 4)
				{
					num3 <<= 8 * (4 - num4);
				}
				array[i] = num3;
			}
			long num5 = 0L;
			for (int k = 0; k < n; k++)
			{
				int num6 = (int)(num5 >> 5);
				int num7 = (int)(num5 & 0x1F);
				ulong num8 = ((ulong)array[num6] << 32) | array[num6 + 1];
				dst[k] = (uint)(num8 << num7 >> 64 - bits);
				num5 += bits;
			}
			p += num;
			return;
		}
		ulong num9 = 0uL;
		int l = 0;
		int num10 = p;
		uint num11 = (uint)((1L << bits) - 1);
		for (int m = 0; m < n; m++)
		{
			for (; l < bits; l += 8)
			{
				num9 |= (ulong)b[num10++] << l;
			}
			dst[m] = (uint)(num9 & num11);
			num9 >>= bits;
			l -= bits;
		}
		p += num;
	}
}
