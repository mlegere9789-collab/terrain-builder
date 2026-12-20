using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO.Imaging;

internal sealed class Tier1
{
	private const int SigNE = 1;

	private const int SigSE = 2;

	private const int SigSW = 4;

	private const int SigNW = 8;

	private const int SigN = 16;

	private const int SigE = 32;

	private const int SigS = 64;

	private const int SigW = 128;

	private const int SgnN = 256;

	private const int SgnE = 512;

	private const int SgnS = 1024;

	private const int SgnW = 2048;

	private const int Sig = 4096;

	private const int Refine = 8192;

	private const int Visit = 16384;

	private static readonly byte[][] Zc;

	private readonly MqDecoder _mq = new MqDecoder();

	private readonly RawDecoder _raw = new RawDecoder();

	private int[] _flags = Array.Empty<int>();

	private int _w;

	private int _h;

	private int _fw;

	private int[] _data = Array.Empty<int>();

	private byte[] _zc = Zc[0];

	private bool _vsc;

	static Tier1()
	{
		Zc = new byte[4][];
		for (int i = 0; i < 4; i++)
		{
			Zc[i] = new byte[256];
			int num6;
			for (int j = 0; j < 256; Zc[i][j] = (byte)num6, j++)
			{
				int num = (((j & 0x80) != 0) ? 1 : 0) + (((j & 0x20) != 0) ? 1 : 0);
				int num2 = (((j & 0x10) != 0) ? 1 : 0) + (((j & 0x40) != 0) ? 1 : 0);
				int num3 = (((j & 1) != 0) ? 1 : 0) + (((j & 2) != 0) ? 1 : 0) + (((j & 4) != 0) ? 1 : 0) + (((j & 8) != 0) ? 1 : 0);
				switch (i)
				{
				case 3:
				{
					int num5 = num + num2;
					num6 = ((num3 >= 3) ? 8 : (num3 switch
					{
						1 => (num5 >= 2) ? 5 : ((num5 == 1) ? 4 : 3), 
						2 => (num5 >= 1) ? 7 : 6, 
						_ => (num5 >= 2) ? 2 : ((num5 == 1) ? 1 : 0), 
					}));
					continue;
				}
				case 1:
				{
					int num4 = num2;
					num2 = num;
					num = num4;
					break;
				}
				}
				num6 = num switch
				{
					1 => (num2 >= 1) ? 7 : ((num3 >= 1) ? 6 : 5), 
					2 => 8, 
					_ => num2 switch
					{
						1 => 3, 
						2 => 4, 
						_ => (num3 >= 2) ? 2 : ((num3 == 1) ? 1 : 0), 
					}, 
				};
			}
		}
	}

	private void SetSig(int idx, int y, bool neg)
	{
		int fw = _fw;
		bool flag = _vsc && (y & 3) == 0;
		_flags[idx] |= 4096;
		_flags[idx - fw] |= ((!flag) ? (0x40 | (neg ? 1024 : 0)) : 0);
		_flags[idx + fw] |= 0x10 | (neg ? 256 : 0);
		_flags[idx - 1] |= 0x20 | (neg ? 512 : 0);
		_flags[idx + 1] |= 0x80 | (neg ? 2048 : 0);
		if (!flag)
		{
			_flags[idx - fw - 1] |= 2;
			_flags[idx - fw + 1] |= 4;
		}
		_flags[idx + fw - 1] |= 1;
		_flags[idx + fw + 1] |= 8;
	}

	private static (int ctx, int xor) ScCtx(int f)
	{
		int num = Compat.Clamp(Hc(128, 2048) + Hc(32, 512), -1, 1);
		int num2 = Compat.Clamp(Hc(16, 256) + Hc(64, 1024), -1, 1);
		return num switch
		{
			1 => num2 switch
			{
				0 => (ctx: 12, xor: 0), 
				1 => (ctx: 13, xor: 0), 
				_ => (ctx: 11, xor: 0), 
			}, 
			0 => num2 switch
			{
				0 => (ctx: 9, xor: 0), 
				1 => (ctx: 10, xor: 0), 
				_ => (ctx: 10, xor: 1), 
			}, 
			_ => num2 switch
			{
				0 => (ctx: 12, xor: 1), 
				1 => (ctx: 11, xor: 1), 
				_ => (ctx: 13, xor: 1), 
			}, 
		};
		int Hc(int sigBit, int sgnBit)
		{
			if ((f & sigBit) != 0)
			{
				if ((f & sgnBit) == 0)
				{
					return 1;
				}
				return -1;
			}
			return 0;
		}
	}

