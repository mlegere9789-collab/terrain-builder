using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO.Imaging;

public sealed class TiffReader : IRasterSource, IDisposable
{
	private readonly Stream _fs;

	private readonly string _path;

	private bool _le;

	private bool _big;

	private readonly Dictionary<int, (int type, long count, long valOff, byte[] inline)> _tags = new Dictionary<int, (int, long, long, byte[])>();

	private int _w;

	private int _h;

	private int _spp;

	private int _bps;

	private int _compression;

	private int _photo;

	private int _planar;

	private int _predictor;

	private int _sampleFormat;

	private int _rps;

	private int _tw;

	private int _th;

	private int _fillOrder = 1;

	private bool _tiled;

	private long[] _offsets = Array.Empty<long>();

	private long[] _counts = Array.Empty<long>();

	private byte[]? _jpegTables;

	private ushort[]? _cmap;

	private int[] _extra = Array.Empty<int>();

	public int Width => _w;

	public int Height => _h;

	public string Format => "TIFF";

	public bool HasAlpha
	{
		get
		{
			if (_extra.Length == 0 || !_extra.Any((int e) => (uint)(e - 1) <= 1u))
			{
				if (_photo == 1 || _photo == 0)
				{
					return _spp == 2;
				}
				return false;
			}
			return true;
		}
	}

	public GeoTags? Tags { get; private set; }

	public int Orientation
	{
		get
		{
			if (_tags.TryGetValue(274, out (int, long, long, byte[]) value))
			{
				long num = Longs(value)[0];
				if (num >= 1 && num <= 8)
				{
					return (int)Longs(value)[0];
				}
			}
			return 1;
		}
	}

	public bool LooksLikeElevation
	{
		get
		{
			bool flag = _spp == 1 && (_sampleFormat != 1 || _bps == 32);
			if (flag)
			{
				int photo = _photo;
				bool flag2 = (uint)photo <= 1u;
				flag = flag2;
			}
			return flag;
		}
	}

	public int BitsPerSample => _bps;

	public int SamplesPerPixel => _spp;

	public string CompressionName => _compression.ToString();

	public TiffReader(Stream fs, string path)
	{
		_fs = fs;
		_path = path;
		byte[] array = new byte[16];
		fs.Position = 0L;
		fs.ReadExactly(array, 0, 8);
		_le = array[0] == 73;
		ushort num = U16(array, 2);
		_big = num == 43;
		long num2;
		if (_big)
		{
			fs.ReadExactly(array, 8, 8);
			num2 = (long)U64(array, 8);
		}
		else
		{
			num2 = U32(array, 4);
		}
		long num3 = -1L;
		long num4 = -1L;
		int num5 = 0;
		while (num2 != 0L && num5++ < 64)
		{
			long next;
			Dictionary<int, (int, long, long, byte[])> dictionary = ReadIfd(num2, out next);
			(int, long, long, byte[]) value;
			long num6 = (dictionary.TryGetValue(254, out value) ? Val(value) : 0);
			(int, long, long, byte[]) value2;
			(int, long, long, byte[]) value3;
			long num7 = (dictionary.TryGetValue(256, out value2) ? Val(value2) : 0) * (dictionary.TryGetValue(257, out value3) ? Val(value3) : 0);
			if ((num6 & 5) == 0L && num7 > num4)
			{
				num3 = num2;
				num4 = num7;
				_tags.Clear();
				foreach (KeyValuePair<int, (int, long, long, byte[])> item in dictionary)
				{
					_tags[item.Key] = item.Value;
				}
			}
			num2 = next;
		}
		if (num3 < 0)
		{
			throw Raster.Bad(path, "TIFF has no image directory");
		}
		Parse();
	}

	private TiffReader(Stream fs, string path, bool geoOnly)
	{
		_fs = fs;
		_path = path;
		byte[] array = new byte[16];
		fs.Position = 0L;
		fs.ReadExactly(array, 0, 8);
		_le = array[0] == 73;
		_big = U16(array, 2) == 43;
		long off;
		if (_big)
		{
			fs.ReadExactly(array, 8, 8);
			off = (long)U64(array, 8);
		}
		else
		{
			off = U32(array, 4);
		}
		long next;
		foreach (KeyValuePair<int, (int, long, long, byte[])> item in ReadIfd(off, out next))
		{
			_tags[item.Key] = item.Value;
		}
		_w = (int)Get(256, 0L);
		_h = (int)Get(257, 0L);
		ReadGeo();
	}

