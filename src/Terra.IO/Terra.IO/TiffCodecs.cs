using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using Terra.Core;

namespace Terra.IO;

public static class TiffCodecs
{
	public static bool IsSupportedCompression(int c)
	{
		switch (c)
		{
		case 1:
		case 5:
		case 6:
		case 7:
		case 8:
		case 32773:
		case 32946:
		case 34887:
		case 50000:
			return true;
		default:
			return false;
		}
	}

	public static int LzwDecode(ReadOnlySpan<byte> src, Span<byte> dst, int stopAt, string what = "")
	{
		if (src.Length >= 2 && src[0] == 0 && ((uint)src[1] & (true ? 1u : 0u)) != 0)
		{
			throw new TerraException(Messages.E110("old-style (LSB-first) LZW", what));
		}
		Span<ushort> span = stackalloc ushort[4096];
		Span<byte> span2 = stackalloc byte[4096];
		Span<ushort> span3 = stackalloc ushort[4096];
		for (int i = 0; i < 256; i++)
		{
			span2[i] = (byte)i;
			span3[i] = 1;
			span[i] = ushort.MaxValue;
		}
		int num = 258;
		int num2 = 9;
		int num3 = -1;
		int num4 = 0;
		uint num5 = 0u;
		int j = 0;
		int num6 = 0;
		stopAt = Math.Min(stopAt, dst.Length);
		while (num4 < stopAt)
		{
			for (; j < num2; j += 8)
			{
				if (num6 >= src.Length)
				{
					return num4;
				}
				num5 = (num5 << 8) | src[num6++];
			}
			int num7 = (int)(num5 >> j - num2) & ((1 << num2) - 1);
			j -= num2;
			switch (num7)
			{
			case 257:
				return num4;
			case 256:
				num = 258;
				num2 = 9;
				num3 = -1;
				continue;
			}
			int num8;
			if (num7 < num && num7 != 256 && num7 != 257)
			{
				num8 = span3[num7];
				if (num4 + num8 > dst.Length)
				{
					throw new TerraException(Messages.E102(dst.Length, num4 + num8, what + ": LZW data expands past the chunk size"));
				}
				Expand(num7, num8, span, span2, dst, num4);
				if (num3 >= 0 && num < 4096)
				{
					span[num] = (ushort)num3;
					span2[num] = dst[num4];
					span3[num] = (ushort)(span3[num3] + 1);
					num++;
				}
			}
			else
			{
				if (num7 != num || num3 < 0 || num >= 4096)
				{
					throw new TerraException(Messages.E102(0L, 0L, what + ": invalid LZW code " + num7));
				}
				num8 = span3[num3] + 1;
				if (num4 + num8 > dst.Length)
				{
					throw new TerraException(Messages.E102(dst.Length, num4 + num8, what + ": LZW data expands past the chunk size"));
				}
				Expand(num3, num8 - 1, span, span2, dst, num4);
				dst[num4 + num8 - 1] = dst[num4];
				span[num] = (ushort)num3;
				span2[num] = dst[num4];
				span3[num] = (ushort)num8;
				num++;
			}
			num4 += num8;
			num3 = num7;
			if (num >= (1 << num2) - 1 && num2 < 12)
			{
				num2++;
			}
		}
		return num4;
	}

	private static void Expand(int code, int len, ReadOnlySpan<ushort> prefix, ReadOnlySpan<byte> suffix, Span<byte> dst, int pos)
	{
		int num = pos + len - 1;
		while (code != 65535 && num >= pos)
		{
			dst[num--] = suffix[code];
			code = prefix[code];
		}
	}

	public static int PackBitsDecode(ReadOnlySpan<byte> src, Span<byte> dst, int stopAt, string what = "")
	{
		int num = 0;
		int num2 = 0;
		stopAt = Math.Min(stopAt, dst.Length);
		while (num2 < stopAt && num < src.Length)
		{
			sbyte b = (sbyte)src[num++];
			if (b >= 0)
			{
				int num3 = b + 1;
				if (num + num3 > src.Length || num2 + num3 > dst.Length)
				{
					throw new TerraException(Messages.E102(dst.Length, num2 + num3, what + ": PackBits run past the end"));
				}
				ReadOnlySpan<byte> readOnlySpan = src.Slice(num, num3);
				int num4 = num2;
				readOnlySpan.CopyTo(dst.Slice(num4, dst.Length - num4));
				num += num3;
				num2 += num3;
			}
			else if (b != sbyte.MinValue)
			{
				int num5 = 1 - b;
				if (num >= src.Length || num2 + num5 > dst.Length)
				{
					throw new TerraException(Messages.E102(dst.Length, num2 + num5, what + ": PackBits run past the end"));
				}
				dst.Slice(num2, num5).Fill(src[num++]);
				num2 += num5;
			}
		}
		return num2;
	}

