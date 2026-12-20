using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.IO.Imaging;

public sealed class JpegDecoder
{
	private sealed class Comp
	{
		public int Id;

		public int H;

		public int V;

		public int Tq;

		public int CompW;

		public int CompH;

		public int BlocksW;

		public int BlocksH;

		public int Bx0;

		public int Bx1;

		public int By0;

		public int By1;

		public int Nbx;

		public int Nby;

		public byte[] Plane = Array.Empty<byte>();

		public short[]? Coef;

		public ulong[]? Nz;

		public int Pred;

		public int Dc;

		public int Ac;
	}

	private sealed class Huff
	{
		public readonly int[] MaxCode = new int[18];

		public readonly int[] ValPtr = new int[17];

		public readonly int[] MinCode = new int[17];

		public byte[] Vals = Array.Empty<byte>();

		public readonly ushort[] Lut = new ushort[512];

		public static Huff Build(byte[] counts, byte[] vals)
		{
			Huff huff = new Huff
			{
				Vals = vals
			};
			int num = 0;
			int num2 = 0;
			for (int i = 1; i <= 16; i++)
			{
				huff.ValPtr[i] = num2;
				huff.MinCode[i] = num;
				for (int j = 0; j < counts[i - 1]; j++)
				{
					if (i <= 9 && num2 < vals.Length)
					{
						int num3 = num << 9 - i;
						for (int k = 0; k < 1 << 9 - i; k++)
						{
							huff.Lut[num3 + k] = (ushort)((i << 8) | vals[num2]);
						}
					}
					num++;
					num2++;
				}
				huff.MaxCode[i] = ((counts[i - 1] == 0) ? (-1) : (num - 1));
				num <<= 1;
			}
			huff.MaxCode[17] = int.MaxValue;
			return huff;
		}
	}

	private static readonly byte[] Zz;

	private readonly Stream _s;

	private readonly string _path;

	private readonly byte[] _buf = new byte[65536];

	private int _bp;

	private int _bn;

	private long _bufStart;

	private uint _bitBuf;

	private int _bitCnt;

	private bool _hitMarker;

	private int _marker;

	private readonly ushort[][] _q = new ushort[4][];

	private readonly Huff?[] _dc = new Huff[4];

	private readonly Huff?[] _ac = new Huff[4];

	private Comp[] _c = Array.Empty<Comp>();

	private int _w;

	private int _h;

	private int _hmax;

	private int _vmax;

	private int _ri;

	private bool _progressive;

	private int _adobe = -1;

	private bool _jfif;

	private long _firstScanPos;

	private int _eobrun;

	private int _ri0;

	private ushort[]?[] _q0 = new ushort[4][];

	private Huff?[] _dc0 = new Huff[4];

	private Huff?[] _ac0 = new Huff[4];

	private readonly short[] _scratch = new short[64];

	private static readonly int[] CrR;

	private static readonly int[] CbB;

	private static readonly int[] CrG;

	private static readonly int[] CbG;

	public int Width => _w;

	public int Height => _h;

	public int Components => _c.Length;

	public bool IsProgressive => _progressive;

	public bool IsCmyk => _c.Length == 4;

	public int Orientation { get; private set; } = 1;


	private long Pos => _bufStart + _bp;

	public JpegDecoder(Stream s, string path)
	{
		_s = s;
		_path = path;
		_s.Position = 0L;
		_bufStart = 0L;
		_bp = (_bn = 0);
		if (Byte() != 255 || Byte() != 216)
		{
			throw Raster.Bad(path, "not a JPEG");
		}
		ParseHeaders();
	}

	private int Byte()
	{
		if (_bp >= _bn)
		{
			_bufStart += _bn;
			_bn = _s.Read(_buf, 0, _buf.Length);
			_bp = 0;
			if (_bn <= 0)
			{
				_bn = 0;
				return -1;
			}
		}
		return _buf[_bp++];
	}

	private void Seek(long p)
	{
		if (p >= _bufStart && p < _bufStart + _bn)
		{
			_bp = (int)(p - _bufStart);
			return;
		}
		_s.Position = p;
		_bufStart = p;
		_bp = (_bn = 0);
	}

	private int U16()
	{
		int num = Byte();
		int num2 = Byte();
		if (num < 0 || num2 < 0)
		{
			throw Raster.Bad(_path, "JPEG ends early");
		}
		return (num << 8) | num2;
	}

	private int NextMarker()
	{
		if (_hitMarker)
		{
			_hitMarker = false;
			return _marker;
		}
		int num;
		while (true)
		{
			num = Byte();
			if (num < 0)
			{
				throw Raster.Bad(_path, "JPEG ends before SOS/EOI");
			}
			if (num == 255)
			{
				do
				{
					num = Byte();
				}
				while (num == 255);
				if (num < 0)
				{
					throw Raster.Bad(_path, "JPEG ends early");
				}
				if (num != 0)
				{
					break;
				}
			}
		}
		return num;
	}

