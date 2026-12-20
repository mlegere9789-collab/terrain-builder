using System;
using System.IO;
using Terra.Core;

namespace Terra.IO.Imaging;

public sealed class GifReader : IRasterSource, IDisposable
{
	private readonly string _path;

	private int _w;

	private int _h;

	private byte[] _rgba;

	public int Orientation => 1;

	public int Width => _w;

	public int Height => _h;

	public string Format => "GIF";

	public bool HasAlpha { get; private set; }

	public GeoTags? Tags => null;

	public GifReader(Stream fs, string path)
	{
		_path = path;
		byte[] array = new byte[fs.Length];
		fs.ReadExactly(array);
		int num = 6;
		if (array.Length < 13)
		{
			throw Raster.Bad(path, "GIF too short");
		}
		_w = array[6] | (array[7] << 8);
		_h = array[8] | (array[9] << 8);
		int num2 = array[10];
		num = 13;
		if (_w <= 0 || _h <= 0)
		{
			throw Raster.Bad(path, "bad GIF size");
		}
		byte[] array2 = Array.Empty<byte>();
		if (((uint)num2 & 0x80u) != 0)
		{
			int num3 = 3 * (1 << (num2 & 7) + 1);
			array2 = Compat.Slice(array, num, num + num3);
			num += num3;
		}
		if ((long)_w * (long)_h > 2800L * (long)array.Length + 65536)
		{
			throw Raster.Bad(path, "GIF size is impossible for the length of the file");
		}
		_rgba = new byte[(long)_w * (long)_h * 4];
		int num4 = -1;
		for (; num < array.Length; num++)
		{
			switch (array[num++])
			{
			case 33:
				if (array[num++] == 249 && array[num] >= 4 && ((uint)array[num + 1] & (true ? 1u : 0u)) != 0)
				{
					num4 = array[num + 4];
				}
				for (; num < array.Length && array[num] != 0; num += array[num] + 1)
				{
				}
				continue;
			case 44:
			{
				int num5 = array[num] | (array[num + 1] << 8);
				int num6 = array[num + 2] | (array[num + 3] << 8);
				int num7 = array[num + 4] | (array[num + 5] << 8);
				int num8 = array[num + 6] | (array[num + 7] << 8);
				int num9 = array[num + 8];
				num += 9;
				byte[] array3 = array2;
				if (((uint)num9 & 0x80u) != 0)
				{
					int num10 = 3 * (1 << (num9 & 7) + 1);
					array3 = Compat.Slice(array, num, num + num10);
					num += num10;
				}
				bool flag = (num9 & 0x40) != 0;
				int minCode = array[num++];
				MemoryStream memoryStream = new MemoryStream();
				for (; num < array.Length && array[num] != 0; num += array[num] + 1)
				{
					memoryStream.Write(array, num + 1, array[num]);
				}
				if ((long)num7 * (long)num8 > 2800L * (long)array.Length + 65536)
				{
					throw Raster.Bad(path, "GIF frame size is impossible for the length of the file");
				}
				byte[] array4 = Lzw(memoryStream.ToArray(), minCode, num7 * num8);
				HasAlpha = true;
				int[] array5 = new int[num8];
				if (!flag)
				{
					for (int i = 0; i < num8; i++)
					{
						array5[i] = i;
					}
				}
				else
				{
					int num11 = 0;
					(int, int)[] array6 = new(int, int)[4]
					{
						(0, 8),
						(4, 8),
						(2, 4),
						(1, 2)
					};
					for (int j = 0; j < array6.Length; j++)
					{
						(int, int) tuple = array6[j];
						int item = tuple.Item1;
						int item2 = tuple.Item2;
						for (int k = item; k < num8; k += item2)
						{
							array5[num11++] = k;
						}
					}
				}
				bool flag2 = false;
				for (int l = 0; l < num8; l++)
				{
					for (int m = 0; m < num7; m++)
					{
						int num12 = num5 + m;
						int num13 = num6 + array5[l];
						if (num12 >= _w || num13 >= _h)
						{
							continue;
						}
						int num14 = array4[l * num7 + m];
						long num15 = ((long)num13 * (long)_w + num12) * 4;
						if (num14 * 3 + 2 < array3.Length)
						{
							_rgba[num15] = array3[num14 * 3];
							_rgba[num15 + 1] = array3[num14 * 3 + 1];
							_rgba[num15 + 2] = array3[num14 * 3 + 2];
							if (num14 == num4)
							{
								flag2 = true;
							}
							else
							{
								_rgba[num15 + 3] = byte.MaxValue;
							}
						}
					}
				}
				if (!flag2 && num5 == 0 && num6 == 0 && num7 >= _w && num8 >= _h)
				{
					HasAlpha = false;
				}
				return;
			}
			default:
				throw Raster.Bad(path, "bad GIF block");
			case 59:
				break;
			}
			break;
		}
		throw Raster.Bad(path, "GIF has no image");
	}

	private static byte[] Lzw(byte[] data, int minCode, int count)
	{
		byte[] array = new byte[count];
		int num = 0;
		if (minCode < 2 || minCode > 11)
		{
			return array;
		}
		int num2 = 1 << minCode;
		int num3 = num2 + 1;
		int num4 = minCode + 1;
		int num5 = num3 + 1;
		short[] array2 = new short[4096];
		byte[] array3 = new byte[4096];
		byte[] array4 = new byte[4097];
		int num6 = 0;
		int i = 0;
		int num7 = 0;
		int num8 = -1;
		byte b = 0;
		while (num < count)
		{
			for (; i < num4; i += 8)
			{
				if (num7 >= data.Length)
				{
					break;
				}
				num6 |= data[num7++] << i;
			}
			if (i < num4)
			{
				break;
			}
			int num9 = num6 & ((1 << num4) - 1);
			num6 >>= num4;
			i -= num4;
			if (num9 == num2)
			{
				num4 = minCode + 1;
				num5 = num3 + 1;
				num8 = -1;
				continue;
			}
			if (num9 == num3)
			{
				break;
			}
			int num10 = 0;
			int num11 = num9;
			if (num8 == -1)
			{
				array[num++] = (byte)num9;
				num8 = num9;
				b = (byte)num9;
				continue;
			}
			if (num9 >= num5)
			{
				array4[num10++] = b;
				num11 = num8;
			}
			while (num11 >= num2)
			{
				array4[num10++] = array3[num11];
				num11 = array2[num11];
			}
			b = (byte)num11;
			array4[num10++] = b;
			while (num10 > 0 && num < count)
			{
				array[num++] = array4[--num10];
			}
			if (num5 < 4096)
			{
				array2[num5] = (short)num8;
				array3[num5] = b;
				num5++;
				if (num5 == 1 << num4 && num4 < 12)
				{
					num4++;
				}
			}
			num8 = num9;
		}
		return array;
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		Raster.CheckWindow(this, x0, y0, w, h, dst);
		for (int i = 0; i < h; i++)
		{
			Buffer.BlockCopy(_rgba, (int)(((long)(y0 + i) * (long)_w + x0) * 4), dst, i * w * 4, w * 4);
		}
	}

	public void Dispose()
	{
	}
}
