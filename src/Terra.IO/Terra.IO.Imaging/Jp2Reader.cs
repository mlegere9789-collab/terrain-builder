using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO.Imaging;

public sealed class Jp2Reader : IRasterSource, IDisposable
{
	private readonly Stream _fs;

	private readonly string _path;

	private readonly J2kDecoder _dec;

	private int _enumCs;

	private int[][]? _palette;

	private int[] _cmapComp = Array.Empty<int>();

	private int[] _cmapType = Array.Empty<int>();

	private int[] _cmapCol = Array.Empty<int>();

	private int[]? _cdefType;

	private int[]? _cdefAssoc;

	private bool _alpha;

	private int _colorChannels;

	private bool _premultAlpha;

	private static readonly byte[] GeoJp2Uuid = new byte[16]
	{
		177, 75, 248, 189, 8, 61, 75, 67, 165, 174,
		140, 215, 213, 166, 206, 3
	};

	public int Orientation => 1;

	public int Width => _dec.Width;

	public int Height => _dec.Height;

	public string Format => "JPEG 2000";

	public bool HasAlpha => _alpha;

	public GeoTags? Tags { get; private set; }

	public bool Truncated => _dec.Truncated;

	public int TilesDecoded => _dec.TilesDecoded;

	public int CodeBlocksDecoded => _dec.CodeBlocksDecoded;

	public int CodeBlocksTotal => _dec.CodeBlocksTotal;

	public Jp2Reader(Stream fs, string path)
	{
		_fs = fs;
		_path = path;
		fs.Position = 0L;
		byte[] array = new byte[4];
		fs.ReadExactly(array);
		long csStart = 0L;
		long csEnd = fs.Length;
		if (array[0] != byte.MaxValue || array[1] != 79)
		{
			bool found = false;
			ParseBoxes(0L, fs.Length, ref csStart, ref csEnd, ref found, 0);
			if (!found)
			{
				throw Raster.Bad(path, "JP2 file has no codestream box");
			}
		}
		_dec = new J2kDecoder(fs, csStart, csEnd, path);
		int csiz = _dec.Csiz;
		if (_cdefType != null)
		{
			_alpha = _cdefType.Any((int t) => (uint)(t - 1) <= 1u);
		}
		_colorChannels = ((_palette != null) ? _cmapCol.Length : (csiz - (_alpha ? 1 : 0)));
		if (_cdefType == null && _palette == null && (csiz == 2 || csiz == 4))
		{
			_alpha = true;
		}
		if (_alpha && _cdefType == null)
		{
			_colorChannels = csiz - 1;
		}
	}

