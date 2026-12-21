using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Terra.Core;

public static class PngDecoder
{
	public static (byte[] rgb, int w, int h) Decode(byte[] png)
	{
		if (png.Length < 33 || png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71)
		{
			throw new ArgumentException("not a PNG file");
		}
		int num = 8;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		byte[] array = null;
		MemoryStream memoryStream = new MemoryStream();
		int num7;
		int num8;
		for (; num + 8 <= png.Length; num = num8 + num7 + 4)
		{
			num7 = (png[num] << 24) | (png[num + 1] << 16) | (png[num + 2] << 8) | png[num + 3];
			string @string = Encoding.ASCII.GetString(png, num + 4, 4);
			num8 = num + 8;
			switch (@string)
			{
			case "IHDR":
				num2 = (png[num8] << 24) | (png[num8 + 1] << 16) | (png[num8 + 2] << 8) | png[num8 + 3];
				num3 = (png[num8 + 4] << 24) | (png[num8 + 5] << 16) | (png[num8 + 6] << 8) | png[num8 + 7];
				num4 = png[num8 + 8];
				num5 = png[num8 + 9];
				num6 = png[num8 + 12];
				continue;
			case "PLTE":
				array = png.AsSpan(num8, num7).ToArray();
				continue;
			case "IDAT":
				memoryStream.Write(png, num8, num7);
				continue;
			default:
				continue;
			case "IEND":
				break;
			}
			break;
		}
		if (num4 != 8 || num6 != 0)
		{
			throw new NotSupportedException("only 8-bit non-interlaced PNG images can be embedded");
		}
		int num9 = num5 switch
		{
			0 => 1, 
			2 => 3, 
			3 => 1, 
			4 => 2, 
			6 => 4, 
			_ => throw new NotSupportedException("PNG colour type"), 
		};
		// the size comes from the header: counted against what a file of this size may inflate to before anything is allocated (QC10-05)
		long rawBytes = ((long)num2 * num9 + 1L) * num3;
		long needed = rawBytes + (long)num2 * num3 * 3L;
		if (num2 <= 0 || num3 <= 0 || needed > InflateBudget.PartLimit(png.Length))
		{
			throw new InflateLimitException("the PNG states a size of " + num2.ToString(System.Globalization.CultureInfo.InvariantCulture) + " x " + num3.ToString(System.Globalization.CultureInfo.InvariantCulture) + " pixels: " + InflateBudget.PartRefusal(needed, png.Length, "it"));
		}
		memoryStream.Position = 2L;
		using DeflateStream deflateStream = new DeflateStream(memoryStream, CompressionMode.Decompress);
		int num10 = num2 * num9;
		byte[] array2 = new byte[(num10 + 1) * num3];
		int i;
		int num11;
		for (i = 0; i < array2.Length; i += num11)
		{
			num11 = deflateStream.Read(array2, i, array2.Length - i);
			if (num11 <= 0)
			{
				break;
			}
		}
		if (i < array2.Length)
		{
			throw new ArgumentException("PNG data truncated");
		}
		byte[] array3 = new byte[num10];
		byte[] array4 = new byte[num10];
		byte[] array5 = new byte[num2 * num3 * 3];
		for (int j = 0; j < num3; j++)
		{
			int num12 = array2[j * (num10 + 1)];
			Array.Copy(array2, j * (num10 + 1) + 1, array3, 0, num10);
			for (int k = 0; k < num10; k++)
			{
				int num13 = ((k >= num9) ? array3[k - num9] : 0);
				int num14 = array4[k];
				int c = ((k >= num9) ? array4[k - num9] : 0);
				int num15 = array3[k];
				byte[] array6 = array3;
				int num16 = k;
				array6[num16] = (byte)(num12 switch
				{
					0 => (uint)num15, 
					1 => (uint)(num15 + num13), 
					2 => (uint)(num15 + num14), 
					3 => (uint)(num15 + (num13 + num14 >> 1)), 
					4 => (uint)(num15 + Paeth(num13, num14, c)), 
					_ => throw new ArgumentException("PNG filter"), 
				});
			}
			for (int l = 0; l < num2; l++)
			{
				int num17 = (j * num2 + l) * 3;
				switch (num5)
				{
				case 0:
				case 4:
					array5[num17] = (array5[num17 + 1] = (array5[num17 + 2] = array3[l * num9]));
					break;
				case 2:
				case 6:
					array5[num17] = array3[l * num9];
					array5[num17 + 1] = array3[l * num9 + 1];
					array5[num17 + 2] = array3[l * num9 + 2];
					break;
				case 3:
				{
					int num18 = array3[l];
					array5[num17] = array[3 * num18];
					array5[num17 + 1] = array[3 * num18 + 1];
					array5[num17 + 2] = array[3 * num18 + 2];
					break;
				}
				}
			}
			byte[] array7 = array3;
			array3 = array4;
			array4 = array7;
		}
		return (rgb: array5, w: num2, h: num3);
	}

	private static int Paeth(int a, int b, int c)
	{
		int num = a + b - c;
		int num2 = Math.Abs(num - a);
		int num3 = Math.Abs(num - b);
		int num4 = Math.Abs(num - c);
		if (num2 > num3 || num2 > num4)
		{
			if (num3 > num4)
			{
				return c;
			}
			return b;
		}
		return a;
	}
}
