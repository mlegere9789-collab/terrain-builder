using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Terra.Render;

/// <summary>A minimal ZIP writer and reader for stored (uncompressed) entries, which is what a USDZ package is: each file starts on a 64 byte boundary. Output bytes are deterministic (fixed time stamps).</summary>
public static class ZipStore
{
	private static readonly uint[] Table = BuildTable();

	private static uint[] BuildTable()
	{
		uint[] t = new uint[256];
		for (uint i = 0; i < 256; i++)
		{
			uint c = i;
			for (int k = 0; k < 8; k++)
			{
				c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
			}
			t[i] = c;
		}
		return t;
	}

	public static uint Crc32(byte[] data)
	{
		uint c = 0xFFFFFFFFu;
		foreach (byte b in data)
		{
			c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
		}
		return c ^ 0xFFFFFFFFu;
	}

	private static void U16(Stream s, int v)
	{
		s.WriteByte((byte)v);
		s.WriteByte((byte)(v >> 8));
	}

	private static void U32(Stream s, uint v)
	{
		U16(s, (int)(v & 0xFFFF));
		U16(s, (int)(v >> 16));
	}

	/// <summary>Packs the files in the given order. When align is true the data of every file starts at a multiple of 64 bytes (a USDZ rule).</summary>
	public static byte[] Write(IList<KeyValuePair<string, byte[]>> files, bool align)
	{
		using (MemoryStream ms = new MemoryStream())
		{
			List<long> offsets = new List<long>();
			List<uint> crcs = new List<uint>();
			foreach (KeyValuePair<string, byte[]> f in files)
			{
				byte[] name = Encoding.UTF8.GetBytes(f.Key);
				uint crc = Crc32(f.Value);
				crcs.Add(crc);
				offsets.Add(ms.Position);
				int extra = 0;
				if (align)
				{
					long dataStart = ms.Position + 30 + name.Length;
					extra = (int)((64 - dataStart % 64) % 64);
					if (extra > 0 && extra < 4)
					{
						extra += 64;
					}
				}
				U32(ms, 0x04034B50u);
				U16(ms, 20);
				U16(ms, 0x0800);
				U16(ms, 0);
				U16(ms, 0);
				U16(ms, 33);
				U32(ms, crc);
				U32(ms, (uint)f.Value.Length);
				U32(ms, (uint)f.Value.Length);
				U16(ms, name.Length);
				U16(ms, extra);
				ms.Write(name, 0, name.Length);
				if (extra > 0)
				{
					U16(ms, 0x1986);
					U16(ms, extra - 4);
					ms.Write(new byte[extra - 4], 0, extra - 4);
				}
				ms.Write(f.Value, 0, f.Value.Length);
			}
			long cdStart = ms.Position;
			for (int i = 0; i < files.Count; i++)
			{
				byte[] name = Encoding.UTF8.GetBytes(files[i].Key);
				U32(ms, 0x02014B50u);
				U16(ms, 20);
				U16(ms, 20);
				U16(ms, 0x0800);
				U16(ms, 0);
				U16(ms, 0);
				U16(ms, 33);
				U32(ms, crcs[i]);
				U32(ms, (uint)files[i].Value.Length);
				U32(ms, (uint)files[i].Value.Length);
				U16(ms, name.Length);
				U16(ms, 0);
				U16(ms, 0);
				U16(ms, 0);
				U16(ms, 0);
				U32(ms, 0);
				U32(ms, (uint)offsets[i]);
				ms.Write(name, 0, name.Length);
			}
			long cdLen = ms.Position - cdStart;
			U32(ms, 0x06054B50u);
			U16(ms, 0);
			U16(ms, 0);
			U16(ms, files.Count);
			U16(ms, files.Count);
			U32(ms, (uint)cdLen);
			U32(ms, (uint)cdStart);
			U16(ms, 0);
			return ms.ToArray();
		}
	}

	/// <summary>Reads a package written by <see cref="Write"/>; throws InvalidDataException with the problem when it is not sound (bad signature, compressed entry, wrong CRC, unaligned data).</summary>
	public static List<KeyValuePair<string, byte[]>> Read(byte[] zip, bool requireAlignment)
	{
		List<KeyValuePair<string, byte[]>> list = new List<KeyValuePair<string, byte[]>>();
		if (zip.Length < 22)
		{
			throw new InvalidDataException("the package is too short");
		}
		int eocd = zip.Length - 22;
		if (BitConverter.ToUInt32(zip, eocd) != 0x06054B50u)
		{
			throw new InvalidDataException("the end of the package is missing");
		}
		int n = BitConverter.ToUInt16(zip, eocd + 10);
		int cd = (int)BitConverter.ToUInt32(zip, eocd + 16);
		int p = cd;
		for (int i = 0; i < n; i++)
		{
			if (BitConverter.ToUInt32(zip, p) != 0x02014B50u)
			{
				throw new InvalidDataException("a directory entry is damaged");
			}
			int method = BitConverter.ToUInt16(zip, p + 10);
			uint crc = BitConverter.ToUInt32(zip, p + 16);
			int size = (int)BitConverter.ToUInt32(zip, p + 24);
			int nl = BitConverter.ToUInt16(zip, p + 28), el = BitConverter.ToUInt16(zip, p + 30), cl = BitConverter.ToUInt16(zip, p + 32);
			int lho = (int)BitConverter.ToUInt32(zip, p + 42);
			string name = Encoding.UTF8.GetString(zip, p + 46, nl);
			if (method != 0)
			{
				throw new InvalidDataException(name + " is compressed");
			}
			if (BitConverter.ToUInt32(zip, lho) != 0x04034B50u)
			{
				throw new InvalidDataException("a file header is damaged");
			}
			int lnl = BitConverter.ToUInt16(zip, lho + 26), lel = BitConverter.ToUInt16(zip, lho + 28);
			int data = lho + 30 + lnl + lel;
			if (requireAlignment && data % 64 != 0)
			{
				throw new InvalidDataException(name + " does not start on a 64 byte boundary");
			}
			if (data + size > cd)
			{
				throw new InvalidDataException(name + " runs past the directory");
			}
			byte[] bytes = new byte[size];
			Buffer.BlockCopy(zip, data, bytes, 0, size);
			if (Crc32(bytes) != crc)
			{
				throw new InvalidDataException(name + " fails its checksum");
			}
			list.Add(new KeyValuePair<string, byte[]>(name, bytes));
			p += 46 + nl + el + cl;
		}
		return list;
	}
}
