using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Terra.Core;

namespace Terra.IO.Imaging;

public static class PngEncoder
{
	private static readonly uint[] CrcT = Enumerable.Range(0, 256).Select(delegate(int i)
	{
		uint num = (uint)i;
		for (int j = 0; j < 8; j++)
		{
			num = (((num & (true ? 1u : 0u)) != 0) ? (0xEDB88320u ^ (num >> 1)) : (num >> 1));
		}
		return num;
	}).ToArray();

	public static uint Crc(ReadOnlySpan<byte> b, uint c = uint.MaxValue)
	{
		ReadOnlySpan<byte> readOnlySpan = b;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			byte b2 = readOnlySpan[i];
			c = CrcT[(c ^ b2) & 0xFF] ^ (c >> 8);
		}
		return c;
	}

	private static void Chunk(Stream o, string type, byte[] data)
	{
		Span<byte> span = stackalloc byte[4];
		span[0] = (byte)(data.Length >> 24);
		span[1] = (byte)(data.Length >> 16);
		span[2] = (byte)(data.Length >> 8);
		span[3] = (byte)data.Length;
		o.Write(span);
		byte[] array = new byte[4 + data.Length];
		for (int i = 0; i < 4; i++)
		{
			array[i] = (byte)type[i];
		}
		Buffer.BlockCopy(data, 0, array, 4, data.Length);
		o.Write(array);
		uint num = Crc(array) ^ 0xFFFFFFFFu;
		o.WriteByte((byte)(num >> 24));
		o.WriteByte((byte)(num >> 16));
		o.WriteByte((byte)(num >> 8));
		o.WriteByte((byte)num);
	}

	public static byte[] Encode(byte[] rgba, int w, int h, bool alpha = true, IReadOnlyList<(string key, string value)>? text = null)
	{
		int num = (alpha ? 4 : 3);
		byte[] array = new byte[(long)h * (long)(w * num + 1)];
		byte[] array2 = new byte[w * num];
		byte[] array3 = new byte[w * num];
		byte[] array4 = new byte[w * num];
		byte[] array5 = new byte[w * num];
		for (int i = 0; i < h; i++)
		{
			for (int j = 0; j < w; j++)
			{
				for (int k = 0; k < num; k++)
				{
					array3[j * num + k] = rgba[((long)i * (long)w + j) * 4 + k];
				}
			}
			int num2 = int.MaxValue;
			int num3 = 0;
			for (int l = 0; l < 5; l++)
			{
				int num4 = 0;
				for (int m = 0; m < array3.Length; m++)
				{
					int num5 = ((m >= num) ? array3[m - num] : 0);
					int num6 = array2[m];
					int num7 = ((m >= num) ? array2[m - num] : 0);
					int num12;
					switch (l)
					{
					case 0:
						num12 = 0;
						break;
					case 1:
						num12 = num5;
						break;
					case 2:
						num12 = num6;
						break;
					case 3:
						num12 = num5 + num6 >> 1;
						break;
					default:
					{
						int num8 = num5 + num6 - num7;
						int num9 = Math.Abs(num8 - num5);
						int num10 = Math.Abs(num8 - num6);
						int num11 = Math.Abs(num8 - num7);
						num12 = ((num9 <= num10 && num9 <= num11) ? num5 : ((num10 <= num11) ? num6 : num7));
						break;
					}
					}
					byte b = (array5[m] = (byte)(array3[m] - num12));
					num4 += ((b < 128) ? b : (256 - b));
				}
				if (num4 < num2)
				{
					num2 = num4;
					num3 = l;
					Buffer.BlockCopy(array5, 0, array4, 0, array5.Length);
				}
			}
			long num13 = (long)i * (long)(w * num + 1);
			array[num13] = (byte)num3;
			Buffer.BlockCopy(array4, 0, array, (int)num13 + 1, array4.Length);
			byte[] array6 = array3;
			array3 = array2;
			array2 = array6;
		}
		using MemoryStream memoryStream = new MemoryStream();
		memoryStream.Write(new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 });
		Chunk(memoryStream, "IHDR", new byte[13]
		{
			(byte)(w >> 24),
			(byte)(w >> 16),
			(byte)(w >> 8),
			(byte)w,
			(byte)(h >> 24),
			(byte)(h >> 16),
			(byte)(h >> 8),
			(byte)h,
			8,
			(byte)(alpha ? 6u : 2u),
			0,
			0,
			0
		});
		if (text != null)
		{
			foreach (var item3 in text)
			{
				string item = item3.key;
				string item2 = item3.value;
				byte[] bytes = Compat.Latin1.GetBytes(item);
				byte[] bytes2 = Compat.Latin1.GetBytes(item2);
				byte[] array7 = new byte[bytes.Length + 1 + bytes2.Length];
				Buffer.BlockCopy(bytes, 0, array7, 0, bytes.Length);
				Buffer.BlockCopy(bytes2, 0, array7, bytes.Length + 1, bytes2.Length);
				Chunk(memoryStream, "tEXt", array7);
			}
		}
		using (MemoryStream memoryStream2 = new MemoryStream())
		{
			using (ZLibStream zLibStream = new ZLibStream(memoryStream2, CompressionLevel.Optimal, leaveOpen: true))
			{
				zLibStream.Write(array);
			}
			Chunk(memoryStream, "IDAT", memoryStream2.ToArray());
		}
		Chunk(memoryStream, "IEND", Array.Empty<byte>());
		return memoryStream.ToArray();
	}
}
