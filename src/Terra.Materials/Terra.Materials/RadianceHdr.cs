using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Terra.Materials;

/// <summary>Reads and writes Radiance .hdr (RGBE) images, the HDRI format Rhino and every renderer accept. Writing uses the standard run-length encoding.</summary>
public static class RadianceHdr
{
	public static byte[] Encode(float[] rgb, int width, int height, double exposure = 1.0)
	{
		if (width < 1 || height < 1 || rgb == null || rgb.LongLength != (long)width * height * 3)
		{
			throw new ArgumentException("pixel buffer does not match the size");
		}
		using (MemoryStream ms = new MemoryStream())
		{
			string header = "#?RADIANCE\nFORMAT=32-bit_rle_rgbe\nEXPOSURE=" + exposure.ToString("0.0#####", CultureInfo.InvariantCulture) + "\n\n-Y " + height.ToString(CultureInfo.InvariantCulture) + " +X " + width.ToString(CultureInfo.InvariantCulture) + "\n";
			byte[] hb = Encoding.ASCII.GetBytes(header);
			ms.Write(hb, 0, hb.Length);
			byte[] row = new byte[width * 4];
			byte[] chan = new byte[width];
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int i = (y * width + x) * 3;
					ToRgbe(rgb[i], rgb[i + 1], rgb[i + 2], row, x * 4);
				}
				if (width < 8 || width > 32767)
				{
					ms.Write(row, 0, row.Length);
					continue;
				}
				ms.WriteByte(2);
				ms.WriteByte(2);
				ms.WriteByte((byte)(width >> 8));
				ms.WriteByte((byte)(width & 255));
				for (int c = 0; c < 4; c++)
				{
					for (int x = 0; x < width; x++)
					{
						chan[x] = row[x * 4 + c];
					}
					Rle(ms, chan, width);
				}
			}
			return ms.ToArray();
		}
	}

	private static void Rle(Stream o, byte[] d, int n)
	{
		int i = 0;
		while (i < n)
		{
			int run = 1;
			while (i + run < n && run < 127 && d[i + run] == d[i])
			{
				run++;
			}
			if (run >= 4)
			{
				o.WriteByte((byte)(128 + run));
				o.WriteByte(d[i]);
				i += run;
				continue;
			}
			int start = i;
			int count = 0;
			while (i < n && count < 128)
			{
				int r = 1;
				while (i + r < n && r < 4 && d[i + r] == d[i])
				{
					r++;
				}
				if (r >= 4)
				{
					break;
				}
				i++;
				count++;
			}
			o.WriteByte((byte)count);
			o.Write(d, start, count);
		}
	}

	private static void ToRgbe(double r, double g, double b, byte[] o, int at)
	{
		double v = Math.Max(r, Math.Max(g, b));
		if (!(v > 1e-32) || double.IsInfinity(v))
		{
			o[at] = 0;
			o[at + 1] = 0;
			o[at + 2] = 0;
			o[at + 3] = 0;
			return;
		}
		int e = (int)Math.Floor(Math.Log(v, 2.0)) + 1;
		double m = v / Math.Pow(2.0, e);
		while (m >= 1.0)
		{
			m *= 0.5;
			e++;
		}
		while (m < 0.5)
		{
			m *= 2.0;
			e--;
		}
		double k = m * 256.0 / v;
		o[at] = (byte)Math.Min(255, (int)(Math.Max(0.0, r) * k));
		o[at + 1] = (byte)Math.Min(255, (int)(Math.Max(0.0, g) * k));
		o[at + 2] = (byte)Math.Min(255, (int)(Math.Max(0.0, b) * k));
		o[at + 3] = (byte)(e + 128);
	}

	public static float[] Decode(byte[] data, out int width, out int height)
	{
		int pos = 0;
		string line = ReadLine(data, ref pos);
		if (line == null || !line.StartsWith("#?", StringComparison.Ordinal))
		{
			throw new InvalidDataException("Not a Radiance HDR file.");
		}
		bool rgbe = false;
		while ((line = ReadLine(data, ref pos)) != null && line.Length > 0)
		{
			if (line.StartsWith("FORMAT=32-bit_rle_rgbe", StringComparison.Ordinal))
			{
				rgbe = true;
			}
		}
		if (!rgbe)
		{
			throw new InvalidDataException("Only 32-bit_rle_rgbe is supported.");
		}
		line = ReadLine(data, ref pos);
		string[] t = line == null ? new string[0] : line.Split(' ');
		if (t.Length != 4 || t[0] != "-Y" || t[2] != "+X" || !int.TryParse(t[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height) || !int.TryParse(t[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out width) || width < 1 || height < 1 || (long)width * height > 268435456L)
		{
			throw new InvalidDataException("Unsupported or missing resolution line.");
		}
		float[] rgb = new float[width * height * 3];
		byte[] row = new byte[width * 4];
		for (int y = 0; y < height; y++)
		{
			if (width >= 8 && width <= 32767 && pos + 4 <= data.Length && data[pos] == 2 && data[pos + 1] == 2 && (data[pos + 2] & 0x80) == 0)
			{
				int w2 = (data[pos + 2] << 8) | data[pos + 3];
				if (w2 != width)
				{
					throw new InvalidDataException("Scanline width mismatch.");
				}
				pos += 4;
				for (int c = 0; c < 4; c++)
				{
					int x = 0;
					while (x < width)
					{
						if (pos >= data.Length)
						{
							throw new InvalidDataException("Truncated file.");
						}
						int code = data[pos++];
						if (code > 128)
						{
							int run = code - 128;
							if (pos >= data.Length || x + run > width)
							{
								throw new InvalidDataException("Bad run.");
							}
							byte val = data[pos++];
							for (int k = 0; k < run; k++)
							{
								row[(x++) * 4 + c] = val;
							}
						}
						else
						{
							if (code == 0 || pos + code > data.Length || x + code > width)
							{
								throw new InvalidDataException("Bad literal run.");
							}
							for (int k = 0; k < code; k++)
							{
								row[(x++) * 4 + c] = data[pos++];
							}
						}
					}
				}
			}
			else
			{
				if (pos + width * 4 > data.Length)
				{
					throw new InvalidDataException("Truncated file.");
				}
				Buffer.BlockCopy(data, pos, row, 0, width * 4);
				pos += width * 4;
			}
			for (int x = 0; x < width; x++)
			{
				int e = row[x * 4 + 3];
				int o = (y * width + x) * 3;
				if (e == 0)
				{
					continue;
				}
				double f = Math.Pow(2.0, e - 136);
				rgb[o] = (float)(row[x * 4] * f);
				rgb[o + 1] = (float)(row[x * 4 + 1] * f);
				rgb[o + 2] = (float)(row[x * 4 + 2] * f);
			}
		}
		return rgb;
	}

	private static string ReadLine(byte[] d, ref int pos)
	{
		if (pos >= d.Length)
		{
			return null;
		}
		int s = pos;
		while (pos < d.Length && d[pos] != 10)
		{
			pos++;
		}
		string r = Encoding.ASCII.GetString(d, s, pos - s);
		pos++;
		return r;
	}
}