	public static int DeflateDecode(byte[] src, Span<byte> dst, int stopAt)
	{
		using MemoryStream stream = new MemoryStream(src, writable: false);
		using ZLibStream zLibStream = new ZLibStream(stream, CompressionMode.Decompress);
		stopAt = Math.Min(stopAt, dst.Length);
		int i;
		int num;
		for (i = 0; i < stopAt; i += num)
		{
			num = zLibStream.Read(dst.Slice(i, stopAt - i));
			if (num <= 0)
			{
				break;
			}
		}
		if (i == dst.Length)
		{
			zLibStream.CopyTo(Stream.Null);
		}
		return i;
	}

	public static void UndoHorizontal(Span<byte> data, int rows, int pixels, int bytesPerSample, bool littleEndian, int samplesPerPixel = 1)
	{
		int num = pixels * samplesPerPixel;
		int num2 = num * bytesPerSample;
		for (int i = 0; i < rows; i++)
		{
			Span<byte> span = data.Slice(i * num2, num2);
			switch (bytesPerSample)
			{
			case 1:
			{
				for (int m = samplesPerPixel; m < num; m++)
				{
					span[m] += span[m - samplesPerPixel];
				}
				break;
			}
			case 2:
			{
				for (int k = samplesPerPixel; k < num; k++)
				{
					ushort num7;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * k;
						num7 = BinaryPrimitives.ReadUInt16BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * k;
						num7 = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					ushort num8;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * (k - samplesPerPixel);
						num8 = BinaryPrimitives.ReadUInt16BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * (k - samplesPerPixel);
						num8 = BinaryPrimitives.ReadUInt16LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					ushort num9 = num8;
					ushort value2 = (ushort)(num7 + num9);
					if (littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * k;
						BinaryPrimitives.WriteUInt16LittleEndian(reference.Slice(num3, reference.Length - num3), value2);
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 2 * k;
						BinaryPrimitives.WriteUInt16BigEndian(reference.Slice(num3, reference.Length - num3), value2);
					}
				}
				break;
			}
			case 4:
			{
				for (int l = samplesPerPixel; l < num; l++)
				{
					uint num10;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * l;
						num10 = BinaryPrimitives.ReadUInt32BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * l;
						num10 = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					uint num11;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * (l - samplesPerPixel);
						num11 = BinaryPrimitives.ReadUInt32BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * (l - samplesPerPixel);
						num11 = BinaryPrimitives.ReadUInt32LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					uint num12 = num11;
					uint value3 = num10 + num12;
					if (littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * l;
						BinaryPrimitives.WriteUInt32LittleEndian(reference.Slice(num3, reference.Length - num3), value3);
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 4 * l;
						BinaryPrimitives.WriteUInt32BigEndian(reference.Slice(num3, reference.Length - num3), value3);
					}
				}
				break;
			}
			case 8:
			{
				for (int j = samplesPerPixel; j < num; j++)
				{
					ulong num4;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * j;
						num4 = BinaryPrimitives.ReadUInt64BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * j;
						num4 = BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					ulong num5;
					if (!littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * (j - samplesPerPixel);
						num5 = BinaryPrimitives.ReadUInt64BigEndian(reference.Slice(num3, reference.Length - num3));
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * (j - samplesPerPixel);
						num5 = BinaryPrimitives.ReadUInt64LittleEndian(reference.Slice(num3, reference.Length - num3));
					}
					ulong num6 = num5;
					ulong value = num4 + num6;
					if (littleEndian)
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * j;
						BinaryPrimitives.WriteUInt64LittleEndian(reference.Slice(num3, reference.Length - num3), value);
					}
					else
					{
						ref Span<byte> reference = ref span;
						int num3 = 8 * j;
						BinaryPrimitives.WriteUInt64BigEndian(reference.Slice(num3, reference.Length - num3), value);
					}
				}
				break;
			}
			default:
				throw new TerraException(Messages.E110($"horizontal predictor on {bytesPerSample * 8}-bit samples"));
			}
		}
	}

	public static void UndoFloatingPoint(Span<byte> data, int rows, int pixels, int bytesPerSample, bool littleEndian, int samplesPerPixel = 1)
	{
		int num = pixels * samplesPerPixel;
		int num2 = num * bytesPerSample;
		byte[] array = new byte[num2];
		for (int i = 0; i < rows; i++)
		{
			Span<byte> span = data.Slice(i * num2, num2);
			for (int j = samplesPerPixel; j < num2; j++)
			{
				span[j] += span[j - samplesPerPixel];
			}
			span.CopyTo(array);
			for (int k = 0; k < num; k++)
			{
				for (int l = 0; l < bytesPerSample; l++)
				{
					span[bytesPerSample * k + l] = (littleEndian ? array[(bytesPerSample - l - 1) * num + k] : array[l * num + k]);
				}
			}
		}
	}
}