	private void ParseHeaders()
	{
		while (true)
		{
			int num = NextMarker();
			switch (num)
			{
			case 208:
			case 209:
			case 210:
			case 211:
			case 212:
			case 213:
			case 214:
			case 215:
			case 216:
				continue;
			}
			switch (num)
			{
			case 1:
				continue;
			case 217:
				throw Raster.Bad(_path, "JPEG has no image data");
			}
			int num2 = U16() - 2;
			if (num2 < 0)
			{
				throw Raster.Bad(_path, "bad JPEG segment");
			}
			byte[] array = new byte[num2];
			for (int i = 0; i < num2; i++)
			{
				int num3 = Byte();
				if (num3 < 0)
				{
					throw Raster.Bad(_path, "JPEG ends early");
				}
				array[i] = (byte)num3;
			}
			bool flag;
			switch (num)
			{
			case 219:
			{
				int num5 = 0;
				while (num5 < num2)
				{
					int num6 = array[num5] >> 4;
					int num7 = array[num5] & 0xF;
					num5++;
					if (num7 > 3)
					{
						throw Raster.Bad(_path, "bad quantisation table");
					}
					ushort[] array2 = new ushort[64];
					for (int l = 0; l < 64; l++)
					{
						array2[Zz[l]] = ((num6 == 0) ? array[num5++] : ((ushort)((array[num5++] << 8) | array[num5++])));
					}
					_q[num7] = array2;
				}
				break;
			}
			case 196:
			{
				int num8 = 0;
				while (num8 < num2)
				{
					int num9 = array[num8] >> 4;
					int num10 = array[num8] & 0xF;
					num8++;
					byte[] array3 = Compat.Slice(array, num8, num8 + 16);
					num8 += 16;
					int num11 = array3.Sum((byte x) => x);
					if (num10 > 3 || num8 + num11 > num2)
					{
						throw Raster.Bad(_path, "bad Huffman table");
					}
					Huff huff = Huff.Build(array3, Compat.Slice(array, num8, num8 + num11));
					num8 += num11;
					if (num9 == 0)
					{
						_dc[num10] = huff;
					}
					else
					{
						_ac[num10] = huff;
					}
				}
				break;
			}
			case 192:
			case 193:
			case 194:
			{
				_progressive = num == 194;
				if (array[0] != 8)
				{
					throw new TerraException(Messages.E110($"{array[0]}-bit JPEG", _path + ". Convert to 8-bit."));
				}
				_h = (array[1] << 8) | array[2];
				_w = (array[3] << 8) | array[4];
				int num4 = array[5];
				flag = _w <= 0 || _h <= 0;
				if (!flag)
				{
					bool flag2 = ((num4 == 1 || (uint)(num4 - 3) <= 1u) ? true : false);
					flag = !flag2;
				}
				if (flag)
				{
					throw Raster.Bad(_path, "bad JPEG frame");
				}
				if ((long)_w * (long)_h > 1000 * _s.Length + 65536)
				{
					throw Raster.Bad(_path, "JPEG size is impossible for the length of the file");
				}
				_c = new Comp[num4];
				for (int j = 0; j < num4; j++)
				{
					_c[j] = new Comp
					{
						Id = array[6 + 3 * j],
						H = array[7 + 3 * j] >> 4,
						V = (array[7 + 3 * j] & 0xF),
						Tq = array[8 + 3 * j]
					};
				}
				if (_c.Any(delegate(Comp c)
				{
					int h = c.H;
					bool flag3 = ((h < 1 || h > 4) ? true : false);
					bool flag4 = flag3;
					if (!flag4)
					{
						int v = c.V;
						bool flag5 = ((v < 1 || v > 4) ? true : false);
						flag4 = flag5;
					}
					return flag4 || c.Tq > 3;
				}))
				{
					throw Raster.Bad(_path, "bad JPEG sampling factors");
				}
				_hmax = _c.Max((Comp c) => c.H);
				_vmax = _c.Max((Comp c) => c.V);
				Comp[] c2 = _c;
				foreach (Comp comp in c2)
				{
					comp.CompW = (_w * comp.H + _hmax - 1) / _hmax;
					comp.CompH = (_h * comp.V + _vmax - 1) / _vmax;
					comp.BlocksW = (comp.CompW + 7) / 8;
					comp.BlocksH = (comp.CompH + 7) / 8;
				}
				break;
			}
			case 195:
			case 199:
			case 203:
			case 207:
				flag = true;
				goto IL_0556;
			case 197:
			case 198:
			case 201:
			case 202:
			case 205:
			case 206:
				flag = false;
				goto IL_0556;
			case 221:
				_ri = (array[0] << 8) | array[1];
				break;
			case 224:
				if (num2 >= 5 && array[0] == 74 && array[1] == 70 && array[2] == 73 && array[3] == 70)
				{
					_jfif = true;
				}
				break;
			case 225:
				if (num2 >= 14 && array[0] == 69 && array[1] == 120 && array[2] == 105 && array[3] == 102)
				{
					Orientation = ExifOrientation(array);
				}
				break;
			case 238:
				if (num2 >= 12 && array[0] == 65 && array[1] == 100 && array[2] == 111 && array[3] == 98 && array[4] == 101)
				{
					_adobe = array[11];
				}
				break;
			case 218:
				{
					if (_c.Length == 0)
					{
						throw Raster.Bad(_path, "JPEG scan before frame");
					}
					_firstScanPos = Pos - num2 - 4;
					_ri0 = _ri;
					Array.Copy(_q, _q0, 4);
					Array.Copy(_dc, _dc0, 4);
					Array.Copy(_ac, _ac0, 4);
					return;
				}
				IL_0556:
				throw new TerraException(Messages.E110(flag ? "lossless JPEG" : ((num >= 201) ? "arithmetic-coded JPEG" : "hierarchical JPEG"), _path + ". Convert to baseline or progressive JPEG."));
			}
		}
	}

