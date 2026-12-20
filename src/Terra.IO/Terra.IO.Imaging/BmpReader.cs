using System;
using System.IO;

namespace Terra.IO.Imaging;

public sealed class BmpReader : IRasterSource, IDisposable
{
	private readonly Stream _fs;

	private readonly string _path;

	private int _w;

	private int _h;

	private int _bpp;

	private int _comp;

	private int _palEntry = 4;

	private bool _topDown;

	private long _dataOff;

	private byte[] _pal = Array.Empty<byte>();

	private int _palN;

	private uint _mR;

	private uint _mG;

	private uint _mB;

	private uint _mA;

	private bool _alphaUsed;

	private byte[]? _rle;

	private byte[]? _rleAlpha;

	public int Orientation => 1;

	public int Width => _w;

	public int Height => _h;

	public string Format => "BMP";

	public bool HasAlpha
	{
		get
		{
			if (!_alphaUsed)
			{
				return _rleAlpha != null;
			}
			return true;
		}
	}

	public GeoTags? Tags => null;

	public BmpReader(Stream fs, string path)
	{
		_fs = fs;
		_path = path;
		byte[] array = new byte[14];
		fs.ReadExactly(array);
		_dataOff = BitConverter.ToUInt32(array, 10);
		byte[] array2 = new byte[4];
		fs.ReadExactly(array2);
		int num = BitConverter.ToInt32(array2, 0);
		if (num < 12 || num > 256)
		{
			throw Raster.Bad(path, "bad BMP header");
		}
		byte[] array3 = new byte[num - 4];
		fs.ReadExactly(array3);
		int num2 = 4;
		int comp;
		if (num == 12)
		{
			_w = BitConverter.ToUInt16(array3, 0);
			_h = BitConverter.ToUInt16(array3, 2);
			_bpp = BitConverter.ToUInt16(array3, 6);
			num2 = 3;
			_comp = 0;
		}
		else
		{
			_w = BitConverter.ToInt32(array3, 0);
			int num3 = BitConverter.ToInt32(array3, 4);
			_bpp = BitConverter.ToUInt16(array3, 10);
			_comp = BitConverter.ToInt32(array3, 12);
			_topDown = num3 < 0;
			_h = Math.Abs(num3);
			_palN = ((array3.Length >= 28) ? BitConverter.ToInt32(array3, 28) : 0);
			if (num >= 52)
			{
				_mR = BitConverter.ToUInt32(array3, 36);
				_mG = BitConverter.ToUInt32(array3, 40);
				_mB = BitConverter.ToUInt32(array3, 44);
				if (num >= 56)
				{
					_mA = BitConverter.ToUInt32(array3, 48);
				}
			}
			comp = _comp;
			if (((comp == 3 || comp == 6) ? true : false) && num == 40)
			{
				byte[] array4 = new byte[(_comp == 6) ? 16 : 12];
				fs.ReadExactly(array4);
				_mR = BitConverter.ToUInt32(array4, 0);
				_mG = BitConverter.ToUInt32(array4, 4);
				_mB = BitConverter.ToUInt32(array4, 8);
				if (array4.Length == 16)
				{
					_mA = BitConverter.ToUInt32(array4, 12);
				}
			}
		}
		if (_w <= 0 || _h <= 0 || _w > 16777216 || _h > 16777216)
		{
			throw Raster.Bad(path, "bad BMP size");
		}
		bool flag;
		switch (_bpp)
		{
		case 1:
		case 4:
		case 8:
		case 16:
		case 24:
		case 32:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			throw Raster.Bad(path, "bad BMP bit depth");
		}
		comp = _comp;
		if (((uint)comp > 3u && comp != 6) || 1 == 0)
		{
			throw Raster.Bad(path, $"BMP compression {_comp} not decodable");
		}
		_palEntry = num2;
		long num4 = ((long)_w * (long)_bpp + 31) / 32 * 4;
		comp = _comp;
		if ((uint)(comp - 1) <= 1u)
		{
			if ((long)_w * (long)_h > 128 * fs.Length + 4096)
			{
				throw Raster.Bad(path, "BMP size is impossible for the length of the file");
			}
		}
		else if (_dataOff < 0 || _dataOff + num4 * _h > fs.Length)
		{
			throw Raster.Bad(path, "BMP pixel data is incomplete");
		}
		int comp2;
		if (_bpp <= 8)
		{
			if (_palN <= 0 || _palN > 1 << _bpp)
			{
				_palN = 1 << _bpp;
			}
			comp = 14 + num;
			comp2 = _comp;
			long num6 = (fs.Position = comp + ((((comp2 == 3 || comp2 == 6) ? true : false) && num == 40) ? ((_comp == 6) ? 16 : 12) : 0));
			_pal = new byte[_palN * num2];
			fs.ReadExactly(_pal, 0, (int)Math.Min(_pal.Length, Math.Max(0L, Math.Min(_dataOff - num6, fs.Length - num6))));
		}
		if (_bpp == 16 && _comp == 0)
		{
			_mR = 31744u;
			_mG = 992u;
			_mB = 31u;
		}
		if (_bpp == 32 && _comp == 0)
		{
			_mR = 16711680u;
			_mG = 65280u;
			_mB = 255u;
			_mA = 0u;
		}
		flag = _bpp == 32;
		if (flag)
		{
			comp2 = _comp;
			flag = ((comp2 == 3 || comp2 == 6) ? true : false);
		}
		if (flag && _mA == 0)
		{
			_mA = 0u;
		}
		flag = _mA != 0;
		if (flag)
		{
			comp2 = _bpp;
			flag = ((comp2 == 16 || comp2 == 32) ? true : false);
		}
		_alphaUsed = flag;
		comp2 = _comp;
		if ((uint)(comp2 - 1) <= 1u)
		{
			DecodeRle();
		}
	}

