using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Terra.IO.Jp2;

/// <summary>The boxes of a JP2 file (ISO/IEC 15444-1 Annex I) that matter for a raster: where the codestream is, the image header, the colour specification, a palette and the metadata boxes (GeoJP2, GML, XML).</summary>
public sealed class Jp2Container
{
	/// <summary>The GeoJP2 box: UUID b14bf8bd-083d-4b43-a5ae-8cd7d5a6ce03 followed by a GeoTIFF.</summary>
	public static readonly byte[] GeoJp2Uuid = { 0xB1, 0x4B, 0xF8, 0xBD, 0x08, 0x3D, 0x4B, 0x43, 0xA5, 0xAE, 0x8C, 0xD7, 0xD5, 0xA6, 0xCE, 0x03 };

	public bool HasFileFormat { get; private set; }
	public long CodestreamStart { get; private set; }
	public long CodestreamEnd { get; private set; }
	public int HeaderWidth { get; private set; }
	public int HeaderHeight { get; private set; }
	public int HeaderComponents { get; private set; }
	public int HeaderBitsPerComponent { get; private set; }
	public int[] ComponentBits { get; private set; } = Array.Empty<int>();
	public int ColourMethod { get; private set; }
	public int EnumeratedColourSpace { get; private set; }
	public bool HasPalette { get; private set; }
	public int PaletteEntries { get; private set; }
	public bool HasChannelDefinition { get; private set; }
	public double CaptureResolutionX { get; private set; }
	public double CaptureResolutionY { get; private set; }
	public List<byte[]> GeoJp2Tiffs { get; } = new List<byte[]>();
	public List<string> XmlBoxes { get; } = new List<string>();
	public string Brand { get; private set; } = "";

	private const int MaxXmlBytes = 4 << 20;
	private const int MaxXmlTotal = 16 << 20;

	/// <summary>True when the first bytes are the JP2 signature box or a raw codestream (SOC + SIZ).</summary>
	public static bool Looks(ReadOnlySpan<byte> h)
	{
		if (h.Length >= 12 && h[0] == 0 && h[1] == 0 && h[2] == 0 && h[3] == 0x0C && h[4] == 0x6A && h[5] == 0x50 && h[6] == 0x20 && h[7] == 0x20 && h[8] == 0x0D && h[9] == 0x0A && h[10] == 0x87 && h[11] == 0x0A) return true;
		if (h.Length >= 4 && h[0] == 0xFF && h[1] == 0x4F && h[2] == 0xFF && h[3] == 0x51) return true;
		return false;
	}

	public static Jp2Container Parse(Stream s)
	{
		Jp2Container c = new Jp2Container();
		long len = s.Length;
		byte[] head = new byte[4];
		s.Position = 0;
		int n = s.Read(head, 0, 4);
		if (n >= 2 && head[0] == 0xFF && head[1] == 0x4F)
		{
			c.CodestreamStart = 0;
			c.CodestreamEnd = len;
			return c;
		}
		c.HasFileFormat = true;
		bool found = false;
		c.ParseBoxes(s, 0, len, 0, ref found);
		if (!found) throw new InvalidDataException("JPEG 2000: the JP2 file has no codestream box");
		return c;
	}