	private static int ExifOrientation(byte[] seg)
	{
		byte[] seg2 = seg;
		try
		{
			int t = 6;
			bool le = seg2[t] == 73;
			int num = U32(4);
			int num2 = U16(num);
			for (int i = 0; i < num2; i++)
			{
				int num3 = num + 2 + 12 * i;
				if (U16(num3) == 274)
				{
					int num4 = U16(num3 + 8);
					return (num4 < 1 || num4 > 8) ? 1 : num4;
				}
			}
			int U16(int o)
			{
				if (!le)
				{
					return (seg2[t + o] << 8) | seg2[t + o + 1];
				}
				return seg2[t + o] | (seg2[t + o + 1] << 8);
			}
			int U32(int o)
			{
				if (!le)
				{
					return (U16(o) << 16) | U16(o + 2);
				}
				return U16(o) | (U16(o + 2) << 16);
			}
		}
		catch (IndexOutOfRangeException)
		{
		}
		return 1;
	}

	private void Fill()
	{
		while (_bitCnt <= 24)
		{
			int num = 0;
			if (!_hitMarker)
			{
				num = Byte();
				if (num == 255)
				{
					int num2 = Byte();
					if (num2 != 0)
					{
						if (num2 < 0)
						{
							num = 0;
							_hitMarker = true;
							_marker = 217;
						}
						else
						{
							while (true)
							{
								switch (num2)
								{
								case 255:
									goto IL_0042;
								default:
									_hitMarker = true;
									_marker = num2;
									num = 0;
									break;
								case 0:
									break;
								}
								break;
								IL_0042:
								num2 = Byte();
							}
						}
					}
				}
				else if (num < 0)
				{
					num = 0;
					_hitMarker = true;
					_marker = 217;
				}
			}
			_bitBuf |= (uint)(num << 24 - _bitCnt);
			_bitCnt += 8;
		}
	}

	private int Bits(int n)
	{
		if (n == 0)
		{
			return 0;
		}
		Fill();
		uint result = _bitBuf >> 32 - n;
		_bitBuf <<= n;
		_bitCnt -= n;
		return (int)result;
	}

	private int Bit()
	{
		Fill();
		uint result = _bitBuf >> 31;
		_bitBuf <<= 1;
		_bitCnt--;
		return (int)result;
	}

	private static int Extend(int v, int n)
	{
		if (v >= 1 << n - 1)
		{
			return v;
		}
		return v - (1 << n) + 1;
	}

	private int Decode(Huff h)
	{
		Fill();
		int num = h.Lut[_bitBuf >> 23];
		if (num != 0)
		{
			int num2 = num >> 8;
			_bitBuf <<= num2;
			_bitCnt -= num2;
			return num & 0xFF;
		}
		int num3 = 10;
		int num4 = (int)(_bitBuf >> 22);
		while (num3 <= 16 && num4 > h.MaxCode[num3])
		{
			num3++;
			num4 = (int)(_bitBuf >> 32 - num3);
		}
		if (num3 > 16)
		{
			throw Raster.Bad(_path, "bad Huffman code in JPEG");
		}
		_bitBuf <<= num3;
		_bitCnt -= num3;
		int num5 = h.ValPtr[num3] + num4 - h.MinCode[num3];
		if (num5 < 0 || num5 >= h.Vals.Length)
		{
			throw Raster.Bad(_path, "bad Huffman code in JPEG");
		}
		return h.Vals[num5];
	}

	private void ResetBits()
	{
		_bitBuf = 0u;
		_bitCnt = 0;
	}

	private void Restart()
	{
		ResetBits();
		if (!_hitMarker)
		{
			int num;
			while (true)
			{
				num = Byte();
				if (num >= 0 && num != 255)
				{
					continue;
				}
				if (num < 0)
				{
					return;
				}
				while (true)
				{
					num = Byte();
					switch (num)
					{
					case 0:
						break;
					case 255:
						continue;
					default:
						goto end_IL_000e;
					}
					break;
				}
				continue;
				end_IL_000e:
				break;
			}
			_marker = num;
		}
		_hitMarker = false;
		Comp[] c = _c;
		for (int i = 0; i < c.Length; i++)
		{
			c[i].Pred = 0;
		}
		_eobrun = 0;
	}