	private void DecodeRle()
	{
		_fs.Position = _dataOff;
		byte[] array = new byte[_fs.Length - _dataOff];
		_fs.ReadExactly(array);
		byte[] idx = new byte[(long)_w * (long)_h];
		byte[] set = new byte[(long)_w * (long)_h];
		int x = 0;
		int y = 0;
		int num = 0;
		bool flag = _comp == 1;
		while (num + 1 < array.Length)
		{
			int num2 = array[num++];
			int num3 = array[num++];
			if (num2 > 0)
			{
				for (int i = 0; i < num2; i++)
				{
					Put(flag ? num3 : (((i & 1) == 0) ? (num3 >> 4) : (num3 & 0xF)));
				}
				continue;
			}
			switch (num3)
			{
			case 0:
				x = 0;
				y++;
				continue;
			case 2:
				if (num + 1 < array.Length)
				{
					x += array[num++];
					y += array[num++];
					continue;
				}
				break;
			default:
			{
				int num4 = num3;
				if (flag)
				{
					for (int j = 0; j < num4; j++)
					{
						if (num >= array.Length)
						{
							break;
						}
						Put(array[num++]);
					}
					if (((uint)num4 & (true ? 1u : 0u)) != 0)
					{
						num++;
					}
				}
				else
				{
					int num5 = (num4 + 1) / 2;
					for (int k = 0; k < num4 && num + (k >> 1) < array.Length; k++)
					{
						int num6 = array[num + (k >> 1)];
						Put(((k & 1) == 0) ? (num6 >> 4) : (num6 & 0xF));
					}
					num += num5;
					if (((uint)num5 & (true ? 1u : 0u)) != 0)
					{
						num++;
					}
				}
				continue;
			}
			case 1:
				break;
			}
			break;
		}
		_rle = idx;
		_rleAlpha = set;
		void Put(int v)
		{
			if (x < _w && y < _h)
			{
				long num7 = (long)y * (long)_w + x;
				idx[num7] = (byte)v;
				set[num7] = 1;
			}
			x++;
		}
	}

	private static int Shift(uint m)
	{
		int num = 0;
		while (m != 0 && (m & 1) == 0)
		{
			m >>= 1;
			num++;
		}
		return num;
	}