	internal static GeoTags? ReadGeoTagsOnly(Stream s, string path)
	{
		return new TiffReader(s, path, geoOnly: true).Tags;
	}

	private ushort U16(byte[] b, int o)
	{
		if (!_le)
		{
			return (ushort)((b[o] << 8) | b[o + 1]);
		}
		return (ushort)(b[o] | (b[o + 1] << 8));
	}

	private uint U32(byte[] b, int o)
	{
		if (!_le)
		{
			return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);
		}
		return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
	}

	private ulong U64(byte[] b, int o)
	{
		if (!_le)
		{
			return ((ulong)U32(b, o) << 32) | U32(b, o + 4);
		}
		return U32(b, o) | ((ulong)U32(b, o + 4) << 32);
	}

	private static int TypeSize(int t)
	{
		switch (t)
		{
		case 1:
		case 2:
		case 6:
		case 7:
			return 1;
		case 3:
		case 8:
			return 2;
		case 4:
		case 9:
		case 11:
		case 13:
			return 4;
		case 5:
		case 10:
		case 12:
		case 16:
		case 17:
		case 18:
			return 8;
		default:
			return 1;
		}
	}

	private Dictionary<int, (int type, long count, long valOff, byte[] inline)> ReadIfd(long off, out long next)
	{
		Dictionary<int, (int, long, long, byte[])> dictionary = new Dictionary<int, (int, long, long, byte[])>();
		_fs.Position = off;
		int num = (_big ? 20 : 12);
		byte[] array = new byte[_big ? 8 : 2];
		_fs.ReadExactly(array);
		long num2 = (long)(_big ? U64(array, 0) : U16(array, 0));
		if (num2 > 4096 || num2 < 0)
		{
			throw Raster.Bad(_path, "bad TIFF directory");
		}
		byte[] array2 = new byte[num2 * num];
		_fs.ReadExactly(array2);
		byte[] array3 = new byte[_big ? 8 : 4];
		int num3 = _fs.Read(array3, 0, array3.Length);
		next = (long)((num3 < array3.Length) ? 0 : (_big ? U64(array3, 0) : U32(array3, 0)));
		for (int i = 0; i < num2; i++)
		{
			int num4 = i * num;
			int key = U16(array2, num4);
			int num5 = U16(array2, num4 + 2);
			long num6 = (long)(_big ? U64(array2, num4 + 4) : U32(array2, num4 + 4));
			int num7 = (_big ? (num4 + 12) : (num4 + 8));
			int num8 = (_big ? 8 : 4);
			long num9 = num6 * TypeSize(num5);
			byte[] item = Array.Empty<byte>();
			long item2 = 0L;
			if (num9 <= num8)
			{
				item = Compat.Slice(array2, num7, num7 + (int)num9);
			}
			else
			{
				item2 = (long)(_big ? U64(array2, num7) : U32(array2, num7));
			}
			dictionary[key] = (num5, num6, item2, item);
		}
		return dictionary;
	}

	private byte[] Raw((int type, long count, long valOff, byte[] inline) t)
	{
		long num = t.count * TypeSize(t.type);
		if (t.inline.Length != 0 || num == 0L)
		{
			return t.inline;
		}
		if (num > int.MaxValue || num < 0 || t.valOff < 0 || t.valOff + num > _fs.Length)
		{
			throw Raster.Bad(_path, "TIFF tag value lies outside the file");
		}
		byte[] array = new byte[num];
		_fs.Position = t.valOff;
		_fs.ReadExactly(array);
		return array;
	}

	private long Val(KeyValuePair<int, (int type, long count, long valOff, byte[] inline)> kv)
	{
		return Val(kv.Value);
	}

	private long Val((int type, long count, long valOff, byte[] inline) t)
	{
		return Longs(t)[0];
	}

	private long[] Longs((int type, long count, long valOff, byte[] inline) t)
	{
		byte[] array = Raw(t);
		int val = TypeSize(t.type);
		long[] array2 = new long[array.Length / Math.Max(1, val)];
		for (int i = 0; i < array2.Length; i++)
		{
			long[] array3 = array2;
			int num = i;
			long num2;
			switch (t.type)
			{
			case 1:
			case 7:
				num2 = array[i];
				break;
			case 6:
				num2 = (sbyte)array[i];
				break;
			case 3:
				num2 = U16(array, 2 * i);
				break;
			case 8:
				num2 = (short)U16(array, 2 * i);
				break;
			case 4:
			case 13:
				num2 = U32(array, 4 * i);
				break;
			case 9:
				num2 = (int)U32(array, 4 * i);
				break;
			case 16:
			case 18:
				num2 = (long)U64(array, 8 * i);
				break;
			default:
				num2 = (long)BitConverter.Int64BitsToDouble((long)U64(array, 8 * i));
				break;
			}
			array3[num] = num2;
		}
		if (array2.Length != 0)
		{
			return array2;
		}
		return new long[1];
	}

	private double[] Doubles((int type, long count, long valOff, byte[] inline) t)
	{
		byte[] array = Raw(t);
		double[] array2 = new double[array.Length / 8];
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i] = BitConverter.Int64BitsToDouble((long)U64(array, 8 * i));
		}
		return array2;
	}

	private long Get(int tag, long dflt)
	{
		if (!_tags.TryGetValue(tag, out (int, long, long, byte[]) value))
		{
			return dflt;
		}
		return Longs(value)[0];
	}

	private void Parse()
	{
		_w = (int)Get(256, 0L);
		_h = (int)Get(257, 0L);
		_compression = (int)Get(259, 1L);
		_photo = (int)Get(262, 1L);
		_spp = (int)Get(277, 1L);
		_planar = (int)Get(284, 1L);
		_predictor = (int)Get(317, 1L);
		_fillOrder = (int)Get(266, 1L);
		_tiled = _tags.ContainsKey(322);
		(int, long, long, byte[]) value;
		long[] array = (_tags.TryGetValue(258, out value) ? Longs(value) : new long[1] { 1L });
		_bps = (int)array[0];
		_sampleFormat = (int)((!_tags.TryGetValue(339, out (int, long, long, byte[]) value2)) ? 1 : Longs(value2)[0]);
		if (_w <= 0 || _h <= 0 || _spp <= 0)
		{
			throw Raster.Bad(_path, "bad TIFF size");
		}
		if (array.Any((long b) => b != _bps))
		{
			throw new TerraException(Messages.E110("TIFF with different bit depths per channel", _path));
		}
		bool flag;
		switch (_bps)
		{
		case 1:
		case 2:
		case 4:
		case 8:
		case 16:
		case 32:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			throw new TerraException(Messages.E110($"{_bps}-bit TIFF samples", _path));
		}
		if (_sampleFormat == 3 && _bps != 32 && _bps != 16)
		{
			throw new TerraException(Messages.E110("floating point TIFF with this bit depth", _path));
		}
		if (_fillOrder == 2)
		{
			throw new TerraException(Messages.E110("TIFF with FillOrder 2", _path));
		}
		if (_tags.TryGetValue(338, out (int, long, long, byte[]) value3))
		{
			_extra = (from x in Longs(value3)
				select (int)x).ToArray();
		}
		int photo = _photo;
		flag = (uint)photo <= 1u;
		if (flag && _spp >= 3)
		{
			_photo = 2;
		}
		if (_photo == 3)
		{
			if (!_tags.TryGetValue(320, out (int, long, long, byte[]) value4))
			{
				throw Raster.Bad(_path, "palette TIFF without colour map");
			}
			_cmap = (from x in Longs(value4)
				select (ushort)x).ToArray();
		}
		photo = _photo;
		if (((uint)photo > 3u && (uint)(photo - 5) > 1u) || 1 == 0)
		{
			throw new TerraException(Messages.E110($"TIFF photometric interpretation {_photo}", _path));
		}
		if (_photo == 6 && _compression != 7)
		{
			throw new TerraException(Messages.E110("uncompressed YCbCr TIFF", _path + ". Convert to RGB."));
		}
		switch (_compression)
		{
		case 1:
		case 5:
		case 7:
		case 8:
		case 32773:
		case 32946:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			throw new TerraException(Messages.E110($"TIFF compression {_compression}", _path + ". Use none, LZW, deflate, PackBits or JPEG."));
		}
		photo = _predictor;
		if ((uint)(photo - 1) > 1u)
		{
			throw new TerraException(Messages.E110($"TIFF predictor {_predictor}", _path));
		}
		if (_planar == 2)
		{
			_ = _compression;
			_ = 7;
		}
		if (_tiled)
		{
			_tw = (int)Get(322, 0L);
			_th = (int)Get(323, 0L);
			if (_tw <= 0 || _th <= 0)
			{
				throw Raster.Bad(_path, "bad TIFF tile size");
			}
			if (!_tags.TryGetValue(324, out (int, long, long, byte[]) value5))
			{
				throw Raster.Bad(_path, "TIFF tiles without offsets");
			}
			_offsets = Longs(value5);
			if (!_tags.TryGetValue(325, out (int, long, long, byte[]) value6))
			{
				throw Raster.Bad(_path, "TIFF tiles without sizes");
			}
			_counts = Longs(value6);
		}
		else
		{
			_rps = (int)Math.Min(Get(278, _h), _h);
			if (_rps <= 0)
			{
				_rps = _h;
			}
			_tw = _w;
			_th = _rps;
			if (!_tags.TryGetValue(273, out (int, long, long, byte[]) value7))
			{
				throw Raster.Bad(_path, "TIFF strips without offsets");
			}
			_offsets = Longs(value7);
			_counts = (_tags.TryGetValue(279, out (int, long, long, byte[]) value8) ? Longs(value8) : new long[_offsets.Length]);
		}
		if (_tags.TryGetValue(347, out (int, long, long, byte[]) value9))
		{
			_jpegTables = Raw(value9);
		}
		int num = ((_planar != 2) ? 1 : _spp);
		long num2 = (_tiled ? ((long)((_w + _tw - 1) / _tw) * (long)((_h + _th - 1) / _th)) : ((_h + _rps - 1) / _rps));
		if (_offsets.Length < num2 * num)
		{
			throw Raster.Bad(_path, "TIFF has fewer strips/tiles than its size requires");
		}
		ReadGeo();
	}

	private void ReadGeo()
	{
		GeoTags geoTags = new GeoTags();
		bool flag = false;
		if (_tags.TryGetValue(33550, out (int, long, long, byte[]) value))
		{
			geoTags.PixelScale = Doubles(value);
			flag = true;
		}
		if (_tags.TryGetValue(33922, out (int, long, long, byte[]) value2))
		{
			geoTags.TiePoints = Doubles(value2);
			flag = true;
		}
		if (_tags.TryGetValue(34264, out (int, long, long, byte[]) value3))
		{
			geoTags.Transformation = Doubles(value3);
			flag = true;
		}
		if (_tags.TryGetValue(42113, out (int, long, long, byte[]) value4) && double.TryParse(Encoding.ASCII.GetString(Raw(value4)).Trim('\0', ' ', '\n'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			geoTags.NoData = result;
		}
		if (_tags.TryGetValue(34735, out (int, long, long, byte[]) value5))
		{
			int[] array = (from x in Longs(value5)
				select (int)x).ToArray();
			if (!_tags.TryGetValue(34736, out (int, long, long, byte[]) value6))
			{
				Array.Empty<double>();
			}
			else
			{
				Doubles(value6);
			}
			(int, long, long, byte[]) value7;
			string text = (_tags.TryGetValue(34737, out value7) ? Encoding.ASCII.GetString(Raw(value7)) : "");
			if (array.Length >= 4)
			{
				int num = array[3];
				for (int i = 0; i < num && 4 + 4 * i + 3 < array.Length; i++)
				{
					int num2 = array[4 + 4 * i];
					int num3 = array[5 + 4 * i];
					int num4 = array[6 + 4 * i];
					int num5 = array[7 + 4 * i];
					switch (num2)
					{
					case 1024:
						geoTags.ModelType = num5;
						break;
					case 1025:
						geoTags.PixelIsPoint = num5 == 2;
						geoTags.RasterTypeKnown = true;
						break;
					case 2048:
						geoTags.GeographicEpsg = num5;
						break;
					case 3072:
						geoTags.ProjectedEpsg = num5;
						break;
					case 1026:
					case 2049:
					case 3073:
						if (num3 == 34737 && num5 + num4 <= text.Length)
						{
							geoTags.Citation = geoTags.Citation + text.Substring(num5, num4).TrimEnd('|', '\0') + " ";
						}
						break;
					}
				}
				flag = true;
			}
		}
		_tags.TryGetValue(42112, out (int, long, long, byte[]) _);
		Tags = (flag ? geoTags : null);
	}

	private byte[] ReadChunk(int idx)
	{
		long num = _counts[idx];
		if (num <= 0 && _compression == 1)
		{
			num = 0L;
		}
		if (num < 0 || _offsets[idx] < 0 || _offsets[idx] + num > _fs.Length)
		{
			throw Raster.Bad(_path, "TIFF strip/tile lies outside the file");
		}
		byte[] array = new byte[num];
		_fs.Position = _offsets[idx];
		if (_fs.Read(array, 0, array.Length) < array.Length)
		{
			throw Raster.Bad(_path, "TIFF data ends early");
		}
		return array;
	}

	private byte[] Decompress(byte[] data, int expected)
	{
		if (expected < 0 || (_compression != 1 && expected > Terra.Core.InflateBudget.PartLimit(data.Length)))
		{
			// QC10-05: a bounded multiple of the strip's own size, never more than 512 MB
			throw Raster.Bad(_path, "TIFF strip/tile claims more pixel data than its compressed bytes can hold: " + Terra.Core.InflateBudget.PartRefusal(expected, data.Length, "it"));
		}
		byte[] array;
		switch (_compression)
		{
		case 1:
			array = data;
			break;
		case 8:
		case 32946:
		{
			using (MemoryStream stream = new MemoryStream(data))
			{
				using ZLibStream zLibStream = new ZLibStream(stream, CompressionMode.Decompress);
				array = new byte[expected];
				int i = 0;
				try
				{
					int num;
					for (; i < expected; i += num)
					{
						num = zLibStream.Read(array, i, expected - i);
						if (num <= 0)
						{
							break;
						}
					}
				}
				catch (InvalidDataException ex)
				{
					throw Raster.Bad(_path, ex.Message);
				}
			}
			break;
		}
		case 32773:
			array = PackBits(data, expected);
			break;
		case 5:
			array = Lzw(data, expected);
			break;
		default:
			throw new TerraException(Messages.E110($"TIFF compression {_compression}", _path));
		}
		return array;
	}

	private static byte[] PackBits(byte[] d, int expected)
	{
		byte[] array = new byte[expected];
		int num = 0;
		int num2 = 0;
		while (num < d.Length && num2 < expected)
		{
			int num3 = (sbyte)d[num++];
			if (num3 >= 0)
			{
				int val = Math.Min(num3 + 1, d.Length - num);
				val = Math.Min(val, expected - num2);
				Buffer.BlockCopy(d, num, array, num2, val);
				num += num3 + 1;
				num2 += val;
			}
			else if (num3 != -128)
			{
				if (num >= d.Length)
				{
					break;
				}
				int num4 = Math.Min(1 - num3, expected - num2);
				Compat.Fill(array, d[num++], num2, num4);
				num2 += num4;
			}
		}
		return array;
	}

	private static byte[] Lzw(byte[] d, int expected)
	{
		byte[] array = new byte[expected];
		int num = 0;
		int[] array2 = new int[4096];
		byte[] array3 = new byte[4096];
		_ = new int[4096];
		byte[] array4 = new byte[4096];
		int num2 = 0;
		int i = 0;
		int num3 = 0;
		int num4 = 9;
		int num5 = 258;
		int num6 = -1;
		if (d.Length >= 2 && d[0] == 0 && ((uint)d[1] & (true ? 1u : 0u)) != 0)
		{
			throw new TerraException(Messages.E110("old-style (bit-reversed) TIFF LZW"));
		}
		while (num < expected)
		{
			for (; i < num4; i += 8)
			{
				if (num3 >= d.Length)
				{
					break;
				}
				num2 = (num2 << 8) | d[num3++];
			}
			if (i < num4)
			{
				break;
			}
			int num7 = (num2 >> i - num4) & ((1 << num4) - 1);
			i -= num4;
			num2 &= (1 << i) - 1;
			switch (num7)
			{
			case 256:
				num4 = 9;
				num5 = 258;
				num6 = -1;
				continue;
			default:
			{
				int num8 = num7;
				if (num6 == -1)
				{
					if (num7 <= 255)
					{
						array[num++] = (byte)num7;
						num6 = num7;
						continue;
					}
					break;
				}
				int num9 = 0;
				if (num7 < num5)
				{
					int num10;
					for (num10 = num7; num10 >= 256; num10 = array2[num10])
					{
						array4[num9++] = array3[num10];
					}
					array4[num9++] = (byte)num10;
				}
				else
				{
					if (num7 != num5)
					{
						break;
					}
					int num11;
					for (num11 = num6; num11 >= 256; num11 = array2[num11])
					{
					}
					int num12 = num11;
					array4[num9++] = (byte)num12;
					for (num11 = num6; num11 >= 256; num11 = array2[num11])
					{
						array4[num9++] = array3[num11];
					}
					array4[num9++] = (byte)num11;
				}
				byte b = array4[num9 - 1];
				int num13 = num9 - 1;
				while (num13 >= 0 && num < expected)
				{
					array[num++] = array4[num13];
					num13--;
				}
				if (num5 < 4096)
				{
					array2[num5] = num6;
					array3[num5] = b;
					num5++;
				}
				if (num5 >= (1 << num4) - 1 && num4 < 12)
				{
					num4++;
				}
				num6 = num8;
				continue;
			}
			case 257:
				break;
			}
			break;
		}
		return array;
	}

	private int BytesPerRow(int width, int spp)
	{
		return (int)(((long)width * (long)spp * _bps + 7) / 8);
	}

	private int Sample(byte[] row, int i)
	{
		switch (_bps)
		{
		case 8:
			return row[i];
		case 16:
			if (!_le)
			{
				return (row[2 * i] << 8) | row[2 * i + 1];
			}
			return row[2 * i] | (row[2 * i + 1] << 8);
		case 32:
			return (int)U32(row, 4 * i);
		default:
		{
			int num = i * _bps;
			return (row[num >> 3] >> 8 - _bps - (num & 7)) & ((1 << _bps) - 1);
		}
		}
	}

	private byte To8(int v)
	{
		if (_sampleFormat == 3)
		{
			double num = ((_bps == 32) ? Compat.Int32BitsToSingle(v) : Compat.UInt16BitsToHalfAsSingle((ushort)v));
			return (byte)Compat.Clamp(Math.Round(double.IsNaN(num) ? 0.0 : (num * 255.0)), 0.0, 255.0);
		}
		return _bps switch
		{
			8 => (byte)v, 
			16 => (byte)((v * 255 + 32767) / 65535), 
			32 => (byte)((uint)v >> 24), 
			_ => (byte)(v * 255 / ((1 << _bps) - 1)), 
		};
	}

	private void PixelsToRgba(byte[] row, int count, int spp, Span<byte> outp)
	{
		PixelsToRgbaRange(row, 0, count, spp, outp);
	}

	private void PixelsToRgbaRange(byte[] row, int first, int end, int spp, Span<byte> outp)
	{
		int num = -1;
		int photo = _photo;
		if ((uint)photo <= 1u)
		{
			if (spp >= 2)
			{
				num = 1;
			}
		}
		else if (_photo == 2)
		{
			if (spp >= 4)
			{
				num = 3;
			}
		}
		else if (_photo == 5)
		{
			if (spp >= 5)
			{
				num = 4;
			}
		}
		else if (_photo == 3 && spp >= 2)
		{
			num = 1;
		}
		bool flag = _extra.Length != 0 && _extra[0] == 1;
		for (int i = first; i < end; i++)
		{
			int num2 = i - first;
			byte b = byte.MaxValue;
			byte b2;
			byte b3;
			byte b4;
			switch (_photo)
			{
			case 0:
			case 1:
			{
				int v = Sample(row, i * spp);
				b2 = (b3 = (b4 = To8(v)));
				if (_photo == 0)
				{
					b2 = (b3 = (b4 = (byte)(255 - b2)));
				}
				break;
			}
			case 3:
			{
				int num7 = Sample(row, i * spp);
				int num8 = _cmap.Length / 3;
				if (num7 >= num8)
				{
					num7 = num8 - 1;
				}
				b2 = (byte)(_cmap[num7] >> 8);
				b3 = (byte)(_cmap[num8 + num7] >> 8);
				b4 = (byte)(_cmap[2 * num8 + num7] >> 8);
				break;
			}
			case 5:
			{
				int num3 = To8(Sample(row, i * spp));
				int num4 = To8(Sample(row, i * spp + 1));
				int num5 = To8(Sample(row, i * spp + 2));
				int num6 = To8(Sample(row, i * spp + 3));
				b2 = (byte)((255 - num3) * (255 - num6) / 255);
				b3 = (byte)((255 - num4) * (255 - num6) / 255);
				b4 = (byte)((255 - num5) * (255 - num6) / 255);
				break;
			}
			default:
				b2 = To8(Sample(row, i * spp));
				b3 = To8(Sample(row, i * spp + 1));
				b4 = To8(Sample(row, i * spp + 2));
				break;
			}
			if (num >= 0)
			{
				b = To8(Sample(row, i * spp + num));
				if (flag && b > 0 && b < byte.MaxValue)
				{
					b2 = (byte)Math.Min(255, (b2 * 255 + b / 2) / b);
					b3 = (byte)Math.Min(255, (b3 * 255 + b / 2) / b);
					b4 = (byte)Math.Min(255, (b4 * 255 + b / 2) / b);
				}
			}
			outp[4 * num2] = b2;
			outp[4 * num2 + 1] = b3;
			outp[4 * num2 + 2] = b4;
			outp[4 * num2 + 3] = b;
		}
	}

	private void Unpredict(byte[] chunk, int rows, int width, int spp)
	{
		if (_predictor != 2)
		{
			return;
		}
		int num = BytesPerRow(width, spp);
		for (int i = 0; i < rows; i++)
		{
			int num2 = i * num;
			if (num2 + num > chunk.Length)
			{
				break;
			}
			if (_bps == 8)
			{
				for (int j = spp; j < width * spp; j++)
				{
					chunk[num2 + j] = (byte)(chunk[num2 + j] + chunk[num2 + j - spp]);
				}
				continue;
			}
			if (_bps == 16)
			{
				for (int k = spp; k < width * spp; k++)
				{
					int num3 = (_le ? (chunk[num2 + 2 * k] | (chunk[num2 + 2 * k + 1] << 8)) : ((chunk[num2 + 2 * k] << 8) | chunk[num2 + 2 * k + 1]));
					int num4 = (_le ? (chunk[num2 + 2 * (k - spp)] | (chunk[num2 + 2 * (k - spp) + 1] << 8)) : ((chunk[num2 + 2 * (k - spp)] << 8) | chunk[num2 + 2 * (k - spp) + 1]));
					int num5 = (num3 + num4) & 0xFFFF;
					if (_le)
					{
						chunk[num2 + 2 * k] = (byte)num5;
						chunk[num2 + 2 * k + 1] = (byte)(num5 >> 8);
					}
					else
					{
						chunk[num2 + 2 * k] = (byte)(num5 >> 8);
						chunk[num2 + 2 * k + 1] = (byte)num5;
					}
				}
				continue;
			}
			throw new TerraException(Messages.E110($"TIFF predictor with {_bps}-bit samples", _path));
		}
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		Raster.CheckWindow(this, x0, y0, w, h, dst);
		int num = x0 / _tw;
		int num2 = (x0 + w - 1) / _tw;
		int num3 = y0 / _th;
		int num4 = (y0 + h - 1) / _th;
		int num5 = (_w + _tw - 1) / _tw;
		int num6 = (_h + _th - 1) / _th;
		int num7 = (_tiled ? (num5 * num6) : num6);
		for (int i = num3; i <= num4; i++)
		{
			for (int j = num; j <= num2; j++)
			{
				int num8 = j * _tw;
				int num9 = i * _th;
				int num10 = (_tiled ? _tw : _w);
				int num11 = (_tiled ? _th : Math.Min(_th, _h - num9));
				int num12 = (_tiled ? (i * num5 + j) : i);
				int num13 = Math.Max(x0, num8);
				int num14 = Math.Min(x0 + w, num8 + num10);
				int num15 = Math.Max(y0, num9);
				int num16 = Math.Min(y0 + h, num9 + num11);
				if (_compression != 7 && _planar == 1)
				{
					byte[] array = Decompress(ReadChunk(num12), BytesPerRow(num10, _spp) * num11);
					Unpredict(array, num11, num10, _spp);
					int num17 = BytesPerRow(num10, _spp);
					if (array.Length < num17 * num11)
					{
						throw Raster.Bad(_path, "TIFF strip/tile is shorter than expected");
					}
					byte[] array2 = new byte[num17];
					for (int k = num15; k < num16; k++)
					{
						Buffer.BlockCopy(array, (k - num9) * num17, array2, 0, num17);
						PixelsToRgbaRange(array2, num13 - num8, num14 - num8, _spp, dst.AsSpan(((k - y0) * w + (num13 - x0)) * 4, (num14 - num13) * 4));
					}
					continue;
				}
				if (_compression == 7 && (long)num10 * (long)num11 > 1000 * Math.Max(1L, _counts[num12]) + 65536)
				{
					throw Raster.Bad(_path, "TIFF JPEG strip/tile claims more pixels than its bytes can hold");
				}
				byte[] array3 = new byte[(long)num10 * (long)num11 * 4];
				if (_compression == 7)
				{
					DecodeJpegChunk(num12, num10, num11, array3);
				}
				else
				{
					byte[][] array4 = new byte[_spp][];
					for (int l = 0; l < _spp; l++)
					{
						array4[l] = Decompress(ReadChunk(l * num7 + num12), BytesPerRow(num10, 1) * num11);
						Unpredict(array4[l], num11, num10, 1);
					}
					int num18 = BytesPerRow(num10, 1);
					byte[] array5 = new byte[BytesPerRow(num10, _spp)];
					int num19 = Math.Max(1, _bps / 8);
					if (_bps < 8)
					{
						throw new TerraException(Messages.E110("planar TIFF with fewer than 8 bits", _path));
					}
					for (int m = 0; m < num11; m++)
					{
						for (int n = 0; n < num10; n++)
						{
							for (int num20 = 0; num20 < _spp; num20++)
							{
								Buffer.BlockCopy(array4[num20], m * num18 + n * num19, array5, (n * _spp + num20) * num19, num19);
							}
						}
						PixelsToRgba(array5, num10, _spp, array3.AsSpan(m * num10 * 4, num10 * 4));
					}
				}
				for (int num21 = num15; num21 < num16; num21++)
				{
					Buffer.BlockCopy(array3, ((num21 - num9) * num10 + (num13 - num8)) * 4, dst, ((num21 - y0) * w + (num13 - x0)) * 4, (num14 - num13) * 4);
				}
			}
		}
	}

	private void DecodeJpegChunk(int idx, int cw, int ch, byte[] rgba)
	{
		byte[] array = ReadChunk(idx);
		byte[] jpegTables = _jpegTables;
		byte[] array2;
		if (jpegTables != null && jpegTables.Length > 4 && array.Length > 2)
		{
			array2 = new byte[jpegTables.Length - 2 + array.Length - 2];
			Buffer.BlockCopy(jpegTables, 0, array2, 0, jpegTables.Length - 2);
			Buffer.BlockCopy(array, 2, array2, jpegTables.Length - 2, array.Length - 2);
		}
		else
		{
			array2 = array;
		}
		JpegDecoder jpegDecoder = new JpegDecoder(new MemoryStream(array2), _path);
		int num = Math.Min(jpegDecoder.Width, cw);
		int num2 = Math.Min(jpegDecoder.Height, ch);
		bool? forceRgb = ((_photo == 2) ? new bool?(true) : ((_photo == 6) ? new bool?(false) : null));
		byte[] array3 = new byte[(long)num * (long)num2 * 4];
		jpegDecoder.DecodeWindow(0, 0, num, num2, array3, forceRgb);
		for (int i = 0; i < num2; i++)
		{
			Buffer.BlockCopy(array3, i * num * 4, rgba, i * cw * 4, num * 4);
		}
		if (_photo == 0 && jpegDecoder.Components == 1)
		{
			for (int j = 0; j < rgba.Length; j += 4)
			{
				rgba[j] = (rgba[j + 1] = (rgba[j + 2] = (byte)(255 - rgba[j])));
			}
		}
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
