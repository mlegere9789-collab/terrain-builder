using System;
using Terra.Core;

namespace Terra.IO.Imaging;

internal sealed class MqDecoder
{
	private static readonly int[] Qe = new int[47]
	{
		22017, 13313, 6145, 2753, 1313, 545, 22017, 21505, 18433, 14337,
		12289, 9217, 7169, 5633, 22017, 21505, 20737, 18433, 14337, 13313,
		12289, 10241, 9217, 8705, 7169, 6145, 5633, 5121, 4609, 4353,
		2753, 2497, 2209, 1313, 1089, 673, 545, 321, 273, 133,
		73, 37, 21, 9, 5, 1, 22017
	};

	private static readonly byte[] Nmps = new byte[47]
	{
		1, 2, 3, 4, 5, 38, 7, 8, 9, 10,
		11, 12, 13, 29, 15, 16, 17, 18, 19, 20,
		21, 22, 23, 24, 25, 26, 27, 28, 29, 30,
		31, 32, 33, 34, 35, 36, 37, 38, 39, 40,
		41, 42, 43, 44, 45, 45, 46
	};

	private static readonly byte[] Nlps = new byte[47]
	{
		1, 6, 9, 12, 29, 33, 6, 14, 14, 14,
		17, 18, 20, 21, 14, 14, 15, 16, 17, 18,
		19, 19, 20, 21, 22, 23, 24, 25, 26, 27,
		28, 29, 30, 31, 32, 33, 34, 35, 36, 37,
		38, 39, 40, 41, 42, 43, 46
	};

	private static readonly byte[] Sw = new byte[47]
	{
		1, 0, 0, 0, 0, 0, 1, 0, 0, 0,
		0, 0, 0, 0, 1, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		0, 0, 0, 0, 0, 0, 0
	};

	private byte[] _d = Array.Empty<byte>();

	private int _bp;

	private int _end;

	private uint _c;

	private uint _a;

	private int _ct;

	private readonly byte[] _state = new byte[19];

	private readonly byte[] _mps = new byte[19];

	public void ResetContexts()
	{
		Compat.Clear(_state);
		Compat.Clear(_mps);
		_state[0] = 4;
		_state[17] = 3;
		_state[18] = 46;
	}

	public void Init(byte[] data, int off, int len)
	{
		_d = data;
		_bp = off;
		_end = off + len;
		_c = (uint)(((len == 0) ? byte.MaxValue : data[_bp]) << 16);
		ByteIn();
		_c <<= 7;
		_ct -= 7;
		_a = 32768u;
	}

	private int At(int i)
	{
		if (i >= _end)
		{
			return 255;
		}
		return _d[i];
	}

	private void ByteIn()
	{
		int num = At(_bp);
		int num2 = At(_bp + 1);
		if (num == 255)
		{
			if (num2 > 143)
			{
				_c += 65280u;
				_ct = 8;
			}
			else
			{
				_bp++;
				_c += (uint)(num2 << 9);
				_ct = 7;
			}
		}
		else
		{
			_bp++;
			_c += (uint)(num2 << 8);
			_ct = 8;
		}
	}

	public int Decode(int cx)
	{
		int num = _state[cx];
		uint num2 = (uint)Qe[num];
		_a -= num2;
		int result;
		if (_c >> 16 < num2)
		{
			if (_a < num2)
			{
				_a = num2;
				result = _mps[cx];
				_state[cx] = Nmps[num];
			}
			else
			{
				_a = num2;
				result = 1 - _mps[cx];
				if (Sw[num] != 0)
				{
					_mps[cx] = (byte)(1 - _mps[cx]);
				}
				_state[cx] = Nlps[num];
			}
			Renorm();
		}
		else
		{
			_c -= num2 << 16;
			if ((_a & 0x8000) == 0)
			{
				if (_a < num2)
				{
					result = 1 - _mps[cx];
					if (Sw[num] != 0)
					{
						_mps[cx] = (byte)(1 - _mps[cx]);
					}
					_state[cx] = Nlps[num];
				}
				else
				{
					result = _mps[cx];
					_state[cx] = Nmps[num];
				}
				Renorm();
			}
			else
			{
				result = _mps[cx];
			}
		}
		return result;
	}

	private void Renorm()
	{
		do
		{
			if (_ct == 0)
			{
				ByteIn();
			}
			_a <<= 1;
			_c <<= 1;
			_ct--;
		}
		while (_a < 32768);
	}
}