	private void ParseBoxes(long start, long end, ref long csStart, ref long csEnd, ref bool found, int depth)
	{
		long num2;
		for (long num = start; num + 8 <= end; num += num2)
		{
			_fs.Position = num;
			byte[] array = new byte[16];
			if (_fs.Read(array, 0, 16) < 8)
			{
				break;
			}
			num2 = (uint)((array[0] << 24) | (array[1] << 16) | (array[2] << 8) | array[3]);
			string @string = Encoding.ASCII.GetString(array, 4, 4);
			int num3 = 8;
			switch (num2)
			{
			case 1L:
				num2 = (long)(((ulong)array[8] << 56) | ((ulong)array[9] << 48) | ((ulong)array[10] << 40) | ((ulong)array[11] << 32) | ((ulong)array[12] << 24) | ((ulong)array[13] << 16) | ((ulong)array[14] << 8) | array[15]);
				num3 = 16;
				break;
			case 0L:
				num2 = end - num;
				break;
			}
			if (num2 < num3 || num + num2 > end)
			{
				num2 = Math.Min(Math.Max(num2, num3), end - num);
			}
			long num4 = num + num3;
			long num5 = num + num2;
			switch (@string)
			{
			case "jp2h":
			case "asoc":
				if (depth < 6)
				{
					ParseBoxes(num4, num5, ref csStart, ref csEnd, ref found, depth + 1);
				}
				break;
			case "jp2c":
				if (!found)
				{
					csStart = num4;
					csEnd = num5;
					found = true;
				}
				break;
			case "colr":
			{
				byte[] array6 = Read(num4, (int)Math.Min(num5 - num4, 64L));
				if (array6.Length >= 7 && array6[0] == 1 && _enumCs == 0)
				{
					_enumCs = (array6[3] << 24) | (array6[4] << 16) | (array6[5] << 8) | array6[6];
				}
				break;
			}
			case "pclr":
			{
				byte[] array2 = Read(num4, (int)Math.Min(num5 - num4, 1048576L));
				int num6 = (array2[0] << 8) | array2[1];
				int num7 = array2[2];
				byte[] array3 = Compat.Slice(array2, 3, 3 + num7);
				int num8 = 3 + num7;
				_palette = new int[num6][];
				for (int i = 0; i < num6; i++)
				{
					_palette[i] = new int[num7];
					for (int j = 0; j < num7; j++)
					{
						int num9 = ((array3[j] & 0x7F) + 8) / 8;
						int num10 = 0;
						for (int k = 0; k < num9; k++)
						{
							num10 = (num10 << 8) | array2[num8++];
						}
						int num11 = (array3[j] & 0x7F) + 1;
						_palette[i][j] = (int)((num11 == 8) ? num10 : ((long)num10 * 255L / ((1L << num11) - 1)));
					}
				}
				break;
			}
			case "cmap":
			{
				byte[] array7 = Read(num4, (int)(num5 - num4));
				int num13 = array7.Length / 4;
				_cmapComp = new int[num13];
				_cmapType = new int[num13];
				_cmapCol = new int[num13];
				for (int m = 0; m < num13; m++)
				{
					_cmapComp[m] = (array7[4 * m] << 8) | array7[4 * m + 1];
					_cmapType[m] = array7[4 * m + 2];
					_cmapCol[m] = array7[4 * m + 3];
				}
				break;
			}
			case "cdef":
			{
				byte[] array4 = Read(num4, (int)(num5 - num4));
				int num12 = (array4[0] << 8) | array4[1];
				_cdefType = new int[num12];
				_cdefAssoc = new int[num12];
				int[] array5 = new int[num12];
				for (int l = 0; l < num12; l++)
				{
					array5[l] = (array4[2 + 6 * l] << 8) | array4[3 + 6 * l];
					_cdefType[l] = (array4[4 + 6 * l] << 8) | array4[5 + 6 * l];
					_cdefAssoc[l] = (array4[6 + 6 * l] << 8) | array4[7 + 6 * l];
					if (_cdefType[l] == 2)
					{
						_premultAlpha = true;
					}
				}
				break;
			}
			case "uuid":
				if (num5 - num4 > 16 && Read(num4, 16).AsSpan().SequenceEqual(GeoJp2Uuid))
				{
					try
					{
						Tags = TiffReader.ReadGeoTagsOnly(new MemoryStream(Read(num4 + 16, (int)Math.Min(num5 - num4 - 16, 16777216L))), _path);
					}
					catch (TerraException)
					{
					}
				}
				break;
			case "xml ":
				if (Tags == null)
				{
					byte[] bytes = Read(num4, (int)Math.Min(num5 - num4, 4194304L));
					Tags = Gmljp2.Parse(Encoding.UTF8.GetString(bytes));
				}
				break;
			}
			if (num2 <= 0)
			{
				break;
			}
		}
	}

