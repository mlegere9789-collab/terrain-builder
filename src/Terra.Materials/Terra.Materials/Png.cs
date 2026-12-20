using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Terra.IO.Imaging;

namespace Terra.Materials;

/// <summary>PNG writer for 8-bit grey (1 channel), RGB (3) and RGBA (4) images. Uses adaptive row filters; the zlib wrapper is written by hand so it works on every .NET target.</summary>
public static class Png
{
	public static byte[] Encode(byte[] pixels, int width, int height, int channels, IReadOnlyList<KeyValuePair<string, string>> text = null)
	{
		if (width < 1 || height < 1)
		{
			throw new ArgumentOutOfRangeException("width");
		}
		if (channels != 1 && channels != 3 && channels != 4)
		{
			throw new ArgumentOutOfRangeException("channels");
		}
		long need = (long)width * height * channels;
		if (pixels == null || pixels.LongLength != need)
		{
			throw new ArgumentException("pixel buffer has " + (pixels == null ? 0L : pixels.LongLength) + " bytes, expected " + need);
		}
		int stride = width * channels;
		byte[] raw = new byte[(long)height * (stride + 1)];
		byte[] prev = new byte[stride];
		byte[] cur = new byte[stride];
		byte[] tmp = new byte[stride];
		byte[] best = new byte[stride];
		for (int y = 0; y < height; y++)
		{
			Buffer.BlockCopy(pixels, y * stride, cur, 0, stride);
			int bestScore = int.MaxValue;
			int bestFilter = 0;
			for (int f = 0; f < 5; f++)
			{
				int score = 0;
				for (int i = 0; i < stride; i++)
				{
					int a = i >= channels ? cur[i - channels] : 0;
					int b = prev[i];
					int c = i >= channels ? prev[i - channels] : 0;
					int pred;
					switch (f)
					{
					case 0:
						pred = 0;
						break;
					case 1:
						pred = a;
						break;
					case 2:
						pred = b;
						break;
					case 3:
						pred = (a + b) >> 1;
						break;
					default:
					{
						int p = a + b - c;
						int pa = Math.Abs(p - a);
						int pb = Math.Abs(p - b);
						int pc = Math.Abs(p - c);
						pred = pa <= pb && pa <= pc ? a : (pb <= pc ? b : c);
						break;
					}
					}
					byte r = (byte)(cur[i] - pred);
					tmp[i] = r;
					score += r < 128 ? r : 256 - r;
				}
				if (score < bestScore)
				{
					bestScore = score;
					bestFilter = f;
					Buffer.BlockCopy(tmp, 0, best, 0, stride);
				}
			}
			long o = (long)y * (stride + 1);
			raw[o] = (byte)bestFilter;
			Buffer.BlockCopy(best, 0, raw, (int)o + 1, stride);
			byte[] swap = prev;
			prev = cur;
			cur = swap;
		}
		using (MemoryStream ms = new MemoryStream())
		{
			ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
			byte colourType = channels == 1 ? (byte)0 : (channels == 3 ? (byte)2 : (byte)6);
			Chunk(ms, "IHDR", new byte[] { (byte)(width >> 24), (byte)(width >> 16), (byte)(width >> 8), (byte)width, (byte)(height >> 24), (byte)(height >> 16), (byte)(height >> 8), (byte)height, 8, colourType, 0, 0, 0 });
			if (text != null)
			{
				foreach (KeyValuePair<string, string> kv in text)
				{
					byte[] k = Encoding.GetEncoding("ISO-8859-1").GetBytes(kv.Key);
					byte[] v = Encoding.GetEncoding("ISO-8859-1").GetBytes(kv.Value);
					byte[] d = new byte[k.Length + 1 + v.Length];
					Buffer.BlockCopy(k, 0, d, 0, k.Length);
					Buffer.BlockCopy(v, 0, d, k.Length + 1, v.Length);
					Chunk(ms, "tEXt", d);
				}
			}
			Chunk(ms, "IDAT", Zlib(raw));
			Chunk(ms, "IEND", new byte[0]);
			return ms.ToArray();
		}
	}

	private static byte[] Zlib(byte[] data)
	{
		using (MemoryStream ms = new MemoryStream())
		{
			ms.WriteByte(0x78);
			ms.WriteByte(0x9C);
			using (DeflateStream ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
			{
				ds.Write(data, 0, data.Length);
			}
			uint a = 1;
			uint b = 0;
			for (int i = 0; i < data.Length; i++)
			{
				a = (a + data[i]) % 65521U;
				b = (b + a) % 65521U;
			}
			uint adler = (b << 16) | a;
			ms.WriteByte((byte)(adler >> 24));
			ms.WriteByte((byte)(adler >> 16));
			ms.WriteByte((byte)(adler >> 8));
			ms.WriteByte((byte)adler);
			return ms.ToArray();
		}
	}

	private static void Chunk(Stream o, string type, byte[] data)
	{
		o.WriteByte((byte)(data.Length >> 24));
		o.WriteByte((byte)(data.Length >> 16));
		o.WriteByte((byte)(data.Length >> 8));
		o.WriteByte((byte)data.Length);
		byte[] body = new byte[4 + data.Length];
		for (int i = 0; i < 4; i++)
		{
			body[i] = (byte)type[i];
		}
		Buffer.BlockCopy(data, 0, body, 4, data.Length);
		o.Write(body, 0, body.Length);
		uint crc = PngEncoder.Crc(body) ^ 0xFFFFFFFFU;
		o.WriteByte((byte)(crc >> 24));
		o.WriteByte((byte)(crc >> 16));
		o.WriteByte((byte)(crc >> 8));
		o.WriteByte((byte)crc);
	}
}