	private static void Idct(short[] coef, int co, ushort[] q, byte[] outp, int oo, int stride)
	{
		Span<int> span = stackalloc int[64];
		for (int i = 0; i < 8; i++)
		{
			int num = co + i;
			if (coef[num + 8] == 0 && coef[num + 16] == 0 && coef[num + 24] == 0 && coef[num + 32] == 0 && coef[num + 40] == 0 && coef[num + 48] == 0 && coef[num + 56] == 0)
			{
				int num2 = coef[num] * q[i] << 2;
				for (int j = 0; j < 8; j++)
				{
					span[j * 8 + i] = num2;
				}
				continue;
			}
			int num3 = coef[num + 16] * q[i + 16];
			int num4 = coef[num + 48] * q[i + 48];
			int num5 = (num3 + num4) * 4433;
			int num6 = num5 + num4 * -15137;
			int num7 = num5 + num3 * 6270;
			num3 = coef[num] * q[i];
			num4 = coef[num + 32] * q[i + 32];
			int num8 = num3 + num4 << 13;
			int num9 = num3 - num4 << 13;
			int num10 = num8 + num7;
			int num11 = num8 - num7;
			int num12 = num9 + num6;
			int num13 = num9 - num6;
			num8 = coef[num + 56] * q[i + 56];
			num9 = coef[num + 40] * q[i + 40];
			num6 = coef[num + 24] * q[i + 24];
			num7 = coef[num + 8] * q[i + 8];
			num5 = num8 + num7;
			num3 = num9 + num6;
			num4 = num8 + num6;
			int num14 = num9 + num7;
			int num15 = (num4 + num14) * 9633;
			num8 *= 2446;
			num9 *= 16819;
			num6 *= 25172;
			num7 *= 12299;
			num5 *= -7373;
			num3 *= -20995;
			num4 *= -16069;
			num14 *= -3196;
			num4 += num15;
			num14 += num15;
			num8 += num5 + num4;
			num9 += num3 + num14;
			num6 += num3 + num4;
			num7 += num5 + num14;
			span[i] = num10 + num7 + 1024 >> 11;
			span[56 + i] = num10 - num7 + 1024 >> 11;
			span[8 + i] = num12 + num6 + 1024 >> 11;
			span[48 + i] = num12 - num6 + 1024 >> 11;
			span[16 + i] = num13 + num9 + 1024 >> 11;
			span[40 + i] = num13 - num9 + 1024 >> 11;
			span[24 + i] = num11 + num8 + 1024 >> 11;
			span[32 + i] = num11 - num8 + 1024 >> 11;
		}
		for (int k = 0; k < 8; k++)
		{
			int num16 = k * 8;
			int num17 = oo + k * stride;
			int num18 = span[num16 + 2];
			int num19 = span[num16 + 6];
			int num20 = (num18 + num19) * 4433;
			int num21 = num20 + num19 * -15137;
			int num22 = num20 + num18 * 6270;
			int num23 = span[num16] + span[num16 + 4] << 13;
			int num24 = span[num16] - span[num16 + 4] << 13;
			int num25 = num23 + num22;
			int num26 = num23 - num22;
			int num27 = num24 + num21;
			int num28 = num24 - num21;
			num23 = span[num16 + 7];
			num24 = span[num16 + 5];
			num21 = span[num16 + 3];
			num22 = span[num16 + 1];
			num20 = num23 + num22;
			num18 = num24 + num21;
			num19 = num23 + num21;
			int num29 = num24 + num22;
			int num30 = (num19 + num29) * 9633;
			num23 *= 2446;
			num24 *= 16819;
			num21 *= 25172;
			num22 *= 12299;
			num20 *= -7373;
			num18 *= -20995;
			num19 *= -16069;
			num29 *= -3196;
			num19 += num30;
			num29 += num30;
			num23 += num20 + num19;
			num24 += num18 + num29;
			num21 += num18 + num19;
			num22 += num20 + num29;
			outp[num17] = Clamp((num25 + num22 + 131072 >> 18) + 128);
			outp[num17 + 7] = Clamp((num25 - num22 + 131072 >> 18) + 128);
			outp[num17 + 1] = Clamp((num27 + num21 + 131072 >> 18) + 128);
			outp[num17 + 6] = Clamp((num27 - num21 + 131072 >> 18) + 128);
			outp[num17 + 2] = Clamp((num28 + num24 + 131072 >> 18) + 128);
			outp[num17 + 5] = Clamp((num28 - num24 + 131072 >> 18) + 128);
			outp[num17 + 3] = Clamp((num26 + num23 + 131072 >> 18) + 128);
			outp[num17 + 4] = Clamp((num26 - num23 + 131072 >> 18) + 128);
		}
	}

	private static byte Clamp(int v)
	{
		if (v >= 0)
		{
			if (v <= 255)
			{
				return (byte)v;
			}
			return byte.MaxValue;
		}
		return 0;
	}

	private bool InWin(Comp c, int bx, int by)
	{
		if (bx >= c.Bx0 && bx <= c.Bx1 && by >= c.By0)
		{
			return by <= c.By1;
		}
		return false;
	}

	private int WinIndex(Comp c, int bx, int by)
	{
		return (by - c.By0) * c.Nbx + (bx - c.Bx0);
	}

	private void SetupWindow(int x0, int y0, int w, int h)
	{
		int num = x0 + w - 1;
		int num2 = y0 + h - 1;
		Comp[] c = _c;
		foreach (Comp comp in c)
		{
			int num3 = Math.Max(0, x0 * comp.H / _hmax - 1);
			int num4 = Math.Min(comp.CompW - 1, num * comp.H / _hmax + 1);
			int num5 = Math.Max(0, y0 * comp.V / _vmax - 1);
			int num6 = Math.Min(comp.CompH - 1, num2 * comp.V / _vmax + 1);
			comp.Bx0 = num3 >> 3;
			comp.Bx1 = num4 >> 3;
			comp.By0 = num5 >> 3;
			comp.By1 = num6 >> 3;
			comp.Nbx = comp.Bx1 - comp.Bx0 + 1;
			comp.Nby = comp.By1 - comp.By0 + 1;
			comp.Plane = new byte[(long)comp.Nbx * 8L * comp.Nby * 8];
			if (_progressive)
			{
				comp.Coef = new short[(long)comp.Nbx * (long)comp.Nby * 64];
				comp.Nz = new ulong[(long)comp.BlocksW * (long)comp.BlocksH];
			}
			comp.Pred = 0;
		}
	}