	private void ParseBoxes(Stream s, long start, long end, int depth, ref bool found)
	{
		long pos = start;
		int count = 0;
		byte[] hdr = new byte[16];
		while (pos + 8 <= end)
		{
			if (++count > 100000) throw new InvalidDataException("JPEG 2000: too many boxes");
			s.Position = pos;
			int got = 0;
			while (got < 16)
			{
				int k = s.Read(hdr, got, 16 - got);
				if (k <= 0) break;
				got += k;
			}
			if (got < 8) break;
			long size = ((long)hdr[0] << 24) | ((long)hdr[1] << 16) | ((long)hdr[2] << 8) | hdr[3];
			string type = Encoding.ASCII.GetString(hdr, 4, 4);
			int hdrLen = 8;
			if (size == 1)
			{
				if (got < 16) break;
				ulong big = 0;
				for (int i = 8; i < 16; i++) big = (big << 8) | hdr[i];
				size = big > (ulong)long.MaxValue / 2 ? long.MaxValue / 2 : (long)big;
				hdrLen = 16;
			}
			else if (size == 0)
			{
				size = end - pos;
			}
			if (size < hdrLen) throw new InvalidDataException("JPEG 2000: a box is shorter than its own header");
			long boxEnd = pos + size;
			if (boxEnd > end || boxEnd < pos) boxEnd = end;
			long body = pos + hdrLen;
			switch (type)
			{
				case "jP  ":
					break;
				case "ftyp":
					if (boxEnd - body >= 4)
					{
						s.Position = body;
						byte[] b = new byte[4];
						s.Read(b, 0, 4);
						Brand = Encoding.ASCII.GetString(b);
					}
					break;
				case "jp2h":
				case "asoc":
					if (depth < 4) ParseBoxes(s, body, boxEnd, depth + 1, ref found);
					break;
				case "jp2c":
					if (!found)
					{
						found = true;
						CodestreamStart = body;
						CodestreamEnd = boxEnd;
					}
					break;
				case "ihdr":
					if (boxEnd - body >= 14)
					{
						byte[] b = ReadBox(s, body, 14);
						HeaderHeight = (int)(((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3]);
						HeaderWidth = (int)(((uint)b[4] << 24) | ((uint)b[5] << 16) | ((uint)b[6] << 8) | b[7]);
						HeaderComponents = (b[8] << 8) | b[9];
						HeaderBitsPerComponent = b[10];
					}
					break;
				case "bpcc":
				{
					int m = (int)Math.Min(boxEnd - body, 16384);
					byte[] b = ReadBox(s, body, m);
					ComponentBits = new int[m];
					for (int i = 0; i < m; i++) ComponentBits[i] = (b[i] & 0x7F) + 1;
					break;
				}
				case "colr":
					if (boxEnd - body >= 3 && ColourMethod == 0)
					{
						byte[] b = ReadBox(s, body, (int)Math.Min(boxEnd - body, 7));
						ColourMethod = b[0];
						if (b[0] == 1 && b.Length >= 7) EnumeratedColourSpace = (b[3] << 24) | (b[4] << 16) | (b[5] << 8) | b[6];
					}
					break;
				case "pclr":
					if (boxEnd - body >= 3)
					{
						byte[] b = ReadBox(s, body, 2);
						HasPalette = true;
						PaletteEntries = (b[0] << 8) | b[1];
					}
					break;
				case "cdef":
					HasChannelDefinition = true;
					break;
				case "res ":
					if (depth < 4) ParseBoxes(s, body, boxEnd, depth + 1, ref found);
					break;
				case "resc":
					if (boxEnd - body >= 10)
					{
						byte[] b = ReadBox(s, body, 10);
						CaptureResolutionY = Resolution(b, 0);
						CaptureResolutionX = Resolution(b, 4);
					}
					break;
				case "uuid":
					if (boxEnd - body > 16)
					{
						byte[] u = ReadBox(s, body, 16);
						if (IsGeoJp2(u))
						{
							int m = (int)Math.Min(boxEnd - body - 16, 16 << 20);
							GeoJp2Tiffs.Add(ReadBox(s, body + 16, m));
						}
					}
					break;
				case "xml ":
				{
					long total = 0;
					foreach (string x in XmlBoxes) total += x.Length;
					if (total < MaxXmlTotal && XmlBoxes.Count < 64)
					{
						int m = (int)Math.Min(boxEnd - body, MaxXmlBytes);
						XmlBoxes.Add(Encoding.UTF8.GetString(ReadBox(s, body, m)).TrimEnd('\0'));
					}
					break;
				}
			}
			if (boxEnd <= pos) break;
			pos = boxEnd;
		}
	}

	private static bool IsGeoJp2(byte[] u)
	{
		for (int i = 0; i < 16; i++) if (u[i] != GeoJp2Uuid[i]) return false;
		return true;
	}

	private static double Resolution(byte[] b, int o)
	{
		int num = (b[o] << 8) | b[o + 1];
		int den = (b[o + 2] << 8) | b[o + 3];
		int exp = (sbyte)b[o + 8 > b.Length - 1 ? b.Length - 1 : o + 8];
		return den == 0 ? 0 : (double)num / den * Math.Pow(10, exp);
	}

	private static byte[] ReadBox(Stream s, long pos, int n)
	{
		s.Position = pos;
		byte[] b = new byte[n];
		int got = 0;
		while (got < n)
		{
			int k = s.Read(b, got, n - got);
			if (k <= 0) break;
			got += k;
		}
		if (got < n) Array.Resize(ref b, got);
		return b;
	}
}
