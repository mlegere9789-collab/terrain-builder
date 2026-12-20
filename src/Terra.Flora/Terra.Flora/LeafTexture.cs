using System;
using System.IO;
using System.IO.Compression;

namespace Terra.Flora;

/// <summary>Procedural leaf-shaped masks as RGBA PNG bytes (white shape, alpha 255 inside and 0 outside), used as transparency maps on leaf cards so the cards read as leaves, not squares.</summary>
public static class LeafTexture
{
	/// <summary>Coverage 0..1 of the leaf shape at (u, v) in 0..1 (v up the leaf).</summary>
	public static double Coverage(LeafKind kind, double u, double v)
	{
		double cx = u - 0.5;
		switch (kind)
		{
			case LeafKind.Needle:
			case LeafKind.Scale:
				{
					// a spray: three tapering needles fanning out
					double best = 0;
					for (int k = -1; k <= 1; k++)
					{
						double ang = k * 0.28;
						double px = cx - Math.Tan(ang) * (v - 0.02) * 0.5;
						double halfW = 0.045 * (1.0 - v);
						best = Math.Max(best, (Math.Abs(px) <= halfW && v >= 0.02 && v <= 0.98) ? 1.0 : 0.0);
					}
					return best;
				}
			case LeafKind.Frond:
				{
					// a leaflet: long, thin, pointed
					double halfW = 0.30 * Math.Sin(Math.PI * FM.Clamp01(v)) ;
					return (Math.Abs(cx) <= halfW && v > 0.0 && v < 1.0) ? 1.0 : 0.0;
				}
			default:
				{
					// broad leaf: pointed ellipse
					double halfW = 0.46 * Math.Pow(Math.Sin(Math.PI * FM.Clamp01(v)), 0.75);
					bool inside = Math.Abs(cx) <= halfW && v > 0.02 && v < 0.98;
					bool rib = Math.Abs(cx) < 0.012 && v > 0.02 && v < 0.98;
					return inside && !rib ? 1.0 : (rib ? 0.0 : 0.0);
				}
		}
	}

	public static byte[] Png(LeafKind kind, int size)
	{
		if (size < 4 || size > 2048)
		{
			throw new ArgumentOutOfRangeException("size");
		}
		byte[] raw = new byte[(size * 4 + 1) * size];
		int p = 0;
		for (int y = 0; y < size; y++)
		{
			raw[p++] = 0;
			double v = 1.0 - (y + 0.5) / size;
			for (int x = 0; x < size; x++)
			{
				double u = (x + 0.5) / size;
				byte a = (Coverage(kind, u, v) > 0.5) ? (byte)255 : (byte)0;
				raw[p++] = 255;
				raw[p++] = 255;
				raw[p++] = 255;
				raw[p++] = a;
			}
		}
		using (MemoryStream ms = new MemoryStream())
		{
			ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
			byte[] ihdr = new byte[13];
			WriteBe(ihdr, 0, (uint)size);
			WriteBe(ihdr, 4, (uint)size);
			ihdr[8] = 8;
			ihdr[9] = 6;
			Chunk(ms, "IHDR", ihdr);
			Chunk(ms, "IDAT", ZlibCompress(raw));
			Chunk(ms, "IEND", new byte[0]);
			return ms.ToArray();
		}
	}

	private static void WriteBe(byte[] b, int o, uint v)
	{
		b[o] = (byte)(v >> 24);
		b[o + 1] = (byte)(v >> 16);
		b[o + 2] = (byte)(v >> 8);
		b[o + 3] = (byte)v;
	}

	private static void Chunk(Stream s, string type, byte[] data)
	{
		byte[] len = new byte[4];
		WriteBe(len, 0, (uint)data.Length);
		s.Write(len, 0, 4);
		byte[] t = new byte[] { (byte)type[0], (byte)type[1], (byte)type[2], (byte)type[3] };
		s.Write(t, 0, 4);
		s.Write(data, 0, data.Length);
		uint crc = Crc32(t, 0xFFFFFFFFu);
		crc = Crc32(data, crc) ^ 0xFFFFFFFFu;
		byte[] c = new byte[4];
		WriteBe(c, 0, crc);
		s.Write(c, 0, 4);
	}

	private static uint[] _table;

	private static uint Crc32(byte[] d, uint crc)
	{
		if (_table == null)
		{
			uint[] t = new uint[256];
			for (uint n = 0; n < 256; n++)
			{
				uint c = n;
				for (int k = 0; k < 8; k++)
				{
					c = ((c & 1) != 0) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
				}
				t[n] = c;
			}
			_table = t;
		}
		foreach (byte b in d)
		{
			crc = _table[(crc ^ b) & 0xFF] ^ (crc >> 8);
		}
		return crc;
	}

	private static byte[] ZlibCompress(byte[] raw)
	{
		using (MemoryStream ms = new MemoryStream())
		{
			ms.WriteByte(0x78);
			ms.WriteByte(0x9C);
			using (DeflateStream ds = new DeflateStream(ms, CompressionLevel.Optimal, true))
			{
				ds.Write(raw, 0, raw.Length);
			}
			uint a = 1;
			uint b = 0;
			foreach (byte x in raw)
			{
				a = (a + x) % 65521;
				b = (b + a) % 65521;
			}
			byte[] ad = new byte[4];
			WriteBe(ad, 0, (b << 16) | a);
			ms.Write(ad, 0, 4);
			return ms.ToArray();
		}
	}
}