	private void DecodeScans()
	{
		_ri = _ri0;
		Array.Copy(_q0, _q, 4);
		Array.Copy(_dc0, _dc, 4);
		Array.Copy(_ac0, _ac, 4);
		Seek(_firstScanPos);
		_hitMarker = false;
		ResetBits();
		int num = 0;
		while (true)
		{
			int num2 = NextMarker();
			switch (num2)
			{
			case 208:
			case 209:
			case 210:
			case 211:
			case 212:
			case 213:
			case 214:
			case 215:
			case 216:
				continue;
			case 218:
				if (DecodeScan() || ++num > 4096)
				{
					return;
				}
				continue;
			case 217:
				return;
			}
			if (num2 == 1)
			{
				continue;
			}
			int num3 = U16() - 2;
			byte[] array = new byte[Math.Max(0, num3)];
			for (int i = 0; i < num3; i++)
			{
				array[i] = (byte)Math.Max(0, Byte());
			}
			switch (num2)
			{
			case 219:
			{
				int num8 = 0;
				while (num8 < num3)
				{
					int num9 = array[num8] >> 4;
					int num10 = array[num8] & 0xF;
					num8++;
					ushort[] array3 = new ushort[64];
					for (int j = 0; j < 64; j++)
					{
						array3[Zz[j]] = ((num9 == 0) ? array[num8++] : ((ushort)((array[num8++] << 8) | array[num8++])));
					}
					_q[num10 & 3] = array3;
				}
				break;
			}
			case 196:
			{
				int num4 = 0;
				while (num4 < num3)
				{
					int num5 = array[num4] >> 4;
					int num6 = array[num4] & 3;
					num4++;
					byte[] array2 = Compat.Slice(array, num4, num4 + 16);
					num4 += 16;
					int num7 = array2.Sum((byte x) => x);
					Huff huff = Huff.Build(array2, Compat.Slice(array, num4, num4 + num7));
					num4 += num7;
					if (num5 == 0)
					{
						_dc[num6] = huff;
					}
					else
					{
						_ac[num6] = huff;
					}
				}
				break;
			}
			case 221:
				_ri = (array[0] << 8) | array[1];
				break;
			}
		}
	}

	private bool DecodeScan()
	{
		int num = U16() - 2;
		byte[] hd = new byte[num];
		for (int j = 0; j < num; j++)
		{
			hd[j] = (byte)Math.Max(0, Byte());
		}
		int num2 = hd[0];
		Comp[] array = new Comp[num2];
		int i;
		for (i = 0; i < num2; i++)
		{
			Comp comp = _c.FirstOrDefault((Comp x) => x.Id == hd[1 + 2 * i]) ?? throw Raster.Bad(_path, "scan refers to an unknown component");
			comp.Dc = hd[2 + 2 * i] >> 4;
			comp.Ac = hd[2 + 2 * i] & 0xF;
			array[i] = comp;
		}
		int ss = hd[1 + 2 * num2];
		int se = hd[2 + 2 * num2];
		int ah = hd[3 + 2 * num2] >> 4;
		int al = hd[3 + 2 * num2] & 0xF;
		if (!_progressive)
		{
			ss = 0;
			se = 63;
			ah = (al = 0);
		}
		ResetBits();
		_hitMarker = false;
		Comp[] c = _c;
		for (int k = 0; k < c.Length; k++)
		{
			c[k].Pred = 0;
		}
		_eobrun = 0;
		long pos = Pos;
		bool flag = num2 > 1;
		int num3;
		int num4;
		if (flag)
		{
			num3 = (_w + 8 * _hmax - 1) / (8 * _hmax);
			num4 = (_h + 8 * _vmax - 1) / (8 * _vmax);
		}
		else
		{
			num3 = array[0].BlocksW;
			num4 = array[0].BlocksH;
		}
		int val = 0;
		c = array;
		foreach (Comp comp2 in c)
		{
			int val2 = (flag ? (comp2.By1 / comp2.V) : comp2.By1);
			val = Math.Max(val, val2);
		}
		int num5 = int.MaxValue;
		c = array;
		foreach (Comp comp3 in c)
		{
			num5 = Math.Min(num5, flag ? (comp3.By0 / comp3.V) : comp3.By0);
		}
		val = Math.Min(val, num4 - 1);
		long num6 = 0L;
		List<long> list = null;
		if (_ri > 0 && !_progressive)
		{
			long num7 = (long)num5 * (long)num3 / _ri;
			if (num7 > 0)
			{
				list = ScanRestarts(pos, num7);
				if (list.Count >= num7)
				{
					Seek(list[(int)num7 - 1]);
					ResetBits();
					_hitMarker = false;
					c = _c;
					for (int k = 0; k < c.Length; k++)
					{
						c[k].Pred = 0;
					}
					_eobrun = 0;
					num6 = num7 * _ri;
				}
				else
				{
					Seek(pos);
				}
			}
		}
		long num8 = (long)num3 * (long)(val + 1);
		for (long num9 = num6; num9 < num8; num9++)
		{
			if (_ri > 0 && num9 > num6 && num9 % _ri == 0L)
			{
				Restart();
			}
			int num10 = (int)(num9 % num3);
			int num11 = (int)(num9 / num3);
			if (!flag)
			{
				Comp c2 = array[0];
				DecodeBlock(c2, num10, num11, ss, se, ah, al);
				continue;
			}
			c = array;
			foreach (Comp comp4 in c)
			{
				for (int l = 0; l < comp4.V; l++)
				{
					for (int m = 0; m < comp4.H; m++)
					{
						DecodeBlock(comp4, num10 * comp4.H + m, num11 * comp4.V + l, ss, se, ah, al);
					}
				}
			}
		}
		ResetBits();
		if (!_progressive)
		{
			return num2 == _c.Length;
		}
		return false;
	}