	public int[] Decode(int w, int h, int orient, int numBps, int roiShift, int style, List<(byte[] data, int off, int len, int passes)> segs)
	{
		_w = w;
		_h = h;
		_fw = w + 2;
		_flags = new int[(w + 2) * (h + 2)];
		_data = new int[w * h];
		_zc = Zc[orient];
		_vsc = (style & 8) != 0;
		bool flag = (style & 1) != 0;
		bool flag2 = (style & 2) != 0;
		bool flag3 = (style & 0x20) != 0;
		_mq.ResetContexts();
		int num = roiShift + numBps;
		int num2 = 2;
		int num3 = 0;
		foreach (var (array, off, len, num4) in segs)
		{
			if (flag && num3 >= 10 && num2 < 2)
			{
				_raw.Init(array, off, len);
			}
			else
			{
				_mq.Init(array, off, len);
			}
			for (int i = 0; i < num4; i++)
			{
				if (num < 1)
				{
					return Finish();
				}
				bool raw = flag && num3 >= 10 && num2 < 2;
				switch (num2)
				{
				case 0:
					SigPass(num, raw);
					break;
				case 1:
					RefPass(num, raw);
					break;
				default:
					CleanPass(num);
					if (flag3)
					{
						for (int j = 0; j < 4; j++)
						{
							_mq.Decode(18);
						}
					}
					break;
				}
				if (flag2)
				{
					_mq.ResetContexts();
				}
				if (++num2 == 3)
				{
					num2 = 0;
					num--;
				}
				num3++;
			}
		}
		return Finish();
	}

	private int[] Finish()
	{
		return _data;
	}

	private void SigPass(int bpno, bool raw)
	{
		int num = 1 << bpno;
		int num2 = num >> 1;
		int num3 = num | num2;
		for (int i = 0; i < _h; i += 4)
		{
			for (int j = 0; j < _w; j++)
			{
				for (int k = i; k < Math.Min(i + 4, _h); k++)
				{
					int num4 = (k + 1) * _fw + j + 1;
					int num5 = _flags[num4];
					if (((uint)num5 & 0x5000u) != 0 || (num5 & 0xFF) == 0)
					{
						continue;
					}
					if (((!raw) ? _mq.Decode(_zc[num5 & 0xFF]) : _raw.Bit()) != 0)
					{
						int num6;
						if (raw)
						{
							num6 = _raw.Bit();
						}
						else
						{
							(int ctx, int xor) tuple = ScCtx(num5);
							int item = tuple.ctx;
							int item2 = tuple.xor;
							num6 = _mq.Decode(item) ^ item2;
						}
						_data[k * _w + j] = ((num6 != 0) ? (-num3) : num3);
						SetSig(num4, k, num6 != 0);
					}
					_flags[num4] |= 16384;
				}
			}
		}
	}

	private void RefPass(int bpno, bool raw)
	{
		int num = 1 << bpno >> 1;
		for (int i = 0; i < _h; i += 4)
		{
			for (int j = 0; j < _w; j++)
			{
				for (int k = i; k < Math.Min(i + 4, _h); k++)
				{
					int num2 = (k + 1) * _fw + j + 1;
					int num3 = _flags[num2];
					if ((num3 & 0x5000) == 4096)
					{
						int num4 = (((raw ? _raw.Bit() : _mq.Decode((((uint)num3 & 0x2000u) != 0) ? 16 : ((((uint)num3 & 0xFFu) != 0) ? 15 : 14))) != 0) ? num : (-num));
						int num5 = k * _w + j;
						_data[num5] += ((_data[num5] < 0) ? (-num4) : num4);
						_flags[num2] |= 8192;
					}
				}
			}
		}
	}

	private void CleanPass(int bpno)
	{
		int num = 1 << bpno;
		int num2 = num >> 1;
		int num3 = num | num2;
		for (int i = 0; i < _h; i += 4)
		{
			for (int j = 0; j < _w; j++)
			{
				int num4 = i;
				int num5 = i;
				if (i + 3 < _h)
				{
					bool flag = true;
					for (int k = i; k < i + 4 && flag; k++)
					{
						if (((uint)_flags[(k + 1) * _fw + j + 1] & 0x50FFu) != 0)
						{
							flag = false;
						}
					}
					if (flag)
					{
						if (_mq.Decode(17) == 0)
						{
							continue;
						}
						int num6 = (_mq.Decode(18) << 1) | _mq.Decode(18);
						num4 = i + num6;
						int num7 = (num4 + 1) * _fw + j + 1;
						(int ctx, int xor) tuple = ScCtx(_flags[num7]);
						int item = tuple.ctx;
						int item2 = tuple.xor;
						int num8 = _mq.Decode(item) ^ item2;
						_data[num4 * _w + j] = ((num8 != 0) ? (-num3) : num3);
						SetSig(num7, num4, num8 != 0);
						num5 = num4 + 1;
					}
				}
				for (int l = num5; l < Math.Min(i + 4, _h); l++)
				{
					int num9 = (l + 1) * _fw + j + 1;
					int num10 = _flags[num9];
					if ((num10 & 0x5000) == 0 && _mq.Decode(_zc[num10 & 0xFF]) != 0)
					{
						(int ctx, int xor) tuple2 = ScCtx(num10);
						int item3 = tuple2.ctx;
						int item4 = tuple2.xor;
						int num11 = _mq.Decode(item3) ^ item4;
						_data[l * _w + j] = ((num11 != 0) ? (-num3) : num3);
						SetSig(num9, l, num11 != 0);
					}
				}
			}
		}
		for (int m = 0; m < _flags.Length; m++)
		{
			_flags[m] &= -16385;
		}
	}
}