	private static int Bits(uint m)
	{
		int num = 0;
		m >>= Shift(m);
		while ((m & (true ? 1u : 0u)) != 0)
		{
			m >>= 1;
			num++;
		}
		return num;
	}

	private static byte Expand(uint v, uint mask)
	{
		if (mask == 0)
		{
			return byte.MaxValue;
		}
		int num = Bits(mask);
		uint num2 = (v & mask) >> Shift(mask);
		if (num >= 8)
		{
			return (byte)(num2 >> num - 8);
		}
		return (byte)(num2 * 255 / (uint)((1 << num) - 1));
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		Raster.CheckWindow(this, x0, y0, w, h, dst);
		int num = (int)(((long)_w * (long)_bpp + 31) / 32 * 4);
		byte[] array = new byte[num];
		for (int i = 0; i < h; i++)
		{
			int num2 = y0 + i;
			if (_rle != null)
			{
				int num3 = (_topDown ? num2 : (_h - 1 - num2));
				for (int j = 0; j < w; j++)
				{
					long num4 = (long)num3 * (long)_w + x0 + j;
					int num5 = _rle[num4];
					long num6 = ((long)i * (long)w + j) * 4;
					if ((num5 + 1) * _palEntry <= _pal.Length)
					{
						dst[num6] = _pal[num5 * _palEntry + 2];
						dst[num6 + 1] = _pal[num5 * _palEntry + 1];
						dst[num6 + 2] = _pal[num5 * _palEntry];
					}
					else
					{
						dst[num6] = (dst[num6 + 1] = (dst[num6 + 2] = 0));
					}
					dst[num6 + 3] = (byte)((_rleAlpha[num4] != 0) ? byte.MaxValue : 0);
				}
				continue;
			}
			int num7 = (_topDown ? num2 : (_h - 1 - num2));
			_fs.Position = _dataOff + (long)num7 * (long)num;
			if (_fs.Read(array, 0, num) < (int)(((long)(x0 + w) * (long)_bpp + 7) / 8))
			{
				throw Raster.Bad(_path, "BMP pixel data ends early");
			}
			int palEntry = _palEntry;
			for (int k = 0; k < w; k++)
			{
				int num8 = x0 + k;
				long num9 = ((long)i * (long)w + k) * 4;
				byte b = byte.MaxValue;
				byte b2;
				byte b3;
				byte b4;
				switch (_bpp)
				{
				case 1:
				case 4:
				case 8:
				{
					int num10 = ((_bpp == 8) ? array[num8] : ((_bpp == 4) ? ((array[num8 >> 1] >> (((num8 & 1) == 0) ? 4 : 0)) & 0xF) : ((array[num8 >> 3] >> 7 - (num8 & 7)) & 1)));
					if ((num10 + 1) * palEntry > _pal.Length)
					{
						b2 = (b3 = (b4 = 0));
						break;
					}
					b4 = _pal[num10 * palEntry];
					b3 = _pal[num10 * palEntry + 1];
					b2 = _pal[num10 * palEntry + 2];
					break;
				}
				case 16:
				{
					uint v2 = (uint)(array[2 * num8] | (array[2 * num8 + 1] << 8));
					b2 = Expand(v2, _mR);
					b3 = Expand(v2, _mG);
					b4 = Expand(v2, _mB);
					if (_mA != 0)
					{
						b = Expand(v2, _mA);
					}
					break;
				}
				case 24:
					b4 = array[3 * num8];
					b3 = array[3 * num8 + 1];
					b2 = array[3 * num8 + 2];
					break;
				default:
				{
					uint v = BitConverter.ToUInt32(array, 4 * num8);
					b2 = Expand(v, _mR);
					b3 = Expand(v, _mG);
					b4 = Expand(v, _mB);
					if (_mA != 0)
					{
						b = Expand(v, _mA);
					}
					break;
				}
				}
				dst[num9] = b2;
				dst[num9 + 1] = b3;
				dst[num9 + 2] = b4;
				dst[num9 + 3] = b;
			}
		}
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