	private List<long> ScanRestarts(long start, long upTo)
	{
		List<long> list = new List<long>();
		Seek(start);
		int num = 0;
		while (list.Count < upTo)
		{
			int num2 = Byte();
			if (num2 < 0)
			{
				break;
			}
			if (num == 255 && num2 >= 208 && num2 <= 215)
			{
				list.Add(Pos);
				num = 0;
				continue;
			}
			if (num == 255 && num2 != 0 && num2 != 255)
			{
				break;
			}
			num = num2;
		}
		Seek(start);
		return list;
	}

	private void DecodeBlock(Comp c, int bx, int by, int ss, int se, int ah, int al)
	{
		bool flag = bx < c.BlocksW && by < c.BlocksH && InWin(c, bx, by);
		if (!_progressive)
		{
			Huff h = _dc[c.Dc] ?? throw Raster.Bad(_path, "missing Huffman table");
			Huff h2 = _ac[c.Ac] ?? throw Raster.Bad(_path, "missing Huffman table");
			short[] scratch = _scratch;
			Compat.Clear(scratch);
			int num = Decode(h);
			int num2 = ((num != 0) ? Extend(Bits(num), num) : 0);
			c.Pred += num2;
			scratch[0] = (short)c.Pred;
			int num3 = 1;
			while (num3 < 64)
			{
				int num4 = Decode(h2);
				int num5 = num4 >> 4;
				int num6 = num4 & 0xF;
				if (num6 == 0)
				{
					if (num5 != 15)
					{
						break;
					}
					num3 += 16;
					continue;
				}
				num3 += num5;
				if (num3 > 63)
				{
					break;
				}
				scratch[Zz[num3]] = (short)Extend(Bits(num6), num6);
				num3++;
			}
			if (flag)
			{
				ushort[] q = _q[c.Tq] ?? throw Raster.Bad(_path, "missing quantisation table");
				Idct(scratch, 0, q, c.Plane, (by - c.By0) * 8 * (c.Nbx * 8) + (bx - c.Bx0) * 8, c.Nbx * 8);
			}
		}
		else if (ss == 0)
		{
			if (ah == 0)
			{
				Huff h3 = _dc[c.Dc] ?? throw Raster.Bad(_path, "missing Huffman table");
				int num7 = Decode(h3);
				int num8 = ((num7 != 0) ? Extend(Bits(num7), num7) : 0);
				c.Pred += num8;
				if (flag)
				{
					c.Coef[WinIndex(c, bx, by) * 64] = (short)(c.Pred << al);
				}
				if (bx < c.BlocksW && by < c.BlocksH && c.Pred << al != 0)
				{
					c.Nz[(long)by * (long)c.BlocksW + bx] |= 1uL;
				}
			}
			else
			{
				int num9 = Bit();
				if (flag && num9 != 0)
				{
					c.Coef[WinIndex(c, bx, by) * 64] |= (short)(1 << al);
				}
			}
		}
		else
		{
			if (bx >= c.BlocksW || by >= c.BlocksH)
			{
				return;
			}
			Huff h4 = _ac[c.Ac] ?? throw Raster.Bad(_path, "missing Huffman table");
			long num10 = (long)by * (long)c.BlocksW + bx;
			if (ah == 0)
			{
				if (_eobrun > 0)
				{
					_eobrun--;
					return;
				}
				short[] array = (flag ? c.Coef : null);
				int num11 = (flag ? (WinIndex(c, bx, by) * 64) : 0);
				ulong num12 = 0uL;
				int num13 = ss;
				while (num13 <= se)
				{
					int num14 = Decode(h4);
					int num15 = num14 >> 4;
					int num16 = num14 & 0xF;
					if (num16 == 0)
					{
						if (num15 < 15)
						{
							_eobrun = (1 << num15) - 1;
							if (num15 > 0)
							{
								_eobrun += Bits(num15);
							}
							break;
						}
						num13 += 16;
						continue;
					}
					num13 += num15;
					if (num13 > 63)
					{
						break;
					}
					int num17 = Extend(Bits(num16), num16) << al;
					if (array != null)
					{
						array[num11 + Zz[num13]] = (short)num17;
					}
					num12 |= (ulong)(1L << num13);
					num13++;
				}
				c.Nz[num10] |= num12;
				return;
			}
			int num18 = 1 << al;
			int num19 = -1 << al;
			short[] array2;
			int num20;
			if (flag)
			{
				array2 = c.Coef;
				num20 = WinIndex(c, bx, by) * 64;
			}
			else
			{
				array2 = _scratch;
				num20 = 0;
				Compat.Clear(array2);
				ulong num21 = c.Nz[num10];
				for (int i = 0; i < 64; i++)
				{
					if (((num21 >> i) & 1) != 0L)
					{
						array2[Zz[i]] = 1;
					}
				}
			}
			int j = ss;
			if (_eobrun <= 0)
			{
				for (; j <= se; j++)
				{
					int num22 = Decode(h4);
					int num23 = num22 >> 4;
					int num24 = num22 & 0xF;
					if (num24 != 0)
					{
						num24 = ((Bit() != 0) ? num18 : num19);
					}
					else if (num23 != 15)
					{
						_eobrun = 1 << num23;
						if (num23 > 0)
						{
							_eobrun += Bits(num23);
						}
						break;
					}
					do
					{
						int num25 = num20 + Zz[j];
						int num26 = array2[num25];
						if (num26 != 0)
						{
							if (Bit() != 0 && (num26 & num18) == 0)
							{
								array2[num25] = (short)((num26 >= 0) ? (num26 + num18) : (num26 + num19));
							}
						}
						else if (--num23 < 0)
						{
							break;
						}
						j++;
					}
					while (j <= se);
					if (num24 != 0 && j <= 63)
					{
						array2[num20 + Zz[j]] = (short)num24;
					}
				}
			}
			if (_eobrun > 0)
			{
				for (; j <= se; j++)
				{
					int num27 = num20 + Zz[j];
					int num28 = array2[num27];
					if (num28 != 0 && Bit() != 0 && (num28 & num18) == 0)
					{
						array2[num27] = (short)((num28 >= 0) ? (num28 + num18) : (num28 + num19));
					}
				}
				_eobrun--;
			}
			ulong num29 = 0uL;
			for (int k = 0; k < 64; k++)
			{
				if (array2[num20 + Zz[k]] != 0)
				{
					num29 |= (ulong)(1L << k);
				}
			}
			c.Nz[num10] = num29;
		}
	}