	private byte[] Read(long pos, int n)
	{
		_fs.Position = pos;
		byte[] array = new byte[n];
		int num = _fs.Read(array, 0, n);
		if (num != n)
		{
			return Compat.SliceTo(array, num);
		}
		return array;
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		Raster.CheckWindow(this, x0, y0, w, h, dst);
		int[][] planes = _dec.Decode(x0, y0, w, h);
		int csiz = _dec.Csiz;
		int j = w * h;
		int[] array = null;
		int[][] array2;
		if (_palette != null && _cmapComp.Length != 0)
		{
			array2 = new int[_cmapComp.Length][];
			int[] array3 = new int[array2.Length];
			for (int k = 0; k < array2.Length; k++)
			{
				int[] array4 = planes[Math.Min(_cmapComp[k], csiz - 1)];
				int[] array5 = new int[j];
				if (_cmapType[k] == 0)
				{
					for (int l = 0; l < j; l++)
					{
						array5[l] = Scale(array4[l], _dec.Prec[Math.Min(_cmapComp[k], csiz - 1)]);
					}
				}
				else
				{
					int val = _cmapCol[k];
					for (int m = 0; m < j; m++)
					{
						int num = Math.Min(array4[m], _palette.Length - 1);
						array5[m] = _palette[num][Math.Min(val, _palette[num].Length - 1)];
					}
				}
				array2[k] = array5;
				array3[k] = 8;
			}
		}
		else
		{
			List<int> list = new List<int>();
			int num2 = -1;
			if (_cdefType != null)
			{
				SortedDictionary<int, int> sortedDictionary = new SortedDictionary<int, int>();
				for (int n = 0; n < _cdefType.Length && n < csiz; n++)
				{
					if (_cdefType[n] == 0)
					{
						sortedDictionary[_cdefAssoc[n]] = n;
						continue;
					}
					int num3 = _cdefType[n];
					bool flag = (uint)(num3 - 1) <= 1u;
					if (flag && num2 < 0)
					{
						num2 = n;
					}
				}
				list = sortedDictionary.Values.ToList();
			}
			else
			{
				int num4 = (_alpha ? (csiz - 1) : csiz);
				for (int num5 = 0; num5 < num4; num5++)
				{
					list.Add(num5);
				}
				if (_alpha)
				{
					num2 = csiz - 1;
				}
			}
			if (list.Count == 0)
			{
				for (int num6 = 0; num6 < Math.Min(csiz, 3); num6++)
				{
					list.Add(num6);
				}
			}
			array2 = list.Select(delegate(int i)
			{
				int[] array6 = new int[j];
				int prec3 = _dec.Prec[i];
				for (int num19 = 0; num19 < j; num19++)
				{
					array6[num19] = Scale(planes[i][num19], prec3);
				}
				return array6;
			}).ToArray();
			int[] array3 = array2.Select((int[] _) => 8).ToArray();
			if (num2 >= 0)
			{
				array = new int[j];
				int prec2 = _dec.Prec[num2];
				for (int num7 = 0; num7 < j; num7++)
				{
					array[num7] = Scale(planes[num2][num7], prec2);
				}
			}
		}
		int num8 = array2.Length;
		for (int num9 = 0; num9 < j; num9++)
		{
			int num10;
			int num11;
			int num12;
			if (num8 >= 3)
			{
				num10 = array2[0][num9];
				num11 = array2[1][num9];
				num12 = array2[2][num9];
				if (_enumCs == 18)
				{
					int num13 = num10;
					int num14 = num11 - 128;
					int num15 = num12 - 128;
					num10 = Compat.Clamp((int)Math.Round((double)num13 + 1.402 * (double)num15), 0, 255);
					num11 = Compat.Clamp((int)Math.Round((double)num13 - 0.34413 * (double)num14 - 0.71414 * (double)num15), 0, 255);
					num12 = Compat.Clamp((int)Math.Round((double)num13 + 1.772 * (double)num14), 0, 255);
				}
			}
			else
			{
				num10 = ((num8 != 2 || array != null) ? (num11 = (num12 = array2[0][num9])) : (num11 = (num12 = array2[0][num9])));
			}
			dst[4 * num9] = (byte)num10;
			dst[4 * num9 + 1] = (byte)num11;
			dst[4 * num9 + 2] = (byte)num12;
			dst[4 * num9 + 3] = ((array != null) ? ((byte)array[num9]) : byte.MaxValue);
		}
		if (!_premultAlpha || array == null)
		{
			return;
		}
		for (int num16 = 0; num16 < j; num16++)
		{
			int num17 = dst[4 * num16 + 3];
			if (num17 > 0 && num17 < 255)
			{
				for (int num18 = 0; num18 < 3; num18++)
				{
					dst[4 * num16 + num18] = (byte)Math.Min(255, (dst[4 * num16 + num18] * 255 + num17 / 2) / num17);
				}
			}
		}
		static int Scale(int v, int prec)
		{
			if (prec != 8)
			{
				return (int)(((long)v * 255L + ((1L << prec) - 1) / 2) / ((1L << prec) - 1));
			}
			return v;
		}
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