	static JpegDecoder()
	{
		Zz = new byte[64]
		{
			0, 1, 8, 16, 9, 2, 3, 10, 17, 24,
			32, 25, 18, 11, 4, 5, 12, 19, 26, 33,
			40, 48, 41, 34, 27, 20, 13, 6, 7, 14,
			21, 28, 35, 42, 49, 56, 57, 50, 43, 36,
			29, 22, 15, 23, 30, 37, 44, 51, 58, 59,
			52, 45, 38, 31, 39, 46, 53, 60, 61, 54,
			47, 55, 62, 63
		};
		CrR = new int[256];
		CbB = new int[256];
		CrG = new int[256];
		CbG = new int[256];
		for (int i = 0; i < 256; i++)
		{
			int num = i - 128;
			CrR[i] = 91881 * num + 32768 >> 16;
			CbB[i] = 116130 * num + 32768 >> 16;
			CrG[i] = -46802 * num;
			CbG[i] = -22554 * num + 32768;
		}
	}

	public void DecodeWindow(int x0, int y0, int w, int h, byte[] dst, bool? forceRgb = null)
	{
		if (x0 < 0 || y0 < 0 || x0 + w > _w || y0 + h > _h)
		{
			throw new ArgumentOutOfRangeException("x0");
		}
		SetupWindow(x0, y0, w, h);
		DecodeScans();
		Comp[] c;
		if (_progressive)
		{
			c = _c;
			foreach (Comp comp in c)
			{
				ushort[] q = _q[comp.Tq] ?? throw Raster.Bad(_path, "missing quantisation table");
				for (int j = comp.By0; j <= comp.By1; j++)
				{
					for (int k = comp.Bx0; k <= comp.Bx1; k++)
					{
						Idct(comp.Coef, WinIndex(comp, k, j) * 64, q, comp.Plane, (j - comp.By0) * 8 * (comp.Nbx * 8) + (k - comp.Bx0) * 8, comp.Nbx * 8);
					}
				}
				comp.Coef = null;
				comp.Nz = null;
			}
		}
		int num = _c.Length;
		bool flag = num == 3 && forceRgb != true && (forceRgb == false || _jfif || ((_adobe >= 0) ? (_adobe != 0) : (_c[0].Id != 82 || _c[1].Id != 71 || _c[2].Id != 66)));
		bool flag2 = num == 4 && _adobe == 2;
		byte[][] array = new byte[num][];
		for (int l = 0; l < num; l++)
		{
			array[l] = new byte[w];
		}
		for (int m = 0; m < h; m++)
		{
			int y = y0 + m;
			for (int n = 0; n < num; n++)
			{
				UpsampleRow(_c[n], y, x0, w, array[n]);
			}
			long num2 = (long)m * (long)w * 4;
			int num3 = 0;
			while (num3 < w)
			{
				byte b;
				byte b2;
				byte b3;
				switch (num)
				{
				case 1:
					b = (b2 = (b3 = array[0][num3]));
					break;
				case 3:
					if (flag)
					{
						byte num13 = array[0][num3];
						int num14 = array[1][num3];
						int num15 = array[2][num3];
						b = Clamp(num13 + CrR[num15]);
						b2 = Clamp(num13 + (CbG[num14] + CrG[num15] >> 16));
						b3 = Clamp(num13 + CbB[num14]);
					}
					else
					{
						b = array[0][num3];
						b2 = array[1][num3];
						b3 = array[2][num3];
					}
					break;
				default:
				{
					int num4 = array[0][num3];
					int num5 = array[1][num3];
					int num6 = array[2][num3];
					int num7 = array[3][num3];
					if (flag2)
					{
						int num8 = num5;
						int num9 = num6;
						int num10 = Clamp(num4 + CrR[num9]);
						int num11 = Clamp(num4 + (CbG[num8] + CrG[num9] >> 16));
						int num12 = Clamp(num4 + CbB[num8]);
						num4 = 255 - num10;
						num5 = 255 - num11;
						num6 = 255 - num12;
					}
					if (_adobe >= 0)
					{
						b = (byte)((num4 * num7 + 127) / 255);
						b2 = (byte)((num5 * num7 + 127) / 255);
						b3 = (byte)((num6 * num7 + 127) / 255);
					}
					else
					{
						b = (byte)(((255 - num4) * (255 - num7) + 127) / 255);
						b2 = (byte)(((255 - num5) * (255 - num7) + 127) / 255);
						b3 = (byte)(((255 - num6) * (255 - num7) + 127) / 255);
					}
					break;
				}
				}
				dst[num2] = b;
				dst[num2 + 1] = b2;
				dst[num2 + 2] = b3;
				dst[num2 + 3] = byte.MaxValue;
				num3++;
				num2 += 4;
			}
		}
		c = _c;
		for (int i = 0; i < c.Length; i++)
		{
			c[i].Plane = Array.Empty<byte>();
		}
	}

	private int S(Comp c, int cx, int cy)
	{
		cx = ((cx >= 0) ? ((cx >= c.CompW) ? (c.CompW - 1) : cx) : 0);
		cy = ((cy >= 0) ? ((cy >= c.CompH) ? (c.CompH - 1) : cy) : 0);
		int num = cx - c.Bx0 * 8;
		int num2 = cy - c.By0 * 8;
		int num3 = c.Nbx * 8;
		if (num < 0)
		{
			num = 0;
		}
		else if (num >= num3)
		{
			num = num3 - 1;
		}
		if (num2 < 0)
		{
			num2 = 0;
		}
		else if (num2 >= c.Nby * 8)
		{
			num2 = c.Nby * 8 - 1;
		}
		return c.Plane[num2 * num3 + num];
	}

	private void UpsampleRow(Comp c, int y, int x0, int w, byte[] outp)
	{
		Comp c2 = c;
		int num = _hmax / c2.H;
		int num2 = _vmax / c2.V;
		bool flag = _hmax % c2.H == 0;
		bool flag2 = _vmax % c2.V == 0;
		int v;
		int v2;
		if (flag && flag2 && num == 1 && num2 == 1)
		{
			for (int i = 0; i < w; i++)
			{
				outp[i] = (byte)S(c2, x0 + i, y);
			}
		}
		else if (flag && flag2 && num == 2 && num2 == 1 && c2.CompW > 2)
		{
			for (int j = 0; j < w; j++)
			{
				int num3 = x0 + j;
				int num4 = num3 >> 1;
				int num5 = S(c2, num4, y);
				outp[j] = (byte)(((num3 & 1) == 0) ? (3 * num5 + S(c2, num4 - 1, y) + 1 >> 2) : (3 * num5 + S(c2, num4 + 1, y) + 2 >> 2));
			}
		}
		else if (flag && flag2 && num == 2 && num2 == 2 && c2.CompW > 2)
		{
			v = y >> 1;
			v2 = (((y & 1) == 0) ? (v - 1) : (v + 1));
			for (int k = 0; k < w; k++)
			{
				int num6 = x0 + k;
				int num7 = num6 >> 1;
				int num8 = sum(num7);
				int num9 = (((num6 & 1) == 0) ? sum(num7 - 1) : sum(num7 + 1));
				outp[k] = (byte)(((num6 & 1) == 0) ? (num8 * 3 + num9 + 8 >> 4) : (num8 * 3 + num9 + 7 >> 4));
			}
		}
		else if (flag && flag2 && num == 1 && num2 == 2)
		{
			int num10 = y >> 1;
			int cy = (((y & 1) == 0) ? (num10 - 1) : (num10 + 1));
			int num11 = (((y & 1) == 0) ? 1 : 2);
			for (int l = 0; l < w; l++)
			{
				outp[l] = (byte)(3 * S(c2, x0 + l, num10) + S(c2, x0 + l, cy) + num11 >> 2);
			}
		}
		else
		{
			for (int m = 0; m < w; m++)
			{
				outp[m] = (byte)S(c2, (x0 + m) * c2.H / _hmax, y * c2.V / _vmax);
			}
		}
		int sum(int ii)
		{
			return 3 * S(c2, ii, v) + S(c2, ii, v2);
		}
	}
}
